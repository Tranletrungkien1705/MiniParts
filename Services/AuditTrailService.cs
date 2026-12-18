using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;

namespace MiniParts.Services;

public sealed record AuditFieldChange(
    string Field,
    string Label,
    object? BeforeValue,
    object? AfterValue,
    string ChangeType); // Added | Removed | Changed

public interface IAuditTrailService
{
    Task<EntityAuditLog> RecordAuditAsync(
        string entityType,
        string entityId,
        string? entityLabel,
        string action,
        string actionLabel,
        object? before,
        object? after,
        string? note = null,
        CancellationToken ct = default);

    Task<object> QueryAuditTrailAsync(
        string? entityType = null,
        string? entityId = null,
        string? action = null,
        string? q = null,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default);

    Task<object?> GetAuditDiffAsync(long entryId, CancellationToken ct = default);
    Task<object?> PreviewRestoreAsync(long entryId, CancellationToken ct = default);
}

public sealed class AuditTrailService(
    AppDbContext db,
    ITenantContext tenant,
    IActorContext? actor = null) : IAuditTrailService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public static readonly IReadOnlyDictionary<string, string> StandardFieldLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["sku"] = "Mã SKU",
        ["oemCode"] = "Mã OEM",
        ["name"] = "Tên phụ tùng",
        ["category"] = "Nhóm hàng",
        ["unit"] = "Đơn vị tính",
        ["warehouseCode"] = "Kho hàng",
        ["locationBin"] = "Vị trí kệ Bin",
        ["compatibleModels"] = "Dòng xe tương thích",
        ["preferredSupplierCode"] = "NCC ưu tiên",
        ["supersededBySku"] = "Mã thay thế OEM",
        ["costPrice"] = "Giá vốn BQGQ",
        ["price"] = "Giá bán niêm yết",
        ["vatRate"] = "Thuế VAT (%)",
        ["stockQty"] = "Tồn kho vật lý",
        ["reservedQty"] = "Đang giữ chỗ",
        ["minStock"] = "Tồn tối thiểu (MinStock)",
        ["reorderPoint"] = "Điểm đặt lại (ROP)",
        ["maxStock"] = "Tồn tối đa (MaxStock)",
        ["safetyStock"] = "Tồn kho an toàn",
        ["leadTimeDays"] = "Lead time (ngày)",
        ["abcClass"] = "Phân loại ABC",
        ["xyzClass"] = "Phân loại XYZ",
        ["aduQty"] = "Tiêu thụ TB/ngày (ADU)",
        ["requiresCoreReturn"] = "Thu hồi xác cũ",
        ["isHazmat"] = "Hóa chất / Pin",
        ["status"] = "Trạng thái",
        ["blindCount"] = "Chế độ đếm mù",
        ["totalSystemQty"] = "Tổng tồn sổ sách",
        ["totalCountedQty"] = "Tổng thực đếm",
        ["totalVarianceQty"] = "Tổng chênh lệch SL",
        ["totalVarianceValue"] = "Giá trị chênh lệch",
        ["approvedBy"] = "Người phê duyệt",
        ["supplierCode"] = "Mã nhà cung cấp",
        ["grandTotal"] = "Tổng giá trị",
        ["note"] = "Ghi chú"
    };

    private Guid Org => tenant.OrgId;
    private readonly IActorContext _actor = actor ?? new ActorContext();

    public static Dictionary<string, object?> ToSnapshotDictionary(object? value)
    {
        if (value is null) return new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (value is Dictionary<string, object?> dict)
            return new Dictionary<string, object?>(dict, StringComparer.OrdinalIgnoreCase);

        var el = value is JsonElement je ? je : JsonSerializer.SerializeToElement(value, JsonOpts);
        if (el.ValueKind != JsonValueKind.Object)
            return new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        var res = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in el.EnumerateObject())
            res[prop.Name] = ConvertJsonElement(prop.Value);
        return res;
    }

    private static object? ConvertJsonElement(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number => el.TryGetInt64(out var l) ? l : el.GetDecimal(),
        JsonValueKind.String => el.GetString(),
        _ => JsonSerializer.Deserialize<object?>(el.GetRawText(), JsonOpts)
    };

    public static List<AuditFieldChange> ComputeFieldDiffs(
        Dictionary<string, object?> before,
        Dictionary<string, object?> after,
        IReadOnlyDictionary<string, string>? labels = null)
    {
        var map = labels ?? StandardFieldLabels;
        var keys = before.Keys.Union(after.Keys, StringComparer.OrdinalIgnoreCase).ToList();
        var changes = new List<AuditFieldChange>();

        foreach (var key in keys)
        {
            before.TryGetValue(key, out var bVal);
            after.TryGetValue(key, out var aVal);
            var bRaw = JsonSerializer.Serialize(bVal, JsonOpts);
            var aRaw = JsonSerializer.Serialize(aVal, JsonOpts);
            if (bRaw == aRaw) continue;

            var bEmpty = bVal is null || (bVal is string bs && string.IsNullOrEmpty(bs));
            var aEmpty = aVal is null || (aVal is string @as && string.IsNullOrEmpty(@as));
            var changeType = bEmpty && !aEmpty ? "Added" : !bEmpty && aEmpty ? "Removed" : "Changed";
            var label = map.TryGetValue(key, out var lbl) ? lbl : key;
            changes.Add(new AuditFieldChange(key, label, bVal, aVal, changeType));
        }
        return changes;
    }

    public async Task<EntityAuditLog> RecordAuditAsync(
        string entityType,
        string entityId,
        string? entityLabel,
        string action,
        string actionLabel,
        object? before,
        object? after,
        string? note = null,
        CancellationToken ct = default)
    {
        var beforeDict = ToSnapshotDictionary(before);
        var afterDict = ToSnapshotDictionary(after);
        var diffs = ComputeFieldDiffs(beforeDict, afterDict);

        var row = new EntityAuditLog
        {
            OrgId = Org,
            EntityType = entityType.Trim(),
            EntityId = entityId.Trim(),
            EntityLabel = entityLabel?.Trim(),
            Action = action.Trim(),
            ActionLabel = actionLabel.Trim(),
            Actor = string.IsNullOrWhiteSpace(_actor.ActorName) ? _actor.ActorId : _actor.ActorName,
            ActorRole = _actor.Roles.Count > 0 ? string.Join(", ", _actor.Roles) : "Staff",
            BeforeJson = JsonSerializer.Serialize(beforeDict, JsonOpts),
            AfterJson = JsonSerializer.Serialize(afterDict, JsonOpts),
            FieldChangesJson = JsonSerializer.Serialize(diffs, JsonOpts),
            ChangedFieldCount = diffs.Count,
            Note = note?.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };
        db.EntityAuditLogs.Add(row);
        await db.SaveChangesAsync(ct);
        return row;
    }

    public async Task<object> QueryAuditTrailAsync(
        string? entityType = null,
        string? entityId = null,
        string? action = null,
        string? q = null,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        var query = db.EntityAuditLogs.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(entityType))
            query = query.Where(x => x.EntityType == entityType.Trim());
        if (!string.IsNullOrWhiteSpace(entityId))
        {
            var idTrim = entityId.Trim();
            query = db.Database.IsNpgsql()
                ? query.Where(x => EF.Functions.ILike(x.EntityId, idTrim))
                : query.Where(x => EF.Functions.Like(x.EntityId, idTrim));
        }
        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(x => x.Action == action.Trim());
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(x =>
                    EF.Functions.ILike(x.EntityId, kw) ||
                    (x.EntityLabel != null && EF.Functions.ILike(x.EntityLabel, kw)) ||
                    EF.Functions.ILike(x.Actor, kw) ||
                    EF.Functions.ILike(x.ActionLabel, kw) ||
                    (x.Note != null && EF.Functions.ILike(x.Note, kw)))
                : query.Where(x =>
                    EF.Functions.Like(x.EntityId, kw) ||
                    (x.EntityLabel != null && EF.Functions.Like(x.EntityLabel, kw)) ||
                    EF.Functions.Like(x.Actor, kw) ||
                    EF.Functions.Like(x.ActionLabel, kw) ||
                    (x.Note != null && EF.Functions.Like(x.Note, kw)));
        }

        var totalCount = await query.CountAsync(ct);
        pageSize = Math.Clamp(pageSize, 1, 200);
        page = Math.Max(1, page);

        var rows = await query
            .AsNoTracking()
            .OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var entityTypes = await db.EntityAuditLogs.AsNoTracking()
            .Where(x => x.OrgId == Org)
            .Select(x => x.EntityType)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(ct);

        var items = rows.Select(MapAuditEntry).ToList();
        return new
        {
            count = items.Count,
            totalCount,
            page,
            pageSize,
            totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize)),
            entityTypes,
            fieldLabels = StandardFieldLabels,
            items
        };
    }

    public async Task<object?> GetAuditDiffAsync(long entryId, CancellationToken ct = default)
    {
        var entry = await db.EntityAuditLogs.AsNoTracking()
            .FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == entryId, ct);
        if (entry is null) return null;

        var history = await db.EntityAuditLogs.AsNoTracking()
            .Where(x => x.OrgId == Org && x.EntityType == entry.EntityType && x.EntityId == entry.EntityId)
            .OrderByDescending(x => x.Id)
            .Take(25)
            .ToListAsync(ct);

        return new
        {
            entry = MapAuditEntry(entry),
            fieldLabels = StandardFieldLabels,
            history = history.Select(MapAuditEntry).ToList()
        };
    }

    public async Task<object?> PreviewRestoreAsync(long entryId, CancellationToken ct = default)
    {
        var entry = await db.EntityAuditLogs.AsNoTracking()
            .FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == entryId, ct);
        if (entry is null) return null;

        var targetSnapshot = ParseJsonDict(entry.BeforeJson);
        if (targetSnapshot.Count == 0)
            targetSnapshot = ParseJsonDict(entry.AfterJson);

        var (exists, currentSnapshot, warning) = await LoadCurrentEntitySnapshotAsync(entry.EntityType, entry.EntityId, ct);
        var restoreDiffs = ComputeFieldDiffs(currentSnapshot, targetSnapshot);
        var canRestore = exists && targetSnapshot.Count > 0 && entry.EntityType is "Part" or "ReorderRule";

        if (exists && !canRestore)
        {
            warning ??= $"Loại chứng từ '{entry.EntityType}' chỉ hỗ trợ xem đối chiếu khôi phục (chỉ đọc) để đảm bảo toàn vẹn sổ kho & kế toán.";
        }

        return new
        {
            entryId = entry.Id,
            entityType = entry.EntityType,
            entityId = entry.EntityId,
            entityLabel = entry.EntityLabel,
            action = entry.Action,
            actionLabel = entry.ActionLabel,
            exists,
            canRestore,
            warning,
            currentState = currentSnapshot,
            targetState = targetSnapshot,
            restoreDiffs,
            changedFieldCount = restoreDiffs.Count,
            fieldLabels = StandardFieldLabels,
            previewedAtUtc = DateTime.UtcNow
        };
    }

    private async Task<(bool Exists, Dictionary<string, object?> Snapshot, string? Warning)> LoadCurrentEntitySnapshotAsync(
        string entityType, string entityId, CancellationToken ct)
    {
        switch (entityType)
        {
            case "Part":
            {
                var p = await db.Parts.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == entityId, ct);
                if (p is null) return (false, new Dictionary<string, object?>(), $"Không tìm thấy phụ tùng {entityId} trong danh mục hiện tại.");
                return (true, ToSnapshotDictionary(BuildPartAuditSnapshot(p)), null);
            }
            case "ReorderRule":
            {
                var p = await db.Parts.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == entityId, ct);
                if (p is null) return (false, new Dictionary<string, object?>(), $"Không tìm thấy phụ tùng {entityId} để đối chiếu định mức ROP.");
                return (true, ToSnapshotDictionary(BuildReorderRuleAuditSnapshot(p)), null);
            }
            case "CycleCount":
            {
                var cc = await db.CycleCountSheets.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.CountNo == entityId, ct);
                if (cc is null) return (false, new Dictionary<string, object?>(), $"Không tìm thấy phiếu kiểm kê {entityId}.");
                return (true, ToSnapshotDictionary(new
                {
                    status = cc.Status.ToString(),
                    cc.WarehouseCode,
                    cc.AbcScope,
                    cc.BlindCount,
                    cc.TotalSystemQty,
                    cc.TotalCountedQty,
                    cc.TotalVarianceQty,
                    cc.TotalVarianceValue,
                    cc.ApprovedBy,
                    cc.Note
                }), null);
            }
            case "PurchaseOrder":
            {
                var po = await db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.PoNo == entityId, ct);
                if (po is null) return (false, new Dictionary<string, object?>(), $"Không tìm thấy đơn mua hàng {entityId}.");
                return (true, ToSnapshotDictionary(new
                {
                    status = po.Status.ToString(),
                    po.SupplierCode,
                    po.WarehouseCode,
                    po.GrandTotal,
                    po.ApprovedBy,
                    po.Note
                }), null);
            }
            default:
                return (false, new Dictionary<string, object?>(), $"Chưa hỗ trợ nạp trạng thái trực tiếp cho loại {entityType}.");
        }
    }

    public static object BuildPartAuditSnapshot(Part p) => new
    {
        p.Sku,
        p.OemCode,
        p.Name,
        p.Category,
        p.Unit,
        p.WarehouseCode,
        p.LocationBin,
        p.CompatibleModels,
        p.PreferredSupplierCode,
        p.SupersededBySku,
        p.CostPrice,
        p.Price,
        p.VatRate,
        p.StockQty,
        p.ReservedQty,
        p.MinStock,
        p.ReorderPoint,
        p.MaxStock,
        p.SafetyStock,
        p.LeadTimeDays,
        p.AbcClass,
        p.XyzClass,
        p.RequiresCoreReturn,
        p.IsHazmat
    };

    public static object BuildReorderRuleAuditSnapshot(Part p) => new
    {
        p.Sku,
        p.WarehouseCode,
        p.PreferredSupplierCode,
        p.MinStock,
        p.ReorderPoint,
        p.MaxStock,
        p.SafetyStock,
        p.LeadTimeDays,
        p.AbcClass,
        p.XyzClass,
        p.AduQty
    };

    private static Dictionary<string, object?> ParseJsonDict(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var doc = JsonDocument.Parse(json);
            return ToSnapshotDictionary(doc.RootElement);
        }
        catch (JsonException)
        {
            return new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static List<AuditFieldChange> ParseFieldChanges(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<AuditFieldChange>>(json, JsonOpts) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static object MapAuditEntry(EntityAuditLog e)
    {
        var before = ParseJsonDict(e.BeforeJson);
        var after = ParseJsonDict(e.AfterJson);
        var changes = ParseFieldChanges(e.FieldChangesJson);
        if (changes.Count == 0 && (before.Count > 0 || after.Count > 0))
            changes = ComputeFieldDiffs(before, after);

        return new
        {
            e.Id,
            e.EntityType,
            e.EntityId,
            e.EntityLabel,
            e.Action,
            e.ActionLabel,
            e.Actor,
            e.ActorRole,
            e.ChangedFieldCount,
            changes,
            before,
            after,
            e.Note,
            e.CreatedAtUtc
        };
    }
}
