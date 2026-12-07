using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MiniParts.Services;

public sealed record ExportTableRequest(string? Title, List<string>? Columns, List<List<JsonElement>>? Rows);

public interface IExportService
{
    Task<byte[]> ExportPartsExcelAsync(string? q = null, string? category = null, bool? lowStockOnly = null, CancellationToken ct = default);
    Task<byte[]> ExportPartsPdfAsync(string? q = null, string? category = null, bool? lowStockOnly = null, CancellationToken ct = default);
    Task<byte[]?> ExportOrderSlipPdfAsync(string idOrOrderNo, CancellationToken ct = default);
    byte[] ExportTableExcel(ExportTableRequest req);
    byte[] ExportTablePdf(ExportTableRequest req);
}

public sealed class ExportService(AppDbContext db, ITenantContext tenant) : IExportService
{
    private static readonly string PdfFont = OperatingSystem.IsLinux() ? "DejaVu Sans" : "Arial";

    static ExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task<byte[]> ExportPartsExcelAsync(string? q = null, string? category = null, bool? lowStockOnly = null, CancellationToken ct = default)
    {
        var orgId = tenant.OrgId;
        var parts = await QueryParts(orgId, q, category, lowStockOnly).ToListAsync(ct);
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
                ("Vị trí kệ", 14),
                ("Giá vốn (VND)", 16),
                ("Giá bán (VND)", 16),
                ("Tồn kho", 12),
                ("Tồn tối thiểu", 14),
                ("Cảnh báo tồn", 18)
            ],
            parts.Select(p => new object?[]
            {
                p.Sku, p.OemCode ?? "", p.Name, p.Category, p.Unit, p.LocationBin ?? "",
                p.CostPrice, p.Price, p.StockQty, p.MinStock,
                p.StockQty <= p.MinStock ? "Dưới định mức" : "Đủ tồn"
            }));

        AddSheet(
            wb,
            "DonDatLuanChuyen",
            [
                ("Số phiếu / Đơn", 20),
                ("Đại lý / Nguồn", 22),
                ("Trạng thái", 18),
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
                ("Loại GD", 15),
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
        var orgId = tenant.OrgId;
        var orgName = await db.Orgs.AsNoTracking().Where(o => o.Id == orgId).Select(o => o.Name).FirstOrDefaultAsync(ct) ?? "Trung tâm Phụ tùng";
        var parts = await QueryParts(orgId, q, category, lowStockOnly).ToListAsync(ct);
        var totalValue = parts.Sum(p => p.Price * p.StockQty);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(12, Unit.Millimetre);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(8.5f).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("BẢNG GIÁ & TỒN KHO PHỤ TÙNG TỔNG HỢP").FontSize(14).Bold().FontColor("#0F766E");
                            c.Item().Text($"{orgName} · {parts.Count} mã SKU · Tổng giá trị bán: {totalValue:N0} đ").FontSize(9).FontColor("#475569");
                        });
                        row.ConstantItem(170).AlignRight().Text($"Xuất lúc: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(8).FontColor("#64748B");
                    });
                    col.Item().PaddingTop(4).LineHorizontal(1.5f).LineColor("#0F766E");
                });

                page.Content().PaddingTop(8).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.ConstantColumn(26);
                        cols.ConstantColumn(92);
                        cols.RelativeColumn(1.8f);
                        cols.RelativeColumn(1.1f);
                        cols.ConstantColumn(44);
                        cols.ConstantColumn(50);
                        cols.ConstantColumn(74);
                        cols.ConstantColumn(46);
                        cols.ConstantColumn(46);
                        cols.ConstantColumn(70);
                    });

                    string[] headers = ["STT", "SKU / OEM", "Tên phụ tùng", "Nhóm hàng", "ĐVT", "Kệ", "Giá bán (đ)", "Tồn kho", "Min", "Tình trạng"];
                    table.Header(h =>
                    {
                        foreach (var title in headers)
                        {
                            h.Cell().Background("#0F766E").PaddingVertical(5).PaddingHorizontal(4)
                                .Text(title).FontColor("#FFFFFF").Bold().FontSize(8);
                        }
                    });

                    for (var i = 0; i < parts.Count; i++)
                    {
                        var p = parts[i];
                        var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                        void CellText(string text, bool right = false, bool bold = false)
                        {
                            var cell = table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").PaddingVertical(4).PaddingHorizontal(4);
                            if (right) cell = cell.AlignRight();
                            if (bold) cell.Text(text).Bold();
                            else cell.Text(text);
                        }

                        CellText((i + 1).ToString());
                        CellText($"{p.Sku}\n{p.OemCode ?? "—"}", false, true);
                        CellText(p.Name);
                        CellText(p.Category);
                        CellText(p.Unit);
                        CellText(p.LocationBin ?? "—");
                        CellText($"{p.Price:N0}", true);
                        CellText(p.StockQty.ToString("N0"), true, true);
                        CellText(p.MinStock.ToString("N0"), true);
                        CellText(p.StockQty <= p.MinStock ? "Cần đặt hàng" : "Đủ tồn");
                    }

                    if (parts.Count == 0)
                    {
                        table.Cell().ColumnSpan(10).Padding(12).AlignCenter().Text("Không có phụ tùng nào.").FontColor("#64748B");
                    }
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span("MiniParts · Trang ").FontSize(8).FontColor("#64748B");
                    t.CurrentPageNumber().FontSize(8).FontColor("#64748B");
                    t.Span(" / ").FontSize(8).FontColor("#64748B");
                    t.TotalPages().FontSize(8).FontColor("#64748B");
                });
            });
        }).GeneratePdf();
    }

    public async Task<byte[]?> ExportOrderSlipPdfAsync(string idOrOrderNo, CancellationToken ct = default)
    {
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

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(14, Unit.Millimetre);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(9.5f).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Background("#0F766E").Padding(10).Row(r =>
                    {
                        r.RelativeItem().Column(c =>
                        {
                            c.Item().Text(isTransfer ? "PHIẾU LUÂN CHUYỂN PHỤ TÙNG" : "PHIẾU ĐẶT & XUẤT PHỤ TÙNG B2B").FontSize(13).Bold().FontColor("#FFFFFF");
                            c.Item().Text(orgName).FontSize(9).FontColor("#CCFBF1");
                        });
                        r.ConstantItem(150).AlignRight().Column(c =>
                        {
                            c.Item().Text($"Số phiếu: {order.OrderNo}").FontSize(10).Bold().FontColor("#FFFFFF");
                            c.Item().Text($"Ngày tạo: {order.CreatedAt:dd/MM/yyyy HH:mm}").FontSize(8.5f).FontColor("#CCFBF1");
                        });
                    });
                });

                page.Content().PaddingTop(12).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Border(0.75f).BorderColor("#CBD5E1").Padding(10).Table(t =>
                    {
                        t.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); });
                        void Pair(string k1, string v1, string k2, string v2)
                        {
                            t.Cell().PaddingBottom(5).Column(c =>
                            {
                                c.Item().Text(k1).FontSize(8).FontColor("#64748B");
                                c.Item().Text(v1).Bold();
                            });
                            t.Cell().PaddingBottom(5).Column(c =>
                            {
                                c.Item().Text(k2).FontSize(8).FontColor("#64748B");
                                c.Item().Text(v2).Bold();
                            });
                        }

                        Pair("Mã chứng từ", order.OrderNo, "Đại lý / Tuyến nhận", order.DealerCode);
                        Pair("Trạng thái", OrderStatusLabel(order.Status), "Tổng giá trị", $"{order.Total:N0} đ");
                        Pair("Ngày xác nhận", order.ConfirmedAt?.ToString("dd/MM/yyyy HH:mm") ?? "Chưa xác nhận",
                             "Ngày xuất giao", order.ShippedAt?.ToString("dd/MM/yyyy HH:mm") ?? "Chưa xuất giao");
                    });

                    col.Item().Text($"Chi tiết danh mục phụ tùng ({lines.Count} dòng)").FontSize(10).Bold().FontColor("#0F766E");

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(28);
                            c.ConstantColumn(96);
                            c.RelativeColumn(2f);
                            c.ConstantColumn(45);
                            c.ConstantColumn(80);
                            c.ConstantColumn(90);
                        });

                        string[] hdrs = ["STT", "Mã SKU", "Tên phụ tùng", "SL", "Đơn giá (đ)", "Thành tiền (đ)"];
                        table.Header(h =>
                        {
                            foreach (var hdr in hdrs)
                                h.Cell().Background("#0F766E").PaddingVertical(5).PaddingHorizontal(4).Text(hdr).FontColor("#FFFFFF").Bold().FontSize(8.5f);
                        });

                        for (var i = 0; i < lines.Count; i++)
                        {
                            var l = lines[i];
                            var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text((i + 1).ToString());
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(l.Sku).Bold();
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(l.Name);
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text(l.Qty.ToString("N0"));
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text($"{l.UnitPrice:N0}");
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text($"{l.LineTotal:N0}").Bold();
                        }

                        if (lines.Count == 0)
                            table.Cell().ColumnSpan(6).Padding(10).AlignCenter().Text("Không có dòng phụ tùng.").FontColor("#64748B");
                    });

                    col.Item().AlignRight().Text($"TỔNG CỘNG: {order.Total:N0} đ").FontSize(11).Bold().FontColor("#0F766E");

                    col.Item().PaddingTop(18).Row(r =>
                    {
                        r.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().Text("NGƯỜI LẬP PHIẾU").Bold();
                            c.Item().Text("(Ký và ghi rõ họ tên)").FontSize(8).FontColor("#64748B");
                        });
                        r.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().Text("THỦ KHO XUẤT").Bold();
                            c.Item().Text("(Ký và ghi rõ họ tên)").FontSize(8).FontColor("#64748B");
                        });
                        r.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().Text("ĐẠI DIỆN BÊN NHẬN").Bold();
                            c.Item().Text("(Ký và ghi rõ họ tên)").FontSize(8).FontColor("#64748B");
                        });
                    });
                });

                page.Footer().AlignCenter().Text($"In lúc {DateTime.Now:dd/MM/yyyy HH:mm} · MiniParts").FontSize(8).FontColor("#64748B");
            });
        }).GeneratePdf();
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
        var title = string.IsNullOrWhiteSpace(req.Title) ? "BÁO CÁO PHỤ TÙNG" : req.Title.Trim();
        var cols = req.Columns is { Count: > 0 } ? req.Columns : ["Nội dung"];
        var rows = req.Rows ?? [];

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(cols.Count > 5 ? PageSizes.A4.Landscape() : PageSizes.A4);
                page.Margin(12, Unit.Millimetre);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(8.5f).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Text(title).FontSize(13).Bold().FontColor("#0F766E");
                    col.Item().Text($"Xuất lúc: {DateTime.Now:dd/MM/yyyy HH:mm} · {rows.Count} dòng").FontSize(8).FontColor("#64748B");
                    col.Item().PaddingTop(4).LineHorizontal(1.5f).LineColor("#0F766E");
                });

                page.Content().PaddingTop(8).Table(table =>
                {
                    table.ColumnsDefinition(cd =>
                    {
                        for (var i = 0; i < cols.Count; i++) cd.RelativeColumn();
                    });

                    table.Header(h =>
                    {
                        foreach (var c in cols)
                            h.Cell().Background("#0F766E").PaddingVertical(5).PaddingHorizontal(4).Text(c).FontColor("#FFFFFF").Bold().FontSize(8);
                    });

                    for (var rIdx = 0; rIdx < rows.Count; rIdx++)
                    {
                        var row = rows[rIdx];
                        var bg = rIdx % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                        for (var cIdx = 0; cIdx < cols.Count; cIdx++)
                        {
                            var val = cIdx < row.Count ? JsonCellToString(row[cIdx]) : "";
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").PaddingVertical(4).PaddingHorizontal(4).Text(val);
                        }
                    }
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span("Trang ").FontSize(8).FontColor("#64748B");
                    t.CurrentPageNumber().FontSize(8).FontColor("#64748B");
                    t.Span(" / ").FontSize(8).FontColor("#64748B");
                    t.TotalPages().FontSize(8).FontColor("#64748B");
                });
            });
        }).GeneratePdf();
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
}
