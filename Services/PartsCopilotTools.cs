using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;
using VinaCore.Core.Copilot;

namespace MiniParts.Services;

internal sealed record LivePartStock(
    long PartId,
    string Sku,
    int OnHandQty,
    int ReservedQty,
    int AvailableQty,
    int QuarantineQty,
    IReadOnlyList<PartBinBalance> Bins);

internal static partial class PartsCopilotHelper
{
    public static async Task<IServiceScope> CreateTenantScopeAsync(
        IServiceScopeFactory scopeFactory,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        Guid tid;
        if (string.IsNullOrWhiteSpace(actor.TenantId)
            || string.Equals(actor.TenantId.Trim(), "default", StringComparison.OrdinalIgnoreCase))
        {
            tid = TenantContext.DefaultOrgId;
        }
        else if (!Guid.TryParse(actor.TenantId.Trim(), out tid) || tid == Guid.Empty)
        {
            throw new UnauthorizedAccessException($"Mã đơn vị (TenantId) không hợp lệ: '{actor.TenantId}'. Không cho phép tự ý chuyển sang đơn vị khác.");
        }

        var scope = scopeFactory.CreateScope();
        try
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var exists = await db.Orgs.AsNoTracking().AnyAsync(o => o.Id == tid, ct);
            if (!exists)
            {
                scope.Dispose();
                throw new UnauthorizedAccessException($"TenantId không tồn tại trong hệ thống: '{tid}'.");
            }

            var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            tenant.OrgId = tid;
            return scope;
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }

    public static async Task<Dictionary<long, LivePartStock>> LoadLiveStockByPartIdAsync(
        AppDbContext db,
        Guid org,
        IReadOnlyList<Part> parts,
        CancellationToken ct = default)
    {
        if (parts.Count == 0) return [];

        var skuToPartId = parts.ToDictionary(p => p.Sku, p => p.Id, StringComparer.OrdinalIgnoreCase);
        var skus = parts.Select(p => p.Sku).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var balances = await db.PartBinBalances.AsNoTracking()
            .Where(b => b.OrgId == org && skus.Contains(b.PartSku))
            .OrderBy(b => b.WarehouseCode)
            .ThenBy(b => b.BinCode)
            .ToListAsync(ct);

        var groupedByPartId = balances
            .Where(b => skuToPartId.ContainsKey(b.PartSku))
            .GroupBy(b => skuToPartId[b.PartSku])
            .ToDictionary(g => g.Key, g => g.ToList());

        var result = new Dictionary<long, LivePartStock>(parts.Count);
        foreach (var p in parts)
        {
            var bins = groupedByPartId.TryGetValue(p.Id, out var list) ? list : [];
            var goodBins = bins.Where(b => string.Equals(b.StockCondition, "Good", StringComparison.OrdinalIgnoreCase)).ToList();
            var onHand = goodBins.Sum(b => b.QtyOnHand);
            var reserved = goodBins.Sum(b => b.QtyReserved);
            var avail = Math.Max(0, onHand - reserved);
            var quarantine = bins.Where(b => !string.Equals(b.StockCondition, "Good", StringComparison.OrdinalIgnoreCase)).Sum(b => b.QtyOnHand);
            result[p.Id] = new LivePartStock(p.Id, p.Sku, onHand, reserved, avail, quarantine, bins);
        }

        return result;
    }

    public static int? ExtractIntArg(IReadOnlyDictionary<string, object?> args, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (args.TryGetValue(k, out var val) && val is not null)
            {
                if (int.TryParse(val.ToString()?.Trim(), out var n)) return n;
            }
        }
        return null;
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
        using var scope = await PartsCopilotHelper.CreateTenantScopeAsync(scopeFactory, actor, ct);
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

        // Nguồn tồn kho sống duy nhất từ PartBinBalance (nhóm theo PartId)
        var liveStockByPartId = await PartsCopilotHelper.LoadLiveStockByPartIdAsync(db, org, matched, ct);

        var rows = matched.Select(p =>
        {
            var live = liveStockByPartId[p.Id];
            var bins = live.Bins
                .Select(b => $"{b.WarehouseCode}/{b.BinCode}{(b.StockCondition != "Good" ? $"[{b.StockCondition}]" : "")}:{b.QtyOnHand}")
                .ToList();
            var binSummary = bins.Count > 0 ? string.Join("; ", bins) : "Chưa phân bổ kệ Bin";
            return (IReadOnlyList<string>)new[]
            {
                p.Sku,
                p.OemCode ?? "—",
                p.Name,
                binSummary,
                live.AvailableQty.ToString(),
                live.ReservedQty.ToString(),
                $"{p.ReorderPoint} / {p.MinStock}",
                $"{p.Price:N0} đ"
            };
        }).ToList();

        var first = matched[0];
        var firstLive = liveStockByPartId[first.Id];
        var summary = matched.Count == 1
            ? $"SKU **{first.Sku}** ({first.Name}): Tồn khả dụng sống (PartBinBalance) **{firstLive.AvailableQty} {first.Unit}** (tồn kệ {firstLive.OnHandQty}, giữ chỗ {firstLive.ReservedQty}{(firstLive.QuarantineQty > 0 ? $", cách ly {firstLive.QuarantineQty}" : "")}), kệ **{first.LocationBin ?? "—"}** tại **{first.WarehouseCode}**, ROP **{first.ReorderPoint}**."
            : $"Tìm thấy **{matched.Count} mã phụ tùng** khớp '{key}' (đầu tiên: **{first.Sku}** · Khả dụng sống {firstLive.AvailableQty} · Tồn kệ {firstLive.OnHandQty} · Kệ {first.LocationBin ?? "—"}).";

        return new CopilotToolResult(
            Summary: summary,
            Table: new CopilotTableData(
                Title: "Kết quả Tồn kho Sống (PartBinBalance) & Kệ Bin Phụ tùng",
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
        using var scope = await PartsCopilotHelper.CreateTenantScopeAsync(scopeFactory, actor, ct);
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
        using var scope = await PartsCopilotHelper.CreateTenantScopeAsync(scopeFactory, actor, ct);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;
        var wh = PartsCopilotHelper.ExtractWarehouseCode(arguments);

        var partsQ = db.Parts.AsNoTracking().Where(p => p.OrgId == org);
        if (!string.IsNullOrWhiteSpace(wh))
            partsQ = partsQ.Where(p => p.WarehouseCode == wh);
        var parts = await partsQ.OrderBy(p => p.Sku).ToListAsync(ct);

        var liveByPartId = await PartsCopilotHelper.LoadLiveStockByPartIdAsync(db, org, parts, ct);

        var onOrderBySku = await db.PurchaseOrderLines.AsNoTracking()
            .Join(
                db.PurchaseOrders.AsNoTracking().Where(po => po.OrgId == org
                    && (po.Status == PurchaseOrderStatus.Draft
                        || po.Status == PurchaseOrderStatus.Approved
                        || po.Status == PurchaseOrderStatus.Ordered
                        || po.Status == PurchaseOrderStatus.PartiallyReceived)),
                l => l.PurchaseOrderId,
                po => po.Id,
                (l, po) => new { l.Sku, Pending = l.OrderedQty - l.ReceivedQty })
            .GroupBy(x => x.Sku)
            .Select(g => new { Sku = g.Key, Qty = g.Sum(x => x.Pending) })
            .ToDictionaryAsync(x => x.Sku, x => x.Qty, StringComparer.OrdinalIgnoreCase, ct);

        var alerts = parts
            .Select(p =>
            {
                var live = liveByPartId[p.Id];
                var onOrder = onOrderBySku.TryGetValue(p.Sku, out var q) ? q : 0;
                var net = live.AvailableQty + onOrder;
                var suggested = Math.Max(0, p.MaxStock - net);
                return new
                {
                    Part = p,
                    AvailableQty = live.AvailableQty,
                    OnOrderQty = onOrder,
                    NetQty = net,
                    SuggestedQty = suggested,
                    EstimatedCost = suggested * p.CostPrice
                };
            })
            .Where(x => x.NetQty <= x.Part.ReorderPoint)
            .OrderBy(x => x.NetQty - x.Part.ReorderPoint)
            .ToList();

        if (alerts.Count == 0)
        {
            return new CopilotToolResult($"Hiện chưa có mã phụ tùng nào chạm ngưỡng ROP cần tái đặt hàng{(wh is not null ? $" tại {wh}" : "")}.");
        }

        decimal totalEst = 0m;
        var rows = new List<IReadOnlyList<string>>();
        foreach (var it in alerts.Take(20))
        {
            totalEst += it.EstimatedCost;
            var sup = string.IsNullOrWhiteSpace(it.Part.PreferredSupplierCode) ? "NCC-MOBIS" : it.Part.PreferredSupplierCode!;
            rows.Add(new[]
            {
                it.Part.Sku,
                it.Part.Name,
                it.Part.WarehouseCode,
                sup,
                $"{it.AvailableQty} (PO:{it.OnOrderQty})",
                it.Part.ReorderPoint.ToString(),
                it.SuggestedQty.ToString(),
                $"{it.EstimatedCost:N0} đ"
            });
        }

        return new CopilotToolResult(
            Summary: $"Phát hiện **{alerts.Count} mã phụ tùng** đang dưới ngưỡng ROP theo tồn sống PartBinBalance{(wh is not null ? $" tại {wh}" : "")}. Tổng giá trị đề xuất bổ sung ước tính **{totalEst:N0} đ**.",
            Table: new CopilotTableData(
                Title: "Danh sách Cảnh báo Tái đặt hàng (Min / ROP · PartBinBalance)",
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
        using var scope = await PartsCopilotHelper.CreateTenantScopeAsync(scopeFactory, actor, ct);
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

public sealed class ListPurchaseOrdersTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_purchase_orders";
    public string DisplayName => "Danh sách Đơn mua hàng NCC (PO)";
    public string Description => "Tra cứu danh sách đơn mua hàng Nhà cung cấp (PO) theo trạng thái, mã nhà cung cấp hoặc kho nhận.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "ThuKho", "Warehouse", "MuaHang", "Procurement", "Manager", "User"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("status", "string", "Trạng thái PO (Draft, Approved, Ordered, PartiallyReceived, Received, Cancelled)", false),
        new("supplierCode", "string", "Mã nhà cung cấp (VD: NCC-MOBIS, NCC-BOSCH)", false),
        new("warehouse", "string", "Mã kho nhận (VD: KHO-PT01)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["don mua hang", "danh sach po", "po ncc", "purchase order", "dat hang ncc", "don nhap hang"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = await PartsCopilotHelper.CreateTenantScopeAsync(scopeFactory, actor, ct);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;

        var statusStr = PartsCopilotHelper.ExtractStringArg(arguments, "status");
        var supplierCode = PartsCopilotHelper.ExtractSupplierCode(arguments);
        var wh = PartsCopilotHelper.ExtractWarehouseCode(arguments);

        var q = db.PurchaseOrders.AsNoTracking().Where(po => po.OrgId == org);
        if (!string.IsNullOrWhiteSpace(statusStr) && Enum.TryParse<PurchaseOrderStatus>(statusStr, true, out var st))
            q = q.Where(po => po.Status == st);
        if (!string.IsNullOrWhiteSpace(supplierCode))
            q = q.Where(po => po.SupplierCode == supplierCode);
        if (!string.IsNullOrWhiteSpace(wh))
            q = q.Where(po => po.WarehouseCode == wh);

        var items = await q.AsNoTracking().OrderByDescending(po => po.CreatedAt).Take(25).ToListAsync(ct);
        if (items.Count == 0)
            return new CopilotToolResult("Không tìm thấy đơn mua hàng (PO) nào phù hợp điều kiện lọc.");

        var totalValue = items.Sum(x => x.GrandTotal);
        var rows = items.Select(po => (IReadOnlyList<string>)new[]
        {
            po.PoNo,
            $"{po.SupplierCode} ({po.SupplierName})",
            po.WarehouseCode,
            po.OrderType,
            po.Status.ToString(),
            $"{po.GrandTotal:N0} đ",
            po.ExpectedDate?.ToString("dd/MM/yyyy") ?? "—"
        }).ToList();

        return new CopilotToolResult(
            Summary: $"Tìm thấy **{items.Count} đơn mua hàng (PO)** với tổng giá trị **{totalValue:N0} đ**.",
            Table: new CopilotTableData(
                Title: "Danh sách Đơn mua hàng Nhà cung cấp (PO)",
                Columns: ["Số PO", "Nhà cung cấp", "Kho", "Loại", "Trạng thái", "Tổng tiền", "Dự kiến giao"],
                Rows: rows),
            EntityCode: items[0].PoNo);
    }
}

public sealed class ListGrnsTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_grns";
    public string DisplayName => "Danh sách Phiếu nhập kho (GRN)";
    public string Description => "Tra cứu danh sách phiếu nhập kho GRN, tiến độ kiểm tra IQC, Putaway và đối khớp 3 bên (PO - GRN - Hóa đơn).";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "ThuKho", "Warehouse", "MuaHang", "Procurement", "Manager", "User"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("status", "string", "Trạng thái GRN (Receiving, IQC_Inspecting, PutawayPending, Posted, Matched3Way)", false),
        new("warehouse", "string", "Mã kho nhập (VD: KHO-PT01)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["phieu nhap kho", "grn", "kiem tra iqc", "putaway", "doi khop 3 ben", "nhap kho ncc"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = await PartsCopilotHelper.CreateTenantScopeAsync(scopeFactory, actor, ct);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;

        var status = PartsCopilotHelper.ExtractStringArg(arguments, "status");
        var wh = PartsCopilotHelper.ExtractWarehouseCode(arguments);

        var q = db.GoodsReceipts.AsNoTracking().Where(g => g.OrgId == org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(g => g.Status == status);
        if (!string.IsNullOrWhiteSpace(wh)) q = q.Where(g => g.WarehouseCode == wh);

        var items = await q.OrderByDescending(g => g.CreatedAt).Take(25).ToListAsync(ct);
        if (items.Count == 0)
            return new CopilotToolResult("Không có phiếu nhập kho (GRN) nào khớp điều kiện.");

        var totalAccepted = items.Sum(x => x.AcceptedAmount);
        var rows = items.Select(g => (IReadOnlyList<string>)new[]
        {
            g.GrnNo,
            g.PoNo,
            g.SupplierCode,
            g.WarehouseCode,
            g.Status,
            g.MatchStatus,
            $"{g.AcceptedAmount:N0} đ",
            g.CreatedAt.ToString("dd/MM/yyyy")
        }).ToList();

        return new CopilotToolResult(
            Summary: $"Có **{items.Count} phiếu nhập kho (GRN)** (tổng giá trị đạt IQC **{totalAccepted:N0} đ**).",
            Table: new CopilotTableData(
                Title: "Danh sách Phiếu nhập kho (GRN · IQC · 3-Way Match)",
                Columns: ["Số GRN", "Số PO", "NCC", "Kho", "Trạng thái", "Đối khớp 3 bên", "Giá trị đạt", "Ngày tạo"],
                Rows: rows),
            EntityCode: items[0].GrnNo);
    }
}

public sealed class ListBackordersTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_backorders";
    public string DisplayName => "Hàng đợi Backorder thiếu hàng";
    public string Description => "Tra cứu danh sách các dòng đơn hàng đang chờ hàng Backorder theo mức độ ưu tiên (VOR > Warranty > Campaign > Stock).";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "ThuKho", "Warehouse", "MuaHang", "Procurement", "Sales", "Manager", "User"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("status", "string", "Trạng thái Backorder (Open, PartiallyAllocated, Fulfilled, Cancelled)", false),
        new("sku", "string", "Mã SKU phụ tùng cần lọc (tùy chọn)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["backorder", "hang doi", "thieu hang", "cho hang", "vor", "don thieu ton"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = await PartsCopilotHelper.CreateTenantScopeAsync(scopeFactory, actor, ct);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;

        var status = PartsCopilotHelper.ExtractStringArg(arguments, "status");
        var sku = PartsCopilotHelper.ExtractSkuOrCode(arguments);

        var q = db.BackorderAllocations.AsNoTracking().Where(b => b.OrgId == org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(b => b.Status == status);
        else q = q.Where(b => b.Status == "Open" || b.Status == "PartiallyAllocated");
        if (!string.IsNullOrWhiteSpace(sku)) q = q.Where(b => b.PartSku == sku);

        var items = await q.OrderBy(b => b.PriorityRank).ThenBy(b => b.CreatedAt).Take(25).ToListAsync(ct);
        if (items.Count == 0)
            return new CopilotToolResult("Hiện không có dòng hàng Backorder nào đang mở.");

        var totalRem = items.Sum(x => x.RemainingQty);
        var rows = items.Select(b => (IReadOnlyList<string>)new[]
        {
            b.OrderNo,
            b.DealerCode,
            $"{b.OrderType} (P{b.PriorityRank})",
            b.PartSku,
            b.PartName,
            b.RequestedQty.ToString(),
            b.AllocatedQty.ToString(),
            b.RemainingQty.ToString(),
            b.Status
        }).ToList();

        return new CopilotToolResult(
            Summary: $"Đang có **{items.Count} dòng Backorder** với tổng số lượng còn thiếu **{totalRem}** đơn vị (xếp ưu tiên VOR trước).",
            Table: new CopilotTableData(
                Title: "Hàng đợi Backorder theo Mức độ Ưu tiên",
                Columns: ["Số đơn", "Đại lý", "Loại (Ưu tiên)", "SKU", "Tên phụ tùng", "Yêu cầu", "Đã cấp", "Còn thiếu", "Trạng thái"],
                Rows: rows),
            EntityCode: items[0].OrderNo);
    }
}

public sealed class ListArDebtTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_ar_debt";
    public string DisplayName => "Công nợ phải thu Đại lý (AR) & Quá hạn";
    public string Description => "Tra cứu công nợ phải thu B2B của các đại lý, hạn mức tín dụng và các hóa đơn bán hàng quá hạn thanh toán.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "Sales", "Manager", "ChiefAccountant", "User"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("dealerCode", "string", "Mã đại lý cần tra cứu công nợ (tùy chọn)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["cong no", "ar", "no dai ly", "qua han", "han muc tin dung", "phai thu"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = await PartsCopilotHelper.CreateTenantScopeAsync(scopeFactory, actor, ct);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;

        var dealerCode = PartsCopilotHelper.ExtractStringArg(arguments, "dealerCode", "dealer");
        var dealersQ = db.Dealers.AsNoTracking().Where(d => d.OrgId == org);
        if (!string.IsNullOrWhiteSpace(dealerCode))
            dealersQ = dealersQ.Where(d => d.DealerCode == dealerCode.ToUpperInvariant());

        var dealers = await dealersQ.OrderByDescending(d => d.CurrentDebt).Take(25).ToListAsync(ct);
        if (dealers.Count == 0)
            return new CopilotToolResult("Không tìm thấy đại lý nào để tra cứu công nợ AR.");

        var now = DateTime.Now;
        var unpaidInvoices = await db.SalesInvoices.AsNoTracking()
            .Where(i => i.OrgId == org && i.Status != "Paid")
            .ToListAsync(ct);

        var rows = new List<IReadOnlyList<string>>();
        decimal totalDebt = 0m;
        decimal totalOverdue = 0m;
        foreach (var d in dealers)
        {
            totalDebt += d.CurrentDebt;
            var dInvs = unpaidInvoices.Where(i => string.Equals(i.DealerCode, d.DealerCode, StringComparison.OrdinalIgnoreCase)).ToList();
            var overdueInvs = dInvs.Where(i => i.DueDate < now).ToList();
            var overdueAmt = overdueInvs.Sum(i => Math.Max(0m, i.TotalAmount - i.PaidAmount - i.CreditApplied));
            totalOverdue += overdueAmt;
            rows.Add(new[]
            {
                d.DealerCode,
                d.Name,
                $"{d.CreditLimit:N0} đ",
                $"{d.CurrentDebt:N0} đ",
                overdueInvs.Count.ToString(),
                $"{overdueAmt:N0} đ",
                d.CreditStatus
            });
        }

        return new CopilotToolResult(
            Summary: $"Tổng công nợ phải thu AR của **{dealers.Count} đại lý** là **{totalDebt:N0} đ** (trong đó quá hạn **{totalOverdue:N0} đ**).",
            Table: new CopilotTableData(
                Title: "Tổng hợp Công nợ Phải thu Đại lý (AR & Quá hạn)",
                Columns: ["Mã đại lý", "Tên đại lý", "Hạn mức tín dụng", "Công nợ hiện tại", "HĐ quá hạn", "Số tiền quá hạn", "Trạng thái"],
                Rows: rows),
            EntityCode: dealers[0].DealerCode);
    }
}

public sealed class ListExpiringPartsTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_expiring_parts";
    public string DisplayName => "Cảnh báo Lô phụ tùng Sắp hết hạn & Cần sạc Ắc-quy";
    public string Description => "Liệt kê các lô phụ tùng (dầu nhớt, hóa chất, cao su, ắc-quy) sắp hết hạn sử dụng hoặc quá hạn sạc định kỳ 60 ngày.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "ThuKho", "Warehouse", "MuaHang", "Procurement", "Manager", "User"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("days", "number", "Số ngày cảnh báo trước hạn sử dụng (mặc định 90 ngày)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["het han", "sap het han", "hsd", "han su dung", "sac ac quy", "recharge", "lo phu tung"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = await PartsCopilotHelper.CreateTenantScopeAsync(scopeFactory, actor, ct);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;

        var days = Math.Clamp(PartsCopilotHelper.ExtractIntArg(arguments, "days") ?? 90, 1, 365);
        var now = DateTime.Now;
        var cutoff = now.AddDays(days);

        var lots = await db.PartLots.AsNoTracking()
            .Where(l => l.OrgId == org)
            .OrderBy(l => l.ExpiryDate ?? DateTime.MaxValue)
            .ToListAsync(ct);

        var flagged = lots.Where(l =>
            (l.ExpiryDate.HasValue && l.ExpiryDate.Value <= cutoff)
            || (l.LastChargeDate.HasValue && (now - l.LastChargeDate.Value).TotalDays >= 60)
            || string.Equals(l.Status, "Expired", StringComparison.OrdinalIgnoreCase)
            || string.Equals(l.Status, "RechargeDue", StringComparison.OrdinalIgnoreCase))
            .Take(25)
            .ToList();

        if (flagged.Count == 0)
            return new CopilotToolResult($"Không có lô phụ tùng nào sắp hết hạn trong {days} ngày tới hoặc quá hạn sạc ắc-quy 60 ngày.");

        var partNames = await db.Parts.AsNoTracking().Where(p => p.OrgId == org)
            .ToDictionaryAsync(p => p.Sku, p => p.Name, StringComparer.OrdinalIgnoreCase, ct);

        var rows = flagged.Select(l =>
        {
            var expDays = l.ExpiryDate.HasValue ? (int)(l.ExpiryDate.Value - now).TotalDays : (int?)null;
            var needRecharge = l.LastChargeDate.HasValue && (now - l.LastChargeDate.Value).TotalDays >= 60;
            var statusLabel = expDays < 0 ? "Đã hết hạn" : needRecharge ? "Cần sạc ắc-quy" : "Sắp hết hạn";
            return (IReadOnlyList<string>)new[]
            {
                l.PartSku,
                partNames.TryGetValue(l.PartSku, out var n) ? n : l.PartSku,
                l.LotNo,
                l.ExpiryDate?.ToString("dd/MM/yyyy") ?? "—",
                expDays.HasValue ? $"{expDays} ngày" : "—",
                l.LastChargeDate?.ToString("dd/MM/yyyy") ?? "—",
                statusLabel
            };
        }).ToList();

        return new CopilotToolResult(
            Summary: $"Phát hiện **{flagged.Count} lô phụ tùng** cần xử lý (sắp/đã hết hạn trong {days} ngày hoặc quá chu kỳ sạc ắc-quy 60 ngày).",
            Table: new CopilotTableData(
                Title: $"Cảnh báo Lô Sắp hết hạn ({days} ngày) & SLA Sạc Ắc-quy",
                Columns: ["SKU", "Tên phụ tùng", "Số lô", "HSD", "Còn lại", "Sạc gần nhất", "Trạng thái"],
                Rows: rows),
            EntityCode: flagged[0].LotNo);
    }
}

public sealed class ListCycleCountsTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_cycle_counts";
    public string DisplayName => "Danh sách Phiếu Kiểm kê Chu kỳ (Cycle Count)";
    public string Description => "Tra cứu danh sách phiếu kiểm kê chu kỳ kho phụ tùng, số lượng chênh lệch và giá trị hao hụt.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "ThuKho", "Warehouse", "Manager", "User"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("status", "string", "Trạng thái phiếu kiểm kê (Scheduled, Counting, Submitted, Approved, Rejected)", false),
        new("warehouse", "string", "Mã kho kiểm kê (VD: KHO-PT01)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["kiem ke", "cycle count", "hao hut", "chenh lech ton", "phieu kiem ke"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = await PartsCopilotHelper.CreateTenantScopeAsync(scopeFactory, actor, ct);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;

        var statusStr = PartsCopilotHelper.ExtractStringArg(arguments, "status");
        var wh = PartsCopilotHelper.ExtractWarehouseCode(arguments);

        var q = db.CycleCountSheets.AsNoTracking().Where(c => c.OrgId == org);
        if (!string.IsNullOrWhiteSpace(statusStr) && Enum.TryParse<CycleCountStatus>(statusStr, true, out var st))
            q = q.Where(c => c.Status == st);
        if (!string.IsNullOrWhiteSpace(wh))
            q = q.Where(c => c.WarehouseCode == wh);

        var items = await q.AsNoTracking().OrderByDescending(c => c.CreatedAt).Take(25).ToListAsync(ct);
        if (items.Count == 0)
            return new CopilotToolResult("Không có phiếu kiểm kê chu kỳ nào khớp điều kiện.");

        var totalVarVal = items.Sum(x => x.TotalVarianceValue);
        var rows = items.Select(c => (IReadOnlyList<string>)new[]
        {
            c.CountNo,
            c.WarehouseCode,
            c.AbcScope,
            c.Status.ToString(),
            c.TotalSystemQty.ToString(),
            c.TotalCountedQty.ToString(),
            c.TotalVarianceQty.ToString(),
            $"{c.TotalVarianceValue:N0} đ"
        }).ToList();

        return new CopilotToolResult(
            Summary: $"Tìm thấy **{items.Count} phiếu kiểm kê chu kỳ** với tổng giá trị chênh lệch **{totalVarVal:N0} đ**.",
            Table: new CopilotTableData(
                Title: "Danh sách Phiếu Kiểm kê Chu kỳ (Cycle Count)",
                Columns: ["Số phiếu KK", "Kho", "Phạm vi ABC", "Trạng thái", "SL hệ thống", "SL đếm", "Chênh lệch SL", "Giá trị lệch"],
                Rows: rows),
            EntityCode: items[0].CountNo);
    }
}

public sealed class ListB2BOrdersTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_b2b_orders";
    public string DisplayName => "Danh sách Đơn hàng B2B Đại lý";
    public string Description => "Tra cứu danh sách đơn đặt hàng phụ tùng B2B từ đại lý (Stock, VOR, Warranty, Campaign) theo trạng thái hoặc mã đại lý.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "ThuKho", "Warehouse", "Sales", "Manager", "User"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("status", "string", "Trạng thái đơn B2B (Draft, Confirmed, Shipped, Cancelled)", false),
        new("dealerCode", "string", "Mã đại lý (tùy chọn)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["don b2b", "don hang dai ly", "don ban phu tung", "b2b order", "don dai ly"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = await PartsCopilotHelper.CreateTenantScopeAsync(scopeFactory, actor, ct);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;

        var statusStr = PartsCopilotHelper.ExtractStringArg(arguments, "status");
        var dealerCode = PartsCopilotHelper.ExtractStringArg(arguments, "dealerCode", "dealer");

        var q = db.Orders.AsNoTracking().Where(o => o.OrgId == org);
        if (!string.IsNullOrWhiteSpace(statusStr) && Enum.TryParse<PartsOrderStatus>(statusStr, true, out var st))
            q = q.Where(o => o.Status == st);
        if (!string.IsNullOrWhiteSpace(dealerCode))
            q = q.Where(o => o.DealerCode == dealerCode.ToUpperInvariant());

        var items = await q.AsNoTracking().OrderByDescending(o => o.CreatedAt).Take(25).ToListAsync(ct);
        if (items.Count == 0)
            return new CopilotToolResult("Không tìm thấy đơn hàng B2B nào phù hợp điều kiện.");

        var totalVal = items.Sum(x => x.Total);
        var rows = items.Select(o => (IReadOnlyList<string>)new[]
        {
            o.OrderNo,
            o.DealerCode,
            o.OrderType,
            o.Status.ToString(),
            $"{o.Total:N0} đ",
            o.InvoiceNo ?? "—",
            o.CreatedAt.ToString("dd/MM/yyyy")
        }).ToList();

        return new CopilotToolResult(
            Summary: $"Có **{items.Count} đơn hàng B2B đại lý** với tổng giá trị **{totalVal:N0} đ**.",
            Table: new CopilotTableData(
                Title: "Danh sách Đơn hàng B2B Đại lý",
                Columns: ["Số đơn B2B", "Đại lý", "Loại đơn", "Trạng thái", "Tổng tiền", "Hóa đơn", "Ngày tạo"],
                Rows: rows),
            EntityCode: items[0].OrderNo);
    }
}

public sealed class ListRoPicksTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_ro_picks";
    public string DisplayName => "Danh sách Phiếu Lĩnh Phụ tùng Xưởng (Pick-to-RO)";
    public string Description => "Tra cứu danh sách phiếu lĩnh phụ tùng xuất cho Xưởng dịch vụ (RO), trạng thái giữ chỗ/đã xuất và kỹ thuật viên.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "ThuKho", "Warehouse", "CoVanDV", "ServiceAdvisor", "Manager", "User"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("status", "string", "Trạng thái phiếu lĩnh (Requested, Reserved, Issued, ReturnedUnused, Cancelled)", false),
        new("roNo", "string", "Số lệnh sửa chữa RO (tùy chọn)", false),
        new("warehouse", "string", "Mã kho xuất (VD: KHO-PT01)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["phieu linh", "linh phu tung", "pick to ro", "xuat xuong", "lenh sua chua", "ro pick"];

    public async Task<CopilotToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, CopilotActorContext actor, CancellationToken ct = default)
    {
        using var scope = await PartsCopilotHelper.CreateTenantScopeAsync(scopeFactory, actor, ct);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId;

        var statusStr = PartsCopilotHelper.ExtractStringArg(arguments, "status");
        var roNo = PartsCopilotHelper.ExtractStringArg(arguments, "roNo", "ro");
        var wh = PartsCopilotHelper.ExtractWarehouseCode(arguments);

        var q = db.WorkshopRequisitions.AsNoTracking().Where(w => w.OrgId == org);
        if (!string.IsNullOrWhiteSpace(statusStr) && Enum.TryParse<WorkshopReqStatus>(statusStr, true, out var st))
            q = q.Where(w => w.Status == st);
        if (!string.IsNullOrWhiteSpace(roNo))
            q = q.Where(w => w.RoNo.Contains(roNo.ToUpperInvariant()));
        if (!string.IsNullOrWhiteSpace(wh))
            q = q.Where(w => w.WarehouseCode == wh);

        var items = await q.AsNoTracking().OrderByDescending(w => w.CreatedAt).Take(25).ToListAsync(ct);
        if (items.Count == 0)
            return new CopilotToolResult("Không tìm thấy phiếu lĩnh phụ tùng Xưởng (RO) nào phù hợp.");

        var totalSell = items.Sum(x => x.TotalSell);
        var rows = items.Select(w => (IReadOnlyList<string>)new[]
        {
            w.ReqNo,
            w.RoNo,
            $"{w.LicensePlate ?? "—"} ({w.VehicleModel ?? "—"})",
            w.TechnicianName,
            w.Priority,
            w.Status.ToString(),
            $"{w.TotalSell:N0} đ",
            w.CreatedAt.ToString("dd/MM/yyyy")
        }).ToList();

        return new CopilotToolResult(
            Summary: $"Có **{items.Count} phiếu lĩnh phụ tùng Xưởng (Pick-to-RO)** với tổng giá trị bán **{totalSell:N0} đ**.",
            Table: new CopilotTableData(
                Title: "Danh sách Phiếu Lĩnh Phụ tùng Xưởng (Pick-to-RO)",
                Columns: ["Số phiếu", "Số RO", "Biển số / Xe", "KTV", "Ưu tiên", "Trạng thái", "Giá trị bán", "Ngày tạo"],
                Rows: rows),
            EntityCode: items[0].ReqNo);
    }
}
