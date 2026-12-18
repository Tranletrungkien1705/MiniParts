using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace MiniParts.Tests;

public sealed class ReplenishmentCycleAuditTests
{
    private sealed class HeaderAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var uid) || string.IsNullOrWhiteSpace(uid))
                return Task.FromResult(AuthenticateResult.NoResult());

            var rolesRaw = Request.Headers.TryGetValue("X-Test-Roles", out var r)
                ? r.ToString()
                : "Admin,WarehouseManager,PurchasingManager,SalesManager,ChiefAccountant,Staff";
            var claims = new List<Claim>
            {
                new("sub", uid.ToString()),
                new("name", uid.ToString()),
                new("email", $"{uid}@miniparts.vn")
            };
            foreach (var role in rolesRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                claims.Add(new Claim("role", role));

            var identity = new ClaimsIdentity(claims, "TestScheme", "name", "role");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "TestScheme")));
        }
    }

    private static WebApplicationFactory<Program> CreateFactory(string dbFile) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={dbFile}");
            builder.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={dbFile}"
                });
            });
            builder.ConfigureServices(services =>
            {
                services.AddAuthentication(opts =>
                {
                    opts.DefaultAuthenticateScheme = "TestScheme";
                    opts.DefaultChallengeScheme = "TestScheme";
                }).AddScheme<AuthenticationSchemeOptions, HeaderAuthHandler>("TestScheme", _ => { });
            });
        });

    private static HttpRequestMessage AuthReq(
        HttpMethod method,
        string url,
        object? body = null,
        string user = "planner-ops",
        string roles = "Admin,WarehouseManager,PurchasingManager,ChiefAccountant,Staff")
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Add("X-Test-User", user);
        req.Headers.Add("X-Test-Roles", roles);
        if (body != null) req.Content = JsonContent.Create(body);
        return req;
    }

    private static async Task<JsonElement> EnsureJsonOkAsync(HttpResponseMessage res, string step)
    {
        var raw = await res.Content.ReadAsStringAsync();
        Assert.True(res.IsSuccessStatusCode, $"{step} failed ({(int)res.StatusCode}): {raw}");
        return JsonDocument.Parse(raw).RootElement.Clone();
    }

    [Fact]
    public async Task Replenishment_ReorderRules_CycleCountSessions_And_AuditDiffEndpoints_WorkEndToEnd()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mp_biz_depth_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var client = factory.CreateClient();

            // 0. Guest 401 checks
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/replenishment/suggestions")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/reorder-points")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/cycle-counts/sessions")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/audit-trail")).StatusCode);

            // 1. Replenishment suggestions + batch Draft PO generation
            var sug = await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Get, "/api/v1/replenishment/suggestions?belowRopOnly=true")),
                "GET replenishment suggestions");
            Assert.True(sug.GetProperty("count").GetInt32() >= 1);
            var firstSugSku = sug.GetProperty("items")[0].GetProperty("sku").GetString()!;

            var genPo = await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Post, "/api/v1/replenishment/generate-po", new
                {
                    skus = new[] { firstSugSku },
                    overrides = new[] { new { sku = firstSugSku, qty = 25 } },
                    note = "xUnit batch draft PO"
                })),
                "POST replenishment generate-po");
            Assert.Equal(1, genPo.GetProperty("createdCount").GetInt32());
            Assert.Equal("Draft", genPo.GetProperty("orders")[0].GetProperty("status").GetString());

            // 2. Reorder points list & update -> writes ReorderRule EntityAuditLog
            var ropList = await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Get, "/api/v1/reorder-points?q=PT-BRAKE-PAD")),
                "GET reorder-points");
            Assert.True(ropList.GetProperty("count").GetInt32() >= 1);

            var ropUpdate = await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Put, "/api/v1/reorder-points", new
                {
                    items = new[]
                    {
                        new
                        {
                            sku = "PT-BRAKE-PAD",
                            minStock = 18,
                            reorderPoint = 26,
                            maxStock = 75,
                            safetyStock = 8,
                            leadTimeDays = 5
                        }
                    }
                })),
                "PUT reorder-points");
            Assert.Equal(1, ropUpdate.GetProperty("updatedCount").GetInt32());

            // 3. Cycle Count Session lifecycle using numeric session id + Maker != Checker
            var createdSession = await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Post, "/api/v1/cycle-counts/sessions", new
                {
                    warehouseCode = "KHO-PT01",
                    abcScope = "All",
                    blindCount = true,
                    note = "xUnit cycle session",
                    skus = new[] { "PT-BRAKE-PAD" }
                }, user: "maker-wh")),
                "POST cycle-counts/sessions");
            var countNo = createdSession.GetProperty("countNo").GetString()!;

            var sessionsList = await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Get, "/api/v1/cycle-counts/sessions")),
                "GET cycle-counts/sessions");
            long sessionId = 0;
            foreach (var s in sessionsList.GetProperty("items").EnumerateArray())
            {
                if (s.GetProperty("countNo").GetString() == countNo)
                {
                    sessionId = s.GetProperty("id").GetInt64();
                    break;
                }
            }
            Assert.True(sessionId > 0);

            await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Post, $"/api/v1/cycle-counts/{sessionId}/start", user: "maker-wh")),
                "POST cycle-counts/{id}/start");

            var sessionDetailCounting = await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Get, $"/api/v1/cycle-counts/sessions/{sessionId}")),
                "GET cycle-counts/sessions/{id}");
            Assert.Equal(JsonValueKind.Null, sessionDetailCounting.GetProperty("totalVarianceQty").ValueKind);

            var submitRes = await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Post, $"/api/v1/cycle-counts/{sessionId}/submit-counts", new
                {
                    lines = new[] { new { sku = "PT-BRAKE-PAD", countedQty = 10, reason = "Kiểm kê mẫu xUnit" } },
                    note = "Đã đếm xong"
                }, user: "maker-wh")),
                "POST cycle-counts/{id}/submit-counts");
            Assert.Equal("Submitted", submitRes.GetProperty("status").GetString());

            var postVarianceRes = await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Post, $"/api/v1/cycle-counts/{sessionId}/post-variance", new
                {
                    approve = true,
                    approvedBy = "checker-acct",
                    note = "Chốt chênh lệch xUnit"
                }, user: "checker-acct")),
                "POST cycle-counts/{id}/post-variance");
            Assert.Equal("Approved", postVarianceRes.GetProperty("status").GetString());

            // 4. Audit Trail field-level diff & restore preview
            var auditQuery = await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Get, "/api/v1/audit-trail?entityType=ReorderRule&entityId=PT-BRAKE-PAD")),
                "GET audit-trail");
            Assert.True(auditQuery.GetProperty("totalCount").GetInt32() >= 1);
            var firstEntry = auditQuery.GetProperty("items")[0];
            var entryId = firstEntry.GetProperty("id").GetInt64();
            Assert.True(firstEntry.GetProperty("changedFieldCount").GetInt32() >= 1);

            var diffRes = await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Get, $"/api/v1/audit-trail/{entryId}/diff")),
                "GET audit-trail/{entryId}/diff");
            Assert.Equal(entryId, diffRes.GetProperty("entry").GetProperty("id").GetInt64());
            Assert.True(diffRes.GetProperty("entry").GetProperty("changes").GetArrayLength() >= 1);

            var restorePreview = await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Post, $"/api/v1/audit-trail/{entryId}/restore-preview")),
                "POST audit-trail/{entryId}/restore-preview");
            Assert.True(restorePreview.GetProperty("exists").GetBoolean());
            Assert.True(restorePreview.GetProperty("canRestore").GetBoolean());
            Assert.True(restorePreview.GetProperty("changedFieldCount").GetInt32() >= 1);

            // Also verify CycleCount audit entry was logged
            var ccAudit = await EnsureJsonOkAsync(
                await client.SendAsync(AuthReq(HttpMethod.Get, $"/api/v1/audit-trail?entityType=CycleCount&entityId={Uri.EscapeDataString(countNo)}")),
                "GET cycle count audit trail");
            Assert.True(ccAudit.GetProperty("totalCount").GetInt32() >= 2);
        }
        finally
        {
            if (File.Exists(dbFile))
            {
                try { File.Delete(dbFile); }
                catch (IOException ex) { Console.WriteLine($"Cleanup skipped: {ex.Message}"); }
            }
        }
    }
}
