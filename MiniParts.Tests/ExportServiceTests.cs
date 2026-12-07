using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Services;
using Xunit;

namespace MiniParts.Tests;

public class ExportServiceTests
{
    private static async Task<(AppDbContext db, ExportService exp, SqliteConnection conn)> NewExportAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        await Seeder.SeedAsync(db);
        return (db, new ExportService(db, new TenantContext()), conn);
    }

    private static void AssertValidXlsx(byte[] bytes, params string[] expectedSheets)
    {
        Assert.True(bytes.Length > 4);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);
        Assert.Equal((byte)0x03, bytes[2]);
        Assert.Equal((byte)0x04, bytes[3]);

        using var ms = new MemoryStream(bytes);
        using var wb = new XLWorkbook(ms);
        foreach (var sheet in expectedSheets)
        {
            Assert.True(wb.TryGetWorksheet(sheet, out var ws), $"Missing sheet {sheet}");
            Assert.Equal(1, ws.SheetView.SplitRow);
            Assert.True(ws.RowCount() >= 2);
            Assert.Equal(XLColor.FromHtml("#0F766E"), ws.Cell(1, 1).Style.Fill.BackgroundColor);
        }
    }

    private static void AssertValidPdf(byte[] bytes)
    {
        Assert.True(bytes.Length > 100);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }

    [Fact]
    public async Task ExportParts_ExcelAndPdf_AreValid()
    {
        var (_, exp, conn) = await NewExportAsync();
        using (conn)
        {
            var xlsx = await exp.ExportPartsExcelAsync();
            AssertValidXlsx(xlsx, "PhuTung", "DonDatLuanChuyen", "TheKho");

            var pdf = await exp.ExportPartsPdfAsync();
            AssertValidPdf(pdf);
        }
    }

    [Fact]
    public async Task ExportOrderSlip_ReturnsPdf_AndNullWhenMissing()
    {
        var (db, exp, conn) = await NewExportAsync();
        using (conn)
        {
            var first = await db.Orders.FirstAsync();
            var byNo = await exp.ExportOrderSlipPdfAsync(first.OrderNo);
            Assert.NotNull(byNo);
            AssertValidPdf(byNo!);

            var byId = await exp.ExportOrderSlipPdfAsync(first.Id.ToString());
            Assert.NotNull(byId);
            AssertValidPdf(byId!);

            var missing = await exp.ExportOrderSlipPdfAsync("PO-KHONG-TON-TAI");
            Assert.Null(missing);
        }
    }

    [Fact]
    public async Task ExportTable_ExcelAndPdf_AreValid()
    {
        var (_, exp, conn) = await NewExportAsync();
        using (conn)
        {
            var req = new ExportTableRequest(
                "Phụ tùng",
                ["SKU", "Tên", "Tồn"],
                [
                    [JsonSerializer.SerializeToElement("PT-01"), JsonSerializer.SerializeToElement("Lọc dầu"), JsonSerializer.SerializeToElement(42)]
                ]);

            var xlsx = exp.ExportTableExcel(req);
            AssertValidXlsx(xlsx, "Phụ tùng");

            var pdf = exp.ExportTablePdf(req);
            AssertValidPdf(pdf);
        }
    }
}
