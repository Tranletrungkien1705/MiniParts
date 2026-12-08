using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;
using VinaCore.Core.Copilot;

namespace MiniParts.Services;

internal static partial class PartsCopilotHelper
{
    public static IServiceScope CreateTenantScope(IServiceScopeFactory scopeFactory, CopilotActorContext actor)
    {
        var scope = scopeFactory.CreateScope();
        var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        if (Guid.TryParse(actor.TenantId, out var tid) && tid != Guid.Empty)
        {
            tenant.OrgId = tid;
        }
        return scope;
    }

    public static string? ExtractStringArg(IReadOnlyDictionary<string, object?> args, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (args.TryGetValue(k, out var val) && val is not null)
            {
                var s = val.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(s)) return s;
            }
        }
        return null;
    }

    public static string? ExtractSkuOrCode(IReadOnlyDictionary<string, object?> args)
    {
        var query = ExtractStringArg(args, "query") ?? string.Empty;
        var explicitCode = ExtractStringArg(args, "sku", "code");
        if (!string.IsNullOrWhiteSpace(explicitCode)
            && !explicitCode.StartsWith("NCC-", StringComparison.OrdinalIgnoreCase)
            && !explicitCode.StartsWith("KHO-", StringComparison.OrdinalIgnoreCase))
        {
            return explicitCode.ToUpperInvariant();
        }

        var pt = PtSkuRegex().Match(query.ToUpperInvariant());
        if (pt.Success) return pt.Value;

        var oem = OemCodeRegex().Match(query.ToUpperInvariant());
        if (oem.Success) return oem.Value;

        var old = OldCodeRegex().Match(query.ToUpperInvariant());
        return old.Success ? old.Value : explicitCode?.ToUpperInvariant();
    }

    public static string? ExtractSupplierCode(IReadOnlyDictionary<string, object?> args)
    {
        var explicitSup = ExtractStringArg(args, "supplierCode", "supplier");
        if (!string.IsNullOrWhiteSpace(explicitSup) && explicitSup.StartsWith("NCC-", StringComparison.OrdinalIgnoreCase))
        {
            return explicitSup.ToUpperInvariant();
        }
        var query = ExtractStringArg(args, "query") ?? string.Empty;
        var m = SupplierRegex().Match(query.ToUpperInvariant());
        return m.Success ? m.Value : explicitSup?.ToUpperInvariant();
    }

    public static string? ExtractWarehouseCode(IReadOnlyDictionary<string, object?> args)
    {
        var explicitWh = ExtractStringArg(args, "warehouse", "warehouseCode");
        if (!string.IsNullOrWhiteSpace(explicitWh)) return explicitWh.ToUpperInvariant();
        var query = ExtractStringArg(args, "query") ?? string.Empty;
        var m = WarehouseRegex().Match(query.ToUpperInvariant());
        return m.Success ? m.Value : null;
    }

    [GeneratedRegex(@"\bPT[-_][A-Z0-9-]{2,20}\b")]
    private static partial Regex PtSkuRegex();

    [GeneratedRegex(@"\b\d{5}-[A-Z0-9]{4,8}\b")]
    private static partial Regex OemCodeRegex();

    [GeneratedRegex(@"\b[A-Z0-9]{3,8}-(?:OLD|V\d)\b")]
    private static partial Regex OldCodeRegex();

    [GeneratedRegex(@"\bNCC-[A-Z0-9]{2,12}\b")]
    private static partial Regex SupplierRegex();

    [GeneratedRegex(@"\bKHO-[A-Z0-9]{2,10}\b")]
    private static partial Regex WarehouseRegex();
}

public sealed class CheckPartStockAndBinTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "check_part_stock_and_bin";
    public string DisplayName => "Tra cứu Tồn kho & Vị trí Kệ Bin";
    public string Description => "Kiểm tra số lượng tồn thực tế, giữ chỗ Xưởng, tồn khả dụng, kệ Bin, lô và định mức ROP theo mã SKU, mã OEM hoặc tên phụ tùng.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "ThuKho", "Warehouse", "MuaHang", "Procurement", "CoVanDV", "ServiceAdvisor", "Sales", "Manager", "User"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("sku", "string", "Mã SKU (VD: PT-BRAKE-PAD, PT-OIL-5W30), mã OEM hoặc từ khóa tên phụ tùng", true)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["ton kho", "ke bin", "vi tri ke", "kiem tra ton", "ma phu tung", "tra cuu phu tung", "ton phu tung", "bin", "sku"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = PartsCopilotHelper.CreateTenantScope(scopeFactory, actor);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;

        var key = PartsCopilotHelper.ExtractSkuOrCode(arguments)
            ?? PartsCopilotHelper.ExtractStringArg(arguments, "query")
            ?? string.Empty;
        var norm = VinaVietnameseIntentRouter.Normalize(key);

        var parts = await db.Parts.AsNoTracking().Where(p => p.OrgId == org).ToListAsync(ct);
        var matched = parts
            .Where(p => string.IsNullOrWhiteSpace(key)
                || p.Sku.Contains(key, StringComparison.OrdinalIgnoreCase)
                || (p.OemCode != null && p.OemCode.Contains(key, StringComparison.OrdinalIgnoreCase))
                || p.Name.Contains(key, StringComparison.OrdinalIgnoreCase)
                || VinaVietnameseIntentRouter.Normalize(p.Name).Contains(norm)
                || (p.CompatibleModels != null && p.CompatibleModels.Contains(key, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(p => p.Sku.Equals(key, StringComparison.OrdinalIgnoreCase))
            .ThenBy(p => p.Sku)
            .Take(10)
            .ToList();

        if (matched.Count == 0)
        {
            return new CopilotToolResult($"Không tìm thấy phụ tùng nào khớp '{key}'. Vui lòng thử mã SKU (VD: PT-OIL-5W30, PT-BRAKE-PAD).");
        }

        var skus = matched.Select(p => p.Sku).ToList();
        var binBalances = await db.PartBinBalances.AsNoTracking()
            .Where(b => b.OrgId == org && skus.Contains(b.PartSku))
            .OrderBy(b => b.WarehouseCode).ThenBy(b => b.BinCode)
            .ToListAsync(ct);

        var rows = matched.Select(p =>
        {
            var bins = binBalances.Where(b => b.PartSku == p.Sku)
                .Select(b => $"{b.WarehouseCode}/{b.BinCode}{(b.StockCondition != "Good" ? $"[{b.StockCondition}]" : "")}:{b.QtyOnHand}")
                .ToList();
            var binSummary = bins.Count > 0 ? string.Join("; ", bins) : $"{p.WarehouseCode}/{p.LocationBin ?? "—"}";
            var avail = Math.Max(0, p.StockQty - p.ReservedQty);
            return (IReadOnlyList<string>)new[]
            {
                p.Sku,
                p.OemCode ?? "—",
                p.Name,
                binSummary,
                avail.ToString(),
                p.ReservedQty.ToString(),
                $"{p.ReorderPoint} / {p.MinStock}",
                $"{p.Price:N0} đ"
            };
        }).ToList();

        var first = matched[0];
        var firstAvail = Math.Max(0, first.StockQty - first.ReservedQty);
        var summary = matched.Count == 1
            ? $"SKU **{first.Sku}** ({first.Name}): Tồn khả dụng **{firstAvail} {first.Unit}** (tổng {first.StockQty}, giữ chỗ {first.ReservedQty}), kệ **{first.LocationBin ?? "—"}** tại **{first.WarehouseCode}**, ROP **{first.ReorderPoint}**."
            : $"Tìm thấy **{matched.Count} mã phụ tùng** khớp '{key}' (đầu tiên: **{first.Sku}** · Khả dụng {firstAvail} · Kệ {first.LocationBin ?? "—"}).";

        return new CopilotToolResult(
            Summary: summary,
            Table: new CopilotTableData(
                Title: "Kết quả Tồn kho & Kệ Bin Phụ tùng",
                Columns: ["SKU", "Mã OEM", "Tên phụ tùng", "Kho / Kệ Bin", "Khả dụng", "Giữ chỗ RO", "ROP / Min", "Giá bán"],
                Rows: rows),
            ExportLinks:
            [
                new("Xuất Excel Tồn kho (.xlsx)", "xlsx", "/api/v1/export/parts.xlsx"),
                new("In Bảng giá & Tồn kho (PDF)", "pdf", "/api/v1/export/parts.pdf")
            ],
            EntityCode: first.Sku);
    }
}

public sealed class TracePartSupersessionTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "trace_part_supersession";
    public string DisplayName => "Truy vết Chuỗi Mã thay thế OEM";
    public string Description => "Truy vết đa chặng (multi-hop) chuỗi mã phụ tùng cũ -> mã thay thế OEM mới nhất (Supersession), tồn kho và giá bán của mã hiện hành.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "ThuKho", "Warehouse", "MuaHang", "Procurement", "CoVanDV", "ServiceAdvisor", "Sales", "Manager", "User"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("sku", "string", "Mã SKU hoặc mã OEM cũ cần truy vết thay thế (VD: 58101-OLD, PT-BRAKE-PAD, PT-AIR-FILT)", true)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["ma thay the", "supersession", "truy vet ma", "thay the", "doi ma", "ma cu", "ma moi"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = PartsCopilotHelper.CreateTenantScope(scopeFactory, actor);
        var wave2 = scope.ServiceProvider.GetRequiredService<IWave2SupplyService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;

        var sku = PartsCopilotHelper.ExtractSkuOrCode(arguments);
        if (string.IsNullOrWhiteSpace(sku))
        {
            var supList = await db.PartSupersessions.AsNoTracking().Where(s => s.OrgId == org).OrderByDescending(s => s.EffectiveDate).Take(10).ToListAsync(ct);
            if (supList.Count == 0)
            {
                return new CopilotToolResult("Vui lòng cung cấp mã SKU hoặc mã OEM cần truy vết thay thế (VD: 58101-OLD).");
            }
            sku = supList[0].OldSku;
        }

        var res = JsonSerializer.SerializeToElement(await wave2.TraceSupersessionChainAsync(sku));
        var isSuperseded = res.GetProperty("isSuperseded").GetBoolean();
        var latestSku = res.GetProperty("latestSku").GetString() ?? sku;
        var latestName = res.GetProperty("latestName").GetString() ?? latestSku;
        var latestAvail = res.GetProperty("latestAvailableQty").GetInt32();
        var latestPrice = res.GetProperty("latestPrice").GetDecimal();
        var chain = res.GetProperty("chain").EnumerateArray().Select(e => e.GetString() ?? "").ToList();
        var preds = res.GetProperty("predecessors").EnumerateArray().Select(e => e.GetString() ?? "").ToList();

        var chainText = string.Join(" -> ", chain);
        var predText = preds.Count > 0 ? string.Join(", ", preds) : "Không có";

        var summary = isSuperseded
            ? $"Chuỗi thay thế OEM của **{sku}**: `{chainText}`. Mã mới nhất hiện hành là **{latestSku}** ({latestName}) — khả dụng **{latestAvail}**, giá bán **{latestPrice:N0} đ**."
            : $"Mã **{sku}** hiện là phiên bản mới nhất (mã tiền nhiệm: {predText}), tồn khả dụng **{latestAvail}**, giá bán **{latestPrice:N0} đ**.";

        return new CopilotToolResult(
            Summary: summary,
            Table: new CopilotTableData(
                Title: $"Truy vết Supersession cho {sku}",
                Columns: ["Mã gốc tra cứu", "Chuỗi thay thế (Multi-hop)", "Mã hiện hành", "Tên phụ tùng mới", "Tồn khả dụng", "Giá bán", "Mã tiền nhiệm"],
                Rows:
                [[
                    sku,
                    chainText,
                    latestSku,
                    latestName,
                    latestAvail.ToString(),
                    $"{latestPrice:N0} đ",
                    predText
                ]]),
            ExportLinks:
            [
                new("Xuất Excel Danh mục (.xlsx)", "xlsx", "/api/v1/export/parts.xlsx"),
                new("In Bảng giá (PDF)", "pdf", "/api/v1/export/parts.pdf")
            ],
            EntityCode: latestSku);
    }
}

public sealed class ListRopReplenishmentAlertsTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_rop_replenishment_alerts";
    public string DisplayName => "Cảnh báo Phụ tùng dưới ROP cần Bổ sung";
    public string Description => "Liệt kê các mã phụ tùng có tồn khả dụng + hàng đang đặt (On-Order) nhỏ hơn hoặc bằng điểm tái đặt hàng (ROP) và đề xuất số lượng mua.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "ThuKho", "Warehouse", "MuaHang", "Procurement", "Manager"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("warehouse", "string", "Mã kho cần lọc (VD: KHO-PT01, tùy chọn)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["canh bao rop", "duoi rop", "can dat hang", "tai dat hang", "rop", "duoi dinh muc", "thieu ton", "bo sung ton"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = PartsCopilotHelper.CreateTenantScope(scopeFactory, actor);
        var partsSvc = scope.ServiceProvider.GetRequiredService<IPartsService>();
        var wh = PartsCopilotHelper.ExtractWarehouseCode(arguments);

        var el = JsonSerializer.SerializeToElement(await partsSvc.ReorderAlertsAsync());
        var items = el.GetProperty("items").EnumerateArray().ToList();
        if (!string.IsNullOrWhiteSpace(wh))
        {
            items = items.Where(x => string.Equals(x.GetProperty("WarehouseCode").GetString(), wh, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (items.Count == 0)
        {
            return new CopilotToolResult("Hiện chưa có mã phụ tùng nào chạm ngưỡng ROP cần tái đặt hàng.");
        }

        decimal totalEst = 0m;
        var rows = new List<IReadOnlyList<string>>();
        foreach (var it in items.Take(20))
        {
            var est = it.GetProperty("estimatedCost").GetDecimal();
            totalEst += est;
            var sup = it.TryGetProperty("PreferredSupplierCode", out var supEl) && supEl.ValueKind == JsonValueKind.String
                ? (supEl.GetString() ?? "NCC-MOBIS")
                : "NCC-MOBIS";
            rows.Add(new[]
            {
                it.GetProperty("Sku").GetString() ?? "",
                it.GetProperty("Name").GetString() ?? "",
                it.GetProperty("WarehouseCode").GetString() ?? "",
                sup,
                $"{it.GetProperty("availableQty").GetInt32()} (PO:{it.GetProperty("onOrderQty").GetInt32()})",
                it.GetProperty("ReorderPoint").GetInt32().ToString(),
                it.GetProperty("suggestedOrderQty").GetInt32().ToString(),
                $"{est:N0} đ"
            });
        }

        return new CopilotToolResult(
            Summary: $"Phát hiện **{items.Count} mã phụ tùng** đang dưới ngưỡng Min/ROP{(wh is not null ? $" tại {wh}" : "")}. Tổng giá trị đề xuất bổ sung ước tính **{totalEst:N0} đ**.",
            Table: new CopilotTableData(
                Title: "Danh sách Cảnh báo Tái đặt hàng (Min / ROP)",
                Columns: ["SKU", "Tên phụ tùng", "Kho", "NCC ưu tiên", "Khả dụng (PO)", "ROP", "SL đề xuất", "Dự kiến vốn"],
                Rows: rows),
            ExportLinks:
            [
                new("Xuất Excel Tồn thiếu (.xlsx)", "xlsx", "/api/v1/export/parts.xlsx?lowStockOnly=true"),
                new("In Báo cáo Tồn (PDF)", "pdf", "/api/v1/export/parts.pdf?lowStockOnly=true")
            ]);
    }
}

public sealed class CreatePurchaseRequisitionDraftTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "create_purchase_requisition_draft";
    public string DisplayName => "Lập Đề xuất Mua hàng (PR) từ ROP";
    public string Description => "Tự động tổng hợp các mã dưới điểm đặt hàng ROP chưa có PO bù để lập Đề xuất Mua hàng (PR) nháp theo Nhà cung cấp (luôn qua Thẻ Xác Nhận trước khi ghi DB).";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "ThuKho", "Warehouse", "MuaHang", "Procurement", "Manager"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("supplierCode", "string", "Mã nhà cung cấp cần lập PR (VD: NCC-BOSCH, NCC-MOBIS; bỏ trống để tách theo từng NCC)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["lap de xuat mua", "de xuat mua hang", "de xuat mua", "lap pr", "tao pr", "pr tu rop", "yeu cau mua hang", "purchase requisition", "mua bo sung", "tao de xuat mua", "dat mua ncc"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = PartsCopilotHelper.CreateTenantScope(scopeFactory, actor);
        var wave2 = scope.ServiceProvider.GetRequiredService<IWave2SupplyService>();
        var supCode = PartsCopilotHelper.ExtractSupplierCode(arguments);
        var requestedBy = actor.FullName ?? actor.UserId;

        try
        {
            var res = JsonSerializer.SerializeToElement(await wave2.CreatePrFromRopAsync(supCode, requestedBy));
            var count = res.GetProperty("createdCount").GetInt32();
            var items = res.GetProperty("items").EnumerateArray().ToList();
            if (count == 0 || items.Count == 0)
            {
                return new CopilotToolResult("Không tạo được đề xuất mua hàng PR nào từ các mã dưới ROP hiện tại.");
            }

            var firstPrNo = items[0].GetProperty("PrNo").GetString() ?? "";
            var totalCost = items.Sum(x => x.GetProperty("TotalEstimatedCost").GetDecimal());
            var rows = items.Select(x => (IReadOnlyList<string>)new[]
            {
                x.GetProperty("PrNo").GetString() ?? "",
                x.GetProperty("SupplierCode").GetString() ?? "",
                x.GetProperty("lineCount").GetInt32().ToString(),
                $"{x.GetProperty("TotalEstimatedCost").GetDecimal():N0} đ",
                "Draft"
            }).ToList();

            return new CopilotToolResult(
                Summary: $"Đã lập **{count} Đề xuất Mua hàng (PR)** nháp từ cảnh báo ROP ({string.Join(", ", items.Select(i => i.GetProperty("PrNo").GetString()))}), tổng dự trù **{totalCost:N0} đ**.",
                Table: new CopilotTableData(
                    Title: "Đề xuất Mua hàng (PR) vừa khởi tạo",
                    Columns: ["Số PR", "Mã NCC", "Số dòng SKU", "Tổng giá trị dự kiến", "Trạng thái"],
                    Rows: rows),
                EntityCode: firstPrNo);
        }
        catch (InvalidOperationException ex)
        {
            return new CopilotToolResult($"Không thể lập PR từ ROP: {ex.Message}");
        }
    }
}
