using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiniParts.Data;
using Xunit;

namespace MiniParts.Tests;

public class PlatformCopilotConsentTests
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
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var rolesRaw = Request.Headers.TryGetValue("X-Test-Roles", out var r) ? r.ToString() : "User";
            var claims = new List<Claim>
            {
                new("sub", uid.ToString()),
                new("name", uid.ToString()),
                new("email", $"{uid}@vinacore.vn")
            };
            foreach (var role in rolesRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                claims.Add(new Claim("role", role));
            }

            var identity = new ClaimsIdentity(claims, "TestScheme", "name", "role");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "TestScheme")));
        }
    }

    private static WebApplicationFactory<Program> CreateFactory(string dbFile) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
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

    [Fact]
    public async Task ConsentEndpoints_EnforceTier1_And_PersistViaAdoNet()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mp_consent_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var client = factory.CreateClient();

            var policy = await client.GetFromJsonAsync<JsonElement>("/api/v1/consent/policy");
            Assert.Equal("2026.1", policy.GetProperty("policyVersion").GetString());

            var bad = await client.PostAsJsonAsync("/api/v1/consent/accept", new
            {
                userId = "u-parts-1",
                email = "thukho@vinacore.vn",
                fullName = "Phạm Thủ Kho",
                consentProfileAndLogin = false,
                consentPreferencesAndAiHistory = true
            });
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

            // Khách không xem được đồng thuận của người khác chỉ bằng mã tài khoản.
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/consent/me?userId=u-parts-1")).StatusCode);

            client.DefaultRequestHeaders.Add("X-Test-User", "u-parts-1");
            var ok = await client.PostAsJsonAsync("/api/v1/consent/accept", new
            {
                userId = "u-parts-1",
                email = "u-parts-1@vinacore.vn",
                fullName = "Phạm Thủ Kho",
                role = "ThuKho",
                consentProfileAndLogin = true,
                consentPreferencesAndAiHistory = true
            });
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

            var status = await client.GetFromJsonAsync<JsonElement>("/api/v1/consent/me?userId=u-parts-1");
            Assert.True(status.GetProperty("hasAcceptedTier1").GetBoolean());
            Assert.True(status.GetProperty("hasAcceptedTier2").GetBoolean());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }

    [Fact]
    public async Task PartsCopilot_EnforcesRbac_TracesSupersession_And_ConfirmsBeforePrWrite()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mp_copilot_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);

            // Guest gets 200 OK with empty toolset (no 401 console spam)
            using var guest = factory.CreateClient();
            var guestMeta = await guest.GetAsync("/api/v1/copilot/meta");
            Assert.Equal(HttpStatusCode.OK, guestMeta.StatusCode);
            var guestMetaJson = await guestMeta.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Empty(guestMetaJson.GetProperty("allowedTools").EnumerateArray());

            // CoVanDV (ServiceAdvisor) can inspect stock & trace supersession; blocked from ROP procurement & PR creation
            using var advisorClient = factory.CreateClient();
            advisorClient.DefaultRequestHeaders.Add("X-Test-User", "covandv-mp");
            advisorClient.DefaultRequestHeaders.Add("X-Test-Roles", "CoVanDV");

            var advisorMeta = await advisorClient.GetFromJsonAsync<JsonElement>("/api/v1/copilot/meta");
            Assert.Equal("PartsCopilot", advisorMeta.GetProperty("persona").GetProperty("botName").GetString());
            var advisorTools = advisorMeta.GetProperty("allowedTools").EnumerateArray().Select(x => x.GetProperty("name").GetString()).ToList();
            Assert.Contains("check_part_stock_and_bin", advisorTools);
            Assert.Contains("trace_part_supersession", advisorTools);
            Assert.DoesNotContain("create_purchase_requisition_draft", advisorTools);

            // RBAC blocks CoVanDV from ROP replenishment & PR creation -> 403
            var blockedRop = await advisorClient.PostAsJsonAsync("/api/v1/copilot/chat", new
            {
                message = "Danh sách cảnh báo phụ tùng dưới định mức ROP cần đặt hàng"
            });
            Assert.Equal(HttpStatusCode.Forbidden, blockedRop.StatusCode);
            Assert.True((await blockedRop.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("blockedByRbac").GetBoolean());

            // ReadOnly 1: Check stock & bin for seeded SKU PT-BRAKE-PAD
            var stockResp = await advisorClient.PostAsJsonAsync("/api/v1/copilot/chat", new
            {
                message = "Kiểm tra tồn kho và vị trí kệ Bin mã PT-BRAKE-PAD"
            });
            Assert.Equal(HttpStatusCode.OK, stockResp.StatusCode);
            var stockJson = await stockResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("check_part_stock_and_bin", stockJson.GetProperty("toolExecuted").GetString());
            Assert.Equal("PT-BRAKE-PAD", stockJson.GetProperty("entityCode").GetString());
            Assert.Contains("B2-03", stockJson.GetProperty("reply").GetString());

            // ReadOnly 2: Multi-hop supersession trace 58101-OLD -> PT-BRAKE-PAD -> PT-BRAKE-RR
            var supResp = await advisorClient.PostAsJsonAsync("/api/v1/copilot/chat", new
            {
                message = "Truy vết chuỗi mã thay thế OEM cho 58101-OLD"
            });
            Assert.Equal(HttpStatusCode.OK, supResp.StatusCode);
            var supJson = await supResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("trace_part_supersession", supJson.GetProperty("toolExecuted").GetString());
            Assert.Equal("PT-BRAKE-RR", supJson.GetProperty("entityCode").GetString());
            Assert.Contains("PT-BRAKE-PAD", supJson.GetProperty("reply").GetString());

            // MuaHang / ThuKho / Admin can view ROP alerts and draft Purchase Requisition with Confirm Card
            using var buyerClient = factory.CreateClient();
            buyerClient.DefaultRequestHeaders.Add("X-Test-User", "muahang-mp");
            buyerClient.DefaultRequestHeaders.Add("X-Test-Roles", "MuaHang");

            var ropResp = await buyerClient.PostAsJsonAsync("/api/v1/copilot/chat", new
            {
                message = "Danh sách cảnh báo phụ tùng dưới định mức ROP"
            });
            Assert.Equal(HttpStatusCode.OK, ropResp.StatusCode);
            var ropJson = await ropResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("list_rop_replenishment_alerts", ropJson.GetProperty("toolExecuted").GetString());
            Assert.True(ropJson.GetProperty("table").GetProperty("rows").GetArrayLength() >= 1);

            // Mutating: Stage PR draft for NCC-BOSCH (must NOT persist yet)
            var draftResp = await buyerClient.PostAsJsonAsync("/api/v1/copilot/chat", new
            {
                message = "Lập đề xuất mua hàng PR cho các mã dưới ROP nhà cung cấp NCC-BOSCH"
            });
            Assert.Equal(HttpStatusCode.OK, draftResp.StatusCode);
            var draftJson = await draftResp.Content.ReadFromJsonAsync<JsonElement>();
            var actionId = draftJson.GetProperty("pendingAction").GetProperty("actionId").GetString()!;

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.False(await db.PurchaseRequisitions.AnyAsync(p => p.SupplierCode == "NCC-BOSCH" && p.Status == "Draft"));
            }

            // Confirm writes real PurchaseRequisition to DB
            var confirmResp = await buyerClient.PostAsync($"/api/v1/copilot/confirm/{actionId}", null);
            Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);
            var confirmJson = await confirmResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("create_purchase_requisition_draft", confirmJson.GetProperty("toolExecuted").GetString());
            var prNo = confirmJson.GetProperty("entityCode").GetString();
            Assert.True(prNo is not null && prNo.StartsWith("PR-", StringComparison.Ordinal),
                $"Expected PR-* entityCode but got '{prNo}'. Reply: {confirmJson.GetProperty("reply").GetString()}");

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.True(await db.PurchaseRequisitions.AnyAsync(p => p.PrNo == prNo && p.SupplierCode == "NCC-BOSCH" && p.Status == "Draft"));
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }
}
