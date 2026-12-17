using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace MiniParts.Tests;

public class ApprovalMatrixTests
{
    private sealed class HeaderAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identity = new ClaimsIdentity(new[]
            {
                new Claim("sub", "parts-mgr"),
                new Claim("name", "Trần Thế Dũng"),
                new Claim("email", "dung.tt@miniparts.vn"),
                new Claim("role", "Admin")
            }, "TestScheme", "name", "role");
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
    public async Task ApprovalMatrix_PoThresholds_MultiStep_BatchApprove_And_AuditDiff()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mp_matrix_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var client = factory.CreateClient();

            // 1. Seeded PO (<30tr, 30-150tr, >150tr) + Stock Adjust + Warranty rules
            var rulesJson = await client.GetFromJsonAsync<JsonElement>("/api/v1/approval-matrix/rules");
            Assert.True(rulesJson.GetProperty("total").GetInt32() >= 5);

            // 2. Create a PO > 150tr -> must match 3-level rule PRT-PO-L3
            var createReqRes = await client.PostAsJsonAsync("/api/v1/approval-matrix/requests", new
            {
                docType = "PARTS_PO",
                docNo = "PO-TEST-2026-99",
                title = "Phiếu mua phụ tùng kiểm thử 195tr",
                summary = "Kiểm thử khớp quy tắc 3 cấp > 150tr",
                amount = 195_000_000m,
                requesterName = "Hoàng Hải Yến",
                requesterDept = "Mua hàng"
            });
            Assert.Equal(HttpStatusCode.OK, createReqRes.StatusCode);
            var reqItem = (await createReqRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("item");
            var reqId = reqItem.GetProperty("id").GetInt64();
            Assert.Equal(3, reqItem.GetProperty("totalLevels").GetInt32());
            Assert.Equal(1, reqItem.GetProperty("currentLevel").GetInt32());

            // Step 1 approve -> advances to Level 2
            var dec1 = await client.PostAsJsonAsync($"/api/v1/approval-matrix/requests/{reqId}/decide", new
            {
                action = "approve",
                comment = "Đã kiểm tra tồn ROP bước 1"
            });
            Assert.Equal(HttpStatusCode.OK, dec1.StatusCode);
            Assert.Equal(2, (await dec1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("item").GetProperty("currentLevel").GetInt32());

            // Step 2 reject -> Rejected
            var dec2 = await client.PostAsJsonAsync($"/api/v1/approval-matrix/requests/{reqId}/decide", new
            {
                action = "reject",
                comment = "Yêu cầu bổ sung báo giá đối chứng"
            });
            Assert.Equal(HttpStatusCode.OK, dec2.StatusCode);
            Assert.Equal("Rejected", (await dec2.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("item").GetProperty("status").GetString());

            // 3. Audit trail records exact before/after field diffs
            var audit = await client.GetFromJsonAsync<JsonElement>($"/api/v1/approval-matrix/requests/{reqId}/audit");
            var entries = audit.GetProperty("entries");
            Assert.True(entries.GetArrayLength() >= 3);
            Assert.Equal("Pending", entries[0].GetProperty("before").GetProperty("status").GetString());
            Assert.Equal("Rejected", entries[0].GetProperty("after").GetProperty("status").GetString());

            // 4. Atomic batch approve
            var pending = await client.GetFromJsonAsync<JsonElement>("/api/v1/approval-matrix/requests?status=Pending");
            var batchIds = pending.GetProperty("items").EnumerateArray().Take(2).Select(x => x.GetProperty("id").GetInt64()).ToList();
            Assert.NotEmpty(batchIds);

            var batchRes = await client.PostAsJsonAsync("/api/v1/approval-matrix/requests/batch-approve", new
            {
                ids = batchIds,
                comment = "Phê duyệt hàng loạt MiniParts"
            });
            Assert.Equal(HttpStatusCode.OK, batchRes.StatusCode);
            Assert.Equal(batchIds.Count, (await batchRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("approvedCount").GetInt32());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                if (File.Exists(dbFile + suffix))
                {
                    try { File.Delete(dbFile + suffix); } catch { }
                }
            }
        }
    }
}
