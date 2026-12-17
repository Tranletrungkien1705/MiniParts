using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;

namespace MiniParts.Services;

// =====================================================================
// P2 ENTERPRISE DTOs & RESULT RECORDS
// =====================================================================

public sealed record CreateImportShipmentLineDto(
    long PartId,
    int ExpectedQty,
    decimal UnitFobPrice,
    string? BoxOrPalletNo = null);

public sealed record CreateImportShipmentDto(
    long SupplierId,
    long? PurchaseOrderId,
    string ContainerNo,
    string BillOfLadingNo,
    string VesselOrFlight,
    DateTime? EtaDate,
    decimal FreightCost,
    decimal InsuranceCost,
    decimal ImportDutyCost,
    decimal PortHandlingCost,
    string? PackingListJson,
    string? Notes,
    IReadOnlyList<CreateImportShipmentLineDto> Lines);

public sealed record UpdateShipmentLineReceivedDto(long LineId, int ReceivedQty);

public sealed record UpdateImportShipmentStatusDto(
    string Status,
    DateTime? ReceivedDate = null,
    string? Notes = null,
    IReadOnlyList<UpdateShipmentLineReceivedDto>? LineReceipts = null);

public sealed record ImportShipmentDetailDto(
    ImportShipment Shipment,
    IReadOnlyList<ImportShipmentLine> Lines);

public sealed record LandedCostAllocationResultDto(
    ImportShipment Shipment,
    IReadOnlyList<ImportShipmentLine> Lines,
    decimal TotalOverheadAllocated,
    int PartsCostUpdatedCount);

public sealed record PutawaySuggestionDto(
    long BinId,
    string WarehouseCode,
    string BinCode,
    string ZoneCode,
    string BinType,
    int OccupancyPct,
    int ExistingQtyOfPart,
    DateTime? EarliestExpiryDate,
    string Reason,
    int Score);

public sealed record CreateWavePickLineDto(
    string SourceDocType,
    string SourceDocCode,
    long PartId,
    int RequiredQty,
    string? PreferredLotNumber = null);

public sealed record CreateWavePickDto(
    long WarehouseId,
    string AssignedPicker,
    IReadOnlyList<CreateWavePickLineDto> Lines);

public sealed record WavePickDetailDto(
    WavePickBatch Batch,
    IReadOnlyList<WavePickLine> Lines);

public sealed record ScanPickLineDto(string Barcode, int Qty);

public sealed record ConfirmPodDto(string SignedBy, string? Notes = null);

public sealed record CreatePartKitBomDto(
    long KitPartId,
    long ComponentPartId,
    int ComponentQty,
    string? Notes = null);

public sealed record KitBundleRequestDto(long KitPartId, long WarehouseId, int Qty);

public sealed record KitBundleResultDto(
    string Operation,
    string RefNo,
    long KitPartId,
    string KitPartCode,
    string WarehouseCode,
    int Qty,
    decimal KitUnitCost,
    int ComponentsProcessed);

public sealed record CreateQualityClaimDto(
    long PartId,
    string LotNumber,
    long? DealerId,
    string? RepairOrderCode,
    string DefectCategory,
    int QtyAffected,
    decimal ClaimAmount,
    string? EvidenceNotes = null);

public sealed record TransitionQualityClaimDto(
    string NextStatus,
    string? ResolutionNotes = null);

public sealed record CreateRecallCampaignDto(
    string Title,
    long PartId,
    string AffectedLotPattern,
    string Severity,
    long? QuarantineWarehouseId = null,
    string? Notes = null);

public sealed record RecallQuarantineResultDto(
    PartRecallCampaign Campaign,
    int LotsQuarantined,
    int TotalQtyQuarantined,
    string TargetWarehouseCode);

public sealed record ExpiryCheckResultDto(
    long PartId,
    string PartCode,
    string LotNumber,
    bool IsBlocked,
    string Status,
    DateTime? ExpiryDate,
    bool HasActiveRecall,
    string? RecallCode,
    string Message);

public sealed record P2UpsertFitmentDto(
    long? Id,
    string PartSku,
    long VehicleModelId,
    string? ModelLabel,
    string? PositionNote,
    int QtyPerVehicle = 1);

public sealed record VinOemPartHitDto(
    long PartId,
    string Sku,
    string? OemCode,
    string Name,
    string Category,
    decimal Price,
    int StockQty,
    string? SupersededBySku,
    string MatchSource,
    IReadOnlyList<string> FitmentModels);

public sealed record VinOemSearchResultDto(
    string Query,
    IReadOnlyList<VehicleModel> MatchedVehicles,
    IReadOnlyList<VinOemPartHitDto> MatchedParts,
    IReadOnlyList<PartSupersession> Supersessions);

public sealed record CreateIssuedEInvoiceLineDto(
    string PartSku,
    string PartName,
    string Unit,
    int Qty,
    decimal UnitPrice,
    int VatRate = 8);

public sealed record CreateIssuedEInvoiceDto(
    long? SalesInvoiceId,
    long? B2BOrderId,
    string BuyerName,
    string BuyerTaxCode,
    string BuyerAddress,
    decimal Subtotal,
    decimal VatAmount,
    string? FormNo = null,
    string? InvoiceSeries = null,
    bool AutoSign = true,
    IReadOnlyList<CreateIssuedEInvoiceLineDto>? Lines = null);

// =====================================================================
// SERVICE INTERFACE
// =====================================================================

public interface IP2EnterpriseService
{
    // 1. ImportShipment & Landed Cost
    Task<IReadOnlyList<ImportShipmentDetailDto>> ListImportShipmentsAsync(string? status = null, CancellationToken ct = default);
    Task<ImportShipmentDetailDto?> GetImportShipmentAsync(long shipmentId, CancellationToken ct = default);
    Task<object?> GetImportShipmentDetailByKeyAsync(string key, CancellationToken ct = default);
    Task<ImportShipmentDetailDto> CreateImportShipmentAsync(CreateImportShipmentDto dto, CancellationToken ct = default);
    Task<ImportShipmentDetailDto> UpdateImportShipmentStatusAsync(long shipmentId, UpdateImportShipmentStatusDto dto, CancellationToken ct = default);
    Task<LandedCostAllocationResultDto> AllocateLandedCostAsync(long shipmentId, CancellationToken ct = default);

    // 2. Smart Warehouse (Putaway, Wave Pick FEFO, Scan, POD)
    Task<IReadOnlyList<PutawaySuggestionDto>> SuggestPutawayBinsAsync(long warehouseId, long partId, int qty, CancellationToken ct = default);
    Task<IReadOnlyList<WavePickDetailDto>> ListWavePicksAsync(string? status = null, long? warehouseId = null, CancellationToken ct = default);
    Task<WavePickDetailDto?> GetWavePickAsync(long waveId, CancellationToken ct = default);
    Task<WavePickDetailDto> CreateWavePickAsync(long warehouseId, string assignedPicker, IReadOnlyList<CreateWavePickLineDto> lines, CancellationToken ct = default);
    Task<WavePickDetailDto> ScanPickLineAsync(long waveLineId, string barcode, int qty, CancellationToken ct = default);
    Task<WavePickBatch> ConfirmPodAsync(long waveId, string signedBy, string? notes = null, CancellationToken ct = default);

    // 3. Kit / BOM
    Task<IReadOnlyList<PartKitBom>> ListPartKitBomsAsync(long? kitPartId = null, CancellationToken ct = default);
    Task<PartKitBom> CreatePartKitBomAsync(CreatePartKitBomDto dto, CancellationToken ct = default);
    Task<bool> DeletePartKitBomAsync(long id, CancellationToken ct = default);
    Task<KitBundleResultDto> BundleKitAsync(long kitPartId, long warehouseId, int qty, CancellationToken ct = default);
    Task<KitBundleResultDto> UnbundleKitAsync(long kitPartId, long warehouseId, int qty, CancellationToken ct = default);

    // 4. Quality Claim & Recall Campaign & Expiry Guard
    Task<IReadOnlyList<PartQualityClaim>> ListQualityClaimsAsync(string? status = null, CancellationToken ct = default);
    Task<PartQualityClaim> CreateQualityClaimAsync(CreateQualityClaimDto dto, CancellationToken ct = default);
    Task<PartQualityClaim> TransitionQualityClaimAsync(long claimId, TransitionQualityClaimDto dto, CancellationToken ct = default);
    Task<bool> DeleteQualityClaimAsync(long claimId, CancellationToken ct = default);
    Task<IReadOnlyList<PartRecallCampaign>> ListRecallCampaignsAsync(string? status = null, CancellationToken ct = default);
    Task<object?> GetRecallCampaignDetailAsync(string key, CancellationToken ct = default);
    Task<PartRecallCampaign> CreateRecallCampaignAsync(CreateRecallCampaignDto dto, CancellationToken ct = default);
    Task<RecallQuarantineResultDto> QuarantineAffectedStockAsync(long recallId, CancellationToken ct = default);
    Task<ExpiryCheckResultDto> CheckExpiryBlockedAsync(long partId, string lotNumber, CancellationToken ct = default);

    // 5. Fitment CRUD & VIN/OEM/Aftermarket Search
    Task<IReadOnlyList<PartFitment>> ListFitmentsAsync(string? partSku = null, long? vehicleModelId = null, CancellationToken ct = default);
    Task<PartFitment> UpsertFitmentAsync(P2UpsertFitmentDto dto, CancellationToken ct = default);
    Task<bool> DeleteFitmentAsync(long id, CancellationToken ct = default);
    Task<VinOemSearchResultDto> SearchByVinOrOemAsync(string query, CancellationToken ct = default);

    // 6. Issued TT78 E-Invoice (DB-persisted)
    Task<IReadOnlyList<IssuedEInvoice>> ListIssuedEInvoicesAsync(string? status = null, CancellationToken ct = default);
    Task<object?> GetIssuedEInvoiceDetailAsync(string key, CancellationToken ct = default);
    Task<IssuedEInvoice> IssueEInvoiceAsync(CreateIssuedEInvoiceDto dto, CancellationToken ct = default);
    Task<IssuedEInvoice> CancelIssuedEInvoiceAsync(long id, string? reason = null, CancellationToken ct = default);
}

// =====================================================================
// SERVICE IMPLEMENTATION
// =====================================================================

public sealed class P2EnterpriseService(
    AppDbContext db,
    ITenantContext tenant,
    IActorContext actor,
    IInventoryLedgerService ledger) : IP2EnterpriseService
{
    private static readonly HashSet<string> ValidShipmentStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Planned", "InTransit", "Arrived", "CustomsCleared", "Received"
    };

    private static readonly HashSet<string> ValidDefectCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "Lỗi sản xuất", "Hư hỏng vận chuyển", "Sai thông số", "Lỗi bao bì"
    };

    private static readonly HashSet<string> ValidSeverities = new(StringComparer.OrdinalIgnoreCase)
    {
        "Cao", "Trung bình", "Thấp"
    };

    // =================================================================
    // 1. IMPORT SHIPMENT (ASN) & LANDED COST
    // =================================================================

    public async Task<IReadOnlyList<ImportShipmentDetailDto>> ListImportShipmentsAsync(string? status = null, CancellationToken ct = default)
    {
        var q = db.ImportShipments.AsNoTracking().Where(x => x.TenantId == tenant.OrgId);
        if (!string.IsNullOrWhiteSpace(status))
            q = q.Where(x => x.Status == status.Trim());

        var shipments = await q.OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        if (shipments.Count == 0) return [];

        var ids = shipments.Select(s => s.Id).ToList();
        var allLines = await db.ImportShipmentLines.AsNoTracking()
            .Where(l => l.TenantId == tenant.OrgId && ids.Contains(l.ShipmentId))
            .OrderBy(l => l.Id)
            .ToListAsync(ct);
        var byShipment = allLines.GroupBy(l => l.ShipmentId).ToDictionary(g => g.Key, g => (IReadOnlyList<ImportShipmentLine>)g.ToList());

        return shipments
            .Select(s => new ImportShipmentDetailDto(s, byShipment.GetValueOrDefault(s.Id, [])))
            .ToList();
    }

    public async Task<ImportShipmentDetailDto?> GetImportShipmentAsync(long shipmentId, CancellationToken ct = default)
    {
        var shipment = await db.ImportShipments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenant.OrgId && x.Id == shipmentId, ct);
        if (shipment is null) return null;

        var lines = await db.ImportShipmentLines.AsNoTracking()
            .Where(l => l.TenantId == tenant.OrgId && l.ShipmentId == shipment.Id)
            .OrderBy(l => l.Id)
            .ToListAsync(ct);

        return new ImportShipmentDetailDto(shipment, lines);
    }

    public async Task<object?> GetImportShipmentDetailByKeyAsync(string key, CancellationToken ct = default)
    {
        var k = key.Trim();
        ImportShipment? shipment = null;
        if (long.TryParse(k, out var id))
            shipment = await db.ImportShipments.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenant.OrgId && x.Id == id, ct);
        shipment ??= await db.ImportShipments.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenant.OrgId && x.ShipmentCode == k, ct);
        if (shipment is null) return null;

        var lines = await db.ImportShipmentLines.AsNoTracking()
            .Where(l => l.TenantId == tenant.OrgId && l.ShipmentId == shipment.Id)
            .OrderBy(l => l.Id)
            .ToListAsync(ct);
        var supplier = await db.Suppliers.AsNoTracking()
            .FirstOrDefaultAsync(s => s.OrgId == tenant.OrgId && s.Id == shipment.SupplierId, ct);
        var po = shipment.PurchaseOrderId.HasValue
            ? await db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Id == shipment.PurchaseOrderId.Value, ct)
            : null;
        var journals = await db.InventoryJournalEntries.AsNoTracking()
            .Where(j => j.OrgId == tenant.OrgId && j.RefNo == shipment.ShipmentCode)
            .OrderByDescending(j => j.PostedAt)
            .ToListAsync(ct);
        return new { shipment, lines, supplier, po, journals };
    }

    public async Task<ImportShipmentDetailDto> CreateImportShipmentAsync(CreateImportShipmentDto dto, CancellationToken ct = default)
    {
        actor.EnsureRole("Tạo lô nhập khẩu / ASN", "PurchasingManager", "WarehouseManager", "Staff");

        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new InvalidOperationException("Lô nhập khẩu (ASN) phải có ít nhất 1 dòng phụ tùng.");

        var supplierExists = await db.Suppliers.AsNoTracking()
            .AnyAsync(s => s.OrgId == tenant.OrgId && s.Id == dto.SupplierId, ct);
        if (!supplierExists)
            throw new InvalidOperationException($"Không tìm thấy nhà cung cấp có mã ID {dto.SupplierId}.");

        if (dto.PurchaseOrderId.HasValue)
        {
            var poExists = await db.PurchaseOrders.AsNoTracking()
                .AnyAsync(p => p.OrgId == tenant.OrgId && p.Id == dto.PurchaseOrderId.Value, ct);
            if (!poExists)
                throw new InvalidOperationException($"Không tìm thấy đơn mua hàng (PO) có mã ID {dto.PurchaseOrderId.Value}.");
        }

        if (dto.FreightCost < 0 || dto.InsuranceCost < 0 || dto.ImportDutyCost < 0 || dto.PortHandlingCost < 0)
            throw new InvalidOperationException("Các khoản chi phí nhập khẩu (cước, bảo hiểm, thuế, phí cảng) không được âm.");

        var partIds = dto.Lines.Select(l => l.PartId).Distinct().ToList();
        var parts = await db.Parts.AsNoTracking()
            .Where(p => p.OrgId == tenant.OrgId && partIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        decimal totalFob = 0m;
        var builtLines = new List<ImportShipmentLine>();
        foreach (var item in dto.Lines)
        {
            if (item.ExpectedQty <= 0)
                throw new InvalidOperationException("Số lượng dự kiến (ExpectedQty) của từng dòng hàng phải lớn hơn 0.");
            if (item.UnitFobPrice < 0)
                throw new InvalidOperationException("Đơn giá FOB không được âm.");
            if (!parts.TryGetValue(item.PartId, out var part))
                throw new InvalidOperationException($"Không tìm thấy phụ tùng có mã ID {item.PartId}.");

            totalFob += item.ExpectedQty * item.UnitFobPrice;
            builtLines.Add(new ImportShipmentLine
            {
                TenantId = tenant.OrgId,
                PartId = part.Id,
                PartCode = part.Sku,
                PartName = part.Name,
                ExpectedQty = item.ExpectedQty,
                ReceivedQty = 0,
                UnitFobPrice = item.UnitFobPrice,
                AllocatedLandedUnitCost = item.UnitFobPrice,
                BoxOrPalletNo = (item.BoxOrPalletNo ?? "").Trim()
            });
        }

        var code = await ledger.NextSequenceAsync("ASN", ct: ct);
        var overhead = dto.FreightCost + dto.InsuranceCost + dto.ImportDutyCost + dto.PortHandlingCost;

        var packingJson = string.IsNullOrWhiteSpace(dto.PackingListJson)
            ? JsonSerializer.Serialize(builtLines.Select(l => new
            {
                l.PartCode,
                l.PartName,
                l.ExpectedQty,
                l.BoxOrPalletNo
            }))
            : dto.PackingListJson.Trim();

        var shipment = new ImportShipment
        {
            TenantId = tenant.OrgId,
            ShipmentCode = code,
            SupplierId = dto.SupplierId,
            PurchaseOrderId = dto.PurchaseOrderId,
            ContainerNo = (dto.ContainerNo ?? "").Trim(),
            BillOfLadingNo = (dto.BillOfLadingNo ?? "").Trim(),
            VesselOrFlight = (dto.VesselOrFlight ?? "").Trim(),
            EtaDate = dto.EtaDate ?? DateTime.UtcNow.AddDays(14),
            Status = "Planned",
            PackingListJson = packingJson,
            TotalFobValue = Math.Round(totalFob, 2),
            FreightCost = dto.FreightCost,
            InsuranceCost = dto.InsuranceCost,
            ImportDutyCost = dto.ImportDutyCost,
            PortHandlingCost = dto.PortHandlingCost,
            TotalLandedCost = Math.Round(totalFob + overhead, 2),
            LandedCostAllocated = false,
            Notes = dto.Notes,
            CreatedBy = actor.ActorId,
            CreatedAt = DateTime.UtcNow
        };

        db.ImportShipments.Add(shipment);
        await db.SaveChangesAsync(ct);

        foreach (var line in builtLines)
        {
            line.ShipmentId = shipment.Id;
            db.ImportShipmentLines.Add(line);
        }
        await db.SaveChangesAsync(ct);

        return new ImportShipmentDetailDto(shipment, builtLines);
    }

    public async Task<ImportShipmentDetailDto> UpdateImportShipmentStatusAsync(
        long shipmentId,
        UpdateImportShipmentStatusDto dto,
        CancellationToken ct = default)
    {
        actor.EnsureRole("Cập nhật trạng thái lô nhập khẩu", "PurchasingManager", "WarehouseManager", "Staff");

        if (string.IsNullOrWhiteSpace(dto.Status) || !ValidShipmentStatuses.Contains(dto.Status.Trim()))
            throw new InvalidOperationException("Trạng thái lô nhập khẩu không hợp lệ. Giá trị cho phép: Planned, InTransit, Arrived, CustomsCleared, Received.");

        var shipment = await db.ImportShipments
            .FirstOrDefaultAsync(x => x.TenantId == tenant.OrgId && x.Id == shipmentId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy lô nhập khẩu ID {shipmentId}.");

        var lines = await db.ImportShipmentLines
            .Where(l => l.TenantId == tenant.OrgId && l.ShipmentId == shipment.Id)
            .OrderBy(l => l.Id)
            .ToListAsync(ct);

        var nextStatus = ValidShipmentStatuses.First(s => s.Equals(dto.Status.Trim(), StringComparison.OrdinalIgnoreCase));
        shipment.Status = nextStatus;

        if (!string.IsNullOrWhiteSpace(dto.Notes))
            shipment.Notes = dto.Notes.Trim();

        if (dto.LineReceipts is { Count: > 0 })
        {
            var map = lines.ToDictionary(l => l.Id);
            foreach (var r in dto.LineReceipts)
            {
                if (!map.TryGetValue(r.LineId, out var line))
                    throw new InvalidOperationException($"Không tìm thấy dòng hàng ID {r.LineId} trong lô {shipment.ShipmentCode}.");
                if (r.ReceivedQty < 0)
                    throw new InvalidOperationException($"Số lượng thực nhận của {line.PartCode} không được âm.");
                line.ReceivedQty = r.ReceivedQty;
            }
        }
        else if (nextStatus == "Received")
        {
            foreach (var line in lines)
            {
                if (line.ReceivedQty <= 0)
                    line.ReceivedQty = line.ExpectedQty;
            }
        }

        if (nextStatus == "Received")
            shipment.ReceivedDate = dto.ReceivedDate ?? DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return new ImportShipmentDetailDto(shipment, lines);
    }

    public async Task<LandedCostAllocationResultDto> AllocateLandedCostAsync(long shipmentId, CancellationToken ct = default)
    {
        actor.EnsureRole("Phân bổ chi phí nhập khẩu (Landed Cost)", "PurchasingManager", "ChiefAccountant", "WarehouseManager");

        var shipment = await db.ImportShipments
            .FirstOrDefaultAsync(x => x.TenantId == tenant.OrgId && x.Id == shipmentId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy lô nhập khẩu ID {shipmentId}.");

        if (shipment.LandedCostAllocated)
            throw new InvalidOperationException($"Lô nhập khẩu {shipment.ShipmentCode} đã được phân bổ Landed Cost trước đó.");

        var lines = await db.ImportShipmentLines
            .Where(l => l.TenantId == tenant.OrgId && l.ShipmentId == shipment.Id)
            .OrderBy(l => l.Id)
            .ToListAsync(ct);

        if (lines.Count == 0)
            throw new InvalidOperationException($"Lô nhập khẩu {shipment.ShipmentCode} không có dòng phụ tùng nào để phân bổ.");

        decimal totalFob = 0m;
        var lineFobs = new Dictionary<long, (int Qty, decimal Fob)>();
        foreach (var l in lines)
        {
            var effectiveQty = l.ReceivedQty > 0 ? l.ReceivedQty : l.ExpectedQty;
            if (effectiveQty <= 0)
                throw new InvalidOperationException($"Dòng hàng {l.PartCode} có số lượng bằng 0, không thể phân bổ Landed Cost.");
            var fob = effectiveQty * l.UnitFobPrice;
            totalFob += fob;
            lineFobs[l.Id] = (effectiveQty, fob);
        }

        if (totalFob <= 0m)
            throw new InvalidOperationException($"Tổng giá trị FOB của lô {shipment.ShipmentCode} phải lớn hơn 0 để phân bổ theo tỷ trọng FOB.");

        var totalOverhead = shipment.FreightCost + shipment.InsuranceCost + shipment.ImportDutyCost + shipment.PortHandlingCost;
        var partIds = lines.Select(l => l.PartId).Distinct().ToList();
        var partsMap = await db.Parts
            .Where(p => p.OrgId == tenant.OrgId && partIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        int updatedParts = 0;
        foreach (var l in lines)
        {
            var (qty, fob) = lineFobs[l.Id];
            var ratio = fob / totalFob;
            var lineOverhead = totalOverhead * ratio;
            var landedUnitCost = Math.Round(l.UnitFobPrice + (lineOverhead / qty), 2);
            l.AllocatedLandedUnitCost = landedUnitCost;

            if (partsMap.TryGetValue(l.PartId, out var part))
            {
                // Cập nhật giá vốn bình quân gia quyền (Part.CostPrice)
                if (part.StockQty > 0 && part.CostPrice > 0)
                {
                    var weighted = ((part.StockQty * part.CostPrice) + (qty * landedUnitCost)) / (part.StockQty + qty);
                    part.CostPrice = Math.Round(weighted, 0);
                }
                else
                {
                    part.CostPrice = Math.Round(landedUnitCost, 0);
                }
                part.UpdatedAt = DateTime.Now;
                updatedParts++;
            }
        }

        shipment.TotalFobValue = Math.Round(totalFob, 2);
        shipment.TotalLandedCost = Math.Round(totalFob + totalOverhead, 2);
        shipment.LandedCostAllocated = true;

        await db.SaveChangesAsync(ct);

        if (totalOverhead > 0m)
        {
            await ledger.PostJournalAsync(
                "LANDED_COST",
                shipment.ShipmentCode,
                "1562",
                "331",
                totalOverhead,
                $"Phân bổ chi phí nhập khẩu (Cước/BH/Thuế/Cảng) cho lô {shipment.ShipmentCode}",
                ct: ct);
        }

        return new LandedCostAllocationResultDto(shipment, lines, totalOverhead, updatedParts);
    }

    // =================================================================
    // 2. SMART WAREHOUSE (PUTAWAY, WAVE PICK FEFO, SCAN, POD)
    // =================================================================

    public async Task<IReadOnlyList<PutawaySuggestionDto>> SuggestPutawayBinsAsync(
        long warehouseId,
        long partId,
        int qty,
        CancellationToken ct = default)
    {
        if (qty <= 0)
            throw new InvalidOperationException("Số lượng cần xếp kệ (Putaway) phải lớn hơn 0.");

        var wh = await db.Warehouses.AsNoTracking()
            .FirstOrDefaultAsync(w => w.OrgId == tenant.OrgId && w.Id == warehouseId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy kho hàng ID {warehouseId}.");

        var part = await db.Parts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Id == partId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy phụ tùng ID {partId}.");

        var bins = await db.WarehouseBins.AsNoTracking()
            .Where(b => b.OrgId == tenant.OrgId && b.WarehouseCode == wh.Code && !b.IsLocked && b.BinType != "Quarantine")
            .ToListAsync(ct);

        if (bins.Count == 0)
            throw new InvalidOperationException($"Kho {wh.Code} chưa có vị trí kệ Bin khả dụng nào (hoặc tất cả đang bị khóa).");

        var balances = await db.PartBinBalances.AsNoTracking()
            .Where(b => b.OrgId == tenant.OrgId && b.WarehouseCode == wh.Code && b.QtyOnHand > 0)
            .ToListAsync(ct);

        var partLots = await db.PartLots.AsNoTracking()
            .Where(l => l.OrgId == tenant.OrgId && l.PartSku == part.Sku)
            .ToDictionaryAsync(l => l.LotNo, StringComparer.OrdinalIgnoreCase, ct);

        var balancesByBin = balances
            .GroupBy(b => b.BinCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var suggestions = new List<PutawaySuggestionDto>();
        foreach (var bin in bins)
        {
            if (part.IsHazmat && !bin.AllowHazmat)
                continue;

            var binBalances = balancesByBin.GetValueOrDefault(bin.BinCode, []);
            var samePartBalances = binBalances
                .Where(b => string.Equals(b.PartSku, part.Sku, StringComparison.OrdinalIgnoreCase) && b.StockCondition == "Good")
                .ToList();

            var existingQtyOfPart = samePartBalances.Sum(b => b.QtyOnHand);
            var isEmpty = binBalances.Count == 0;
            var isHomeBin = !string.IsNullOrWhiteSpace(part.LocationBin)
                && string.Equals(bin.BinCode, part.LocationBin, StringComparison.OrdinalIgnoreCase);

            DateTime? earliestExpiry = samePartBalances
                .Select(b => partLots.TryGetValue(b.LotNo, out var lot) ? lot.ExpiryDate : null)
                .Where(d => d.HasValue)
                .OrderBy(d => d)
                .FirstOrDefault();

            int score = 0;
            string reason;

            if (samePartBalances.Count > 0 && bin.OccupancyPct < 95)
            {
                score = 100 - bin.OccupancyPct + (isHomeBin ? 20 : 0) + (bin.BinType == "Pick" ? 10 : 0);
                reason = earliestExpiry.HasValue
                    ? $"Gom cùng mã {part.Sku} (đang có {existingQtyOfPart}, FEFO HSD gần nhất {earliestExpiry.Value:dd/MM/yyyy})"
                    : $"Gom cùng mã {part.Sku} tại kệ hiện hữu (đang có {existingQtyOfPart})";
            }
            else if (isEmpty)
            {
                score = 75 - bin.OccupancyPct + (isHomeBin ? 15 : 0) + (bin.BinType == "Pick" ? 10 : 0);
                reason = $"Kệ trống sẵn sàng (Loại {bin.BinType}, độ đầy {bin.OccupancyPct}%)";
            }
            else if (bin.OccupancyPct < 85)
            {
                score = 40 - (bin.OccupancyPct / 2);
                reason = $"Kệ còn chỗ trống (độ đầy {bin.OccupancyPct}%, gom bổ sung)";
            }
            else
            {
                continue;
            }

            suggestions.Add(new PutawaySuggestionDto(
                bin.Id,
                bin.WarehouseCode,
                bin.BinCode,
                bin.ZoneCode,
                bin.BinType,
                bin.OccupancyPct,
                existingQtyOfPart,
                earliestExpiry,
                reason,
                score));
        }

        return suggestions
            .OrderByDescending(s => s.Score)
            .ThenBy(s => s.EarliestExpiryDate ?? DateTime.MaxValue)
            .ThenBy(s => s.OccupancyPct)
            .Take(10)
            .ToList();
    }

    public async Task<IReadOnlyList<WavePickDetailDto>> ListWavePicksAsync(string? status = null, long? warehouseId = null, CancellationToken ct = default)
    {
        var q = db.WavePickBatches.AsNoTracking().Where(w => w.TenantId == tenant.OrgId);
        if (!string.IsNullOrWhiteSpace(status))
            q = q.Where(w => w.Status == status.Trim());
        if (warehouseId.HasValue)
            q = q.Where(w => w.WarehouseId == warehouseId.Value);

        var batches = await q.AsNoTracking().OrderByDescending(w => w.CreatedAt).ToListAsync(ct);
        if (batches.Count == 0) return [];

        var ids = batches.Select(b => b.Id).ToList();
        var allLines = await db.WavePickLines.AsNoTracking()
            .Where(l => l.TenantId == tenant.OrgId && ids.Contains(l.WaveId))
            .OrderBy(l => l.Id)
            .ToListAsync(ct);
        var byWave = allLines.GroupBy(l => l.WaveId).ToDictionary(g => g.Key, g => (IReadOnlyList<WavePickLine>)g.ToList());

        return batches.Select(b => new WavePickDetailDto(b, byWave.GetValueOrDefault(b.Id, []))).ToList();
    }

    public async Task<WavePickDetailDto?> GetWavePickAsync(long waveId, CancellationToken ct = default)
    {
        var batch = await db.WavePickBatches.AsNoTracking()
            .FirstOrDefaultAsync(w => w.TenantId == tenant.OrgId && w.Id == waveId, ct);
        if (batch is null) return null;

        var lines = await db.WavePickLines.AsNoTracking()
            .Where(l => l.TenantId == tenant.OrgId && l.WaveId == batch.Id)
            .OrderBy(l => l.Id)
            .ToListAsync(ct);

        return new WavePickDetailDto(batch, lines);
    }

    public async Task<WavePickDetailDto> CreateWavePickAsync(
        long warehouseId,
        string assignedPicker,
        IReadOnlyList<CreateWavePickLineDto> lines,
        CancellationToken ct = default)
    {
        actor.EnsureRole("Tạo đợt lấy hàng gộp (Wave Pick)", "WarehouseManager", "Staff");

        if (lines is null || lines.Count == 0)
            throw new InvalidOperationException("Phiếu lấy hàng gộp (Wave Pick) phải có ít nhất 1 dòng phụ tùng.");

        var wh = await db.Warehouses.AsNoTracking()
            .FirstOrDefaultAsync(w => w.OrgId == tenant.OrgId && w.Id == warehouseId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy kho hàng ID {warehouseId}.");

        await ledger.EnsureWarehouseScopeAsync(wh.Code, ct: ct);

        var nowUtc = DateTime.UtcNow;
        var partIds = lines.Select(l => l.PartId).Distinct().ToList();
        var parts = await db.Parts.AsNoTracking()
            .Where(p => p.OrgId == tenant.OrgId && partIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        var skus = parts.Values.Select(p => p.Sku).Distinct().ToList();
        var allBins = await db.PartBinBalances.AsNoTracking()
            .Where(b => b.OrgId == tenant.OrgId && b.WarehouseCode == wh.Code && skus.Contains(b.PartSku) && b.StockCondition == "Good")
            .ToListAsync(ct);

        var allLots = await db.PartLots.AsNoTracking()
            .Where(l => l.OrgId == tenant.OrgId && skus.Contains(l.PartSku))
            .ToListAsync(ct);

        var activeRecalls = await db.PartRecallCampaigns.AsNoTracking()
            .Where(r => r.TenantId == tenant.OrgId && r.Status == "Active" && partIds.Contains(r.PartId))
            .ToListAsync(ct);

        var generatedLines = new List<WavePickLine>();

        foreach (var req in lines)
        {
            if (req.RequiredQty <= 0)
                throw new InvalidOperationException("Số lượng yêu cầu lấy hàng phải lớn hơn 0.");

            if (!parts.TryGetValue(req.PartId, out var part))
                throw new InvalidOperationException($"Không tìm thấy phụ tùng ID {req.PartId}.");

            var docType = string.IsNullOrWhiteSpace(req.SourceDocType) ? "B2B" : req.SourceDocType.Trim();
            if (docType is not ("B2B" or "RO" or "StockOut"))
                throw new InvalidOperationException($"Loại chứng từ nguồn '{docType}' không hợp lệ (chỉ chấp nhận B2B, RO hoặc StockOut).");

            var partLotMap = allLots
                .Where(l => string.Equals(l.PartSku, part.Sku, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(l => l.LotNo, StringComparer.OrdinalIgnoreCase);

            var partRecalls = activeRecalls.Where(r => r.PartId == part.Id).ToList();

            // Nếu người dùng chỉ định đích danh lô -> kiểm tra chặn lô hết hạn / cách ly / thu hồi
            if (!string.IsNullOrWhiteSpace(req.PreferredLotNumber))
            {
                var prefLot = req.PreferredLotNumber.Trim();
                if (partLotMap.TryGetValue(prefLot, out var lotEntity))
                {
                    if ((lotEntity.ExpiryDate.HasValue && lotEntity.ExpiryDate.Value < nowUtc)
                        || string.Equals(lotEntity.Status, "Expired", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException($"Chặn xuất kho FEFO: Lô '{prefLot}' của phụ tùng {part.Sku} đã hết hạn sử dụng ({lotEntity.ExpiryDate:dd/MM/yyyy}).");
                    if (string.Equals(lotEntity.Status, "Quarantine", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException($"Chặn xuất kho: Lô '{prefLot}' của phụ tùng {part.Sku} đang ở trạng thái cách ly (Quarantine).");
                }
                var hitRecall = partRecalls.FirstOrDefault(r => MatchesLotPattern(prefLot, r.AffectedLotPattern));
                if (hitRecall is not null)
                    throw new InvalidOperationException($"Chặn xuất kho: Lô '{prefLot}' thuộc diện thu hồi {hitRecall.RecallCode} ({hitRecall.Title}).");
            }

            var candidates = allBins
                .Where(b => string.Equals(b.PartSku, part.Sku, StringComparison.OrdinalIgnoreCase) && (b.QtyOnHand - b.QtyReserved) > 0)
                .Select(b =>
                {
                    partLotMap.TryGetValue(b.LotNo, out var lot);
                    var isExpired = (lot?.ExpiryDate.HasValue == true && lot.ExpiryDate.Value < nowUtc)
                        || string.Equals(lot?.Status, "Expired", StringComparison.OrdinalIgnoreCase);
                    var isQuarantined = string.Equals(lot?.Status, "Quarantine", StringComparison.OrdinalIgnoreCase)
                        || partRecalls.Any(r => MatchesLotPattern(b.LotNo, r.AffectedLotPattern));
                    return new
                    {
                        Bin = b,
                        Available = b.QtyOnHand - b.QtyReserved,
                        ExpiryDate = lot?.ExpiryDate,
                        IsExpired = isExpired,
                        IsQuarantined = isQuarantined
                    };
                })
                .ToList();

            var validCandidates = candidates
                .Where(c => !c.IsExpired && !c.IsQuarantined)
                .Where(c => string.IsNullOrWhiteSpace(req.PreferredLotNumber)
                    || string.Equals(c.Bin.LotNo, req.PreferredLotNumber.Trim(), StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.ExpiryDate ?? DateTime.MaxValue) // FEFO: HSD gần nhất ưu tiên xuất trước
                .ThenByDescending(c => c.Available)
                .ToList();

            if (validCandidates.Count == 0)
            {
                if (candidates.Any(c => c.IsExpired))
                    throw new InvalidOperationException($"Chặn xuất kho FEFO: Tất cả các lô tồn của phụ tùng {part.Sku} tại kho {wh.Code} đều đã hết hạn sử dụng.");
                if (candidates.Any(c => c.IsQuarantined))
                    throw new InvalidOperationException($"Chặn xuất kho: Các lô tồn của phụ tùng {part.Sku} tại kho {wh.Code} đang bị cách ly / thu hồi.");

                // Fallback khi part có tồn tổng nhưng chưa có PartBinBalance chi tiết
                if (part.StockQty - part.ReservedQty >= req.RequiredQty)
                {
                    generatedLines.Add(new WavePickLine
                    {
                        TenantId = tenant.OrgId,
                        SourceDocType = docType,
                        SourceDocCode = (req.SourceDocCode ?? "").Trim(),
                        PartId = part.Id,
                        PartCode = part.Sku,
                        SuggestedBinCode = string.IsNullOrWhiteSpace(part.LocationBin) ? "A1-01" : part.LocationBin,
                        LotNumber = string.IsNullOrWhiteSpace(req.PreferredLotNumber) ? "DEFAULT" : req.PreferredLotNumber.Trim(),
                        ExpiryDate = null,
                        RequiredQty = req.RequiredQty,
                        PickedQty = 0,
                        IsPicked = false
                    });
                    continue;
                }

                throw new InvalidOperationException($"Kho {wh.Code} không đủ tồn khả dụng (hợp lệ FEFO) cho phụ tùng {part.Sku} (cần {req.RequiredQty}).");
            }

            int remaining = req.RequiredQty;
            foreach (var cand in validCandidates)
            {
                if (remaining <= 0) break;
                var take = Math.Min(remaining, cand.Available);
                generatedLines.Add(new WavePickLine
                {
                    TenantId = tenant.OrgId,
                    SourceDocType = docType,
                    SourceDocCode = (req.SourceDocCode ?? "").Trim(),
                    PartId = part.Id,
                    PartCode = part.Sku,
                    SuggestedBinCode = cand.Bin.BinCode,
                    LotNumber = cand.Bin.LotNo,
                    ExpiryDate = cand.ExpiryDate,
                    RequiredQty = take,
                    PickedQty = 0,
                    IsPicked = false
                });
                remaining -= take;
            }

            if (remaining > 0)
                throw new InvalidOperationException($"Kho {wh.Code} không đủ tồn hợp lệ FEFO cho phụ tùng {part.Sku} (thiếu {remaining} đơn vị sau khi loại trừ lô hết hạn/cách ly).");
        }

        var waveCode = await ledger.NextSequenceAsync("WAVE", ct: ct);
        var batch = new WavePickBatch
        {
            TenantId = tenant.OrgId,
            WaveCode = waveCode,
            WarehouseId = wh.Id,
            AssignedPicker = string.IsNullOrWhiteSpace(assignedPicker) ? actor.ActorName : assignedPicker.Trim(),
            Status = "Open",
            TotalLines = generatedLines.Count,
            PickedLines = 0,
            CreatedAt = DateTime.UtcNow
        };

        db.WavePickBatches.Add(batch);
        await db.SaveChangesAsync(ct);

        foreach (var line in generatedLines)
        {
            line.WaveId = batch.Id;
            db.WavePickLines.Add(line);
        }
        await db.SaveChangesAsync(ct);

        return new WavePickDetailDto(batch, generatedLines);
    }

    public async Task<WavePickDetailDto> ScanPickLineAsync(long waveLineId, string barcode, int qty, CancellationToken ct = default)
    {
        actor.EnsureRole("Quét mã vạch lấy hàng (Wave Pick)", "WarehouseManager", "Staff");

        if (string.IsNullOrWhiteSpace(barcode))
            throw new InvalidOperationException("Vui lòng cung cấp mã vạch (Barcode / SKU / Lot) khi quét lấy hàng.");
        if (qty <= 0)
            throw new InvalidOperationException("Số lượng quét lấy hàng phải lớn hơn 0.");

        var line = await db.WavePickLines
            .FirstOrDefaultAsync(l => l.TenantId == tenant.OrgId && l.Id == waveLineId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy dòng lấy hàng ID {waveLineId}.");

        var batch = await db.WavePickBatches
            .FirstOrDefaultAsync(b => b.TenantId == tenant.OrgId && b.Id == line.WaveId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy phiếu lấy hàng gộp ID {line.WaveId}.");

        if (batch.Status is "Dispatched")
            throw new InvalidOperationException($"Phiếu lấy hàng {batch.WaveCode} đã xuất giao (Dispatched), không thể quét thêm.");

        if (line.ExpiryDate.HasValue && line.ExpiryDate.Value < DateTime.UtcNow)
            throw new InvalidOperationException($"Chặn quét lấy hàng: Lô {line.LotNumber} của phụ tùng {line.PartCode} đã hết hạn ({line.ExpiryDate.Value:dd/MM/yyyy}).");

        var part = await db.Parts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Id == line.PartId, ct);

        var scan = barcode.Trim();
        bool barcodeMatches =
            string.Equals(scan, line.PartCode, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(part?.OemCode) && string.Equals(scan, part.OemCode, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrWhiteSpace(line.LotNumber) && string.Equals(scan, line.LotNumber, StringComparison.OrdinalIgnoreCase))
            || scan.StartsWith($"{line.PartCode}|", StringComparison.OrdinalIgnoreCase);

        if (!barcodeMatches)
            throw new InvalidOperationException($"Mã vạch '{scan}' không khớp với phụ tùng {line.PartCode} (OEM: {part?.OemCode ?? "N/A"}, Lô: {line.LotNumber}).");

        if (line.PickedQty + qty > line.RequiredQty)
            throw new InvalidOperationException($"Số lượng lấy vượt yêu cầu cho {line.PartCode} (đã lấy {line.PickedQty}, yêu cầu {line.RequiredQty}, quét thêm {qty}).");

        line.PickedQty += qty;
        line.ScannedBarcode = scan;
        line.IsPicked = line.PickedQty >= line.RequiredQty;

        await db.SaveChangesAsync(ct);

        var allLines = await db.WavePickLines
            .Where(l => l.TenantId == tenant.OrgId && l.WaveId == batch.Id)
            .OrderBy(l => l.Id)
            .AsNoTracking()
            .ToListAsync(ct);

        batch.TotalLines = allLines.Count;
        batch.PickedLines = allLines.Count(l => l.IsPicked);
        batch.Status = batch.PickedLines >= batch.TotalLines ? "Packed" : "Picking";

        await db.SaveChangesAsync(ct);
        return new WavePickDetailDto(batch, allLines);
    }

    public async Task<WavePickBatch> ConfirmPodAsync(long waveId, string signedBy, string? notes = null, CancellationToken ct = default)
    {
        actor.EnsureRole("Xác nhận biên bản giao hàng (POD)", "WarehouseManager", "Staff");

        if (string.IsNullOrWhiteSpace(signedBy))
            throw new InvalidOperationException("Vui lòng nhập tên người ký nhận POD.");

        var batch = await db.WavePickBatches
            .FirstOrDefaultAsync(b => b.TenantId == tenant.OrgId && b.Id == waveId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy phiếu lấy hàng gộp ID {waveId}.");

        if (batch.Status == "Dispatched")
            throw new InvalidOperationException($"Phiếu lấy hàng {batch.WaveCode} đã được xác nhận POD trước đó.");

        batch.PodSignedBy = signedBy.Trim();
        batch.PodSignedAt = DateTime.UtcNow;
        batch.PodNotes = notes?.Trim();
        batch.Status = "Dispatched";

        await db.SaveChangesAsync(ct);
        return batch;
    }

    // =================================================================
    // 3. KIT / BOM (BỘ PHỤ TÙNG BẢO DƯỠNG ĐỊNH KỲ)
    // =================================================================

    public async Task<IReadOnlyList<PartKitBom>> ListPartKitBomsAsync(long? kitPartId = null, CancellationToken ct = default)
    {
        var q = db.PartKitBoms.AsNoTracking().Where(k => k.TenantId == tenant.OrgId && k.IsActive);
        if (kitPartId.HasValue)
            q = q.Where(k => k.KitPartId == kitPartId.Value);

        return await q.OrderBy(k => k.KitPartCode).ThenBy(k => k.ComponentPartCode).ToListAsync(ct);
    }

    public async Task<PartKitBom> CreatePartKitBomAsync(CreatePartKitBomDto dto, CancellationToken ct = default)
    {
        actor.EnsureRole("Cấu hình định mức bộ phụ tùng (Kit/BOM)", "WarehouseManager", "PurchasingManager");

        if (dto.KitPartId == dto.ComponentPartId)
            throw new InvalidOperationException("Phụ tùng thành phần không được trùng với chính mã bộ phụ tùng (Kit).");
        if (dto.ComponentQty <= 0)
            throw new InvalidOperationException("Định mức số lượng thành phần trong bộ (ComponentQty) phải lớn hơn 0.");

        var kitPart = await db.Parts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Id == dto.KitPartId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy mã bộ phụ tùng (Kit) ID {dto.KitPartId}.");

        var compPart = await db.Parts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Id == dto.ComponentPartId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy phụ tùng thành phần ID {dto.ComponentPartId}.");

        var exists = await db.PartKitBoms.FirstOrDefaultAsync(
            k => k.TenantId == tenant.OrgId && k.KitPartId == dto.KitPartId && k.ComponentPartId == dto.ComponentPartId, ct);

        if (exists is not null)
        {
            exists.ComponentQty = dto.ComponentQty;
            exists.Notes = dto.Notes;
            exists.IsActive = true;
            exists.KitPartCode = kitPart.Sku;
            exists.KitName = kitPart.Name;
            exists.ComponentPartCode = compPart.Sku;
            await db.SaveChangesAsync(ct);
            return exists;
        }

        var bom = new PartKitBom
        {
            TenantId = tenant.OrgId,
            KitPartId = kitPart.Id,
            KitPartCode = kitPart.Sku,
            KitName = kitPart.Name,
            ComponentPartId = compPart.Id,
            ComponentPartCode = compPart.Sku,
            ComponentQty = dto.ComponentQty,
            Notes = dto.Notes?.Trim(),
            IsActive = true
        };
        db.PartKitBoms.Add(bom);
        await db.SaveChangesAsync(ct);
        return bom;
    }

    public async Task<bool> DeletePartKitBomAsync(long id, CancellationToken ct = default)
    {
        actor.EnsureRole("Xóa định mức bộ phụ tùng (Kit/BOM)", "WarehouseManager", "PurchasingManager");

        var bom = await db.PartKitBoms
            .FirstOrDefaultAsync(k => k.TenantId == tenant.OrgId && k.Id == id, ct);
        if (bom is null) return false;

        db.PartKitBoms.Remove(bom);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<KitBundleResultDto> BundleKitAsync(long kitPartId, long warehouseId, int qty, CancellationToken ct = default)
    {
        actor.EnsureRole("Đóng gói bộ phụ tùng (Bundle Kit)", "WarehouseManager", "Staff");

        if (qty <= 0)
            throw new InvalidOperationException("Số lượng bộ phụ tùng cần đóng gói phải lớn hơn 0.");

        var wh = await db.Warehouses.AsNoTracking()
            .FirstOrDefaultAsync(w => w.OrgId == tenant.OrgId && w.Id == warehouseId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy kho hàng ID {warehouseId}.");

        await ledger.EnsureWarehouseScopeAsync(wh.Code, ct: ct);

        var kitPart = await db.Parts
            .FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Id == kitPartId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy mã bộ phụ tùng ID {kitPartId}.");

        var bomItems = await db.PartKitBoms.AsNoTracking()
            .Where(k => k.TenantId == tenant.OrgId && k.KitPartId == kitPartId && k.IsActive)
            .ToListAsync(ct);

        if (bomItems.Count == 0)
            throw new InvalidOperationException($"Bộ phụ tùng {kitPart.Sku} chưa được khai báo định mức thành phần (Kit/BOM).");

        var compIds = bomItems.Select(b => b.ComponentPartId).Distinct().ToList();
        var compParts = await db.Parts
            .Where(p => p.OrgId == tenant.OrgId && compIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        // Kiểm tra tồn khả dụng của toàn bộ thành phần trước khi trừ kho
        foreach (var item in bomItems)
        {
            if (!compParts.TryGetValue(item.ComponentPartId, out var cp))
                throw new InvalidOperationException($"Không tìm thấy phụ tùng thành phần {item.ComponentPartCode}.");

            var need = item.ComponentQty * qty;
            var avail = await ledger.GetWarehouseAvailableQtyAsync(cp.Sku, wh.Code, ct);
            if (avail < need)
                throw new InvalidOperationException($"Kho {wh.Code} không đủ tồn thành phần {cp.Sku} để đóng gói {qty} bộ {kitPart.Sku} (khả dụng {avail}, cần {need}).");
        }

        var refNo = await ledger.NextSequenceAsync("KIT", ct: ct);
        decimal kitUnitCost = 0m;

        foreach (var item in bomItems)
        {
            var cp = compParts[item.ComponentPartId];
            var deduct = item.ComponentQty * qty;
            kitUnitCost += item.ComponentQty * cp.CostPrice;

            await ledger.ApplyStockAsync(
                cp,
                wh.Code,
                cp.LocationBin,
                "DEFAULT",
                "Good",
                qtyDelta: -deduct,
                reservedDelta: 0,
                movementType: "KIT_BUNDLE_OUT",
                unitCost: cp.CostPrice,
                refNo: refNo,
                note: $"Xuất linh kiện đóng gói {qty} bộ {kitPart.Sku}",
                ct: ct);
        }

        if (kitUnitCost <= 0m) kitUnitCost = kitPart.CostPrice;
        await ledger.ApplyStockAsync(
            kitPart,
            wh.Code,
            kitPart.LocationBin,
            "DEFAULT",
            "Good",
            qtyDelta: qty,
            reservedDelta: 0,
            movementType: "KIT_BUNDLE_IN",
            unitCost: kitUnitCost,
            refNo: refNo,
            note: $"Nhập thành phẩm đóng gói {qty} bộ {kitPart.Sku}",
            ct: ct);

        return new KitBundleResultDto("Bundle", refNo, kitPart.Id, kitPart.Sku, wh.Code, qty, kitUnitCost, bomItems.Count);
    }

    public async Task<KitBundleResultDto> UnbundleKitAsync(long kitPartId, long warehouseId, int qty, CancellationToken ct = default)
    {
        actor.EnsureRole("Tách bộ phụ tùng (Unbundle Kit)", "WarehouseManager", "Staff");

        if (qty <= 0)
            throw new InvalidOperationException("Số lượng bộ phụ tùng cần tách phải lớn hơn 0.");

        var wh = await db.Warehouses.AsNoTracking()
            .FirstOrDefaultAsync(w => w.OrgId == tenant.OrgId && w.Id == warehouseId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy kho hàng ID {warehouseId}.");

        await ledger.EnsureWarehouseScopeAsync(wh.Code, ct: ct);

        var kitPart = await db.Parts
            .FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Id == kitPartId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy mã bộ phụ tùng ID {kitPartId}.");

        var bomItems = await db.PartKitBoms.AsNoTracking()
            .Where(k => k.TenantId == tenant.OrgId && k.KitPartId == kitPartId && k.IsActive)
            .ToListAsync(ct);

        if (bomItems.Count == 0)
            throw new InvalidOperationException($"Bộ phụ tùng {kitPart.Sku} chưa được khai báo định mức thành phần (Kit/BOM).");

        var kitAvail = await ledger.GetWarehouseAvailableQtyAsync(kitPart.Sku, wh.Code, ct);
        if (kitAvail < qty)
            throw new InvalidOperationException($"Kho {wh.Code} không đủ tồn bộ phụ tùng {kitPart.Sku} để tách (khả dụng {kitAvail}, cần {qty}).");

        var compIds = bomItems.Select(b => b.ComponentPartId).Distinct().ToList();
        var compParts = await db.Parts
            .Where(p => p.OrgId == tenant.OrgId && compIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        var refNo = await ledger.NextSequenceAsync("UKIT", ct: ct);

        await ledger.ApplyStockAsync(
            kitPart,
            wh.Code,
            kitPart.LocationBin,
            "DEFAULT",
            "Good",
            qtyDelta: -qty,
            reservedDelta: 0,
            movementType: "KIT_UNBUNDLE_OUT",
            unitCost: kitPart.CostPrice,
            refNo: refNo,
            note: $"Xuất tách {qty} bộ phụ tùng {kitPart.Sku}",
            ct: ct);

        foreach (var item in bomItems)
        {
            if (!compParts.TryGetValue(item.ComponentPartId, out var cp))
                throw new InvalidOperationException($"Không tìm thấy phụ tùng thành phần {item.ComponentPartCode}.");

            var addQty = item.ComponentQty * qty;
            await ledger.ApplyStockAsync(
                cp,
                wh.Code,
                cp.LocationBin,
                "DEFAULT",
                "Good",
                qtyDelta: addQty,
                reservedDelta: 0,
                movementType: "KIT_UNBUNDLE_IN",
                unitCost: cp.CostPrice,
                refNo: refNo,
                note: $"Nhập hoàn linh kiện từ tách {qty} bộ {kitPart.Sku}",
                ct: ct);
        }

        return new KitBundleResultDto("Unbundle", refNo, kitPart.Id, kitPart.Sku, wh.Code, qty, kitPart.CostPrice, bomItems.Count);
    }

    // =================================================================
    // 4. QUALITY CLAIM, RECALL CAMPAIGN & EXPIRY GUARD
    // =================================================================

    public async Task<IReadOnlyList<PartQualityClaim>> ListQualityClaimsAsync(string? status = null, CancellationToken ct = default)
    {
        var q = db.PartQualityClaims.AsNoTracking().Where(c => c.TenantId == tenant.OrgId);
        if (!string.IsNullOrWhiteSpace(status))
            q = q.Where(c => c.Status == status.Trim());

        return await q.OrderByDescending(c => c.CreatedAt).ToListAsync(ct);
    }

    public async Task<PartQualityClaim> CreateQualityClaimAsync(CreateQualityClaimDto dto, CancellationToken ct = default)
    {
        actor.EnsureRole("Lập khiếu nại chất lượng phụ tùng", "WarehouseManager", "PurchasingManager", "SalesManager", "Staff");

        if (dto.QtyAffected <= 0)
            throw new InvalidOperationException("Số lượng phụ tùng bị lỗi (QtyAffected) phải lớn hơn 0.");
        if (dto.ClaimAmount < 0)
            throw new InvalidOperationException("Giá trị khiếu nại không được âm.");

        var defect = string.IsNullOrWhiteSpace(dto.DefectCategory) ? "Lỗi sản xuất" : dto.DefectCategory.Trim();
        if (!ValidDefectCategories.Contains(defect))
            throw new InvalidOperationException("Nhóm lỗi không hợp lệ. Giá trị cho phép: Lỗi sản xuất, Hư hỏng vận chuyển, Sai thông số, Lỗi bao bì.");

        var part = await db.Parts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Id == dto.PartId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy phụ tùng ID {dto.PartId}.");

        var code = await ledger.NextSequenceAsync("QCL", ct: ct);
        var claim = new PartQualityClaim
        {
            TenantId = tenant.OrgId,
            ClaimCode = code,
            PartId = part.Id,
            PartCode = part.Sku,
            LotNumber = (dto.LotNumber ?? "").Trim(),
            DealerId = dto.DealerId,
            RepairOrderCode = dto.RepairOrderCode?.Trim(),
            DefectCategory = ValidDefectCategories.First(v => v.Equals(defect, StringComparison.OrdinalIgnoreCase)),
            QtyAffected = dto.QtyAffected,
            ClaimAmount = dto.ClaimAmount > 0 ? dto.ClaimAmount : dto.QtyAffected * part.Price,
            Status = "Submitted",
            EvidenceNotes = dto.EvidenceNotes?.Trim(),
            CreatedBy = actor.ActorId,
            CreatedAt = DateTime.UtcNow
        };

        db.PartQualityClaims.Add(claim);
        await db.SaveChangesAsync(ct);
        return claim;
    }

    public async Task<PartQualityClaim> TransitionQualityClaimAsync(long claimId, TransitionQualityClaimDto dto, CancellationToken ct = default)
    {
        var claim = await db.PartQualityClaims
            .FirstOrDefaultAsync(c => c.TenantId == tenant.OrgId && c.Id == claimId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy phiếu khiếu nại chất lượng ID {claimId}.");

        var next = (dto.NextStatus ?? "").Trim();
        var allowed = claim.Status switch
        {
            "Submitted" => new[] { "Inspecting", "Rejected" },
            "Inspecting" => new[] { "Approved", "Rejected" },
            "Approved" => new[] { "Settled" },
            _ => Array.Empty<string>()
        };

        var matchedNext = allowed.FirstOrDefault(s => s.Equals(next, StringComparison.OrdinalIgnoreCase));
        if (matchedNext is null)
            throw new InvalidOperationException($"Không thể chuyển trạng thái khiếu nại {claim.ClaimCode} từ '{claim.Status}' sang '{next}'.");

        if (matchedNext is "Approved" or "Rejected" or "Settled")
        {
            actor.EnsureRole($"Chuyển trạng thái khiếu nại sang {matchedNext}", "PurchasingManager", "WarehouseManager", "ChiefAccountant");
            actor.EnsureMakerNotChecker(claim.CreatedBy, $"Khiếu nại chất lượng {claim.ClaimCode}");
        }
        else
        {
            actor.EnsureRole("Tiếp nhận giám định khiếu nại", "WarehouseManager", "PurchasingManager", "Staff");
        }

        claim.Status = matchedNext;
        if (!string.IsNullOrWhiteSpace(dto.ResolutionNotes))
            claim.ResolutionNotes = dto.ResolutionNotes.Trim();

        await db.SaveChangesAsync(ct);
        return claim;
    }

    public async Task<bool> DeleteQualityClaimAsync(long claimId, CancellationToken ct = default)
    {
        actor.EnsureRole("Xóa phiếu khiếu nại chất lượng", "PurchasingManager", "WarehouseManager");

        var claim = await db.PartQualityClaims
            .FirstOrDefaultAsync(c => c.TenantId == tenant.OrgId && c.Id == claimId, ct);
        if (claim is null) return false;

        if (claim.Status is not ("Submitted" or "Rejected"))
            throw new InvalidOperationException($"Chỉ được xóa khiếu nại ở trạng thái Submitted hoặc Rejected (hiện tại: {claim.Status}).");

        db.PartQualityClaims.Remove(claim);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<PartRecallCampaign>> ListRecallCampaignsAsync(string? status = null, CancellationToken ct = default)
    {
        var q = db.PartRecallCampaigns.AsNoTracking().Where(r => r.TenantId == tenant.OrgId);
        if (!string.IsNullOrWhiteSpace(status))
            q = q.Where(r => r.Status == status.Trim());

        return await q.OrderByDescending(r => r.IssuedDate).ToListAsync(ct);
    }

    public async Task<object?> GetRecallCampaignDetailAsync(string key, CancellationToken ct = default)
    {
        var k = key.Trim();
        PartRecallCampaign? campaign = null;
        if (long.TryParse(k, out var id))
            campaign = await db.PartRecallCampaigns.AsNoTracking().FirstOrDefaultAsync(r => r.TenantId == tenant.OrgId && r.Id == id, ct);
        campaign ??= await db.PartRecallCampaigns.AsNoTracking().FirstOrDefaultAsync(r => r.TenantId == tenant.OrgId && r.RecallCode == k, ct);
        if (campaign is null) return null;

        var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Id == campaign.PartId, ct);
        var allBins = await db.PartBinBalances.AsNoTracking()
            .Where(b => b.OrgId == tenant.OrgId && b.PartSku == campaign.PartCode && b.QtyOnHand > 0)
            .ToListAsync(ct);
        var affectedBins = allBins.Where(b => MatchesLotPattern(b.LotNo, campaign.AffectedLotPattern)).ToList();
        var allLots = await db.PartLots.AsNoTracking()
            .Where(l => l.OrgId == tenant.OrgId && l.PartSku == campaign.PartCode)
            .ToListAsync(ct);
        var affectedLots = allLots.Where(l => MatchesLotPattern(l.LotNo, campaign.AffectedLotPattern)).ToList();
        var movements = await db.StockMovements.AsNoTracking()
            .Where(m => m.OrgId == tenant.OrgId && m.RefNo == campaign.RecallCode)
            .OrderByDescending(m => m.At)
            .ToListAsync(ct);
        var quarantineWarehouse = campaign.QuarantineWarehouseId.HasValue
            ? await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.OrgId == tenant.OrgId && w.Id == campaign.QuarantineWarehouseId.Value, ct)
            : await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.OrgId == tenant.OrgId && w.WarehouseType == "Quarantine", ct);

        return new { campaign, part, affectedBins, affectedLots, movements, quarantineWarehouse };
    }

    public async Task<PartRecallCampaign> CreateRecallCampaignAsync(CreateRecallCampaignDto dto, CancellationToken ct = default)
    {
        actor.EnsureRole("Khởi tạo chiến dịch thu hồi phụ tùng theo lô", "WarehouseManager", "PurchasingManager");

        if (string.IsNullOrWhiteSpace(dto.Title))
            throw new InvalidOperationException("Vui lòng nhập tiêu đề chiến dịch thu hồi.");
        if (string.IsNullOrWhiteSpace(dto.AffectedLotPattern))
            throw new InvalidOperationException("Vui lòng nhập mẫu số lô bị ảnh hưởng (AffectedLotPattern).");

        var severity = string.IsNullOrWhiteSpace(dto.Severity) ? "Cao" : dto.Severity.Trim();
        if (!ValidSeverities.Contains(severity))
            throw new InvalidOperationException("Mức độ nghiêm trọng không hợp lệ (chỉ chấp nhận: Cao, Trung bình, Thấp).");

        var part = await db.Parts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Id == dto.PartId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy phụ tùng ID {dto.PartId}.");

        var pattern = dto.AffectedLotPattern.Trim();
        var matchingBalances = await db.PartBinBalances.AsNoTracking()
            .Where(b => b.OrgId == tenant.OrgId && b.PartSku == part.Sku && b.QtyOnHand > 0)
            .ToListAsync(ct);

        var affectedQty = matchingBalances
            .Where(b => MatchesLotPattern(b.LotNo, pattern))
            .Sum(b => b.QtyOnHand);

        var code = await ledger.NextSequenceAsync("RCL", ct: ct);
        var campaign = new PartRecallCampaign
        {
            TenantId = tenant.OrgId,
            RecallCode = code,
            Title = dto.Title.Trim(),
            PartId = part.Id,
            PartCode = part.Sku,
            AffectedLotPattern = pattern,
            Severity = ValidSeverities.First(s => s.Equals(severity, StringComparison.OrdinalIgnoreCase)),
            IssuedDate = DateTime.UtcNow,
            Status = "Active",
            QuarantineWarehouseId = dto.QuarantineWarehouseId,
            AffectedQty = affectedQty,
            QuarantinedQty = 0,
            Notes = dto.Notes?.Trim()
        };

        db.PartRecallCampaigns.Add(campaign);
        await db.SaveChangesAsync(ct);
        return campaign;
    }

    public async Task<RecallQuarantineResultDto> QuarantineAffectedStockAsync(long recallId, CancellationToken ct = default)
    {
        actor.EnsureRole("Cách ly tồn kho thu hồi theo lô", "WarehouseManager", "PurchasingManager");

        var recall = await db.PartRecallCampaigns
            .FirstOrDefaultAsync(r => r.TenantId == tenant.OrgId && r.Id == recallId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy chiến dịch thu hồi ID {recallId}.");

        var part = await db.Parts
            .FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Id == recall.PartId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy phụ tùng ID {recall.PartId}.");

        string? quarantineWhCode = null;
        if (recall.QuarantineWarehouseId.HasValue)
        {
            quarantineWhCode = await db.Warehouses.AsNoTracking()
                .Where(w => w.OrgId == tenant.OrgId && w.Id == recall.QuarantineWarehouseId.Value)
                .Select(w => w.Code)
                .FirstOrDefaultAsync(ct);
        }
        quarantineWhCode ??= await db.Warehouses.AsNoTracking()
            .Where(w => w.OrgId == tenant.OrgId && w.WarehouseType == "Quarantine")
            .Select(w => w.Code)
            .FirstOrDefaultAsync(ct) ?? part.WarehouseCode;

        var goodBalances = await db.PartBinBalances
            .AsNoTracking()
            .Where(b => b.OrgId == tenant.OrgId && b.PartSku == part.Sku && b.StockCondition == "Good" && b.QtyOnHand > 0)
            .ToListAsync(ct);

        var matchedBalances = goodBalances
            .Where(b => MatchesLotPattern(b.LotNo, recall.AffectedLotPattern))
            .ToList();

        var partLots = await db.PartLots
            .Where(l => l.OrgId == tenant.OrgId && l.PartSku == part.Sku)
            .ToListAsync(ct);

        int lotsQuarantined = 0;
        foreach (var lot in partLots.Where(l => MatchesLotPattern(l.LotNo, recall.AffectedLotPattern)))
        {
            if (lot.Status != "Quarantine")
            {
                lot.Status = "Quarantine";
                lotsQuarantined++;
            }
        }
        await db.SaveChangesAsync(ct);

        int totalQuarantined = 0;
        foreach (var bal in matchedBalances)
        {
            var moveQty = bal.QtyOnHand;
            if (moveQty <= 0) continue;

            // Giảm tồn khả dụng (Good) và giải phóng giữ chỗ nếu có trên lô lỗi
            await ledger.ApplyStockAsync(
                part,
                bal.WarehouseCode,
                bal.BinCode,
                bal.LotNo,
                "Good",
                qtyDelta: -moveQty,
                reservedDelta: -bal.QtyReserved,
                movementType: "RECALL_QUARANTINE_OUT",
                unitCost: part.CostPrice,
                refNo: recall.RecallCode,
                note: $"Cách ly thu hồi theo chiến dịch {recall.RecallCode} (Lô {bal.LotNo})",
                bypassBinLock: true,
                ct: ct);

            // Chuyển sang tồn cách ly (Quarantine)
            await ledger.ApplyStockAsync(
                part,
                quarantineWhCode,
                "Q-RECALL",
                bal.LotNo,
                "Quarantine",
                qtyDelta: moveQty,
                reservedDelta: 0,
                movementType: "RECALL_QUARANTINE_IN",
                unitCost: part.CostPrice,
                refNo: recall.RecallCode,
                note: $"Nhập kho cách ly thu hồi {recall.RecallCode} (Lô {bal.LotNo})",
                bypassBinLock: true,
                ct: ct);

            totalQuarantined += moveQty;
        }

        recall.QuarantinedQty += totalQuarantined;
        if (recall.AffectedQty < recall.QuarantinedQty)
            recall.AffectedQty = recall.QuarantinedQty;

        await db.SaveChangesAsync(ct);
        return new RecallQuarantineResultDto(recall, lotsQuarantined, totalQuarantined, quarantineWhCode);
    }

    public async Task<ExpiryCheckResultDto> CheckExpiryBlockedAsync(long partId, string lotNumber, CancellationToken ct = default)
    {
        var part = await db.Parts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Id == partId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy phụ tùng ID {partId}.");

        var normLot = (lotNumber ?? "").Trim();
        var lot = await db.PartLots.AsNoTracking()
            .FirstOrDefaultAsync(l => l.OrgId == tenant.OrgId && l.PartSku == part.Sku && l.LotNo == normLot, ct);

        var activeRecalls = await db.PartRecallCampaigns.AsNoTracking()
            .Where(r => r.TenantId == tenant.OrgId && r.PartId == part.Id && r.Status == "Active")
            .ToListAsync(ct);
        var hitRecall = activeRecalls.FirstOrDefault(r => MatchesLotPattern(normLot, r.AffectedLotPattern));

        var nowUtc = DateTime.UtcNow;
        bool expired = lot is not null && ((lot.ExpiryDate.HasValue && lot.ExpiryDate.Value < nowUtc)
            || string.Equals(lot.Status, "Expired", StringComparison.OrdinalIgnoreCase));
        bool quarantined = lot is not null && string.Equals(lot.Status, "Quarantine", StringComparison.OrdinalIgnoreCase);

        if (hitRecall is not null)
        {
            return new ExpiryCheckResultDto(
                part.Id, part.Sku, normLot, true, "Recalled", lot?.ExpiryDate, true, hitRecall.RecallCode,
                $"CHẶN XUẤT: Lô '{normLot}' thuộc diện thu hồi {hitRecall.RecallCode} ({hitRecall.Title}).");
        }

        if (expired)
        {
            return new ExpiryCheckResultDto(
                part.Id, part.Sku, normLot, true, "Expired", lot!.ExpiryDate, false, null,
                $"CHẶN XUẤT FEFO: Lô '{normLot}' của {part.Sku} đã hết hạn sử dụng ({lot.ExpiryDate:dd/MM/yyyy}).");
        }

        if (quarantined)
        {
            return new ExpiryCheckResultDto(
                part.Id, part.Sku, normLot, true, "Quarantine", lot!.ExpiryDate, false, null,
                $"CHẶN XUẤT: Lô '{normLot}' của {part.Sku} đang ở trạng thái cách ly (Quarantine).");
        }

        return new ExpiryCheckResultDto(
            part.Id, part.Sku, normLot, false, lot?.Status ?? "Active", lot?.ExpiryDate, false, null,
            lot?.ExpiryDate.HasValue == true
                ? $"Hợp lệ xuất kho (HSD: {lot.ExpiryDate.Value:dd/MM/yyyy})."
                : "Hợp lệ xuất kho (không giới hạn hạn sử dụng).");
    }

    // =================================================================
    // 5. FITMENT CRUD & VIN / OEM / AFTERMARKET SEARCH
    // =================================================================

    public async Task<IReadOnlyList<PartFitment>> ListFitmentsAsync(string? partSku = null, long? vehicleModelId = null, CancellationToken ct = default)
    {
        var q = db.PartFitments.AsNoTracking().Where(f => f.OrgId == tenant.OrgId);
        if (!string.IsNullOrWhiteSpace(partSku))
        {
            var sku = partSku.Trim().ToUpperInvariant();
            q = q.Where(f => f.PartSku == sku);
        }
        if (vehicleModelId.HasValue)
            q = q.Where(f => f.VehicleModelId == vehicleModelId.Value);

        return await q.AsNoTracking().OrderBy(f => f.PartSku).ThenBy(f => f.ModelLabel).ToListAsync(ct);
    }

    public async Task<PartFitment> UpsertFitmentAsync(P2UpsertFitmentDto dto, CancellationToken ct = default)
    {
        actor.EnsureRole("Cập nhật tương thích dòng xe (Fitment)", "WarehouseManager", "PurchasingManager", "SalesManager");

        if (string.IsNullOrWhiteSpace(dto.PartSku))
            throw new InvalidOperationException("Vui lòng nhập mã phụ tùng (PartSku).");
        if (dto.QtyPerVehicle <= 0)
            throw new InvalidOperationException("Số lượng phụ tùng trên mỗi xe (QtyPerVehicle) phải lớn hơn 0.");

        var normSku = dto.PartSku.Trim().ToUpperInvariant();
        var partExists = await db.Parts.AsNoTracking()
            .AnyAsync(p => p.OrgId == tenant.OrgId && p.Sku == normSku, ct);
        if (!partExists)
            throw new InvalidOperationException($"Không tìm thấy phụ tùng có mã SKU '{normSku}'.");

        var vm = await db.VehicleModels.AsNoTracking()
            .FirstOrDefaultAsync(v => v.OrgId == tenant.OrgId && v.Id == dto.VehicleModelId, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy dòng xe ID {dto.VehicleModelId}.");

        var label = string.IsNullOrWhiteSpace(dto.ModelLabel)
            ? $"{vm.Brand} {vm.ModelName} ({vm.YearFrom}-{vm.YearTo})"
            : dto.ModelLabel.Trim();

        PartFitment? entity = null;
        if (dto.Id.HasValue && dto.Id.Value > 0)
        {
            entity = await db.PartFitments
                .FirstOrDefaultAsync(f => f.OrgId == tenant.OrgId && f.Id == dto.Id.Value, ct)
                ?? throw new InvalidOperationException($"Không tìm thấy bản ghi Fitment ID {dto.Id.Value}.");
        }
        else
        {
            entity = await db.PartFitments.FirstOrDefaultAsync(
                f => f.OrgId == tenant.OrgId && f.PartSku == normSku && f.VehicleModelId == vm.Id, ct);
        }

        if (entity is null)
        {
            entity = new PartFitment
            {
                OrgId = tenant.OrgId,
                PartSku = normSku,
                VehicleModelId = vm.Id,
                ModelLabel = label,
                PositionNote = (dto.PositionNote ?? "").Trim(),
                QtyPerVehicle = dto.QtyPerVehicle
            };
            db.PartFitments.Add(entity);
        }
        else
        {
            entity.PartSku = normSku;
            entity.VehicleModelId = vm.Id;
            entity.ModelLabel = label;
            entity.PositionNote = (dto.PositionNote ?? "").Trim();
            entity.QtyPerVehicle = dto.QtyPerVehicle;
        }

        await db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<bool> DeleteFitmentAsync(long id, CancellationToken ct = default)
    {
        actor.EnsureRole("Xóa tương thích dòng xe (Fitment)", "WarehouseManager", "PurchasingManager", "SalesManager");

        var entity = await db.PartFitments
            .FirstOrDefaultAsync(f => f.OrgId == tenant.OrgId && f.Id == id, ct);
        if (entity is null) return false;

        db.PartFitments.Remove(entity);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<VinOemSearchResultDto> SearchByVinOrOemAsync(string query, CancellationToken ct = default)
    {
        var raw = (query ?? "").Trim();
        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException("Vui lòng nhập số VIN, mã OEM, mã phụ tùng hoặc tên dòng xe cần tra cứu.");

        var upper = raw.ToUpperInvariant();

        var allVehicles = await db.VehicleModels.AsNoTracking()
            .Where(v => v.OrgId == tenant.OrgId)
            .ToListAsync(ct);

        var matchedVehicles = allVehicles
            .Where(v =>
                (!string.IsNullOrWhiteSpace(v.VinPrefix) && (
                    upper.StartsWith(v.VinPrefix.ToUpperInvariant(), StringComparison.OrdinalIgnoreCase)
                    || v.VinPrefix.ToUpperInvariant().Contains(upper, StringComparison.OrdinalIgnoreCase)))
                || v.ModelName.Contains(raw, StringComparison.OrdinalIgnoreCase)
                || v.Brand.Contains(raw, StringComparison.OrdinalIgnoreCase)
                || v.EngineCode.Contains(raw, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var matchedVehicleIds = matchedVehicles.Select(v => v.Id).ToHashSet();

        var allFitments = await db.PartFitments.AsNoTracking()
            .Where(f => f.OrgId == tenant.OrgId)
            .ToListAsync(ct);

        var fitmentSkus = allFitments
            .Where(f => matchedVehicleIds.Contains(f.VehicleModelId)
                || f.ModelLabel.Contains(raw, StringComparison.OrdinalIgnoreCase))
            .Select(f => f.PartSku)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var allSupersessions = await db.PartSupersessions.AsNoTracking()
            .Where(s => s.OrgId == tenant.OrgId)
            .ToListAsync(ct);

        var relatedSupersessions = allSupersessions
            .Where(s => s.OldSku.Contains(upper, StringComparison.OrdinalIgnoreCase)
                || s.NewSku.Contains(upper, StringComparison.OrdinalIgnoreCase)
                || fitmentSkus.Contains(s.OldSku)
                || fitmentSkus.Contains(s.NewSku))
            .ToList();

        var supersessionSkus = relatedSupersessions
            .SelectMany(s => new[] { s.OldSku, s.NewSku })
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var allParts = await db.Parts.AsNoTracking()
            .Where(p => p.OrgId == tenant.OrgId)
            .ToListAsync(ct);

        var fitmentsBySku = allFitments
            .GroupBy(f => f.PartSku, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.ModelLabel).Distinct().ToList(), StringComparer.OrdinalIgnoreCase);

        var hits = new List<VinOemPartHitDto>();
        foreach (var p in allParts)
        {
            string? source = null;
            if (string.Equals(p.Sku, upper, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(p.OemCode) && string.Equals(p.OemCode, upper, StringComparison.OrdinalIgnoreCase)))
                source = "OEM/SKU chính xác";
            else if (p.Sku.Contains(upper, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(p.OemCode) && p.OemCode.Contains(upper, StringComparison.OrdinalIgnoreCase)))
                source = "OEM/Aftermarket gần đúng";
            else if (fitmentSkus.Contains(p.Sku))
                source = "Tương thích VIN / Dòng xe";
            else if (supersessionSkus.Contains(p.Sku))
                source = "Mã thay thế (Supersession)";
            else if (p.Name.Contains(raw, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(p.CompatibleModels) && p.CompatibleModels.Contains(raw, StringComparison.OrdinalIgnoreCase)))
                source = "Tên / Dòng xe tương thích";

            if (source is not null)
            {
                hits.Add(new VinOemPartHitDto(
                    p.Id,
                    p.Sku,
                    p.OemCode,
                    p.Name,
                    p.Category,
                    p.Price,
                    p.StockQty,
                    p.SupersededBySku,
                    source,
                    fitmentsBySku.GetValueOrDefault(p.Sku, [])));
            }
        }

        return new VinOemSearchResultDto(raw, matchedVehicles, hits, relatedSupersessions);
    }

    // =================================================================
    // 6. ISSUED TT78 E-INVOICE (DB-PERSISTED)
    // =================================================================

    public async Task<IReadOnlyList<IssuedEInvoice>> ListIssuedEInvoicesAsync(string? status = null, CancellationToken ct = default)
    {
        var q = db.IssuedEInvoices.AsNoTracking().Where(e => e.TenantId == tenant.OrgId);
        if (!string.IsNullOrWhiteSpace(status))
            q = q.Where(e => e.Status == status.Trim());

        return await q.OrderByDescending(e => e.IssuedAt).ToListAsync(ct);
    }

    public async Task<object?> GetIssuedEInvoiceDetailAsync(string key, CancellationToken ct = default)
    {
        var k = key.Trim();
        IssuedEInvoice? inv = null;
        if (long.TryParse(k, out var id))
            inv = await db.IssuedEInvoices.AsNoTracking().FirstOrDefaultAsync(e => e.TenantId == tenant.OrgId && e.Id == id, ct);
        inv ??= await db.IssuedEInvoices.AsNoTracking().FirstOrDefaultAsync(e => e.TenantId == tenant.OrgId && e.InvoiceNo == k, ct);
        if (inv is null) return null;

        var cert = inv.OrgCertId.HasValue
            ? await db.OrgDigitalCerts.AsNoTracking().FirstOrDefaultAsync(c => c.OrgId == tenant.OrgId && c.Id == inv.OrgCertId.Value, ct)
            : await db.OrgDigitalCerts.AsNoTracking().FirstOrDefaultAsync(c => c.OrgId == tenant.OrgId && c.IsDefault, ct);
        var config = inv.EInvoiceConfigId.HasValue
            ? await db.EInvoiceSysConfigs.AsNoTracking().FirstOrDefaultAsync(c => c.OrgId == tenant.OrgId && c.Id == inv.EInvoiceConfigId.Value, ct)
            : await db.EInvoiceSysConfigs.AsNoTracking().FirstOrDefaultAsync(c => c.OrgId == tenant.OrgId, ct);
        var salesInvoice = inv.SalesInvoiceId.HasValue
            ? await db.SalesInvoices.AsNoTracking().FirstOrDefaultAsync(s => s.OrgId == tenant.OrgId && s.Id == inv.SalesInvoiceId.Value, ct)
            : null;
        var order = inv.B2BOrderId.HasValue
            ? await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.OrgId == tenant.OrgId && o.Id == inv.B2BOrderId.Value, ct)
            : (salesInvoice is not null ? await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.OrgId == tenant.OrgId && o.OrderNo == salesInvoice.OrderNo, ct) : null);

        var parsedLines = ParseXmlInvoiceLines(inv.XmlPayload);
        if (parsedLines.Count == 0 && order is not null)
        {
            var ol = await db.OrderLines.AsNoTracking().Where(l => l.OrgId == tenant.OrgId && l.OrderId == order.Id).ToListAsync(ct);
            parsedLines = ol.Select((x, idx) => (object)new
            {
                stt = idx + 1,
                partSku = x.Sku,
                partName = x.Name,
                unit = "Cái",
                qty = x.Qty,
                unitPrice = x.UnitPrice,
                lineTotal = x.LineTotal,
                vatRate = "8%"
            }).ToList();
        }

        var (xmlChecks, passedAll) = InspectTt78Xml(inv.XmlPayload, inv.FormNo, inv.InvoiceSeries);
        return new
        {
            invoice = inv,
            lines = parsedLines,
            xmlChecks,
            passedAll,
            cert,
            config,
            salesInvoice,
            order
        };
    }

    private static List<object> ParseXmlInvoiceLines(string? xml)
    {
        var list = new List<object>();
        if (string.IsNullOrWhiteSpace(xml)) return list;
        try
        {
            var doc = System.Xml.Linq.XDocument.Parse(xml);
            var nodes = doc.Descendants("HHDVu").ToList();
            int idx = 1;
            foreach (var n in nodes)
            {
                decimal.TryParse(n.Element("SLuong")?.Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var qty);
                decimal.TryParse(n.Element("DGia")?.Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var price);
                decimal.TryParse(n.Element("ThTien")?.Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var total);
                list.Add(new
                {
                    stt = int.TryParse(n.Element("STT")?.Value, out var s) ? s : idx,
                    partSku = n.Element("MHHDVu")?.Value ?? "",
                    partName = n.Element("THHDVu")?.Value ?? "",
                    unit = n.Element("DVTinh")?.Value ?? "Cái",
                    qty,
                    unitPrice = price,
                    lineTotal = total,
                    vatRate = n.Element("TSuat")?.Value ?? "8%"
                });
                idx++;
            }
        }
        catch (Exception ex) { Console.Error.WriteLine($"[MiniParts] P2EnterpriseService XML line parse fallback: {ex.Message}"); }
        return list;
    }

    private static (List<object> Checks, bool PassedAll) InspectTt78Xml(string? xml, string expectedFormNo, string expectedSeries)
    {
        var results = new List<(string Name, bool Ok)>();
        System.Xml.Linq.XDocument? doc = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(xml))
                doc = System.Xml.Linq.XDocument.Parse(xml);
            results.Add(("Cấu trúc XML hợp lệ (<HDon>)", doc?.Root?.Name.LocalName == "HDon"));
        }
        catch
        {
            results.Add(("Cấu trúc XML hợp lệ (<HDon>)", false));
        }

        var dl = doc?.Root?.Element("DLHDon");
        var tt = dl?.Element("TTChung");
        var nd = dl?.Element("NDHDon");
        var pban = tt?.Element("PBan")?.Value.Trim() ?? "";
        results.Add(("Phiên bản chuẩn Thông tư 78 (<PBan> 2.1.0/2.0.1)", pban is "2.1.0" or "2.0.1"));
        results.Add(("Mẫu số & Ký hiệu (<KHMSHDon>/<KHHDon>)", !string.IsNullOrWhiteSpace(tt?.Element("KHMSHDon")?.Value) && !string.IsNullOrWhiteSpace(tt?.Element("KHHDon")?.Value)));
        results.Add(("Thông tin Bên bán (<NBan>/<MST>)", !string.IsNullOrWhiteSpace(nd?.Element("NBan")?.Element("Ten")?.Value) && !string.IsNullOrWhiteSpace(nd?.Element("NBan")?.Element("MST")?.Value)));
        results.Add(("Thông tin Bên mua (<NMua>/<MST>)", !string.IsNullOrWhiteSpace(nd?.Element("NMua")?.Element("Ten")?.Value)));
        results.Add(("Chi tiết hàng hóa dịch vụ (<DSHHDVu>/<HHDVu>)", nd?.Element("DSHHDVu")?.Elements("HHDVu").Any() == true));
        results.Add(("Tổng tiền thanh toán & Bằng chữ (<TToan>)", !string.IsNullOrWhiteSpace(nd?.Element("TToan")?.Element("TgTTTBSo")?.Value)));
        var hasSig = doc?.Root?.Element("DSCKS")?.Descendants("DigestValue").Any(x => !string.IsNullOrWhiteSpace(x.Value)) == true;
        results.Add(("Chữ ký số XAdES-BES (<DSCKS>/<DigestValue>)", hasSig));

        var checks = results.Select(r => (object)new { name = r.Name, ok = r.Ok }).ToList();
        return (checks, results.All(r => r.Ok));
    }

    public async Task<IssuedEInvoice> IssueEInvoiceAsync(CreateIssuedEInvoiceDto dto, CancellationToken ct = default)
    {
        actor.EnsureRole("Phát hành hóa đơn điện tử TT78", "ChiefAccountant", "SalesManager");

        if (string.IsNullOrWhiteSpace(dto.BuyerName))
            throw new InvalidOperationException("Vui lòng nhập tên đơn vị mua hàng trên hóa đơn điện tử.");
        if (dto.Subtotal < 0 || dto.VatAmount < 0)
            throw new InvalidOperationException("Tiền hàng và thuế GTGT không được âm.");

        var cfg = await db.EInvoiceSysConfigs.AsNoTracking()
            .FirstOrDefaultAsync(c => c.OrgId == tenant.OrgId, ct);
        var cert = await db.OrgDigitalCerts.AsNoTracking()
            .Where(c => c.OrgId == tenant.OrgId && c.Status == "Active")
            .OrderByDescending(c => c.IsDefault)
            .FirstOrDefaultAsync(ct);

        var formNo = string.IsNullOrWhiteSpace(dto.FormNo) ? (cfg?.InvoiceFormNo ?? "1") : dto.FormNo.Trim();
        var series = string.IsNullOrWhiteSpace(dto.InvoiceSeries) ? (cfg?.InvoiceSerial ?? "C26TPT") : dto.InvoiceSeries.Trim();
        var invNo = await ledger.NextSequenceAsync("EINV", ct: ct);

        decimal subtotal = dto.Subtotal;
        decimal vatAmount = dto.VatAmount;
        var sbLines = new StringBuilder();
        if (dto.Lines is { Count: > 0 })
        {
            subtotal = 0m;
            vatAmount = 0m;
            int stt = 1;
            foreach (var l in dto.Lines)
            {
                var qty = Math.Max(1, l.Qty);
                var lineSub = Math.Round(qty * l.UnitPrice, 0);
                var lineVat = Math.Round(lineSub * l.VatRate / 100m, 0);
                subtotal += lineSub;
                vatAmount += lineVat;
                sbLines.AppendLine($"""
                        <HHDVu>
                          <TChat>1</TChat>
                          <STT>{stt++}</STT>
                          <MHHDVu>{System.Security.SecurityElement.Escape(l.PartSku.Trim())}</MHHDVu>
                          <THHDVu>{System.Security.SecurityElement.Escape(l.PartName.Trim())}</THHDVu>
                          <DVTinh>{System.Security.SecurityElement.Escape(string.IsNullOrWhiteSpace(l.Unit) ? "Cái" : l.Unit.Trim())}</DVTinh>
                          <SLuong>{qty}</SLuong>
                          <DGia>{l.UnitPrice:0}</DGia>
                          <ThTien>{lineSub:0}</ThTien>
                          <TSuat>{l.VatRate}%</TSuat>
                        </HHDVu>
                """);
            }
        }
        else
        {
            sbLines.AppendLine($"""
                    <HHDVu>
                      <TChat>1</TChat>
                      <STT>1</STT>
                      <MHHDVu>PT-TONGHOP</MHHDVu>
                      <THHDVu>Phụ tùng chính hãng theo chứng từ</THHDVu>
                      <DVTinh>Lô</DVTinh>
                      <SLuong>1</SLuong>
                      <DGia>{subtotal:0}</DGia>
                      <ThTien>{subtotal:0}</ThTien>
                      <TSuat>8%</TSuat>
                    </HHDVu>
            """);
        }

        var total = Math.Round(subtotal + vatAmount, 0);
        var nowUtc = DateTime.UtcNow;
        var preHash = SHA256.HashData(Encoding.UTF8.GetBytes($"{invNo}|{series}|{subtotal:0}|{vatAmount:0}|{total:0}|{cert?.SerialNumber ?? "NO-CERT"}"));
        var sha256Hex = Convert.ToHexString(preHash);
        var digestBase64 = Convert.ToBase64String(preHash);
        var cqtCode = dto.AutoSign ? $"M1-{nowUtc:yy}-{series}-{sha256Hex[..12]}" : "";

        var xml = $"""
            <?xml version="1.0" encoding="utf-8"?>
            <HDon>
              <DLHDon Id="HDon-{invNo}">
                <TTChung>
                  <PBan>2.1.0</PBan>
                  <THDon>HÓA ĐƠN GIÁ TRỊ GIA TĂNG</THDon>
                  <KHMSHDon>{formNo}</KHMSHDon>
                  <KHHDon>{series}</KHHDon>
                  <SHDon>{invNo}</SHDon>
                  <NLap>{nowUtc:yyyy-MM-dd}</NLap>
                  <DVTTe>VND</DVTTe>
                  <TGia>1</TGia>
                </TTChung>
                <NDHDon>
                  <NBan>
                    <Ten>{System.Security.SecurityElement.Escape(cfg?.SellerName ?? "Công ty Phân phối Phụ tùng Chính hãng VinaCore")}</Ten>
                    <MST>{System.Security.SecurityElement.Escape(cfg?.SellerTaxCode ?? "0108123499")}</MST>
                    <DChi>{System.Security.SecurityElement.Escape(cfg?.SellerAddress ?? "KCN Bắc Thăng Long, Đông Anh, Hà Nội")}</DChi>
                  </NBan>
                  <NMua>
                    <Ten>{System.Security.SecurityElement.Escape(dto.BuyerName.Trim())}</Ten>
                    <MST>{System.Security.SecurityElement.Escape((dto.BuyerTaxCode ?? "").Trim())}</MST>
                    <DChi>{System.Security.SecurityElement.Escape((dto.BuyerAddress ?? "").Trim())}</DChi>
                  </NMua>
                  <DSHHDVu>
            {sbLines.ToString().TrimEnd()}
                  </DSHHDVu>
                  <TToan>
                    <TgTCThue>{subtotal:0}</TgTCThue>
                    <TgTThue>{vatAmount:0}</TgTThue>
                    <TgTTTBSo>{total:0}</TgTTTBSo>
                    <TgTTTBChu>{total:N0} đồng chẵn</TgTTTBChu>
                  </TToan>
                </NDHDon>
              </DLHDon>
              <DSCKS>
                <NBan>
                  <Signature Id="Sig-XAdES-BES">
                    <SignedInfo>
                      <DigestMethod>http://www.w3.org/2001/04/xmlenc#sha256</DigestMethod>
                      <DigestValue>{digestBase64}</DigestValue>
                      <SigningCertificate>
                        <SerialNumber>{System.Security.SecurityElement.Escape(cert?.SerialNumber ?? "540108123499002026A1")}</SerialNumber>
                        <IssuerCA>{System.Security.SecurityElement.Escape(cert?.IssuerCa ?? "VNPT-CA")}</IssuerCA>
                      </SigningCertificate>
                    </SignedInfo>
                  </Signature>
                </NBan>
              </DSCKS>
            </HDon>
            """;

        var einv = new IssuedEInvoice
        {
            TenantId = tenant.OrgId,
            InvoiceNo = invNo,
            InvoiceSeries = series,
            FormNo = formNo,
            SalesInvoiceId = dto.SalesInvoiceId,
            B2BOrderId = dto.B2BOrderId,
            BuyerName = dto.BuyerName.Trim(),
            BuyerTaxCode = (dto.BuyerTaxCode ?? "").Trim(),
            BuyerAddress = (dto.BuyerAddress ?? "").Trim(),
            OrgCertId = cert?.Id,
            EInvoiceConfigId = cfg?.Id,
            Subtotal = subtotal,
            VatAmount = vatAmount,
            TotalAmount = total,
            TaxAuthorityCode = cqtCode,
            Status = dto.AutoSign ? "Accepted" : "Draft",
            XmlPayload = xml,
            SignedHashSha256 = sha256Hex,
            IssuedBy = actor.ActorId,
            IssuedAt = nowUtc
        };

        db.IssuedEInvoices.Add(einv);
        await db.SaveChangesAsync(ct);
        return einv;
    }

    public async Task<IssuedEInvoice> CancelIssuedEInvoiceAsync(long id, string? reason = null, CancellationToken ct = default)
    {
        actor.EnsureRole("Hủy hóa đơn điện tử TT78", "ChiefAccountant");

        var einv = await db.IssuedEInvoices
            .FirstOrDefaultAsync(e => e.TenantId == tenant.OrgId && e.Id == id, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy hóa đơn điện tử ID {id}.");

        if (einv.Status == "Cancelled")
            throw new InvalidOperationException($"Hóa đơn điện tử {einv.InvoiceNo} đã bị hủy trước đó.");

        einv.Status = "Cancelled";
        await db.SaveChangesAsync(ct);
        return einv;
    }

    // =================================================================
    // PRIVATE HELPERS
    // =================================================================

    private static bool MatchesLotPattern(string lotNumber, string pattern)
    {
        if (string.IsNullOrWhiteSpace(lotNumber) || string.IsNullOrWhiteSpace(pattern))
            return false;

        var p = pattern.Trim();
        var l = lotNumber.Trim();
        if (p == "*") return true;

        if (p.Contains('*') || p.Contains('?'))
        {
            var regex = "^" + Regex.Escape(p).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return Regex.IsMatch(l, regex, RegexOptions.IgnoreCase);
        }

        return l.Contains(p, StringComparison.OrdinalIgnoreCase);
    }
}
