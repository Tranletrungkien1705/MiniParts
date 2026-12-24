using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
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

public sealed class DomainWorkflowE2ETests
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

            var rolesRaw = Request.Headers.TryGetValue("X-Test-Roles", out var r)
                ? r.ToString()
                : "Admin,WarehouseManager,PurchasingManager,SalesManager,ChiefAccountant,Staff";
            var claims = new List<Claim>
            {
                new("sub", uid.ToString()),
                new("name", uid.ToString()),
                new("email", uid.ToString().Contains('@') ? uid.ToString() : $"{uid}@miniparts.vn")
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
        string user = "e2e-ops",
        string roles = "Admin,WarehouseManager,PurchasingManager,SalesManager,ChiefAccountant,Staff")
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
    public async Task EmailGhiCung_KhongCoVai_ChiDuocXem_VaiAdminVanDungDuoc()
    {
        await using var factory = CreateFactory(Path.Combine(Path.GetTempPath(), $"mp_role_{Guid.NewGuid():N}.db"));
        using var client = factory.CreateClient();
        const string email = "admin@vinacore.vn"; // email không được tự thành vai
        object part = new { sku = "PT-VAI-01", name = "Lọc gió kiểm vai trò", unit = "Cái", price = 100_000m, stockQty = 1, costPrice = 50_000m, minStock = 1, warehouseCode = "KHO-PT01" };

        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(AuthReq(HttpMethod.Get, "/api/parts", user: email, roles: ","))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(AuthReq(HttpMethod.Post, "/api/parts", part, email, ","))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(AuthReq(HttpMethod.Delete, "/api/p2/kit-boms/1", null, email, ","))).StatusCode);
        await EnsureJsonOkAsync(await client.SendAsync(AuthReq(HttpMethod.Post, "/api/parts", part, email, "Admin")), "Vai Admin thêm phụ tùng");
    }

    [Fact]
    public async Task EndToEnd_CatalogRop_ReceiveAllocate_TransferKitBom_RecallTt78_Export_And_Guest401()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"mp_domain_e2e_{Guid.NewGuid():N}.db");
        try
        {
            await using var factory = CreateFactory(dbFile);
            using var client = factory.CreateClient();

            // 0. Guest 401 enforcement
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/parts")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/parts", new { sku = "X", name = "Y" })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/v1/replenishment/recalculate", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/p2/kit-boms/bundle", new { kitCode = "X", qty = 1 })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/p2/recall-campaigns", new { title = "R" })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/export/parts.pdf")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/export/parts.xlsx")).StatusCode);

            // 1. Part Catalog + ABC-XYZ ROP recalculation
            var addCompRes = await client.SendAsync(AuthReq(HttpMethod.Post, "/api/parts", new
            {
                sku = "PT-E2E-COMP",
                name = "Cụm bơm nhiên liệu E2E",
                unit = "Cái",
                price = 850_000m,
                stockQty = 20,
                category = "Hệ thống nhiên liệu",
                locationBin = "A1-01",
                costPrice = 500_000m,
                minStock = 15,
                warehouseCode = "KHO-PT01",
                vatRate = 10,
                abcClass = "A",
                preferredSupplierCode = "NCC-MOBIS"
            }));
            addCompRes.EnsureSuccessStatusCode();

            var addKitRes = await client.SendAsync(AuthReq(HttpMethod.Post, "/api/parts", new
            {
                sku = "PT-E2E-KIT",
                name = "Bộ bảo dưỡng nhiên liệu E2E",
                unit = "Bộ",
                price = 1_800_000m,
                stockQty = 0,
                category = "Kit bảo dưỡng",
                locationBin = "A1-02",
                costPrice = 1_000_000m,
                minStock = 2,
                warehouseCode = "KHO-PT01",
                vatRate = 10,
                abcClass = "A"
            }));
            addKitRes.EnsureSuccessStatusCode();

            var ropRes = await client.SendAsync(AuthReq(HttpMethod.Post, "/api/v1/replenishment/recalculate?windowDays=90&zScore=1.65"));
            ropRes.EnsureSuccessStatusCode();
            var ropJson = await ropRes.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(ropJson.GetProperty("updatedSkus").GetInt32() >= 2);

            // Resolve part IDs & warehouse IDs
            var compDetail = await (await client.SendAsync(AuthReq(HttpMethod.Get, "/api/parts/PT-E2E-COMP"))).Content.ReadFromJsonAsync<JsonElement>();
            var kitDetail = await (await client.SendAsync(AuthReq(HttpMethod.Get, "/api/parts/PT-E2E-KIT"))).Content.ReadFromJsonAsync<JsonElement>();
            var compPartId = compDetail.GetProperty("id").GetInt64();
            var kitPartId = kitDetail.GetProperty("id").GetInt64();

            var whJson = await (await client.SendAsync(AuthReq(HttpMethod.Get, "/api/v1/master/warehouses"))).Content.ReadFromJsonAsync<JsonElement>();
            var whItems = whJson.GetProperty("items");
            long mainWhId = 0;
            string? targetWhCode = null;
            foreach (var w in whItems.EnumerateArray())
            {
                var code = w.GetProperty("code").GetString()!;
                if (code == "KHO-PT01") mainWhId = w.GetProperty("id").GetInt64();
                else if (targetWhCode == null && w.GetProperty("warehouseType").GetString() != "Quarantine") targetWhCode = code;
            }
            Assert.True(mainWhId > 0);
            if (targetWhCode == null)
            {
                var newWhRes = await client.SendAsync(AuthReq(HttpMethod.Post, "/api/v1/master/warehouses", new
                {
                    code = "KHO-E2E-HCM",
                    name = "Kho Chi nhánh HCM E2E",
                    warehouseType = "Branch",
                    province = "TP.HCM"
                }));
                newWhRes.EnsureSuccessStatusCode();
                targetWhCode = "KHO-E2E-HCM";
            }

            // 2. Stock Receive (PO -> Approve -> Order -> GRN -> IQC -> Putaway) + B2B Allocation
            var supJson = await (await client.SendAsync(AuthReq(HttpMethod.Get, "/api/v1/master/suppliers"))).Content.ReadFromJsonAsync<JsonElement>();
            var supplierCode = supJson.GetProperty("items")[0].GetProperty("code").GetString()!;

            var poRes = await client.SendAsync(AuthReq(HttpMethod.Post, "/api/v1/purchase-orders", new
            {
                supplierCode,
                warehouseCode = "KHO-PT01",
                lines = new[] { new { sku = "PT-E2E-COMP", orderedQty = 20, unitCost = 500_000m } },
                note = "PO E2E Workflow"
            }));
            poRes.EnsureSuccessStatusCode();
            var poNo = (await poRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("poNo").GetString()!;

            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(AuthReq(HttpMethod.Post, $"/api/v1/purchase-orders/{poNo}/approve", user: "e2e-ops"))).StatusCode);
            (await client.SendAsync(AuthReq(HttpMethod.Post, $"/api/v1/purchase-orders/{poNo}/approve", user: "e2e-checker"))).EnsureSuccessStatusCode();
            (await client.SendAsync(AuthReq(HttpMethod.Post, $"/api/v1/purchase-orders/{poNo}/order", user: "e2e-checker"))).EnsureSuccessStatusCode();

            var grnRes = await client.SendAsync(AuthReq(HttpMethod.Post, "/api/v1/grn", new { poNo, note = "GRN E2E" }));
            var grnNo = (await EnsureJsonOkAsync(grnRes, "CreateGRN")).GetProperty("grnNo").GetString()!;

            var iqcRes = await client.SendAsync(AuthReq(HttpMethod.Post, $"/api/v1/grn/{grnNo}/iqc", new
            {
                lines = new[]
                {
                    new { sku = "PT-E2E-COMP", acceptedQty = 20, rejectedQty = 0, targetBinCode = "A1-01", lotNo = "LOT-E2E-01", iqcNote = (string?)null }
                },
                inspectedBy = "e2e-ops"
            }));
            await EnsureJsonOkAsync(iqcRes, "IqcGRN");

            var putawayRes = await client.SendAsync(AuthReq(HttpMethod.Post, $"/api/v1/grn/{grnNo}/putaway"));
            await EnsureJsonOkAsync(putawayRes, "PutawayGRN");

            var afterReceive = await (await client.SendAsync(AuthReq(HttpMethod.Get, "/api/parts/PT-E2E-COMP"))).Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(40, afterReceive.GetProperty("stockQty").GetInt32());

            var dealerJson = await (await client.SendAsync(AuthReq(HttpMethod.Get, "/api/v1/master/dealers"))).Content.ReadFromJsonAsync<JsonElement>();
            string? dealerCode = null;
            foreach (var d in dealerJson.GetProperty("items").EnumerateArray())
            {
                if (d.GetProperty("creditStatus").GetString() == "Normal")
                {
                    dealerCode = d.GetProperty("dealerCode").GetString();
                    break;
                }
            }
            dealerCode ??= dealerJson.GetProperty("items")[0].GetProperty("dealerCode").GetString()!;

            var orderRes = await client.SendAsync(AuthReq(HttpMethod.Post, "/api/orders", new
            {
                dealerCode,
                orderType = "Stock",
                lines = new[] { new { sku = "PT-E2E-COMP", qty = 5 } },
                note = "Đơn B2B E2E"
            }));
            orderRes.EnsureSuccessStatusCode();
            var orderNo = (await orderRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderNo").GetString()!;

            var confirmOrderRes = await client.SendAsync(AuthReq(HttpMethod.Post, $"/api/orders/{orderNo}/confirm"));
            confirmOrderRes.EnsureSuccessStatusCode();

            var afterAlloc = await (await client.SendAsync(AuthReq(HttpMethod.Get, "/api/parts/PT-E2E-COMP"))).Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(35, afterAlloc.GetProperty("stockQty").GetInt32());

            // 3. Inter-Warehouse Transfer + Kit/BOM Bundle
            var trRes = await client.SendAsync(AuthReq(HttpMethod.Post, "/api/v1/transfers", new
            {
                fromWarehouseCode = "KHO-PT01",
                toWarehouseCode = targetWhCode,
                lines = new[] { new { sku = "PT-E2E-COMP", qty = 3 } },
                carrierName = "Nội bộ E2E"
            }));
            trRes.EnsureSuccessStatusCode();
            var trNo = (await trRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("transferNo").GetString()!;

            (await client.SendAsync(AuthReq(HttpMethod.Post, $"/api/v1/transfers/{trNo}/dispatch"))).EnsureSuccessStatusCode();
            var recTrRes = await client.SendAsync(AuthReq(HttpMethod.Post, $"/api/v1/transfers/{trNo}/receive", new
            {
                lines = new[] { new { sku = "PT-E2E-COMP", receivedQty = 3, damagedQty = 0 } }
            }));
            recTrRes.EnsureSuccessStatusCode();
            Assert.Equal("Received", (await recTrRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

            var bomRes = await client.SendAsync(AuthReq(HttpMethod.Post, "/api/p2/kit-boms", new
            {
                kitPartId,
                componentPartId = compPartId,
                componentQty = 2,
                notes = "Định mức Kit E2E"
            }));
            bomRes.EnsureSuccessStatusCode();

            var bundleRes = await client.SendAsync(AuthReq(HttpMethod.Post, "/api/p2/kit-boms/bundle", new
            {
                kitPartId,
                warehouseId = mainWhId,
                qty = 2
            }));
            bundleRes.EnsureSuccessStatusCode();
            var bundleJson = await bundleRes.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Bundle", bundleJson.GetProperty("operation").GetString());

            var kitAfterBundle = await (await client.SendAsync(AuthReq(HttpMethod.Get, "/api/parts/PT-E2E-KIT"))).Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(2, kitAfterBundle.GetProperty("stockQty").GetInt32());

            // 4. Quality Recall Quarantine + TT78 XML Preview + Real Binary Exports
            var recallRes = await client.SendAsync(AuthReq(HttpMethod.Post, "/api/p2/recall-campaigns", new
            {
                title = "Thu hồi lô LOT-E2E-01",
                partId = compPartId,
                affectedLotPattern = "LOT-E2E*",
                severity = "Cao",
                notes = "Cách ly kiểm tra E2E"
            }));
            recallRes.EnsureSuccessStatusCode();
            var recallId = (await recallRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();

            var quarRes = await client.SendAsync(AuthReq(HttpMethod.Post, $"/api/p2/recall-campaigns/{recallId}/quarantine"));
            quarRes.EnsureSuccessStatusCode();
            var quarJson = await quarRes.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(quarJson.GetProperty("lotsQuarantined").GetInt32() >= 1);
            Assert.True(quarJson.GetProperty("totalQtyQuarantined").GetInt32() >= 1);

            var tt78Res = await client.SendAsync(AuthReq(HttpMethod.Get, $"/api/v1/invoices/tt78/order/{orderNo}/xml"));
            tt78Res.EnsureSuccessStatusCode();
            var tt78Json = await tt78Res.Content.ReadFromJsonAsync<JsonElement>();
            var xmlStr = tt78Json.GetProperty("xml").GetString()!;
            Assert.Contains("<HDon", xmlStr);
            Assert.Contains("<TgTTTBChu>", xmlStr);

            var xlsxRes = await client.SendAsync(AuthReq(HttpMethod.Get, "/api/v1/export/parts.xlsx"));
            xlsxRes.EnsureSuccessStatusCode();
            var xlsxBytes = await xlsxRes.Content.ReadAsByteArrayAsync();
            Assert.True(xlsxBytes.Length > 500);
            Assert.Equal((byte)'P', xlsxBytes[0]);
            Assert.Equal((byte)'K', xlsxBytes[1]);

            var pdfRes = await client.SendAsync(AuthReq(HttpMethod.Get, "/api/v1/export/parts.pdf"));
            pdfRes.EnsureSuccessStatusCode();
            var pdfBytes = await pdfRes.Content.ReadAsByteArrayAsync();
            Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

            var slipRes = await client.SendAsync(AuthReq(HttpMethod.Get, $"/api/v1/export/orders/{orderNo}/slip.pdf"));
            slipRes.EnsureSuccessStatusCode();
            var slipBytes = await slipRes.Content.ReadAsByteArrayAsync();
            Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(slipBytes, 0, 5));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbFile)) File.Delete(dbFile);
        }
    }
}
