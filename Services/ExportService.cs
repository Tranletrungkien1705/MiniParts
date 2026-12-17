using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;
using PdfSharpCore;
using PdfSharpCore.Drawing;
using PdfSharpCore.Fonts;
using PdfSharpCore.Pdf;

namespace MiniParts.Services;

public sealed record ExportTableRequest(string? Title, List<string>? Columns, List<List<JsonElement>>? Rows);

public interface IExportService
{
    Task<byte[]> ExportPartsExcelAsync(string? q = null, string? category = null, bool? lowStockOnly = null, CancellationToken ct = default);
    Task<byte[]> ExportPartsPdfAsync(string? q = null, string? category = null, bool? lowStockOnly = null, CancellationToken ct = default);
    Task<byte[]?> ExportOrderSlipPdfAsync(string idOrOrderNo, CancellationToken ct = default);
    Task<byte[]?> ExportTransferSlipPdfAsync(string idOrTransferNo, CancellationToken ct = default);
    Task<byte[]?> ExportPoSlipPdfAsync(string poNo, CancellationToken ct = default);
    Task<byte[]?> ExportGrnSlipPdfAsync(string grnNo, CancellationToken ct = default);
    Task<byte[]?> ExportWorkshopSlipPdfAsync(string reqNo, CancellationToken ct = default);
    Task<byte[]?> ExportCycleCountSlipPdfAsync(string countNo, CancellationToken ct = default);
    Task<byte[]?> ExportStockOutSlipPdfAsync(string orderNo, CancellationToken ct = default);
    Task<byte[]?> ExportShippingNoteSlipPdfAsync(string noteNo, CancellationToken ct = default);
    Task<byte[]?> ExportEInvoiceSlipPdfAsync(string key, CancellationToken ct = default);
    byte[] ExportTableExcel(ExportTableRequest req);
    byte[] ExportTablePdf(ExportTableRequest req);
}

public sealed class ExportService(AppDbContext db, ITenantContext tenant) : IExportService
{
    private const string FontFamilyName = "MiniPartsSans";
    private const int MaxPdfRows = 2000;

    // Font/brush/pen dùng lại giữa các lần xuất PDF (tạo XFont mỗi lần rất tốn).
    private static readonly Lazy<TableStyle> Style = new(() => new TableStyle(FontFamilyName));

    private sealed class TableStyle(string family)
    {
        public readonly XFont Title = new(family, 13, XFontStyle.Bold);
        public readonly XFont Sub = new(family, 8.5, XFontStyle.Regular);
        public readonly XFont Head = new(family, 8, XFontStyle.Bold);
        public readonly XFont Cell = new(family, 8, XFontStyle.Regular);
        public readonly XSolidBrush Teal = new(XColor.FromArgb(15, 118, 110));
        public readonly XSolidBrush Dark = new(XColor.FromArgb(15, 23, 42));
        public readonly XSolidBrush Muted = new(XColor.FromArgb(100, 116, 139));
        public readonly XSolidBrush Alt = new(XColor.FromArgb(248, 250, 252));
        public readonly XPen Border = new(XColor.FromArgb(226, 232, 240), 0.5);
        public readonly XPen Line = new(XColor.FromArgb(15, 118, 110), 1.5);
    }
    private static readonly object FontLock = new();
    private static bool _fontInitialized;

    static ExportService()
    {
        EnsureFontResolver();
    }

    private static void EnsureFontResolver()
    {
        if (_fontInitialized) return;
        lock (FontLock)
        {
            if (_fontInitialized) return;
            try
            {
                GlobalFontSettings.FontResolver = new MiniPartsFontResolver();
            }
            catch (InvalidOperationException ex)
            {
                Console.Error.WriteLine($"[MiniParts] ExportService keeping existing locked font resolver: {ex.Message}");
            }
            _fontInitialized = true;
        }
    }

    public async Task<byte[]> ExportPartsExcelAsync(string? q = null, string? category = null, bool? lowStockOnly = null, CancellationToken ct = default)
    {
        var orgId = tenant.OrgId;
        var parts = await QueryParts(orgId, q, category, lowStockOnly).AsNoTracking().ToListAsync(ct);
        var orders = await db.Orders.AsNoTracking().Where(o => o.OrgId == orgId).OrderByDescending(o => o.CreatedAt).ToListAsync(ct);
        var moves = await db.StockMovements.AsNoTracking().Where(m => m.OrgId == orgId).OrderByDescending(m => m.At).Take(500).ToListAsync(ct);

        using var wb = new XLWorkbook();

        AddSheet(
            wb,
            "PhuTung",
            [
                ("Mã SKU", 18),
                ("Mã OEM", 18),
                ("Tên phụ tùng", 36),
                ("Nhóm hàng", 24),
                ("ĐVT", 10),
                ("Kho / Kệ", 18),
                ("Giá vốn (VND)", 16),
                ("Giá bán (VND)", 16),
                ("Tồn kho", 12),
                ("Giữ chỗ", 12),
                ("MinStock", 12),
                ("Cảnh báo tồn", 18)
            ],
            parts.Select(p => new object?[]
            {
                p.Sku, p.OemCode ?? "", p.Name, p.Category, p.Unit, $"{p.WarehouseCode} / {p.LocationBin ?? "—"}",
                p.CostPrice, p.Price, p.StockQty, p.ReservedQty, p.MinStock,
                p.StockQty <= p.MinStock ? "Dưới định mức" : "Đủ tồn"
            }));

        AddSheet(
            wb,
            "DonDatLuanChuyen",
            [
                ("Số phiếu / Đơn", 20),
                ("Đại lý / Nguồn", 22),
                ("Trạng thái", 20),
                ("Tổng giá trị (VND)", 18),
                ("Ngày tạo", 19),
                ("Ngày xác nhận", 19),
                ("Ngày xuất giao", 19)
            ],
            orders.Select(o => new object?[]
            {
                o.OrderNo, o.DealerCode, OrderStatusLabel(o.Status), o.Total,
                o.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                o.ConfirmedAt?.ToString("dd/MM/yyyy HH:mm") ?? "",
                o.ShippedAt?.ToString("dd/MM/yyyy HH:mm") ?? ""
            }));

        AddSheet(
            wb,
            "TheKho",
            [
                ("Thời gian", 19),
                ("Mã SKU", 18),
                ("Tên phụ tùng", 34),
                ("Loại GD", 16),
                ("Số lượng", 12),
                ("Tồn sau", 12),
                ("Chứng từ", 18),
                ("Kho", 14),
                ("Diễn giải", 34)
            ],
            moves.Select(m => new object?[]
            {
                m.At.ToString("dd/MM/yyyy HH:mm"), m.Sku, m.PartName, m.MovementType,
                m.Qty, m.BalanceAfter, m.RefNo ?? "", m.WarehouseCode, m.Note ?? ""
            }));

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportPartsPdfAsync(string? q = null, string? category = null, bool? lowStockOnly = null, CancellationToken ct = default)
    {
        EnsureFontResolver();
        var orgId = tenant.OrgId;
        var orgName = await db.Orgs.AsNoTracking().Where(o => o.Id == orgId).Select(o => o.Name).FirstOrDefaultAsync(ct) ?? "Trung tâm Phụ tùng";
        // Chỉ lấy cột cần in (không nạp cả entity) để tạo PDF nhanh.
        var parts = await QueryParts(orgId, q, category, lowStockOnly)
            .Select(p => new { p.Sku, p.OemCode, p.Name, p.Category, p.WarehouseCode, p.LocationBin, p.CostPrice, p.Price, p.StockQty, p.MinStock, p.Unit })
            .ToListAsync(ct);
        var totalCost = parts.Sum(p => p.CostPrice * p.StockQty);
        var totalSell = parts.Sum(p => p.Price * p.StockQty);
        var truncated = parts.Count > MaxPdfRows;

        var headers = new[] { "STT", "SKU / OEM", "Tên phụ tùng", "Nhóm hàng", "Kho / Kệ", "Giá vốn", "Giá bán", "Tồn", "Min", "Tình trạng" };
        var colWidths = new[] { 28.0, 92.0, 178.0, 96.0, 82.0, 68.0, 68.0, 44.0, 40.0, 74.0 };
        var rightAlign = new[] { false, false, false, false, false, true, true, true, true, false };

        var rows = parts.Take(MaxPdfRows).Select((p, i) => new[]
        {
            (i + 1).ToString(),
            string.IsNullOrWhiteSpace(p.OemCode) ? p.Sku : $"{p.Sku} ({p.OemCode})",
            p.Name,
            p.Category,
            $"{p.WarehouseCode}/{p.LocationBin ?? "—"}",
            $"{p.CostPrice:N0}",
            $"{p.Price:N0}",
            $"{p.StockQty} {p.Unit}",
            p.MinStock.ToString("N0"),
            p.StockQty <= p.MinStock ? "Cần đặt hàng" : "Đủ tồn"
        }).ToList();

        return RenderTablePdf(
            "BẢNG GIÁ & TỒN KHO PHỤ TÙNG TỔNG HỢP",
            $"{orgName} · {parts.Count} mã SKU{(truncated ? $" (in {MaxPdfRows} dòng đầu, xuất Excel để lấy đủ)" : "")} · Giá trị vốn: {totalCost:N0} VNĐ · Giá trị bán: {totalSell:N0} VNĐ",
            headers,
            colWidths,
            rightAlign,
            rows,
            landscape: true);
    }

    public async Task<byte[]?> ExportOrderSlipPdfAsync(string idOrOrderNo, CancellationToken ct = default)
    {
        EnsureFontResolver();
        var orgId = tenant.OrgId;
        var key = idOrOrderNo.Trim();
        PartsOrder? order = null;
        if (long.TryParse(key, out var numId))
            order = await db.Orders.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.Id == numId, ct);
        order ??= await db.Orders.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.OrderNo == key, ct);
        if (order is null) return null;

        var lines = await db.OrderLines.AsNoTracking()
            .Where(l => l.OrgId == orgId && l.OrderId == order.Id)
            .OrderBy(l => l.Id)
            .ToListAsync(ct);
        var orgName = await db.Orgs.AsNoTracking().Where(o => o.Id == orgId).Select(o => o.Name).FirstOrDefaultAsync(ct) ?? "Trung tâm Phụ tùng";
        var isTransfer = order.OrderNo.StartsWith("TRF", StringComparison.OrdinalIgnoreCase);

        using var doc = new PdfDocument();
        var page = doc.AddPage();
        page.Size = PageSize.A4;
        page.Orientation = PageOrientation.Portrait;

        var fTitle = new XFont(FontFamilyName, 13, XFontStyle.Bold);
        var fSub = new XFont(FontFamilyName, 9, XFontStyle.Regular);
        var fBold = new XFont(FontFamilyName, 9, XFontStyle.Bold);
        var fCell = new XFont(FontFamilyName, 8.5, XFontStyle.Regular);
        var fSmall = new XFont(FontFamilyName, 8, XFontStyle.Regular);

        var tealBrush = new XSolidBrush(XColor.FromArgb(15, 118, 110));
        var darkBrush = new XSolidBrush(XColor.FromArgb(15, 23, 42));
        var mutedBrush = new XSolidBrush(XColor.FromArgb(100, 116, 139));
        var altBrush = new XSolidBrush(XColor.FromArgb(248, 250, 252));
        var borderPen = new XPen(XColor.FromArgb(203, 213, 225), 0.7);

        double margin = 34;
        double usableW = page.Width.Point - margin * 2;
        var g = XGraphics.FromPdfPage(page);

        // Header banner
        g.DrawRectangle(tealBrush, margin, margin, usableW, 52);
        g.DrawString(isTransfer ? "PHIẾU LUÂN CHUYỂN PHỤ TÙNG" : "PHIẾU ĐẶT & XUẤT PHỤ TÙNG B2B", fTitle, XBrushes.White, new XRect(margin + 12, margin + 8, 340, 20), XStringFormats.TopLeft);
        g.DrawString(orgName, fSub, new XSolidBrush(XColor.FromArgb(204, 251, 241)), new XRect(margin + 12, margin + 28, 340, 16), XStringFormats.TopLeft);
        g.DrawString($"Số phiếu: {order.OrderNo}", fBold, XBrushes.White, new XRect(margin + usableW - 180, margin + 10, 168, 18), XStringFormats.TopRight);
        g.DrawString($"Ngày tạo: {order.CreatedAt:dd/MM/yyyy HH:mm}", fSmall, new XSolidBrush(XColor.FromArgb(204, 251, 241)), new XRect(margin + usableW - 180, margin + 28, 168, 16), XStringFormats.TopRight);

        double y = margin + 64;
        g.DrawRectangle(borderPen, altBrush, margin, y, usableW, 66);
        g.DrawString($"Mã chứng từ: {order.OrderNo}", fBold, darkBrush, margin + 10, y + 16);
        g.DrawString($"Đại lý / Tuyến nhận: {order.DealerCode}", fBold, darkBrush, margin + usableW / 2, y + 16);
        g.DrawString($"Trạng thái: {OrderStatusLabel(order.Status)}", fCell, darkBrush, margin + 10, y + 36);
        g.DrawString($"Tổng giá trị: {order.Total:N0} đ", fBold, tealBrush, margin + usableW / 2, y + 36);
        g.DrawString($"Xác nhận: {order.ConfirmedAt?.ToString("dd/MM/yyyy HH:mm") ?? "Chưa xác nhận"}", fSmall, mutedBrush, margin + 10, y + 54);
        g.DrawString($"Xuất giao: {order.ShippedAt?.ToString("dd/MM/yyyy HH:mm") ?? "Chưa xuất giao"}", fSmall, mutedBrush, margin + usableW / 2, y + 54);

        y += 84;
        g.DrawString($"Chi tiết danh mục phụ tùng ({lines.Count} dòng)", fBold, tealBrush, margin, y);
        y += 10;

        var cols = new[] { "STT", "Mã SKU", "Tên phụ tùng", "SL", "Đơn giá (đ)", "Thành tiền (đ)" };
        var widths = new[] { 32.0, 96.0, 200.0, 42.0, 76.0, usableW - 446.0 };
        var right = new[] { false, false, false, true, true, true };

        DrawRow(g, margin, y, 22, cols, widths, right, tealBrush, XBrushes.White, fBold, borderPen);
        y += 22;

        for (var i = 0; i < lines.Count; i++)
        {
            if (y > page.Height.Point - 120)
            {
                g.Dispose();
                page = doc.AddPage();
                page.Size = PageSize.A4;
                g = XGraphics.FromPdfPage(page);
                y = margin;
                DrawRow(g, margin, y, 22, cols, widths, right, tealBrush, XBrushes.White, fBold, borderPen);
                y += 22;
            }
            var l = lines[i];
            var bg = i % 2 == 1 ? altBrush : XBrushes.White;
            var vals = new[] { (i + 1).ToString(), l.Sku, l.Name, l.Qty.ToString("N0"), $"{l.UnitPrice:N0}", $"{l.LineTotal:N0}" };
            DrawRow(g, margin, y, 20, vals, widths, right, bg, darkBrush, fCell, borderPen);
            y += 20;
        }

        y += 18;
        g.DrawString($"TỔNG CỘNG: {order.Total:N0} đ", new XFont(FontFamilyName, 11, XFontStyle.Bold), tealBrush, new XRect(margin, y, usableW, 20), XStringFormats.TopRight);

        y += 38;
        var sigW = usableW / 3;
        g.DrawString("NGƯỜI LẬP PHIẾU", fBold, darkBrush, new XRect(margin, y, sigW, 16), XStringFormats.TopCenter);
        g.DrawString("THỦ KHO XUẤT", fBold, darkBrush, new XRect(margin + sigW, y, sigW, 16), XStringFormats.TopCenter);
        g.DrawString("ĐẠI DIỆN BÊN NHẬN", fBold, darkBrush, new XRect(margin + sigW * 2, y, sigW, 16), XStringFormats.TopCenter);
        g.DrawString("(Ký và ghi rõ họ tên)", fSmall, mutedBrush, new XRect(margin, y + 14, sigW, 14), XStringFormats.TopCenter);
        g.DrawString("(Ký và ghi rõ họ tên)", fSmall, mutedBrush, new XRect(margin + sigW, y + 14, sigW, 14), XStringFormats.TopCenter);
        g.DrawString("(Ký và ghi rõ họ tên)", fSmall, mutedBrush, new XRect(margin + sigW * 2, y + 14, sigW, 14), XStringFormats.TopCenter);

        g.DrawString($"In lúc {DateTime.Now:dd/MM/yyyy HH:mm} · MiniParts", fSmall, mutedBrush, new XRect(margin, page.Height.Point - 28, usableW, 14), XStringFormats.TopCenter);
        g.Dispose();

        using var ms = new MemoryStream();
        doc.Save(ms, false);
        return ms.ToArray();
    }

    private byte[] RenderVoucherSlipPdf(string voucherTitle, string docNo, (string Label, string Value)[] meta, string[] cols, double[] widths, bool[] rightAlign, List<string[]> rows, string footerTotal, string[] sigLabels)
    {
        EnsureFontResolver();
        using var doc = new PdfDocument();
        doc.Info.Title = $"{voucherTitle} - {docNo}";
        var page = doc.AddPage();
        page.Size = PageSize.A4;
        var g = XGraphics.FromPdfPage(page);

        var fTitle = new XFont(FontFamilyName, 14, XFontStyle.Bold);
        var fSub = new XFont(FontFamilyName, 9, XFontStyle.Regular);
        var fBold = new XFont(FontFamilyName, 8.5, XFontStyle.Bold);
        var fCell = new XFont(FontFamilyName, 8.2, XFontStyle.Regular);
        var fSmall = new XFont(FontFamilyName, 7.5, XFontStyle.Regular);
        var tealBrush = new XSolidBrush(XColor.FromArgb(15, 118, 110));
        var darkBrush = new XSolidBrush(XColor.FromArgb(15, 23, 42));
        var mutedBrush = new XSolidBrush(XColor.FromArgb(100, 116, 139));
        var altBrush = new XSolidBrush(XColor.FromArgb(248, 250, 252));
        var borderPen = new XPen(XColor.FromArgb(203, 213, 225), 0.5);

        const double margin = 36;
        double usableW = page.Width.Point - margin * 2;
        double y = margin;

        g.DrawString(voucherTitle, fTitle, tealBrush, margin, y + 14);
        g.DrawString($"Số chứng từ: {docNo} · In lúc {DateTime.Now:dd/MM/yyyy HH:mm}", fSub, mutedBrush, margin, y + 30);
        y += 44;

        var metaRows = (int)Math.Ceiling(meta.Length / 2.0);
        double boxH = Math.Max(40, metaRows * 18 + 14);
        g.DrawRectangle(borderPen, altBrush, margin, y, usableW, boxH);
        for (int i = 0; i < meta.Length; i++)
        {
            double mx = margin + 10 + (i % 2) * (usableW / 2);
            double my = y + 16 + (i / 2) * 18;
            g.DrawString($"{meta[i].Label}: {meta[i].Value}", i < 2 ? fBold : fCell, darkBrush, mx, my);
        }
        y += boxH + 14;

        DrawRow(g, margin, y, 22, cols, widths, rightAlign, tealBrush, XBrushes.White, fBold, borderPen);
        y += 22;

        for (int i = 0; i < rows.Count; i++)
        {
            if (y > page.Height.Point - 110)
            {
                g.Dispose();
                page = doc.AddPage();
                page.Size = PageSize.A4;
                g = XGraphics.FromPdfPage(page);
                y = margin;
                DrawRow(g, margin, y, 22, cols, widths, rightAlign, tealBrush, XBrushes.White, fBold, borderPen);
                y += 22;
            }
            var bg = i % 2 == 1 ? altBrush : XBrushes.White;
            DrawRow(g, margin, y, 20, rows[i], widths, rightAlign, bg, darkBrush, fCell, borderPen);
            y += 20;
        }

        y += 14;
        if (!string.IsNullOrWhiteSpace(footerTotal))
            g.DrawString(footerTotal, new XFont(FontFamilyName, 10.5, XFontStyle.Bold), tealBrush, new XRect(margin, y, usableW, 18), XStringFormats.TopRight);

        y += 32;
        var sigW = usableW / Math.Max(1, sigLabels.Length);
        for (int i = 0; i < sigLabels.Length; i++)
        {
            g.DrawString(sigLabels[i], fBold, darkBrush, new XRect(margin + sigW * i, y, sigW, 16), XStringFormats.TopCenter);
            g.DrawString("(Ký và ghi rõ họ tên)", fSmall, mutedBrush, new XRect(margin + sigW * i, y + 14, sigW, 14), XStringFormats.TopCenter);
        }
        g.DrawString("VinaCore MiniParts · Chứng từ chuẩn PPPT", fSmall, mutedBrush, new XRect(margin, page.Height.Point - 26, usableW, 14), XStringFormats.TopCenter);
        g.Dispose();

        using var ms = new MemoryStream();
        doc.Save(ms, false);
        return ms.ToArray();
    }

    public async Task<byte[]?> ExportTransferSlipPdfAsync(string idOrTransferNo, CancellationToken ct = default)
    {
        var key = idOrTransferNo.Trim();
        var tr = long.TryParse(key, out var lid)
            ? await db.StockTransfers.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == tenant.OrgId && x.Id == lid, ct)
            : await db.StockTransfers.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == tenant.OrgId && x.TransferNo == key, ct);
        if (tr is null) return null;
        var lines = await db.StockTransferLines.AsNoTracking().Where(l => l.OrgId == tenant.OrgId && l.TransferId == tr.Id).ToListAsync(ct);
        const double usableW = 523;
        return RenderVoucherSlipPdf(
            "PHIẾU XUẤT KHO KIÊM VẬN CHUYỂN NỘI BỘ (PXK-KVCNB)", tr.TransferNo,
            [("Kho xuất", tr.FromWarehouseCode), ("Kho nhận", tr.ToWarehouseCode), ("Trạng thái", tr.Status.ToString()), ("Đơn vị vận chuyển", $"{tr.CarrierName ?? "Nội bộ"} · {tr.TrackingNo ?? "-"}"), ("Người lập", tr.CreatedBy ?? "-"), ("OS&D Claim", tr.OsdClaimNo ?? "Không")],
            ["STT", "Mã SKU", "Tên phụ tùng", "SL gửi", "SL nhận", "Hỏng", "Giá trị (VNĐ)"],
            [30, 88, 175, 48, 48, 42, usableW - 431],
            [false, false, false, true, true, true, true],
            lines.Select((l, i) => new[] { (i + 1).ToString(), l.Sku, l.PartName, l.SentQty.ToString("N0"), l.ReceivedQty.ToString("N0"), l.DamagedQty.ToString("N0"), $"{l.LineValue:N0}" }).ToList(),
            $"TỔNG GIÁ TRỊ CHUYỂN KHO: {tr.TotalValue:N0} VNĐ",
            ["NGƯỜI LẬP PHIẾU", "THỦ KHO XUẤT", "NGƯỜI VẬN CHUYỂN", "THỦ KHO NHẬN"]);
    }

    public async Task<byte[]?> ExportPoSlipPdfAsync(string poNo, CancellationToken ct = default)
    {
        var po = await db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == tenant.OrgId && x.PoNo == poNo.Trim(), ct);
        if (po is null) return null;
        var lines = await db.PurchaseOrderLines.AsNoTracking().Where(l => l.OrgId == tenant.OrgId && l.PurchaseOrderId == po.Id).ToListAsync(ct);
        const double usableW = 523;
        return RenderVoucherSlipPdf(
            "ĐƠN ĐẶT HÀNG NHÀ CUNG CẤP (PURCHASE ORDER)", po.PoNo,
            [("Nhà cung cấp", $"{po.SupplierCode} - {po.SupplierName}"), ("Loại đơn OEM", po.OrderType), ("Kho nhận", po.WarehouseCode), ("Trạng thái", po.Status.ToString()), ("Người lập", po.CreatedBy ?? "-"), ("Người duyệt", po.ApprovedBy ?? "Chưa duyệt")],
            ["STT", "Mã SKU", "Tên phụ tùng", "Đặt", "Đã nhận", "Đơn giá", "Thành tiền (VNĐ)"],
            [30, 88, 175, 45, 50, 62, usableW - 450],
            [false, false, false, true, true, true, true],
            lines.Select((l, i) => new[] { (i + 1).ToString(), l.Sku, l.PartName, l.OrderedQty.ToString("N0"), l.ReceivedQty.ToString("N0"), $"{l.UnitCost:N0}", $"{l.LineTotal:N0}" }).ToList(),
            $"TỔNG THANH TOÁN (GỒM VAT): {po.GrandTotal:N0} VNĐ",
            ["NGƯỜI LẬP PO", "PHÒNG MUA HÀNG DUYỆT", "ĐẠI DIỆN NHÀ CUNG CẤP"]);
    }

    public async Task<byte[]?> ExportGrnSlipPdfAsync(string grnNo, CancellationToken ct = default)
    {
        var grn = await db.GoodsReceipts.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == tenant.OrgId && x.GrnNo == grnNo.Trim(), ct);
        if (grn is null) return null;
        var lines = await db.GoodsReceiptLines.AsNoTracking().Where(l => l.OrgId == tenant.OrgId && l.GoodsReceiptId == grn.Id).ToListAsync(ct);
        const double usableW = 523;
        return RenderVoucherSlipPdf(
            "PHIẾU NHẬP KHO & KIỂM TRA CHẤT LƯỢNG IQC (GRN)", grn.GrnNo,
            [("Số PO", grn.PoNo), ("Nhà cung cấp", grn.SupplierCode), ("Kho nhập", grn.WarehouseCode), ("Trạng thái", $"{grn.Status} ({grn.MatchStatus})"), ("Hóa đơn NCC", grn.InvoiceNo ?? "-"), ("Kiểm IQC bởi", grn.InspectedBy ?? "-")],
            ["STT", "Mã SKU", "Tên phụ tùng", "Đạt", "Lỗi", "Bin", "Lô"],
            [30, 88, 195, 42, 38, 55, usableW - 448],
            [false, false, false, true, true, false, false],
            lines.Select((l, i) => new[] { (i + 1).ToString(), l.Sku, l.PartName, l.AcceptedQty.ToString("N0"), l.RejectedQty.ToString("N0"), l.TargetBinCode, l.LotNo }).ToList(),
            $"TỔNG GIÁ TRỊ NHẬP ĐẠT IQC: {grn.AcceptedAmount:N0} VNĐ",
            ["THỦ KHO NHẬN", "NHÂN VIÊN IQC", "KẾ TOÁN KHO"]);
    }

    public async Task<byte[]?> ExportWorkshopSlipPdfAsync(string reqNo, CancellationToken ct = default)
    {
        var wr = await db.WorkshopRequisitions.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == tenant.OrgId && x.ReqNo == reqNo.Trim(), ct);
        if (wr is null) return null;
        var lines = await db.WorkshopReqLines.AsNoTracking().Where(l => l.OrgId == tenant.OrgId && l.RequisitionId == wr.Id).ToListAsync(ct);
        const double usableW = 523;
        return RenderVoucherSlipPdf(
            "PHIẾU LĨNH PHỤ TÙNG XƯỞNG DỊCH VỤ (RO)", wr.ReqNo,
            [("Lệnh sửa chữa (RO)", wr.RoNo), ("Nguồn thanh toán", wr.PayerType), ("Cố vấn dịch vụ", wr.AdvisorName), ("Kỹ thuật viên", wr.TechnicianName), ("Biển số / VIN", $"{wr.LicensePlate ?? "-"} / {wr.Vin ?? "-"}"), ("Trạng thái", wr.Status.ToString())],
            ["STT", "Mã SKU", "Tên phụ tùng", "Bin", "YC", "Đã xuất", "Trả thừa"],
            [30, 92, 196, 55, 45, 50, usableW - 468],
            [false, false, false, false, true, true, true],
            lines.Select((l, i) => new[] { (i + 1).ToString(), l.Sku, l.PartName, l.LocationBin ?? "-", l.RequestedQty.ToString("N0"), l.IssuedQty.ToString("N0"), l.ReturnedQty.ToString("N0") }).ToList(),
            $"TỔNG GIÁ BÁN XƯỞNG: {wr.TotalSell:N0} VNĐ",
            ["CỐ VẤN DỊCH VỤ", "THỦ KHO PHỤ TÙNG", "KỸ THUẬT VIÊN NHẬN"]);
    }

    public async Task<byte[]?> ExportCycleCountSlipPdfAsync(string countNo, CancellationToken ct = default)
    {
        var cc = await db.CycleCountSheets.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == tenant.OrgId && x.CountNo == countNo.Trim(), ct);
        if (cc is null) return null;
        var lines = await db.CycleCountLines.AsNoTracking().Where(l => l.OrgId == tenant.OrgId && l.CycleCountId == cc.Id).OrderBy(l => l.Sku).ToListAsync(ct);
        var hideSys = cc.BlindCount && cc.Status is CycleCountStatus.Scheduled or CycleCountStatus.Counting;
        const double usableW = 523;
        return RenderVoucherSlipPdf(
            hideSys ? "PHIẾU KIỂM KÊ MÙ (BLIND CYCLE COUNT)" : "BIÊN BẢN KIỂM KÊ & XỬ LÝ CHÊNH LỆCH KHO", cc.CountNo,
            [("Kho kiểm kê", cc.WarehouseCode), ("Phạm vi ABC", cc.AbcScope), ("Trạng thái", cc.Status.ToString()), ("Chế độ", cc.BlindCount ? "Kiểm kê mù (Freeze Bin)" : "Kiểm kê mở"), ("Người lập", cc.CreatedBy ?? "-"), ("Người duyệt", cc.ApprovedBy ?? "Chưa duyệt")],
            ["STT", "Mã SKU", "Tên phụ tùng", "Bin", "Sổ sách", "Thực đếm", "Chênh lệch"],
            [30, 88, 185, 55, 55, 55, usableW - 468],
            [false, false, false, false, true, true, true],
            lines.Select((l, i) => new[] { (i + 1).ToString(), l.Sku, l.PartName, l.LocationBin ?? "-", hideSys ? "***" : l.SystemQty.ToString("N0"), l.CountedQty.ToString("N0"), hideSys ? "***" : l.VarianceQty.ToString("+#;-#;0") }).ToList(),
            hideSys ? "PHIẾU ĐẾM MÙ — ĐÃ KHÓA BIN TRONG QUÁ TRÌNH ĐẾM" : $"TỔNG GIÁ TRỊ CHÊNH LỆCH: {cc.TotalVarianceValue:N0} VNĐ",
            ["TỔ KIỂM KÊ", "THỦ KHO", "KẾ TOÁN TRƯỞNG DUYỆT"]);
    }

    public async Task<byte[]?> ExportStockOutSlipPdfAsync(string orderNo, CancellationToken ct = default)
    {
        var ord = await db.StockOutOrders.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == tenant.OrgId && x.OrderNo == orderNo.Trim(), ct);
        if (ord is null) return null;
        var lines = await db.StockOutOrderLines.AsNoTracking().Where(l => l.OrgId == tenant.OrgId && l.StockOutOrderId == ord.Id).ToListAsync(ct);
        const double usableW = 523;
        return RenderVoucherSlipPdf(
            "PHIẾU YÊU CẦU XUẤT KHO PHỤ TÙNG (INV_STOCKOUTORDER)", ord.OrderNo,
            [("Loại xuất kho", ord.OrderTypeCode), ("Kho xuất", ord.WarehouseCode), ("Người nhận", ord.ReceiverName), ("Chứng từ gốc", ord.RefDocNo ?? "-"), ("Trạng thái", ord.Status), ("Duyệt bởi", ord.ApprovedBy ?? "-")],
            ["STT", "Mã SKU", "Tên phụ tùng", "Bin", "SL YC", "SL Xuất", "Giá trị (VNĐ)"],
            [30, 88, 185, 50, 45, 45, usableW - 443],
            [false, false, false, false, true, true, true],
            lines.Select((l, i) => new[] { (i + 1).ToString(), l.PartSku, l.PartName, l.BinCode, l.RequestedQty.ToString("N0"), l.IssuedQty.ToString("N0"), $"{l.LineTotal:N0}" }).ToList(),
            $"TỔNG GIÁ VỐN XUẤT KHO: {ord.TotalCost:N0} VNĐ",
            ["NGƯỜI LẬP", "TRƯỞNG KHO DUYỆT", "NGƯỜI NHẬN HÀNG"]);
    }

    public async Task<byte[]?> ExportShippingNoteSlipPdfAsync(string noteNo, CancellationToken ct = default)
    {
        var note = await db.ShippingNotes.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == tenant.OrgId && x.NoteNo == noteNo.Trim(), ct);
        if (note is null) return null;
        var lines = await db.ShippingNoteLines.AsNoTracking().Where(l => l.OrgId == tenant.OrgId && l.ShippingNoteId == note.Id).ToListAsync(ct);
        const double usableW = 523;
        return RenderVoucherSlipPdf(
            "PHIẾU VẬN CHUYỂN & GIAO NHẬN POD (SHP_SHIPPINGNOTE)", note.NoteNo,
            [("Chứng từ tham chiếu", $"{note.RefType} · {note.RefDocNo}"), ("Đơn vị vận chuyển", $"{note.CarrierName} ({note.ShipMethodCode})"), ("Mã vận đơn", note.TrackingNo ?? "-"), ("Trạng thái", note.Status), ("Địa chỉ giao", note.DestinationAddress), ("Ký nhận POD", note.PodSignedBy ?? "Chưa ký nhận")],
            ["STT", "Mã SKU", "Tên phụ tùng", "Số lượng", "Trọng lượng (kg)"],
            [34, 100, 240, 65, usableW - 439],
            [false, false, false, true, true],
            lines.Select((l, i) => new[] { (i + 1).ToString(), l.PartSku, l.PartName, l.Qty.ToString("N0"), l.WeightKg.ToString("N1") }).ToList(),
            $"CƯỚC VẬN CHUYỂN: {note.FreightFee:N0} VNĐ · COD: {note.CodAmount:N0} VNĐ",
            ["KHO XUẤT HÀNG", "TÀI XẾ / ĐƠN VỊ VC", "KHÁCH HÀNG KÝ NHẬN POD"]);
    }

    public async Task<byte[]?> ExportEInvoiceSlipPdfAsync(string key, CancellationToken ct = default)
    {
        var k = key.Trim();
        IssuedEInvoice? inv = null;
        if (long.TryParse(k, out var id))
            inv = await db.IssuedEInvoices.AsNoTracking().FirstOrDefaultAsync(e => e.TenantId == tenant.OrgId && e.Id == id, ct);
        inv ??= await db.IssuedEInvoices.AsNoTracking().FirstOrDefaultAsync(e => e.TenantId == tenant.OrgId && e.InvoiceNo == k, ct);
        if (inv is null) return null;

        var cfg = await db.EInvoiceSysConfigs.AsNoTracking().FirstOrDefaultAsync(c => c.OrgId == tenant.OrgId, ct);
        var rows = new List<string[]>();
        if (!string.IsNullOrWhiteSpace(inv.XmlPayload))
        {
            try
            {
                var doc = System.Xml.Linq.XDocument.Parse(inv.XmlPayload);
                int idx = 1;
                foreach (var n in doc.Descendants("HHDVu"))
                {
                    decimal.TryParse(n.Element("SLuong")?.Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var qty);
                    decimal.TryParse(n.Element("DGia")?.Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var price);
                    decimal.TryParse(n.Element("ThTien")?.Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var lineTotal);
                    rows.Add([
                        (idx++).ToString(),
                        n.Element("MHHDVu")?.Value ?? "-",
                        n.Element("THHDVu")?.Value ?? "-",
                        n.Element("DVTinh")?.Value ?? "Cái",
                        qty.ToString("N0"),
                        $"{price:N0}",
                        $"{lineTotal:N0}"
                    ]);
                }
            }
            catch (Exception ex) { Console.Error.WriteLine($"[MiniParts] ExportService TT78 XML line parse fallback: {ex.Message}"); }
        }
        if (rows.Count == 0)
        {
            rows.Add(["1", "PT-TONGHOP", "Phụ tùng chính hãng theo hóa đơn", "Lô", "1", $"{inv.Subtotal:N0}", $"{inv.Subtotal:N0}"]);
        }

        const double usableW = 523;
        return RenderVoucherSlipPdf(
            "HÓA ĐƠN GIÁ TRỊ GIA TĂNG ĐIỆN TỬ (CHUẨN THÔNG TƯ 78)",
            $"{inv.FormNo}{inv.InvoiceSeries} · Số {inv.InvoiceNo}",
            [
                ("Đơn vị bán hàng", cfg?.SellerName ?? "Công ty Phân phối Phụ tùng Chính hãng VinaCore"),
                ("MST bên bán", cfg?.SellerTaxCode ?? "0108123499"),
                ("Đơn vị mua hàng", inv.BuyerName),
                ("MST bên mua", string.IsNullOrWhiteSpace(inv.BuyerTaxCode) ? "-" : inv.BuyerTaxCode),
                ("Mã CQT / Trạng thái", $"{(string.IsNullOrWhiteSpace(inv.TaxAuthorityCode) ? "Chưa cấp mã" : inv.TaxAuthorityCode)} · {inv.Status}"),
                ("Ngày phát hành", inv.IssuedAt.ToString("dd/MM/yyyy HH:mm"))
            ],
            ["STT", "Mã SKU", "Tên hàng hóa, dịch vụ", "ĐVT", "SL", "Đơn giá", "Thành tiền (VNĐ)"],
            [28, 78, 175, 38, 38, 78, usableW - 435],
            [false, false, false, false, true, true, true],
            rows,
            $"CỘNG TIỀN HÀNG: {inv.Subtotal:N0} VNĐ · THUẾ GTGT: {inv.VatAmount:N0} VNĐ · TỔNG THANH TOÁN: {inv.TotalAmount:N0} VNĐ",
            ["NGƯỜI MUA HÀNG", "KẾ TOÁN TRƯỞNG", "ĐẠI DIỆN BÊN BÁN (KÝ SỐ XAdES)"]);
    }

    public byte[] ExportTableExcel(ExportTableRequest req)
    {
        var cols = req.Columns is { Count: > 0 } ? req.Columns : ["Dữ liệu"];
        var rows = req.Rows ?? [];

        using var wb = new XLWorkbook();
        var colDefs = cols.Select(c => (c, Math.Clamp(c.Length + 8, 14.0, 36.0))).ToArray();
        AddSheet(
            wb,
            SanitizeSheetName(req.Title ?? "DuLieu"),
            colDefs,
            rows.Select(r => Enumerable.Range(0, cols.Count).Select(i => (object?)(i < r.Count ? JsonCellToString(r[i]) : "")).ToArray()));

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportTablePdf(ExportTableRequest req)
    {
        EnsureFontResolver();
        var title = string.IsNullOrWhiteSpace(req.Title) ? "BÁO CÁO PHỤ TÙNG" : req.Title.Trim();
        var cols = req.Columns is { Count: > 0 } ? req.Columns.ToArray() : ["Nội dung"];
        var rows = (req.Rows ?? []).Take(MaxPdfRows).Select(r => Enumerable.Range(0, cols.Length).Select(i => i < r.Count ? JsonCellToString(r[i]).Replace(" đ", " VNĐ") : "").ToArray()).ToList();
        var landscape = cols.Length > 5;
        double usableW = (landscape ? 842.0 : 595.0) - 68.0;
        var w = usableW / cols.Length;
        var widths = Enumerable.Repeat(w, cols.Length).ToArray();
        var right = Enumerable.Repeat(false, cols.Length).ToArray();

        return RenderTablePdf(
            title,
            $"MiniParts · Xuất lúc: {DateTime.Now:dd/MM/yyyy HH:mm} · {rows.Count} dòng dữ liệu",
            cols,
            widths,
            right,
            rows,
            landscape);
    }

    private static byte[] RenderTablePdf(string title, string subtitle, string[] headers, double[] colWidths, bool[] rightAlign, List<string[]> rows, bool landscape)
    {
        EnsureFontResolver();
        using var doc = new PdfDocument();
        var st = Style.Value;
        var fTitle = st.Title; var fSub = st.Sub; var fHead = st.Head; var fCell = st.Cell; var fFoot = st.Cell;
        var tealBrush = st.Teal; var darkBrush = st.Dark; var mutedBrush = st.Muted; var altBrush = st.Alt;
        var borderPen = st.Border; var linePen = st.Line;

        const double margin = 34;
        const double rowH = 19;
        const double headH = 22;

        int pageIdx = 0;
        int rowIdx = 0;
        do
        {
            pageIdx++;
            var page = doc.AddPage();
            page.Size = PageSize.A4;
            page.Orientation = landscape ? PageOrientation.Landscape : PageOrientation.Portrait;
            double usableW = page.Width.Point - margin * 2;
            double maxY = page.Height.Point - 40;

            using var g = XGraphics.FromPdfPage(page);
            g.DrawString(title, fTitle, tealBrush, margin, margin + 12);
            g.DrawString(subtitle, fSub, mutedBrush, margin, margin + 27);
            g.DrawLine(linePen, margin, margin + 35, margin + usableW, margin + 35);

            double y = margin + 44;
            DrawRow(g, margin, y, headH, headers, colWidths, rightAlign, tealBrush, XBrushes.White, fHead, borderPen);
            y += headH;

            if (rows.Count == 0)
            {
                g.DrawString("Không có dữ liệu phù hợp.", fCell, mutedBrush, new XRect(margin, y + 8, usableW, 20), XStringFormats.TopCenter);
            }
            else
            {
                while (rowIdx < rows.Count && y + rowH <= maxY)
                {
                    var bg = rowIdx % 2 == 1 ? altBrush : XBrushes.White;
                    DrawRow(g, margin, y, rowH, rows[rowIdx], colWidths, rightAlign, bg, darkBrush, fCell, borderPen);
                    y += rowH;
                    rowIdx++;
                }
            }

            g.DrawString($"MiniParts · Trang {pageIdx}", fFoot, mutedBrush, new XRect(margin, page.Height.Point - 24, usableW, 14), XStringFormats.TopCenter);
        } while (rowIdx < rows.Count);

        using var ms = new MemoryStream();
        doc.Save(ms, false);
        return ms.ToArray();
    }

    private static void DrawRow(XGraphics g, double x0, double y, double h, string[] cells, double[] widths, bool[] rightAlign, XBrush bg, XBrush fg, XFont font, XPen border)
    {
        double x = x0;
        for (int i = 0; i < widths.Length; i++)
        {
            double w = widths[i];
            g.DrawRectangle(border, bg, x, y, w, h);
            var txt = i < cells.Length ? cells[i] ?? "" : "";
            var fitted = FitText(g, txt, font, w - 8);
            var fmt = (i < rightAlign.Length && rightAlign[i]) ? XStringFormats.CenterRight : XStringFormats.CenterLeft;
            g.DrawString(fitted, font, fg, new XRect(x + 4, y, w - 8, h), fmt);
            x += w;
        }
    }

    private static string FitText(XGraphics g, string text, XFont font, double maxWidth)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 8) return "";
        text = text.Replace("\r", " ").Replace("\n", " ");
        // Chuỗi rất ngắn so với bề rộng ô thì khỏi đo (đo chữ là phần chậm nhất).
        if (text.Length * font.Size * 0.5 <= maxWidth) return text;
        if (g.MeasureString(text, font).Width <= maxWidth) return text;
        int lo = 1, hi = text.Length - 1; // tìm độ dài lớn nhất còn vừa ô
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (g.MeasureString(text[..mid] + "…", font).Width <= maxWidth) lo = mid; else hi = mid - 1;
        }
        return lo <= 1 ? text[..1] : text[..lo] + "…";
    }

    private IQueryable<Part> QueryParts(Guid orgId, string? q, string? category, bool? lowStockOnly)
    {
        var query = db.Parts.AsNoTracking().Where(p => p.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim();
            query = query.Where(p => p.Sku.Contains(k) || p.Name.Contains(k) || (p.OemCode != null && p.OemCode.Contains(k)));
        }
        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(p => p.Category == category);
        if (lowStockOnly == true)
            query = query.Where(p => p.StockQty <= p.MinStock);
        return query.OrderBy(p => p.Sku);
    }

    private static void AddSheet(XLWorkbook wb, string sheetName, (string Header, double Width)[] columns, IEnumerable<object?[]> rows)
    {
        var ws = wb.Worksheets.Add(sheetName);
        ws.SheetView.FreezeRows(1);
        ws.Row(1).Height = 24;

        for (var c = 0; c < columns.Length; c++)
        {
            ws.Column(c + 1).Width = columns[c].Width;
            var cell = ws.Cell(1, c + 1);
            cell.Value = columns[c].Header;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0F766E");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Font.Bold = true;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#0D5E57");
        }

        var rowIndex = 2;
        foreach (var row in rows)
        {
            for (var c = 0; c < columns.Length; c++)
            {
                var cell = ws.Cell(rowIndex, c + 1);
                var val = c < row.Length ? row[c] : null;
                switch (val)
                {
                    case null:
                        cell.Value = "";
                        break;
                    case int iv:
                        cell.Value = iv;
                        break;
                    case long lv:
                        cell.Value = lv;
                        break;
                    case decimal dv:
                        cell.Value = dv;
                        cell.Style.NumberFormat.Format = "#,##0";
                        break;
                    case double dbv:
                        cell.Value = dbv;
                        break;
                    default:
                        cell.Value = val.ToString() ?? "";
                        break;
                }
                cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#E2E8F0");
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            }
            rowIndex++;
        }
    }

    private static string OrderStatusLabel(PartsOrderStatus s) => s switch
    {
        PartsOrderStatus.Draft => "Đơn nháp",
        PartsOrderStatus.Confirmed => "Đã xác nhận & Trừ kho",
        PartsOrderStatus.Shipped => "Đã xuất giao",
        PartsOrderStatus.Cancelled => "Đã hủy",
        _ => s.ToString()
    };

    private static string JsonCellToString(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => el.GetString() ?? "",
        JsonValueKind.Null or JsonValueKind.Undefined => "",
        _ => el.ToString()
    };

    private static string SanitizeSheetName(string name)
    {
        var invalid = new[] { '\\', '/', '?', '*', '[', ']', ':' };
        var cleaned = new string(name.Where(ch => !invalid.Contains(ch)).ToArray()).Trim();
        if (string.IsNullOrEmpty(cleaned)) cleaned = "DuLieu";
        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }

    private sealed class MiniPartsFontResolver : IFontResolver
    {
        private readonly byte[] _regular;
        private readonly byte[] _bold;
        private readonly byte[] _italic;

        public string DefaultFontName => FontFamilyName;

        public MiniPartsFontResolver()
        {
            _regular = LoadFirstFont(
                "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
                "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
                @"C:\Windows\Fonts\arial.ttf",
                @"C:\Windows\Fonts\segoeui.ttf",
                @"C:\Windows\Fonts\tahoma.ttf");

            _bold = LoadFirstFontOrNull(
                "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
                "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf",
                @"C:\Windows\Fonts\arialbd.ttf",
                @"C:\Windows\Fonts\segoeuib.ttf",
                @"C:\Windows\Fonts\tahomabd.ttf") ?? _regular;

            _italic = LoadFirstFontOrNull(
                "/usr/share/fonts/truetype/dejavu/DejaVuSans-Oblique.ttf",
                "/usr/share/fonts/truetype/liberation/LiberationSans-Italic.ttf",
                @"C:\Windows\Fonts\ariali.ttf",
                @"C:\Windows\Fonts\segoeuii.ttf") ?? _regular;
        }

        private static byte[] LoadFirstFont(params string[] paths) =>
            LoadFirstFontOrNull(paths)
            ?? throw new FileNotFoundException($"Không tìm thấy font TrueType Unicode tiếng Việt trong: {string.Join(", ", paths)}");

        private static byte[]? LoadFirstFontOrNull(params string[] paths)
        {
            foreach (var p in paths)
            {
                if (File.Exists(p)) return File.ReadAllBytes(p);
            }
            return null;
        }

        public byte[] GetFont(string faceName) => faceName switch
        {
            "mp-bold" => _bold,
            "mp-italic" => _italic,
            _ => _regular
        };

        public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic)
        {
            if (isBold) return new FontResolverInfo("mp-bold");
            if (isItalic) return new FontResolverInfo("mp-italic");
            return new FontResolverInfo("mp-regular");
        }
    }
}
