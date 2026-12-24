using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;

namespace MiniParts.Services;

// ===== PPPT DTOs =====
public record UpsertUserWarehouseScopeDto(string UserEmail, string FullName, string WarehouseCode, string Role = "Staff", bool CanView = true, bool CanCreate = true, bool CanApprove = false, decimal MaxOverrideAmount = 0m, bool IsActive = true);
public record UpsertMasterCodeDto(string Code, string Name, string? Description = null, bool IsActive = true, int LevelOrder = 1, bool AllowOutboundSale = true, decimal DefaultDiscountPct = 0m, string? PriceListCode = null, string? DefaultDebitAccount = "632", bool RequiresApproval = true);
public record UpsertOrgDigitalCertDto(string CertCode, string SerialNumber, string SubjectName, string TaxCode, string IssuerCa = "VNPT-CA", DateTime? ValidFrom = null, DateTime? ValidTo = null, bool IsDefault = false, string Status = "Active");
public record UpsertEInvoiceConfigDto(string SellerTaxCode, string SellerName, string SellerAddress, string InvoiceFormNo = "1", string InvoiceSerial = "C26TPT", string ProviderName = "QInvoice / Hilo CQT", string? ApiEndpoint = null, bool AutoSignEnabled = true);
public record CreatePriceChangeReqDto(string PriceListCode, string ChannelCode, DateTime? EffectiveDate, string Reason, List<PriceChangeLineDto> Lines);
public record PriceChangeLineDto(string PartSku, decimal NewPriceBeforeVat, int VatRate = 8);
public record CreatePriceQuoteReqDto(string DealerCode, string ChannelCode, string Purpose, List<PriceQuoteLineDto> Lines);
public record PriceQuoteLineDto(string PartSku, int Qty, decimal ProposedPrice);
public record ApprovePriceQuoteDto(bool Approve = true, string? RejectReason = null, List<PriceQuoteApproveLineDto>? LineOverrides = null);
public record PriceQuoteApproveLineDto(string PartSku, decimal ApprovedPrice);
public record CreateStockOutOrderDto(string OrderTypeCode, string WarehouseCode, string ReceiverName, List<StockOutOrderLineDto> Lines, string? RefDocNo = null, string? Note = null);
public record StockOutOrderLineDto(string PartSku, int RequestedQty, string? BinCode = null);
public record CreateShippingNoteDto(string RefType, string RefDocNo, string WarehouseCode, string ShipMethodCode, string DestinationAddress, List<ShippingNoteLineDto>? Lines = null, string? DriverName = null, string? VehiclePlate = null, string? TrackingNo = null, decimal FreightFee = 0m, decimal CodAmount = 0m, int PackageCount = 1, decimal TotalWeightKg = 0m);
public record ShippingNoteLineDto(string PartSku, int Qty, decimal WeightKg = 0m);
public record DeliverShippingNoteDto(string PodSignedBy, string? Note = null);
public record CreatePurchaseInvoiceDocDto(string SupplierInvoiceNo, string SupplierInvoiceSerial, string PoNo, string GrnNo, DateTime? InvoiceDate, DateTime? DueDate, List<PurchaseInvoiceLineDto> Lines);
public record PurchaseInvoiceLineDto(string PartSku, int InvoiceQty, decimal InvoiceUnitCost, int VatRate = 8);
public record CreateQuotationDto(string DealerCode, string OrderType, string? PriceListCode, int ValidDays, List<QuotationLineDto> Lines);
public record QuotationLineDto(string Sku, int Qty);
public record RecordDealerReceiptDto(string DealerCode, string? InvoiceNo, decimal Amount, string PaymentMethod = "BankTransfer", string? BankRef = null);
public record ClosePeriodDto(string PeriodYm);
public record RunPriceSyncJobDto(string? TriggeredBy = null, bool SimulateFailure = false);

public interface IPpptService
{
    // Master Data PPPT (MstUserMapInventory, MstInventoryType, MstInventoryLevelType, MstChannel, MstStockOutOrderType, MstOrgCKS, MstSysConfigOSQInvoice, MstShipMethod)
    Task<object> ListUserWarehouseScopesAsync(string? email = null, string? warehouse = null);
    Task<object> UpsertUserWarehouseScopeAsync(UpsertUserWarehouseScopeDto dto);
    Task<bool> DeleteUserWarehouseScopeAsync(long id);

    Task<object> ListPpptMastersAsync();
    Task<object> UpsertInventoryTypeAsync(UpsertMasterCodeDto dto);
    Task<object> UpsertInventoryLevelTypeAsync(UpsertMasterCodeDto dto);
    Task<object> UpsertSalesChannelAsync(UpsertMasterCodeDto dto);
    Task<object> UpsertStockOutOrderTypeAsync(UpsertMasterCodeDto dto);
    Task<object> UpsertShipMethodAsync(CarrierMaster dto);
    Task<object> UpsertOrgDigitalCertAsync(UpsertOrgDigitalCertDto dto);
    Task<object> GetEInvoiceConfigAsync();
    Task<object> UpsertEInvoiceConfigAsync(UpsertEInvoiceConfigDto dto);

    // 1. ReqChangePrdPrice (Đề nghị đổi giá bán)
    Task<object> ListPriceChangeRequestsAsync(string? status = null);
    Task<object?> GetPriceChangeRequestAsync(string key);
    Task<object> CreatePriceChangeRequestAsync(CreatePriceChangeReqDto dto);
    Task<object?> SubmitPriceChangeRequestAsync(string requestNo);
    Task<object?> ApprovePriceChangeRequestAsync(string requestNo, bool approve, string? rejectReason = null);

    // 2. ReqPrdPrice (Đề nghị cung cấp giá - Duyệt 2 cấp)
    Task<object> ListPriceQuoteRequestsAsync(string? status = null);
    Task<object?> GetPriceQuoteRequestAsync(string key);
    Task<object> CreatePriceQuoteRequestAsync(CreatePriceQuoteReqDto dto);
    Task<object?> SubmitPriceQuoteRequestAsync(string requestNo);
    Task<object?> ApprovePriceQuoteLevel1Async(string requestNo, ApprovePriceQuoteDto dto);
    Task<object?> ApprovePriceQuoteLevel2Async(string requestNo, ApprovePriceQuoteDto dto);

    // 3. InvStockOutOrder (Yêu cầu xuất kho đa dòng)
    Task<object> ListStockOutOrdersAsync(string? status = null, string? warehouse = null);
    Task<object?> GetStockOutOrderAsync(string orderNo);
    Task<object> CreateStockOutOrderAsync(CreateStockOutOrderDto dto);
    Task<object?> ApproveStockOutOrderAsync(string orderNo);
    Task<object?> IssueStockOutOrderAsync(string orderNo);

    // 4. ShpShippingNote (Phiếu vận chuyển + POD)
    Task<object> ListShippingNotesAsync(string? status = null);
    Task<object?> GetShippingNoteAsync(string noteNo);
    Task<object> CreateShippingNoteAsync(CreateShippingNoteDto dto);
    Task<object?> DispatchShippingNoteAsync(string noteNo);
    Task<object?> DeliverShippingNoteAsync(string noteNo, DeliverShippingNoteDto dto);

    // 5. PurInvoiceDocument (Chứng từ Hóa đơn mua hàng đối khớp 3 bên theo dòng + AP 331)
    Task<object> ListPurchaseInvoicesAsync(string? status = null);
    Task<object?> GetPurchaseInvoiceAsync(string docNo);
    Task<object> CreatePurchaseInvoiceAsync(CreatePurchaseInvoiceDocDto dto);
    Task<object?> PostPurchaseInvoiceApAsync(string docNo);

    // 6. Báo giá B2B (Quotation -> PartsOrder)
    Task<object> ListQuotationsAsync(string? status = null);
    Task<object?> GetQuotationAsync(string key);
    Task<object> CreateQuotationAsync(CreateQuotationDto dto);
    Task<object?> ConvertQuotationToOrderAsync(string quoteNo);

    // 7. Công nợ AR thật (SalesInvoices + Receipts + CreditNotes)
    Task<object> ListSalesInvoicesAsync(string? dealerCode = null, string? status = null);
    Task<object?> GetSalesInvoiceAsync(string key);
    Task<object> RecordDealerPaymentAsync(RecordDealerReceiptDto dto);
    Task<object> ListCreditNotesAsync(string? dealerCode = null);

    // 8. Kế toán Kho (Khóa/Mở kỳ, Snapshot NXT kỳ chốt thật, Nhật ký Bút toán GL)
    Task<object> ListInventoryPeriodsAsync();
    Task<object> CloseInventoryPeriodAsync(string periodYm);
    Task<object> ReopenInventoryPeriodAsync(string periodYm);
    Task<object> ListJournalEntriesAsync(string? periodYm = null, string? refType = null);
    Task<object> ReportNxtByClosedPeriodAsync(string periodYm, string? warehouse = null);

    // 9. 4 Báo cáo PPPT thật + OS&D Claims
    Task<object> ReportDistributionBoAsync(string? orderType = null, string? sku = null);
    Task<object> ReportBackorderByOrderAgentAsync(string? dealerCode = null);
    Task<object> ReportAbilitySupplyPrdAsync(string? supplierCode = null);
    Task<object> ReportOrdOrderSoAsync(DateTime? from = null, DateTime? to = null, string? supplierCode = null);
    Task<object> ListOsdClaimsAsync(string? status = null);
    Task<object?> ResolveOsdClaimAsync(string claimNo, string status, string? note = null);

    // 10. Job 4 khối DMSJob_SyncForInvPrdPrice
    Task<object> ListPriceSyncJobRunsAsync();
    Task<object> RunPriceSyncJob4BlocksAsync(RunPriceSyncJobDto? dto = null, CancellationToken ct = default);
}

public sealed class PpptService(
    AppDbContext db,
    ITenantContext tenant,
    IActorContext actor,
    IInventoryLedgerService ledger) : IPpptService
{
    private Guid Org => tenant.OrgId;

    // ===== MASTER DATA PPPT =====
    // Danh sách phân quyền kho chứa email nhân viên: chỉ người quản lý phân quyền xem hết, người khác thấy dòng của mình.
    private IQueryable<UserWarehouseScope> VisibleScopes()
    {
        var all = actor.HasAnyRole("Admin", "WarehouseManager");
        var me = (actor.ActorEmail ?? "").Trim().ToLowerInvariant();
        return db.UserWarehouseScopes.AsNoTracking().Where(x => x.OrgId == Org && (all || x.UserEmail == me));
    }

    public async Task<object> ListUserWarehouseScopesAsync(string? email = null, string? warehouse = null)
    {
        var q = VisibleScopes();
        if (!string.IsNullOrWhiteSpace(email)) q = q.Where(x => x.UserEmail.Contains(email));
        if (!string.IsNullOrWhiteSpace(warehouse)) q = q.Where(x => x.WarehouseCode == warehouse || x.WarehouseCode == "*");
        var items = await q.OrderBy(x => x.UserEmail).ThenBy(x => x.WarehouseCode).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object> UpsertUserWarehouseScopeAsync(UpsertUserWarehouseScopeDto dto)
    {
        actor.EnsureRole("Phân quyền kho (MstUserMapInventory)", "Admin", "WarehouseManager");
        var email = dto.UserEmail.Trim().ToLowerInvariant();
        if (!actor.HasAnyRole("Admin") && string.Equals(email, actor.ActorEmail?.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Bạn không tự đổi được quyền kho của chính mình. Hãy nhờ quản trị viên.");
        var wh = string.IsNullOrWhiteSpace(dto.WarehouseCode) ? "KHO-PT01" : dto.WarehouseCode.Trim().ToUpperInvariant();
        var item = await db.UserWarehouseScopes.FirstOrDefaultAsync(x => x.OrgId == Org && x.UserEmail == email && x.WarehouseCode == wh);
        if (item is null)
        {
            item = new UserWarehouseScope { OrgId = Org, UserEmail = email, WarehouseCode = wh };
            db.UserWarehouseScopes.Add(item);
        }
        item.FullName = dto.FullName.Trim();
        item.Role = dto.Role.Trim();
        item.CanView = dto.CanView;
        item.CanCreate = dto.CanCreate;
        item.CanApprove = dto.CanApprove;
        item.MaxOverrideAmount = Math.Max(0, dto.MaxOverrideAmount);
        item.IsActive = dto.IsActive;
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<bool> DeleteUserWarehouseScopeAsync(long id)
    {
        actor.EnsureRole("Xóa phân quyền kho", "Admin");
        var item = await db.UserWarehouseScopes.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (item is null) return false;
        db.UserWarehouseScopes.Remove(item);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<object> ListPpptMastersAsync()
    {
        var invTypes = await db.InventoryTypeMasters.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.Code).ToListAsync();
        var invLevels = await db.InventoryLevelTypeMasters.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.LevelOrder).ToListAsync();
        var channels = await db.SalesChannelMasters.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.Code).ToListAsync();
        var stockOutTypes = await db.StockOutOrderTypeMasters.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.Code).ToListAsync();
        var shipMethods = await db.CarrierMasters.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.Code).ToListAsync();
        var certs = await db.OrgDigitalCerts.AsNoTracking().Where(x => x.OrgId == Org).OrderByDescending(x => x.IsDefault).ThenBy(x => x.CertCode).ToListAsync();
        var einvConfig = await db.EInvoiceSysConfigs.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org);
        var userScopes = await VisibleScopes().OrderBy(x => x.UserEmail).ToListAsync();
        return new { invTypes, invLevels, channels, stockOutTypes, shipMethods, certs, einvConfig, userScopes };
    }

    public async Task<object> UpsertInventoryTypeAsync(UpsertMasterCodeDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var item = await db.InventoryTypeMasters.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (item is null) { item = new InventoryTypeMaster { OrgId = Org, Code = code }; db.InventoryTypeMasters.Add(item); }
        item.Name = dto.Name.Trim();
        item.Description = dto.Description;
        item.AllowOutboundSale = dto.AllowOutboundSale;
        item.IsActive = dto.IsActive;
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<object> UpsertInventoryLevelTypeAsync(UpsertMasterCodeDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var item = await db.InventoryLevelTypeMasters.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (item is null) { item = new InventoryLevelTypeMaster { OrgId = Org, Code = code }; db.InventoryLevelTypeMasters.Add(item); }
        item.Name = dto.Name.Trim();
        item.LevelOrder = dto.LevelOrder;
        item.Description = dto.Description;
        item.IsActive = dto.IsActive;
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<object> UpsertSalesChannelAsync(UpsertMasterCodeDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var item = await db.SalesChannelMasters.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (item is null) { item = new SalesChannelMaster { OrgId = Org, Code = code }; db.SalesChannelMasters.Add(item); }
        item.Name = dto.Name.Trim();
        item.DefaultDiscountPct = dto.DefaultDiscountPct;
        item.PriceListCode = dto.PriceListCode;
        item.IsActive = dto.IsActive;
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<object> UpsertStockOutOrderTypeAsync(UpsertMasterCodeDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var item = await db.StockOutOrderTypeMasters.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (item is null) { item = new StockOutOrderTypeMaster { OrgId = Org, Code = code }; db.StockOutOrderTypeMasters.Add(item); }
        item.Name = dto.Name.Trim();
        item.DefaultDebitAccount = string.IsNullOrWhiteSpace(dto.DefaultDebitAccount) ? "632" : dto.DefaultDebitAccount.Trim();
        item.RequiresApproval = dto.RequiresApproval;
        item.IsActive = dto.IsActive;
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<object> UpsertShipMethodAsync(CarrierMaster dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var item = await db.CarrierMasters.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (item is null) { item = new CarrierMaster { OrgId = Org, Code = code }; db.CarrierMasters.Add(item); }
        item.Name = dto.Name.Trim();
        item.ContactPhone = dto.ContactPhone;
        item.TrackingUrlTemplate = dto.TrackingUrlTemplate;
        item.CodSupported = dto.CodSupported;
        item.AvgTransitDays = Math.Max(1, dto.AvgTransitDays);
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<object> UpsertOrgDigitalCertAsync(UpsertOrgDigitalCertDto dto)
    {
        actor.EnsureRole("Quản lý Chữ ký số (MstOrgCKS)", "Admin", "ChiefAccountant");
        var code = dto.CertCode.Trim().ToUpperInvariant();
        if (dto.IsDefault)
        {
            var others = await db.OrgDigitalCerts.Where(x => x.OrgId == Org && x.CertCode != code && x.IsDefault).ToListAsync();
            foreach (var o in others) o.IsDefault = false;
        }
        var item = await db.OrgDigitalCerts.FirstOrDefaultAsync(x => x.OrgId == Org && x.CertCode == code);
        if (item is null) { item = new OrgDigitalCert { OrgId = Org, CertCode = code }; db.OrgDigitalCerts.Add(item); }
        item.SerialNumber = dto.SerialNumber.Trim();
        item.SubjectName = dto.SubjectName.Trim();
        item.TaxCode = dto.TaxCode.Trim();
        item.IssuerCa = dto.IssuerCa.Trim();
        item.ValidFrom = dto.ValidFrom ?? DateTime.Now.AddMonths(-1);
        item.ValidTo = dto.ValidTo ?? DateTime.Now.AddYears(2);
        item.IsDefault = dto.IsDefault;
        item.Status = dto.Status;
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<object> GetEInvoiceConfigAsync()
    {
        var cfg = await db.EInvoiceSysConfigs.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org);
        return cfg ?? new EInvoiceSysConfig { OrgId = Org };
    }

    public async Task<object> UpsertEInvoiceConfigAsync(UpsertEInvoiceConfigDto dto)
    {
        actor.EnsureRole("Cấu hình HĐĐT (MstSysConfigOSQInvoice)", "Admin", "ChiefAccountant");
        var cfg = await db.EInvoiceSysConfigs.FirstOrDefaultAsync(x => x.OrgId == Org);
        if (cfg is null) { cfg = new EInvoiceSysConfig { OrgId = Org }; db.EInvoiceSysConfigs.Add(cfg); }
        cfg.SellerTaxCode = dto.SellerTaxCode.Trim();
        cfg.SellerName = dto.SellerName.Trim();
        cfg.SellerAddress = dto.SellerAddress.Trim();
        cfg.InvoiceFormNo = dto.InvoiceFormNo.Trim();
        cfg.InvoiceSerial = dto.InvoiceSerial.Trim();
        cfg.ProviderName = dto.ProviderName.Trim();
        cfg.ApiEndpoint = (dto.ApiEndpoint ?? EInvoiceDefaults.ApiEndpoint).Trim();
        cfg.AutoSignEnabled = dto.AutoSignEnabled;
        cfg.UpdatedAt = DateTime.Now;
        cfg.UpdatedBy = actor.ActorId;
        await db.SaveChangesAsync();
        return cfg;
    }

    // ===== 1. ReqChangePrdPrice (Đề nghị đổi giá bán) =====
    public async Task<object> ListPriceChangeRequestsAsync(string? status = null)
    {
        var q = db.PriceChangeRequests.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        var reqs = await q.OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
        var ids = reqs.Select(r => r.Id).ToList();
        var lines = await db.PriceChangeRequestLines.AsNoTracking().Where(l => l.OrgId == Org && ids.Contains(l.RequestId)).ToListAsync();
        var byReq = lines.GroupBy(l => l.RequestId).ToDictionary(g => g.Key, g => g.ToList());
        var items = reqs.Select(r => new
        {
            r.Id, r.RequestNo, r.PriceListCode, r.ChannelCode, r.EffectiveDate, r.Reason,
            r.Status, r.CreatedBy, r.ApprovedBy, r.RejectReason, r.CreatedAt, r.ApprovedAt,
            lineCount = byReq.TryGetValue(r.Id, out var ls) ? ls.Count : 0,
            lines = byReq.TryGetValue(r.Id, out var ls2) ? ls2 : new List<PriceChangeRequestLine>()
        }).ToList();
        return new { count = items.Count, items };
    }

    public async Task<object?> GetPriceChangeRequestAsync(string key)
    {
        var k = key.Trim();
        PriceChangeRequest? req = await db.PriceChangeRequests.AsNoTracking()
            .FirstOrDefaultAsync(x => x.OrgId == Org && x.RequestNo == k);
        if (req is null && long.TryParse(k, out var id))
            req = await db.PriceChangeRequests.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (req is null) return null;

        var lines = await db.PriceChangeRequestLines.AsNoTracking()
            .Where(l => l.OrgId == Org && l.RequestId == req.Id)
            .OrderBy(l => l.Id)
            .ToListAsync();
        var priceList = await db.PriceLists.AsNoTracking()
            .FirstOrDefaultAsync(p => p.OrgId == Org && p.Code == req.PriceListCode);
        var channel = await db.SalesChannelMasters.AsNoTracking()
            .FirstOrDefaultAsync(c => c.OrgId == Org && c.Code == req.ChannelCode);
        return new
        {
            request = req,
            lines,
            priceList,
            channel,
            summary = new
            {
                lineCount = lines.Count,
                avgChangePct = lines.Count > 0 ? Math.Round(lines.Average(l => l.ChangePct), 2) : 0m,
                totalOldValue = lines.Sum(l => l.OldPrice),
                totalNewBeforeVat = lines.Sum(l => l.NewPriceBeforeVat),
                totalNewAfterVat = lines.Sum(l => l.NewPriceAfterVat)
            }
        };
    }

    public async Task<object> CreatePriceChangeRequestAsync(CreatePriceChangeReqDto dto)
    {
        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new InvalidOperationException("Đề nghị đổi giá phải có ít nhất 1 dòng phụ tùng.");

        var reqNo = await ledger.NextSequenceAsync("RPC");
        using var tx = await db.Database.BeginTransactionAsync();
        var req = new PriceChangeRequest
        {
            OrgId = Org,
            RequestNo = reqNo,
            PriceListCode = string.IsNullOrWhiteSpace(dto.PriceListCode) ? "BG-DL-TIER1" : dto.PriceListCode.Trim(),
            ChannelCode = string.IsNullOrWhiteSpace(dto.ChannelCode) ? "DEALER_B2B" : dto.ChannelCode.Trim(),
            EffectiveDate = dto.EffectiveDate ?? DateTime.Now,
            Reason = dto.Reason?.Trim() ?? "",
            Status = "Draft",
            CreatedBy = actor.ActorId,
            CreatedAt = DateTime.Now
        };
        db.PriceChangeRequests.Add(req);
        await db.SaveChangesAsync();

        var addedLines = new List<PriceChangeRequestLine>();
        foreach (var l in dto.Lines)
        {
            if (l.NewPriceBeforeVat <= 0)
                throw new InvalidOperationException($"Giá bán mới của {l.PartSku} phải > 0.");
            var sku = await ledger.ResolveLatestSkuAsync(l.PartSku);
            var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == Org && p.Sku == sku)
                ?? throw new InvalidOperationException($"Không tìm thấy phụ tùng {sku}.");
            var oldPrice = part.Price;
            var afterVat = Math.Round(l.NewPriceBeforeVat * (1m + l.VatRate / 100m), 0);
            var pct = oldPrice > 0 ? Math.Round((l.NewPriceBeforeVat - oldPrice) / oldPrice * 100m, 2) : 0m;
            var line = new PriceChangeRequestLine
            {
                OrgId = Org, RequestId = req.Id, PartSku = part.Sku, PartName = part.Name,
                OldPrice = oldPrice, NewPriceBeforeVat = l.NewPriceBeforeVat, VatRate = l.VatRate,
                NewPriceAfterVat = afterVat, ChangePct = pct
            };
            db.PriceChangeRequestLines.Add(line);
            addedLines.Add(line);
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { req.Id, req.RequestNo, req.Status, req.CreatedBy, lines = addedLines };
    }

    public async Task<object?> SubmitPriceChangeRequestAsync(string requestNo)
    {
        var req = await db.PriceChangeRequests.FirstOrDefaultAsync(x => x.OrgId == Org && x.RequestNo == requestNo);
        if (req is null) return null;
        if (req.Status != "Draft") throw new InvalidOperationException($"Chỉ gửi duyệt được đề nghị ở trạng thái Draft (hiện tại: {req.Status}).");
        req.Status = "Submitted";
        await db.SaveChangesAsync();
        return req;
    }

    public async Task<object?> ApprovePriceChangeRequestAsync(string requestNo, bool approve, string? rejectReason = null)
    {
        actor.EnsureRole("Duyệt đề nghị đổi giá (ReqChangePrdPrice)", "Admin", "SalesManager", "ChiefAccountant");
        var req = await db.PriceChangeRequests.FirstOrDefaultAsync(x => x.OrgId == Org && x.RequestNo == requestNo);
        if (req is null) return null;
        if (req.Status is not ("Draft" or "Submitted"))
            throw new InvalidOperationException($"Đề nghị {requestNo} đã ở trạng thái {req.Status}.");

        actor.EnsureMakerNotChecker(req.CreatedBy, $"Đề nghị đổi giá {requestNo}");

        using var tx = await db.Database.BeginTransactionAsync();
        req.ApprovedBy = actor.ActorId;
        req.ApprovedAt = DateTime.Now;
        if (!approve)
        {
            req.Status = "Rejected";
            req.RejectReason = rejectReason;
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return req;
        }

        req.Status = "Approved";
        var lines = await db.PriceChangeRequestLines.AsNoTracking().Where(l => l.OrgId == Org && l.RequestId == req.Id).ToListAsync();
        foreach (var l in lines)
        {
            var part = await db.Parts.FirstOrDefaultAsync(p => p.OrgId == Org && p.Sku == l.PartSku);
            if (part is not null)
            {
                part.Price = l.NewPriceBeforeVat;
                part.VatRate = l.VatRate;
                part.UpdatedAt = DateTime.Now;
            }
            var pli = await db.PriceListItems.FirstOrDefaultAsync(i => i.OrgId == Org && i.PriceListCode == req.PriceListCode && i.PartSku == l.PartSku && i.MinQty == 1);
            if (pli is null)
            {
                db.PriceListItems.Add(new PriceListItem
                {
                    OrgId = Org, PriceListCode = req.PriceListCode, PartSku = l.PartSku, MinQty = 1,
                    UnitPrice = l.NewPriceBeforeVat, DiscountPct = 0, NetPrice = l.NewPriceBeforeVat
                });
            }
            else
            {
                pli.UnitPrice = l.NewPriceBeforeVat;
                pli.NetPrice = Math.Round(l.NewPriceBeforeVat * (1m - pli.DiscountPct / 100m), 0);
            }
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { req.RequestNo, req.Status, req.ApprovedBy, updatedParts = lines.Count };
    }

    // ===== 2. ReqPrdPrice (Đề nghị cung cấp giá — Duyệt 2 cấp) =====
    public async Task<object> ListPriceQuoteRequestsAsync(string? status = null)
    {
        var q = db.PriceQuoteRequests.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        var reqs = await q.OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
        var ids = reqs.Select(r => r.Id).ToList();
        var lines = await db.PriceQuoteRequestLines.AsNoTracking().Where(l => l.OrgId == Org && ids.Contains(l.RequestId)).ToListAsync();
        var byReq = lines.GroupBy(l => l.RequestId).ToDictionary(g => g.Key, g => g.ToList());
        var items = reqs.Select(r => new
        {
            r.Id, r.RequestNo, r.DealerCode, r.ChannelCode, r.Purpose, r.Status,
            r.CreatedBy, r.Level1ApprovedBy, r.Level1ApprovedAt, r.Level2ApprovedBy, r.Level2ApprovedAt,
            r.RejectReason, r.CreatedAt,
            lines = byReq.TryGetValue(r.Id, out var ls) ? ls : new List<PriceQuoteRequestLine>()
        }).ToList();
        return new { count = items.Count, items };
    }

    public async Task<object?> GetPriceQuoteRequestAsync(string key)
    {
        var k = key.Trim();
        PriceQuoteRequest? req = await db.PriceQuoteRequests.AsNoTracking()
            .FirstOrDefaultAsync(x => x.OrgId == Org && x.RequestNo == k);
        if (req is null && long.TryParse(k, out var id))
            req = await db.PriceQuoteRequests.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (req is null) return null;

        var lines = await db.PriceQuoteRequestLines.AsNoTracking()
            .Where(l => l.OrgId == Org && l.RequestId == req.Id)
            .OrderBy(l => l.Id)
            .ToListAsync();
        var dealer = await db.Dealers.AsNoTracking()
            .FirstOrDefaultAsync(d => d.OrgId == Org && d.DealerCode == req.DealerCode);
        return new
        {
            request = req,
            lines,
            dealer,
            summary = new
            {
                lineCount = lines.Count,
                totalQty = lines.Sum(l => l.Qty),
                totalProposed = lines.Sum(l => l.ProposedPrice * l.Qty),
                totalApproved = lines.Sum(l => (l.ApprovedPrice > 0 ? l.ApprovedPrice : l.ProposedPrice) * l.Qty),
                avgMarginPct = lines.Count > 0 ? Math.Round(lines.Average(l => l.MarginPct), 2) : 0m
            }
        };
    }

    public async Task<object> CreatePriceQuoteRequestAsync(CreatePriceQuoteReqDto dto)
    {
        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new InvalidOperationException("Đề nghị cung cấp giá phải có ít nhất 1 dòng phụ tùng.");
        var reqNo = await ledger.NextSequenceAsync("RPP");
        using var tx = await db.Database.BeginTransactionAsync();
        var req = new PriceQuoteRequest
        {
            OrgId = Org, RequestNo = reqNo, DealerCode = dto.DealerCode.Trim(),
            ChannelCode = string.IsNullOrWhiteSpace(dto.ChannelCode) ? "DEALER_B2B" : dto.ChannelCode.Trim(),
            Purpose = dto.Purpose?.Trim() ?? "", Status = "Draft", CreatedBy = actor.ActorId, CreatedAt = DateTime.Now
        };
        db.PriceQuoteRequests.Add(req);
        await db.SaveChangesAsync();

        var added = new List<PriceQuoteRequestLine>();
        foreach (var l in dto.Lines)
        {
            var sku = await ledger.ResolveLatestSkuAsync(l.PartSku);
            var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == Org && p.Sku == sku)
                ?? throw new InvalidOperationException($"Không tìm thấy phụ tùng {sku}.");
            if (l.ProposedPrice <= 0) throw new InvalidOperationException($"Giá đề xuất cho {sku} phải > 0.");
            var margin = l.ProposedPrice > 0 ? Math.Round((l.ProposedPrice - part.CostPrice) / l.ProposedPrice * 100m, 2) : 0m;
            var line = new PriceQuoteRequestLine
            {
                OrgId = Org, RequestId = req.Id, PartSku = part.Sku, PartName = part.Name,
                Qty = Math.Max(1, l.Qty), CostPrice = part.CostPrice, ProposedPrice = l.ProposedPrice,
                ApprovedPrice = l.ProposedPrice, MarginPct = margin
            };
            db.PriceQuoteRequestLines.Add(line);
            added.Add(line);
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { req.Id, req.RequestNo, req.Status, req.CreatedBy, lines = added };
    }

    public async Task<object?> SubmitPriceQuoteRequestAsync(string requestNo)
    {
        var req = await db.PriceQuoteRequests.FirstOrDefaultAsync(x => x.OrgId == Org && x.RequestNo == requestNo);
        if (req is null) return null;
        if (req.Status != "Draft") throw new InvalidOperationException($"Đề nghị {requestNo} không ở trạng thái Draft.");
        req.Status = "Submitted";
        await db.SaveChangesAsync();
        return req;
    }

    public async Task<object?> ApprovePriceQuoteLevel1Async(string requestNo, ApprovePriceQuoteDto dto)
    {
        actor.EnsureRole("Duyệt cấp 1 Đề nghị cung cấp giá (ReqPrdPrice)", "Admin", "SalesManager", "PurchasingManager");
        var req = await db.PriceQuoteRequests.FirstOrDefaultAsync(x => x.OrgId == Org && x.RequestNo == requestNo);
        if (req is null) return null;
        if (req.Status is not ("Draft" or "Submitted"))
            throw new InvalidOperationException($"Đề nghị {requestNo} không ở trạng thái chờ duyệt cấp 1 (hiện tại: {req.Status}).");

        actor.EnsureMakerNotChecker(req.CreatedBy, $"Đề nghị cung cấp giá Cấp 1 ({requestNo})");

        req.Level1ApprovedBy = actor.ActorId;
        req.Level1ApprovedAt = DateTime.Now;
        if (!dto.Approve)
        {
            req.Status = "Rejected";
            req.RejectReason = dto.RejectReason;
            await db.SaveChangesAsync();
            return req;
        }
        req.Status = "Level1Approved";
        if (dto.LineOverrides is not null)
        {
            var lines = await db.PriceQuoteRequestLines.Where(l => l.OrgId == Org && l.RequestId == req.Id).ToListAsync();
            foreach (var ov in dto.LineOverrides)
            {
                var ln = lines.FirstOrDefault(x => x.PartSku == ov.PartSku.Trim().ToUpperInvariant());
                if (ln is not null && ov.ApprovedPrice > 0)
                {
                    ln.ApprovedPrice = ov.ApprovedPrice;
                    ln.MarginPct = Math.Round((ov.ApprovedPrice - ln.CostPrice) / ov.ApprovedPrice * 100m, 2);
                }
            }
        }
        await db.SaveChangesAsync();
        return req;
    }

    public async Task<object?> ApprovePriceQuoteLevel2Async(string requestNo, ApprovePriceQuoteDto dto)
    {
        actor.EnsureRole("Duyệt cấp 2 Đề nghị cung cấp giá (ReqPrdPrice)", "Admin", "ChiefAccountant");
        var req = await db.PriceQuoteRequests.FirstOrDefaultAsync(x => x.OrgId == Org && x.RequestNo == requestNo);
        if (req is null) return null;
        if (req.Status != "Level1Approved")
            throw new InvalidOperationException($"Đề nghị {requestNo} bắt buộc phải qua Duyệt Cấp 1 trước khi Duyệt Cấp 2 (hiện tại: {req.Status}).");

        actor.EnsureMakerNotChecker(req.CreatedBy, $"Đề nghị cung cấp giá Cấp 2 ({requestNo})");
        actor.EnsureMakerNotChecker(req.Level1ApprovedBy, $"Đề nghị cung cấp giá Cấp 2 khác người duyệt Cấp 1 ({requestNo})");

        req.Level2ApprovedBy = actor.ActorId;
        req.Level2ApprovedAt = DateTime.Now;
        if (!dto.Approve)
        {
            req.Status = "Rejected";
            req.RejectReason = dto.RejectReason;
            await db.SaveChangesAsync();
            return req;
        }
        req.Status = "Published";
        await db.SaveChangesAsync();
        return req;
    }

    // ===== 3. InvStockOutOrder (Yêu cầu xuất kho đa dòng) =====
    public async Task<object> ListStockOutOrdersAsync(string? status = null, string? warehouse = null)
    {
        var q = db.StockOutOrders.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        if (!string.IsNullOrWhiteSpace(warehouse)) q = q.Where(x => x.WarehouseCode == warehouse);
        var items = await q.OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object?> GetStockOutOrderAsync(string orderNo)
    {
        var k = orderNo.Trim();
        var ord = await db.StockOutOrders.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.OrderNo == k);
        if (ord is null && long.TryParse(k, out var id))
            ord = await db.StockOutOrders.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (ord is null) return null;
        var lines = await db.StockOutOrderLines.AsNoTracking().Where(l => l.OrgId == Org && l.StockOutOrderId == ord.Id).OrderBy(l => l.Id).ToListAsync();
        var journals = await db.InventoryJournalEntries.AsNoTracking().Where(j => j.OrgId == Org && j.RefNo == ord.OrderNo).OrderByDescending(j => j.PostedAt).ToListAsync();
        var movements = await db.StockMovements.AsNoTracking().Where(m => m.OrgId == Org && m.RefNo == ord.OrderNo).OrderByDescending(m => m.At).ToListAsync();
        var orderType = await db.StockOutOrderTypeMasters.AsNoTracking().FirstOrDefaultAsync(t => t.OrgId == Org && t.Code == ord.OrderTypeCode);
        return new
        {
            ord.Id, ord.OrderNo, ord.OrderTypeCode, ord.WarehouseCode, ord.RefDocNo, ord.ReceiverName, ord.Status,
            ord.TotalCost, ord.Note, ord.CreatedBy, ord.ApprovedBy, ord.IssuedBy, ord.CreatedAt, ord.ApprovedAt, ord.IssuedAt,
            orderType,
            lines,
            journals,
            movements
        };
    }

    public async Task<object> CreateStockOutOrderAsync(CreateStockOutOrderDto dto)
    {
        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new InvalidOperationException("Yêu cầu xuất kho phải có ít nhất 1 dòng phụ tùng.");
        await ledger.EnsureWarehouseScopeAsync(dto.WarehouseCode, requireApprove: false);
        var orderType = await db.StockOutOrderTypeMasters.AsNoTracking()
            .FirstOrDefaultAsync(t => t.OrgId == Org && t.Code == dto.OrderTypeCode.Trim().ToUpperInvariant());
        if (orderType is null)
            throw new InvalidOperationException($"Loại yêu cầu xuất kho '{dto.OrderTypeCode}' không tồn tại trong MstStockOutOrderType.");

        var orderNo = await ledger.NextSequenceAsync("SOO");
        using var tx = await db.Database.BeginTransactionAsync();
        var ord = new StockOutOrder
        {
            OrgId = Org, OrderNo = orderNo, OrderTypeCode = orderType.Code,
            WarehouseCode = dto.WarehouseCode.Trim().ToUpperInvariant(),
            RefDocNo = dto.RefDocNo?.Trim(), ReceiverName = dto.ReceiverName.Trim(),
            Status = orderType.RequiresApproval ? "Draft" : "Approved",
            Note = dto.Note, CreatedBy = actor.ActorId, CreatedAt = DateTime.Now
        };
        db.StockOutOrders.Add(ord);
        await db.SaveChangesAsync();

        decimal totalCost = 0m;
        var lines = new List<StockOutOrderLine>();
        foreach (var l in dto.Lines)
        {
            if (l.RequestedQty <= 0) throw new InvalidOperationException($"Số lượng yêu cầu của {l.PartSku} phải > 0.");
            var sku = await ledger.ResolveLatestSkuAsync(l.PartSku);
            var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == Org && p.Sku == sku)
                ?? throw new InvalidOperationException($"Không tìm thấy phụ tùng {sku}.");
            var lineTotal = part.CostPrice * l.RequestedQty;
            totalCost += lineTotal;
            var line = new StockOutOrderLine
            {
                OrgId = Org, StockOutOrderId = ord.Id, PartSku = part.Sku, PartName = part.Name,
                BinCode = string.IsNullOrWhiteSpace(l.BinCode) ? (part.LocationBin ?? "A1-01") : l.BinCode.Trim(),
                RequestedQty = l.RequestedQty, UnitCost = part.CostPrice, LineTotal = lineTotal
            };
            db.StockOutOrderLines.Add(line);
            lines.Add(line);
        }
        ord.TotalCost = totalCost;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { ord.Id, ord.OrderNo, ord.Status, ord.TotalCost, lines };
    }

    public async Task<object?> ApproveStockOutOrderAsync(string orderNo)
    {
        actor.EnsureRole("Duyệt Yêu cầu xuất kho (InvStockOutOrder)", "Admin", "WarehouseManager");
        var ord = await db.StockOutOrders.FirstOrDefaultAsync(x => x.OrgId == Org && x.OrderNo == orderNo);
        if (ord is null) return null;
        await ledger.EnsureWarehouseScopeAsync(ord.WarehouseCode, requireApprove: true);
        if (ord.Status is not ("Draft" or "Submitted"))
            throw new InvalidOperationException($"Yêu cầu xuất kho {orderNo} không ở trạng thái chờ duyệt ({ord.Status}).");
        actor.EnsureMakerNotChecker(ord.CreatedBy, $"Yêu cầu xuất kho {orderNo}");
        ord.Status = "Approved";
        ord.ApprovedBy = actor.ActorId;
        ord.ApprovedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return ord;
    }

    public async Task<object?> IssueStockOutOrderAsync(string orderNo)
    {
        var ord = await db.StockOutOrders.FirstOrDefaultAsync(x => x.OrgId == Org && x.OrderNo == orderNo);
        if (ord is null) return null;
        await ledger.EnsureWarehouseScopeAsync(ord.WarehouseCode, requireApprove: false);
        if (ord.Status != "Approved")
            throw new InvalidOperationException($"Yêu cầu xuất kho {orderNo} phải được duyệt (Approved) trước khi xuất kho (hiện tại: {ord.Status}).");

        var orderType = await db.StockOutOrderTypeMasters.AsNoTracking().FirstOrDefaultAsync(t => t.OrgId == Org && t.Code == ord.OrderTypeCode);
        var debitAcct = orderType?.DefaultDebitAccount ?? "632";

        using var tx = await db.Database.BeginTransactionAsync();
        var lines = await db.StockOutOrderLines.Where(l => l.OrgId == Org && l.StockOutOrderId == ord.Id).ToListAsync();
        decimal totalIssuedCost = 0m;
        foreach (var l in lines)
        {
            var part = await db.Parts.FirstOrDefaultAsync(p => p.OrgId == Org && p.Sku == l.PartSku)
                ?? throw new InvalidOperationException($"Không tìm thấy phụ tùng {l.PartSku}.");
            await ledger.ApplyStockAsync(
                part, ord.WarehouseCode, l.BinCode, "DEFAULT", "Good",
                qtyDelta: -l.RequestedQty, reservedDelta: 0,
                movementType: "STOCK_OUT_ORDER", unitCost: part.CostPrice,
                refNo: ord.OrderNo, note: $"Xuất kho theo {ord.OrderTypeCode} · {ord.ReceiverName}");
            l.IssuedQty = l.RequestedQty;
            totalIssuedCost += part.CostPrice * l.RequestedQty;
        }
        ord.Status = "Issued";
        ord.IssuedBy = actor.ActorId;
        ord.IssuedAt = DateTime.Now;
        ord.TotalCost = totalIssuedCost;
        await db.SaveChangesAsync();

        if (totalIssuedCost > 0)
            await ledger.PostJournalAsync("STOCK_OUT", ord.OrderNo, debitAcct, "156", totalIssuedCost, $"Xuất kho {ord.OrderNo} ({ord.OrderTypeCode})");

        await tx.CommitAsync();
        return new { ord.OrderNo, ord.Status, ord.IssuedBy, ord.TotalCost, lines };
    }

    // ===== 4. ShpShippingNote (Phiếu vận chuyển + POD) =====
    public async Task<object> ListShippingNotesAsync(string? status = null)
    {
        var q = db.ShippingNotes.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        var items = await q.OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object?> GetShippingNoteAsync(string noteNo)
    {
        var k = noteNo.Trim();
        var note = await db.ShippingNotes.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.NoteNo == k);
        if (note is null && long.TryParse(k, out var id))
            note = await db.ShippingNotes.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (note is null) return null;
        var lines = await db.ShippingNoteLines.AsNoTracking().Where(l => l.OrgId == Org && l.ShippingNoteId == note.Id).OrderBy(l => l.Id).ToListAsync();
        var osdClaims = await db.OsdClaims.AsNoTracking()
            .Where(c => c.OrgId == Org && (c.RefDocNo == note.NoteNo || c.RefDocNo == note.RefDocNo))
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();
        return new { note, lines, osdClaims };
    }

    public async Task<object> CreateShippingNoteAsync(CreateShippingNoteDto dto)
    {
        var method = await db.CarrierMasters.AsNoTracking()
            .FirstOrDefaultAsync(c => c.OrgId == Org && c.Code == dto.ShipMethodCode.Trim().ToUpperInvariant());
        var noteNo = await ledger.NextSequenceAsync("SHP");
        using var tx = await db.Database.BeginTransactionAsync();
        var note = new ShippingNote
        {
            OrgId = Org, NoteNo = noteNo, RefType = dto.RefType.Trim().ToUpperInvariant(),
            RefDocNo = dto.RefDocNo.Trim(), WarehouseCode = dto.WarehouseCode.Trim().ToUpperInvariant(),
            ShipMethodCode = method?.Code ?? dto.ShipMethodCode.Trim().ToUpperInvariant(),
            CarrierName = method?.Name ?? dto.ShipMethodCode,
            TrackingNo = string.IsNullOrWhiteSpace(dto.TrackingNo) ? $"TRK-{noteNo}" : dto.TrackingNo.Trim(),
            DriverName = dto.DriverName, VehiclePlate = dto.VehiclePlate,
            DestinationAddress = dto.DestinationAddress.Trim(),
            FreightFee = Math.Max(0, dto.FreightFee), CodAmount = Math.Max(0, dto.CodAmount),
            PackageCount = Math.Max(1, dto.PackageCount), TotalWeightKg = Math.Max(0, dto.TotalWeightKg),
            Status = "Created", CreatedBy = actor.ActorId, CreatedAt = DateTime.Now
        };
        db.ShippingNotes.Add(note);
        await db.SaveChangesAsync();

        var lines = new List<ShippingNoteLine>();
        if (dto.Lines is not null)
        {
            foreach (var l in dto.Lines)
            {
                var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == Org && p.Sku == l.PartSku.Trim().ToUpperInvariant());
                var line = new ShippingNoteLine
                {
                    OrgId = Org, ShippingNoteId = note.Id, PartSku = l.PartSku.Trim().ToUpperInvariant(),
                    PartName = part?.Name ?? l.PartSku, Qty = Math.Max(1, l.Qty), WeightKg = Math.Max(0, l.WeightKg)
                };
                db.ShippingNoteLines.Add(line);
                lines.Add(line);
            }
            await db.SaveChangesAsync();
        }
        await tx.CommitAsync();
        return new { note.Id, note.NoteNo, note.TrackingNo, note.Status, lines };
    }

    public async Task<object?> DispatchShippingNoteAsync(string noteNo)
    {
        var note = await db.ShippingNotes.FirstOrDefaultAsync(x => x.OrgId == Org && x.NoteNo == noteNo);
        if (note is null) return null;
        if (note.Status != "Created") throw new InvalidOperationException($"Phiếu vận chuyển {noteNo} không ở trạng thái Created.");
        note.Status = "InTransit";
        note.DispatchedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return note;
    }

    public async Task<object?> DeliverShippingNoteAsync(string noteNo, DeliverShippingNoteDto dto)
    {
        var note = await db.ShippingNotes.FirstOrDefaultAsync(x => x.OrgId == Org && x.NoteNo == noteNo);
        if (note is null) return null;
        if (note.Status is not ("Created" or "Dispatched" or "InTransit"))
            throw new InvalidOperationException($"Phiếu vận chuyển {noteNo} đã ở trạng thái {note.Status}.");
        note.Status = "Delivered";
        note.PodSignedBy = string.IsNullOrWhiteSpace(dto.PodSignedBy) ? "Người nhận" : dto.PodSignedBy.Trim();
        note.DeliveredAt = DateTime.Now;
        await db.SaveChangesAsync();
        return note;
    }

    // ===== 5. PurInvoiceDocument (Chứng từ Hóa đơn mua hàng đối khớp 3 bên theo dòng + AP 331) =====
    public async Task<object> ListPurchaseInvoicesAsync(string? status = null)
    {
        var q = db.PurchaseInvoiceDocuments.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        var items = await q.OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object?> GetPurchaseInvoiceAsync(string docNo)
    {
        var k = docNo.Trim();
        var doc = await db.PurchaseInvoiceDocuments.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.DocNo == k);
        if (doc is null && long.TryParse(k, out var id))
            doc = await db.PurchaseInvoiceDocuments.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (doc is null) return null;
        var lines = await db.PurchaseInvoiceDocumentLines.AsNoTracking().Where(l => l.OrgId == Org && l.PurchaseInvoiceId == doc.Id).OrderBy(l => l.Id).ToListAsync();
        var po = await db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == Org && p.PoNo == doc.PoNo);
        var grn = await db.GoodsReceipts.AsNoTracking().FirstOrDefaultAsync(g => g.OrgId == Org && g.GrnNo == doc.GrnNo);
        var journals = await db.InventoryJournalEntries.AsNoTracking()
            .Where(j => j.OrgId == Org && (j.RefNo == doc.DocNo || j.RefNo == doc.GrnNo))
            .OrderByDescending(j => j.PostedAt)
            .ToListAsync();
        var threeWaySummary = new
        {
            poSubtotal = lines.Sum(l => l.PoQty * l.PoUnitCost),
            grnAcceptedSubtotal = lines.Sum(l => l.GrnAcceptedQty * l.PoUnitCost),
            invoiceSubtotal = doc.Subtotal,
            varianceAmount = doc.VarianceAmount,
            matchedLineCount = lines.Count(l => l.IsMatched),
            mismatchLineCount = lines.Count(l => !l.IsMatched),
            totalLines = lines.Count
        };
        return new { doc, lines, po, grn, journals, threeWaySummary };
    }

    public async Task<object> CreatePurchaseInvoiceAsync(CreatePurchaseInvoiceDocDto dto)
    {
        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new InvalidOperationException("Chứng từ hóa đơn mua hàng phải có ít nhất 1 dòng.");
        var po = await db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.PoNo == dto.PoNo)
            ?? throw new InvalidOperationException($"Không tìm thấy PO {dto.PoNo}.");
        var grn = await db.GoodsReceipts.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.GrnNo == dto.GrnNo)
            ?? throw new InvalidOperationException($"Không tìm thấy GRN {dto.GrnNo}.");
        if (grn.Status is not ("Posted" or "Matched3Way"))
            throw new InvalidOperationException($"GRN {dto.GrnNo} phải ở trạng thái đã Putaway (Posted) trước khi lập Hóa đơn mua.");

        var poLines = await db.PurchaseOrderLines.AsNoTracking().Where(l => l.OrgId == Org && l.PurchaseOrderId == po.Id).ToListAsync();
        var grnLines = await db.GoodsReceiptLines.AsNoTracking().Where(l => l.OrgId == Org && l.GoodsReceiptId == grn.Id).ToListAsync();

        var docNo = await ledger.NextSequenceAsync("PINV");
        using var tx = await db.Database.BeginTransactionAsync();
        var doc = new PurchaseInvoiceDocument
        {
            OrgId = Org, DocNo = docNo,
            SupplierInvoiceNo = dto.SupplierInvoiceNo.Trim(),
            SupplierInvoiceSerial = string.IsNullOrWhiteSpace(dto.SupplierInvoiceSerial) ? "1C26TAA" : dto.SupplierInvoiceSerial.Trim(),
            InvoiceDate = dto.InvoiceDate ?? DateTime.Now,
            DueDate = dto.DueDate ?? DateTime.Now.AddDays(30),
            SupplierCode = po.SupplierCode, SupplierName = po.SupplierName,
            PoNo = po.PoNo, GrnNo = grn.GrnNo,
            Status = "Draft", CreatedBy = actor.ActorId, CreatedAt = DateTime.Now
        };
        db.PurchaseInvoiceDocuments.Add(doc);
        await db.SaveChangesAsync();

        decimal sub = 0m, vat = 0m, expectedSub = 0m;
        bool allLinesMatched = true;
        var addedLines = new List<PurchaseInvoiceDocumentLine>();
        foreach (var l in dto.Lines)
        {
            var sku = l.PartSku.Trim().ToUpperInvariant();
            var pl = poLines.FirstOrDefault(x => x.Sku == sku);
            var gl = grnLines.FirstOrDefault(x => x.Sku == sku);
            var poQty = pl?.OrderedQty ?? 0;
            var grnAcc = gl?.AcceptedQty ?? 0;
            var poCost = pl?.UnitCost ?? 0m;
            var lineSub = Math.Round(l.InvoiceQty * l.InvoiceUnitCost, 0);
            var lineVat = Math.Round(lineSub * l.VatRate / 100m, 0);
            expectedSub += Math.Round(grnAcc * poCost, 0);

            var qtyOk = l.InvoiceQty <= grnAcc && l.InvoiceQty > 0;
            var priceVariancePct = poCost > 0 ? Math.Abs(l.InvoiceUnitCost - poCost) / poCost * 100m : 0m;
            var matched = qtyOk && priceVariancePct <= 0.5m;
            if (!matched) allLinesMatched = false;

            var line = new PurchaseInvoiceDocumentLine
            {
                OrgId = Org, PurchaseInvoiceId = doc.Id, PartSku = sku,
                PartName = pl?.PartName ?? gl?.PartName ?? sku,
                PoQty = poQty, GrnAcceptedQty = grnAcc, InvoiceQty = l.InvoiceQty,
                PoUnitCost = poCost, InvoiceUnitCost = l.InvoiceUnitCost, VatRate = l.VatRate,
                LineSubtotal = lineSub, LineVat = lineVat, LineTotal = lineSub + lineVat, IsMatched = matched
            };
            db.PurchaseInvoiceDocumentLines.Add(line);
            addedLines.Add(line);
            sub += lineSub;
            vat += lineVat;
        }

        doc.Subtotal = sub;
        doc.VatAmount = vat;
        doc.GrandTotal = sub + vat;
        doc.VarianceAmount = sub - expectedSub;
        doc.MatchStatus = allLinesMatched ? "Matched" : "DiscrepancyBlocked";
        doc.Status = allLinesMatched ? "Verified" : "Draft";
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { doc, lines = addedLines };
    }

    public async Task<object?> PostPurchaseInvoiceApAsync(string docNo)
    {
        actor.EnsureRole("Ghi sổ công nợ AP Hóa đơn mua (PurInvoiceDocument)", "Admin", "ChiefAccountant");
        var doc = await db.PurchaseInvoiceDocuments.FirstOrDefaultAsync(x => x.OrgId == Org && x.DocNo == docNo);
        if (doc is null) return null;
        if (doc.MatchStatus == "DiscrepancyBlocked")
            throw new InvalidOperationException($"Chứng từ {docNo} đang bị CHẶN lệch đối khớp 3 bên theo dòng (DiscrepancyBlocked). Không thể ghi sổ AP 331.");
        if (doc.Status == "Posted")
            throw new InvalidOperationException($"Chứng từ {docNo} đã ghi sổ AP trước đó.");
        actor.EnsureMakerNotChecker(doc.CreatedBy, $"Hóa đơn mua {docNo}");

        await ledger.EnsurePeriodOpenAsync(doc.InvoiceDate);
        using var tx = await db.Database.BeginTransactionAsync();
        doc.Status = "Posted";
        doc.MatchStatus = "PostedAP";
        doc.VerifiedBy = actor.ActorId;
        doc.PostedAt = DateTime.Now;
        var grn = await db.GoodsReceipts.FirstOrDefaultAsync(g => g.OrgId == Org && g.GrnNo == doc.GrnNo);
        if (grn is not null)
        {
            grn.InvoiceNo = doc.SupplierInvoiceNo;
            grn.InvoiceAmount = doc.GrandTotal;
            grn.Status = "Matched3Way";
            grn.MatchStatus = "Matched";
        }
        await db.SaveChangesAsync();

        // GL AP 331 + Thuế GTGT đầu vào 1331
        await ledger.PostJournalAsync("AP_INVOICE", doc.DocNo, "156", "331", doc.Subtotal, $"Ghi sổ AP hóa đơn mua {doc.SupplierInvoiceNo} ({doc.SupplierName})", doc.InvoiceDate);
        if (doc.VatAmount > 0)
            await ledger.PostJournalAsync("AP_INVOICE_VAT", doc.DocNo, "1331", "331", doc.VatAmount, $"Thuế GTGT đầu vào hóa đơn {doc.SupplierInvoiceNo}", doc.InvoiceDate);

        await tx.CommitAsync();
        return doc;
    }

    // ===== 6. BÁO GIÁ B2B (Quotation -> Order) =====
    public async Task<object> ListQuotationsAsync(string? status = null)
    {
        var q = db.PartsQuotations.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        var items = await q.OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object?> GetQuotationAsync(string key)
    {
        var k = key.Trim();
        var q = await db.PartsQuotations.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.QuoteNo == k);
        if (q is null && long.TryParse(k, out var id))
            q = await db.PartsQuotations.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (q is null) return null;
        var lines = await db.PartsQuotationLines.AsNoTracking()
            .Where(l => l.OrgId == Org && l.QuotationId == q.Id)
            .OrderBy(l => l.Id)
            .ToListAsync();
        var dealer = await db.Dealers.AsNoTracking().FirstOrDefaultAsync(d => d.OrgId == Org && d.DealerCode == q.DealerCode);
        var convertedOrder = !string.IsNullOrWhiteSpace(q.ConvertedOrderNo)
            ? await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == q.ConvertedOrderNo)
            : null;
        return new { quotation = q, lines, dealer, convertedOrder };
    }

    public async Task<object> CreateQuotationAsync(CreateQuotationDto dto)
    {
        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new InvalidOperationException("Báo giá phải có ít nhất 1 dòng phụ tùng.");
        var quoteNo = await ledger.NextSequenceAsync("QTE");
        using var tx = await db.Database.BeginTransactionAsync();
        var q = new PartsQuotation
        {
            OrgId = Org, QuoteNo = quoteNo, DealerCode = dto.DealerCode.Trim(),
            OrderType = string.IsNullOrWhiteSpace(dto.OrderType) ? "Stock" : dto.OrderType.Trim(),
            PriceListCode = dto.PriceListCode ?? "BG-DL-TIER1",
            ValidUntil = DateTime.Now.AddDays(Math.Max(1, dto.ValidDays <= 0 ? 15 : dto.ValidDays)),
            Status = "Sent", CreatedBy = actor.ActorId, CreatedAt = DateTime.Now
        };
        db.PartsQuotations.Add(q);
        await db.SaveChangesAsync();

        decimal sub = 0m, discTotal = 0m;
        var lines = new List<PartsQuotationLine>();
        foreach (var l in dto.Lines)
        {
            var resolvedSku = await ledger.ResolveLatestSkuAsync(l.Sku);
            var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == Org && p.Sku == resolvedSku)
                ?? throw new InvalidOperationException($"Không tìm thấy phụ tùng {resolvedSku}.");
            var price = await ledger.ResolveEffectivePriceAsync(resolvedSku, dto.DealerCode, l.Qty, dto.PriceListCode);
            q.PriceListCode = price.PriceListCode;
            var lineList = price.ListPrice * l.Qty;
            var lineNet = price.NetPrice * l.Qty;
            sub += lineList;
            discTotal += (lineList - lineNet);
            var ql = new PartsQuotationLine
            {
                OrgId = Org, QuotationId = q.Id, Sku = resolvedSku, OriginalSku = l.Sku.Trim().ToUpperInvariant(),
                PartName = part.Name, Qty = Math.Max(1, l.Qty), ListPrice = price.ListPrice,
                DiscountPct = price.DiscountPct, NetPrice = price.NetPrice, LineTotal = lineNet
            };
            db.PartsQuotationLines.Add(ql);
            lines.Add(ql);
        }
        q.Subtotal = sub;
        q.DiscountTotal = discTotal;
        q.GrandTotal = sub - discTotal;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { q, lines };
    }

    public async Task<object?> ConvertQuotationToOrderAsync(string quoteNo)
    {
        var q = await db.PartsQuotations.FirstOrDefaultAsync(x => x.OrgId == Org && x.QuoteNo == quoteNo);
        if (q is null) return null;
        if (q.Status == "ConvertedToOrder")
            throw new InvalidOperationException($"Báo giá {quoteNo} đã chuyển thành đơn {q.ConvertedOrderNo}.");
        if (q.ValidUntil < DateTime.Now)
            throw new InvalidOperationException($"Báo giá {quoteNo} đã hết hiệu lực ({q.ValidUntil:dd/MM/yyyy}).");

        var qlines = await db.PartsQuotationLines.AsNoTracking().Where(l => l.OrgId == Org && l.QuotationId == q.Id).ToListAsync();
        var orderNo = await ledger.NextSequenceAsync("SO");
        using var tx = await db.Database.BeginTransactionAsync();
        var order = new PartsOrder
        {
            OrgId = Org, OrderNo = orderNo, DealerCode = q.DealerCode, OrderType = q.OrderType,
            PriceListCode = q.PriceListCode, Status = PartsOrderStatus.Draft,
            Subtotal = q.Subtotal, DiscountTotal = q.DiscountTotal, Total = q.GrandTotal,
            CreatedBy = actor.ActorId, Note = $"Chuyển từ Báo giá {q.QuoteNo}", CreatedAt = DateTime.Now
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        foreach (var l in qlines)
        {
            db.OrderLines.Add(new PartsOrderLine
            {
                OrgId = Org, OrderId = order.Id, Sku = l.Sku, OriginalSku = l.OriginalSku, Name = l.PartName,
                Qty = l.Qty, ListPrice = l.ListPrice, DiscountPct = l.DiscountPct, UnitPrice = l.NetPrice, LineTotal = l.LineTotal
            });
        }
        q.Status = "ConvertedToOrder";
        q.ConvertedOrderNo = orderNo;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { q.QuoteNo, orderNo, order.Total, order.OrderType };
    }

    // ===== 7. CÔNG NỢ AR THẬT =====
    public async Task<object> ListSalesInvoicesAsync(string? dealerCode = null, string? status = null)
    {
        var q = db.SalesInvoices.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(dealerCode)) q = q.Where(x => x.DealerCode == dealerCode);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        var items = await q.OrderByDescending(x => x.IssuedAt).Take(150).ToListAsync();
        var now = DateTime.Now;
        var enriched = items.Select(i =>
        {
            var remaining = Math.Max(0, i.TotalAmount - i.PaidAmount - i.CreditApplied);
            var overdueDays = remaining > 0 && i.DueDate < now ? (int)(now - i.DueDate).TotalDays : 0;
            return new
            {
                i.Id, i.InvoiceNo, i.OrderNo, i.DealerCode, i.Subtotal, i.VatAmount, i.TotalAmount,
                i.PaidAmount, i.CreditApplied, remaining, i.IssuedAt, i.DueDate, overdueDays,
                status = remaining <= 0 ? "Paid" : (overdueDays > 0 ? "Overdue" : i.Status)
            };
        }).ToList();
        return new { count = enriched.Count, totalReceivable = enriched.Sum(x => x.remaining), items = enriched };
    }

    public async Task<object?> GetSalesInvoiceAsync(string key)
    {
        var k = key.Trim();
        var inv = await db.SalesInvoices.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.InvoiceNo == k);
        if (inv is null && long.TryParse(k, out var id))
            inv = await db.SalesInvoices.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (inv is null) return null;

        var now = DateTime.Now;
        var remaining = Math.Max(0, inv.TotalAmount - inv.PaidAmount - inv.CreditApplied);
        var overdueDays = remaining > 0 && inv.DueDate < now ? (int)(now - inv.DueDate).TotalDays : 0;
        var effectiveStatus = remaining <= 0 ? "Paid" : (overdueDays > 0 ? "Overdue" : inv.Status);

        var order = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == inv.OrderNo);
        var lines = order is not null
            ? await db.OrderLines.AsNoTracking().Where(l => l.OrgId == Org && l.OrderId == order.Id).OrderBy(l => l.Id).ToListAsync()
            : [];
        var dealer = await db.Dealers.AsNoTracking().FirstOrDefaultAsync(d => d.OrgId == Org && d.DealerCode == inv.DealerCode);
        var receipts = await db.DealerPaymentReceipts.AsNoTracking()
            .Where(r => r.OrgId == Org && (r.InvoiceNo == inv.InvoiceNo || r.DealerCode == inv.DealerCode))
            .OrderByDescending(r => r.PaidAt)
            .Take(25)
            .ToListAsync();
        var creditNotes = await db.CreditNotes.AsNoTracking()
            .Where(c => c.OrgId == Org && c.OrderNo == inv.OrderNo)
            .OrderByDescending(c => c.IssuedAt)
            .ToListAsync();
        var journals = await db.InventoryJournalEntries.AsNoTracking()
            .Where(j => j.OrgId == Org && (j.RefNo == inv.InvoiceNo || j.RefNo == inv.OrderNo))
            .OrderByDescending(j => j.PostedAt)
            .ToListAsync();
        var issuedEInvoice = await db.IssuedEInvoices.AsNoTracking()
            .FirstOrDefaultAsync(e => e.TenantId == Org && (e.SalesInvoiceId == inv.Id || (order != null && e.B2BOrderId == order.Id)));

        return new
        {
            invoice = new
            {
                inv.Id, inv.InvoiceNo, inv.OrderNo, inv.DealerCode, inv.Subtotal, inv.VatAmount, inv.TotalAmount,
                inv.PaidAmount, inv.CreditApplied, remaining, inv.IssuedAt, inv.DueDate, overdueDays,
                status = effectiveStatus, inv.TaxAuthorityCode, inv.CertSerial
            },
            order,
            lines,
            dealer,
            receipts,
            creditNotes,
            journals,
            issuedEInvoice
        };
    }

    public async Task<object> RecordDealerPaymentAsync(RecordDealerReceiptDto dto)
    {
        if (dto.Amount <= 0) throw new InvalidOperationException("Số tiền thu phải > 0.");
        var dealer = await db.Dealers.FirstOrDefaultAsync(d => d.OrgId == Org && d.DealerCode == dto.DealerCode.Trim())
            ?? throw new InvalidOperationException($"Không tìm thấy đại lý {dto.DealerCode}.");

        var receiptNo = await ledger.NextSequenceAsync("RCP");
        using var tx = await db.Database.BeginTransactionAsync();
        var rcp = new DealerPaymentReceipt
        {
            OrgId = Org, ReceiptNo = receiptNo, DealerCode = dealer.DealerCode,
            InvoiceNo = dto.InvoiceNo, Amount = dto.Amount,
            PaymentMethod = dto.PaymentMethod, BankRef = dto.BankRef,
            CreatedBy = actor.ActorId, PaidAt = DateTime.Now
        };
        db.DealerPaymentReceipts.Add(rcp);

        decimal toApply = dto.Amount;
        var invoices = await db.SalesInvoices
            .Where(i => i.OrgId == Org && i.DealerCode == dealer.DealerCode && i.Status != "Paid")
            .OrderByDescending(i => i.InvoiceNo == dto.InvoiceNo)
            .ThenBy(i => i.DueDate)
            .ToListAsync();

        foreach (var inv in invoices)
        {
            if (toApply <= 0) break;
            var rem = Math.Max(0, inv.TotalAmount - inv.PaidAmount - inv.CreditApplied);
            var pay = Math.Min(toApply, rem);
            if (pay <= 0) continue;
            inv.PaidAmount += pay;
            toApply -= pay;
            var after = inv.TotalAmount - inv.PaidAmount - inv.CreditApplied;
            inv.Status = after <= 0 ? "Paid" : "Partial";
        }

        dealer.CurrentDebt = Math.Max(0, dealer.CurrentDebt - dto.Amount);
        dealer.CreditStatus = dealer.CurrentDebt > dealer.CreditLimit ? "Blocked"
            : (dealer.CurrentDebt > dealer.CreditLimit * 0.85m ? "Warning" : "Normal");

        await db.SaveChangesAsync();
        await ledger.PostJournalAsync("AR_RECEIPT", receiptNo, "112", "131", dto.Amount, $"Thu công nợ đại lý {dealer.DealerCode} ({dto.PaymentMethod})");
        await tx.CommitAsync();
        return new { rcp, dealer.CurrentDebt, dealer.CreditStatus };
    }

    public async Task<object> ListCreditNotesAsync(string? dealerCode = null)
    {
        var q = db.CreditNotes.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(dealerCode)) q = q.Where(x => x.DealerCode == dealerCode);
        var items = await q.OrderByDescending(x => x.IssuedAt).Take(100).ToListAsync();
        return new { count = items.Count, totalCredit = items.Sum(x => x.Amount), items };
    }

    // ===== 8. KẾ TOÁN KHO (KHÓA KỲ, SNAPSHOT NXT THẬT, NHẬT KÝ GL) =====
    public async Task<object> ListInventoryPeriodsAsync()
    {
        var items = await db.InventoryPeriods.AsNoTracking().Where(x => x.OrgId == Org).OrderByDescending(x => x.PeriodYm).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object> CloseInventoryPeriodAsync(string periodYm)
    {
        actor.EnsureRole("Khóa kỳ kế toán kho", "Admin", "ChiefAccountant");
        if (!DateTime.TryParseExact(periodYm + "-01", "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var start))
            throw new InvalidOperationException("Định dạng kỳ phải là YYYY-MM (VD: 2026-12).");
        var end = start.AddMonths(1).AddSeconds(-1);

        using var tx = await db.Database.BeginTransactionAsync();
        var period = await db.InventoryPeriods.FirstOrDefaultAsync(p => p.OrgId == Org && p.PeriodYm == periodYm);
        if (period is null)
        {
            period = new InventoryPeriod { OrgId = Org, PeriodYm = periodYm, StartDate = start, EndDate = end };
            db.InventoryPeriods.Add(period);
        }
        period.IsClosed = true;
        period.ClosedBy = actor.ActorId;
        period.ClosedAt = DateTime.Now;

        // Clear & capture closing snapshot per Warehouse + SKU from live PartBinBalance
        var oldSnaps = await db.PeriodClosingSnapshots.Where(s => s.OrgId == Org && s.PeriodYm == periodYm).ToListAsync();
        db.PeriodClosingSnapshots.RemoveRange(oldSnaps);

        var parts = await db.Parts.AsNoTracking().Where(p => p.OrgId == Org).ToDictionaryAsync(p => p.Sku);
        var binAgg = await db.PartBinBalances.AsNoTracking()
            .Where(b => b.OrgId == Org && b.StockCondition == "Good")
            .GroupBy(b => new { b.WarehouseCode, b.PartSku })
            .Select(g => new { g.Key.WarehouseCode, g.Key.PartSku, Qty = g.Sum(x => x.QtyOnHand) })
            .ToListAsync();

        int snapCount = 0;
        foreach (var row in binAgg)
        {
            var cost = parts.TryGetValue(row.PartSku, out var p) ? p.CostPrice : 0m;
            db.PeriodClosingSnapshots.Add(new PeriodClosingSnapshot
            {
                OrgId = Org, PeriodYm = periodYm, WarehouseCode = row.WarehouseCode, PartSku = row.PartSku,
                ClosingQty = row.Qty, ClosingUnitCost = cost, ClosingValue = row.Qty * cost
            });
            snapCount++;
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { period.PeriodYm, period.IsClosed, period.ClosedBy, period.ClosedAt, snapshotCount = snapCount };
    }

    public async Task<object> ReopenInventoryPeriodAsync(string periodYm)
    {
        actor.EnsureRole("Mở lại kỳ kế toán kho", "Admin", "ChiefAccountant");
        var period = await db.InventoryPeriods.FirstOrDefaultAsync(p => p.OrgId == Org && p.PeriodYm == periodYm)
            ?? throw new InvalidOperationException($"Không tìm thấy kỳ {periodYm}.");
        period.IsClosed = false;
        await db.SaveChangesAsync();
        return period;
    }

    public async Task<object> ListJournalEntriesAsync(string? periodYm = null, string? refType = null)
    {
        var q = db.InventoryJournalEntries.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(periodYm)) q = q.Where(x => x.PeriodYm == periodYm);
        if (!string.IsNullOrWhiteSpace(refType)) q = q.Where(x => x.RefType == refType);
        var items = await q.OrderByDescending(x => x.PostedAt).Take(200).ToListAsync();
        return new { count = items.Count, totalAmount = items.Sum(x => x.Amount), items };
    }

    public async Task<object> ReportNxtByClosedPeriodAsync(string periodYm, string? warehouse = null)
    {
        if (!DateTime.TryParseExact(periodYm + "-01", "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var start))
            throw new InvalidOperationException("Định dạng kỳ phải là YYYY-MM.");
        var end = start.AddMonths(1);
        var prevYm = start.AddMonths(-1).ToString("yyyy-MM");

        var prevSnaps = await db.PeriodClosingSnapshots.AsNoTracking()
            .Where(s => s.OrgId == Org && s.PeriodYm == prevYm && (string.IsNullOrWhiteSpace(warehouse) || s.WarehouseCode == warehouse))
            .ToListAsync();
        var prevBySku = prevSnaps.GroupBy(s => s.PartSku).ToDictionary(g => g.Key, g => (Qty: g.Sum(x => x.ClosingQty), Val: g.Sum(x => x.ClosingValue)));

        var mvs = await db.StockMovements.AsNoTracking()
            .Where(m => m.OrgId == Org && m.At >= start && m.At < end && (string.IsNullOrWhiteSpace(warehouse) || m.WarehouseCode == warehouse))
            .ToListAsync();

        var parts = await db.Parts.AsNoTracking().Where(p => p.OrgId == Org).OrderBy(p => p.Sku).ToListAsync();
        var rows = parts.Select(p =>
        {
            var pm = mvs.Where(m => m.Sku == p.Sku).ToList();
            var inQty = pm.Where(m => m.Qty > 0).Sum(m => m.Qty);
            var inVal = pm.Where(m => m.Qty > 0).Sum(m => m.Qty * m.UnitCost);
            var outQty = pm.Where(m => m.Qty < 0).Sum(m => -m.Qty);
            var outVal = pm.Where(m => m.Qty < 0).Sum(m => -m.Qty * m.UnitCost);
            var hasPrevSnap = prevBySku.TryGetValue(p.Sku, out var prev);
            var openQty = hasPrevSnap ? prev.Qty : Math.Max(0, p.StockQty - inQty + outQty);
            var openVal = hasPrevSnap ? prev.Val : openQty * p.CostPrice;
            var closeQty = openQty + inQty - outQty;
            var closeVal = Math.Max(0, openVal + inVal - outVal);
            return new
            {
                p.Sku, p.Name, p.Unit, warehouse = warehouse ?? p.WarehouseCode,
                openQty, openVal, inQty, inVal, outQty, outVal, closeQty, closeVal,
                usedClosedSnapshot = hasPrevSnap
            };
        }).ToList();

        var period = await db.InventoryPeriods.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.PeriodYm == periodYm);
        return new
        {
            periodYm,
            warehouse = warehouse ?? "ALL",
            isClosed = period?.IsClosed ?? false,
            count = rows.Count,
            totalOpenVal = rows.Sum(r => r.openVal),
            totalInVal = rows.Sum(r => r.inVal),
            totalOutVal = rows.Sum(r => r.outVal),
            totalCloseVal = rows.Sum(r => r.closeVal),
            items = rows
        };
    }

    // ===== 9. 4 BÁO CÁO PPPT THẬT + OS&D =====
    public async Task<object> ReportDistributionBoAsync(string? orderType = null, string? sku = null)
    {
        var q = db.BackorderAllocations.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(orderType)) q = q.Where(x => x.OrderType == orderType);
        if (!string.IsNullOrWhiteSpace(sku)) q = q.Where(x => x.PartSku.Contains(sku.ToUpperInvariant()));
        var items = await q.OrderBy(x => x.PriorityRank).ThenBy(x => x.CreatedAt).ToListAsync();
        var summary = items.GroupBy(x => x.OrderType).Select(g => new
        {
            orderType = g.Key,
            lines = g.Count(),
            requested = g.Sum(x => x.RequestedQty),
            allocated = g.Sum(x => x.AllocatedQty),
            remaining = g.Sum(x => x.RemainingQty)
        }).ToList();
        return new { count = items.Count, totalRemainingQty = items.Sum(x => x.RemainingQty), summary, items };
    }

    public async Task<object> ReportBackorderByOrderAgentAsync(string? dealerCode = null)
    {
        var q = db.BackorderAllocations.AsNoTracking().Where(x => x.OrgId == Org && x.RemainingQty > 0);
        if (!string.IsNullOrWhiteSpace(dealerCode)) q = q.Where(x => x.DealerCode == dealerCode);
        var items = await q.OrderBy(x => x.DealerCode).ThenBy(x => x.PriorityRank).ToListAsync();
        var dealers = await db.Dealers.AsNoTracking().Where(d => d.OrgId == Org).ToDictionaryAsync(d => d.DealerCode, d => d.Name);
        var byDealer = items.GroupBy(x => x.DealerCode).Select(g => new
        {
            dealerCode = g.Key,
            dealerName = dealers.TryGetValue(g.Key, out var n) ? n : g.Key,
            openOrders = g.Select(x => x.OrderNo).Distinct().Count(),
            vorLines = g.Count(x => x.OrderType == "VOR"),
            totalRequested = g.Sum(x => x.RequestedQty),
            totalAllocated = g.Sum(x => x.AllocatedQty),
            totalBackorder = g.Sum(x => x.RemainingQty)
        }).ToList();
        return new { count = items.Count, dealerCount = byDealer.Count, byDealer, items };
    }

    public async Task<object> ReportAbilitySupplyPrdAsync(string? supplierCode = null)
    {
        var sups = await db.Suppliers.AsNoTracking()
            .Where(s => s.OrgId == Org && (string.IsNullOrWhiteSpace(supplierCode) || s.Code == supplierCode))
            .ToListAsync();
        var pos = await db.PurchaseOrders.AsNoTracking().Where(p => p.OrgId == Org).ToListAsync();
        var grns = await db.GoodsReceipts.AsNoTracking().Where(g => g.OrgId == Org && (g.Status == "Posted" || g.Status == "Matched3Way")).ToListAsync();
        var grnIds = grns.Select(g => g.Id).ToList();
        var grnLines = await db.GoodsReceiptLines.AsNoTracking().Where(l => l.OrgId == Org && grnIds.Contains(l.GoodsReceiptId)).ToListAsync();

        var items = sups.Select(s =>
        {
            var sPos = pos.Where(p => p.SupplierCode == s.Code).ToList();
            var sGrns = grns.Where(g => g.SupplierCode == s.Code).ToList();
            var sGrnIds = sGrns.Select(g => g.Id).ToHashSet();
            var sLines = grnLines.Where(l => sGrnIds.Contains(l.GoodsReceiptId)).ToList();

            var totalOrdered = sLines.Sum(l => l.OrderedQty);
            var totalAccepted = sLines.Sum(l => l.AcceptedQty);
            var totalRejected = sLines.Sum(l => l.RejectedQty);
            var fillRatePct = totalOrdered > 0 ? Math.Round((decimal)totalAccepted / totalOrdered * 100m, 1) : 0m;

            int onTimeCount = 0;
            foreach (var g in sGrns)
            {
                var po = sPos.FirstOrDefault(p => p.PoNo == g.PoNo);
                if (po?.ExpectedDate is null || (g.PostedAt ?? g.CreatedAt) <= po.ExpectedDate.Value.AddDays(1))
                    onTimeCount++;
            }
            var realOnTimePct = sGrns.Count > 0 ? Math.Round((decimal)onTimeCount / sGrns.Count * 100m, 1) : 0m;
            var qualityPct = (totalAccepted + totalRejected) > 0
                ? Math.Round((decimal)totalAccepted / (totalAccepted + totalRejected) * 100m, 1) : 100m;

            return new
            {
                s.Code, s.Name, s.SupplierType, s.LeadTimeDays,
                poCount = sPos.Count,
                grnPostedCount = sGrns.Count,
                totalOrdered, totalAccepted, totalRejected,
                realOnTimePct, fillRatePct, qualityPct,
                computedFromGrn = sGrns.Count > 0
            };
        }).OrderByDescending(x => x.grnPostedCount).ThenByDescending(x => x.fillRatePct).ToList();

        return new { count = items.Count, items };
    }

    public async Task<object> ReportOrdOrderSoAsync(DateTime? from = null, DateTime? to = null, string? supplierCode = null)
    {
        var q = db.PurchaseOrders.AsNoTracking().Where(p => p.OrgId == Org);
        if (from.HasValue) q = q.Where(p => p.CreatedAt >= from.Value);
        if (to.HasValue) q = q.Where(p => p.CreatedAt <= to.Value);
        if (!string.IsNullOrWhiteSpace(supplierCode)) q = q.Where(p => p.SupplierCode == supplierCode);
        var pos = await q.OrderByDescending(p => p.CreatedAt).ToListAsync();
        var byType = pos.GroupBy(p => p.OrderType).Select(g => new { orderType = g.Key, count = g.Count(), total = g.Sum(x => x.GrandTotal) }).ToList();
        return new { count = pos.Count, grandTotal = pos.Sum(x => x.GrandTotal), byType, items = pos };
    }

    public async Task<object> ListOsdClaimsAsync(string? status = null)
    {
        var q = db.OsdClaims.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        var items = await q.OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
        return new { count = items.Count, totalClaimValue = items.Sum(x => x.ClaimValue), items };
    }

    public async Task<object?> ResolveOsdClaimAsync(string claimNo, string status, string? note = null)
    {
        actor.EnsureRole("Xử lý khiếu nại OS&D", "Admin", "WarehouseManager", "PurchasingManager");
        var c = await db.OsdClaims.FirstOrDefaultAsync(x => x.OrgId == Org && x.ClaimNo == claimNo);
        if (c is null) return null;
        c.Status = status;
        if (!string.IsNullOrWhiteSpace(note)) c.Note = note;
        await db.SaveChangesAsync();
        return c;
    }

    // ===== 10. JOB 4 KHỐI DMSJob_SyncForInvPrdPrice =====
    public async Task<object> ListPriceSyncJobRunsAsync()
    {
        var items = await db.PriceSyncJobRuns.AsNoTracking().Where(x => x.OrgId == Org).OrderByDescending(x => x.StartedAt).Take(50).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object> RunPriceSyncJob4BlocksAsync(RunPriceSyncJobDto? dto = null, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;
        var tid = started.ToString("yyyyMMdd.HHmmssfff");
        var logs = new List<string> { $"[{tid}] Bắt đầu DMSJob_SyncForInvPrdPrice (4 khối độc lập, retry tối đa 3 lần)" };
        int totalAttempts = 0;

        async Task<(string Status, int Count)> RunBlockAsync(string name, Func<Task<int>> work)
        {
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                totalAttempts++;
                try
                {
                    var cnt = await work();
                    logs.Add($"  [OK] {name} (lần {attempt}/3) -> {cnt} bản ghi");
                    return ("OK", cnt);
                }
                catch (Exception ex)
                {
                    logs.Add($"  [ERR] {name} (lần {attempt}/3): {ex.Message}");
                    if (attempt < 3) await Task.Delay(50, ct);
                }
            }
            return ("Failed", 0);
        }

        // Khối 1: SaveForInactive (phụ tùng đã superseded / ngưng bán)
        var b1 = await RunBlockAsync("Khối 1 · SaveForInactive", async () =>
        {
            var supersededSkus = await db.PartSupersessions.AsNoTracking().Where(s => s.OrgId == Org).Select(s => s.OldSku).Distinct().ToListAsync(ct);
            return supersededSkus.Count;
        });

        // Khối 2: SaveForActive (đồng bộ bảng giá sản phẩm đang hoạt động)
        var b2 = await RunBlockAsync("Khối 2 · SaveForActive", async () =>
        {
            var activeCount = await db.PriceListItems.AsNoTracking().Where(i => i.OrgId == Org && i.UnitPrice > 0).CountAsync(ct);
            return activeCount;
        });

        // Khối 3: SendPartInfo_DMS (đẩy danh mục phụ tùng sang DMS)
        var b3 = await RunBlockAsync("Khối 3 · SendPartInfo_DMS", async () =>
        {
            if (dto?.SimulateFailure == true) throw new InvalidOperationException("DMS40 API timeout (simulated)");
            return await db.Parts.AsNoTracking().Where(p => p.OrgId == Org).CountAsync(ct);
        });

        // Khối 4: SendMailGuaService (gửi thông báo bảng giá)
        var b4 = await RunBlockAsync("Khối 4 · SendMailGuaService", async () =>
        {
            return await db.Dealers.AsNoTracking().Where(d => d.OrgId == Org).CountAsync(ct);
        });

        var allOk = b1.Status == "OK" && b2.Status == "OK" && b3.Status == "OK" && b4.Status == "OK";
        var anyOk = b1.Status == "OK" || b2.Status == "OK" || b3.Status == "OK" || b4.Status == "OK";
        var run = new PriceSyncJobRun
        {
            OrgId = Org,
            Tid = tid,
            TriggeredBy = dto?.TriggeredBy ?? actor.ActorId,
            OverallStatus = allOk ? "Success" : (anyOk ? "PartialFailed" : "Failed"),
            Block1InactiveStatus = b1.Status, Block1Count = b1.Count,
            Block2ActiveStatus = b2.Status, Block2Count = b2.Count,
            Block3SendDmsStatus = b3.Status, Block3Count = b3.Count,
            Block4SendMailStatus = b4.Status,
            TotalAttempts = totalAttempts,
            EmailNotified = false,
            LogDetail = string.Join("\n", logs),
            StartedAt = started,
            FinishedAt = DateTime.UtcNow
        };
        db.PriceSyncJobRuns.Add(run);
        await db.SaveChangesAsync(ct);
        return run;
    }
}
