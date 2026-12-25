using System.Data.Common;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using MiniParts.Data;
using Npgsql;

namespace MiniParts.Endpoints;

public static class ApprovalMatrixEndpoints
{
    private const string AppCode = "MiniParts";
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private static readonly SemaphoreSlim InitGate = new(1, 1);
    private static readonly HashSet<string> InitializedConns = new(StringComparer.Ordinal);

    public sealed record ApprovalStepDto(
        int Level,
        string Role,
        string ApproverName,
        string? ApproverEmail,
        int SlaHours,
        string? Status = null,
        string? ActedBy = null,
        string? ActedAtUtc = null,
        string? Comment = null,
        string? ActedById = null);

    public sealed record ApprovalRuleDto(
        long Id,
        string RuleCode,
        string DocType,
        string Name,
        decimal MinAmount,
        decimal? MaxAmount,
        List<ApprovalStepDto> Steps,
        int SlaHours,
        string EscalateToRole,
        string? DelegateFrom,
        string? DelegateTo,
        string? DelegateUntilUtc,
        string? DelegateReason,
        bool DelegationActive,
        bool IsActive,
        string UpdatedAtUtc);

    public sealed record UpsertRuleRequest(
        string? RuleCode,
        string? DocType,
        string? Name,
        decimal MinAmount,
        decimal? MaxAmount,
        List<ApprovalStepDto>? Steps,
        int SlaHours,
        string? EscalateToRole,
        string? DelegateFrom,
        string? DelegateTo,
        string? DelegateUntilUtc,
        string? DelegateReason,
        bool? IsActive);

    public sealed record CreateRequestPayload(
        string? DocType,
        string? DocNo,
        string? Title,
        string? Summary,
        decimal Amount,
        string? RequesterName,
        string? RequesterDept);

    public sealed record DecidePayload(
        string? Action,
        string? Comment,
        string? Actor,
        string? ActorRole);

    public sealed record BatchApprovePayload(
        List<long>? Ids,
        string? Comment,
        string? Actor,
        string? ActorRole);

    public static void MapApprovalMatrixEndpoints(this WebApplication app, string connectionString)
    {
        var group = app.MapGroup("/api/v1/approval-matrix").AddEndpointFilter(MiniParts.Services.SessionTenant.HomeOnly).RequireAuthorization();

        group.MapGet("/rules", async (CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            await using var conn = await OpenConnectionAsync(connectionString, ct);
            var rules = await LoadRulesAsync(conn, ct);
            return Results.Ok(new { items = rules, total = rules.Count });
        });

        group.MapPost("/rules", async (UpsertRuleRequest req, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.DocType))
                return Results.BadRequest(new { error = "Cần nhập tên quy tắc và loại chứng từ." });

            var steps = NormalizeSteps(req.Steps);
            if (steps.Count == 0)
                return Results.BadRequest(new { error = "Cần cấu hình ít nhất 1 cấp phê duyệt." });

            if (req.MaxAmount.HasValue && req.MaxAmount.Value < req.MinAmount)
                return Results.BadRequest(new { error = "Hạn mức tối đa phải lớn hơn hoặc bằng hạn mức tối thiểu." });

            await EnsureInitializedAsync(connectionString, ct);
            await using var conn = await OpenConnectionAsync(connectionString, ct);
            var isPg = DbUtil.IsPostgres(connectionString);
            var now = DateTime.UtcNow.ToString("O");
            var code = string.IsNullOrWhiteSpace(req.RuleCode)
                ? $"PRT-RULE-{DateTime.UtcNow:yyyyMMddHHmmss}"
                : req.RuleCode.Trim().ToUpperInvariant();
            if ((await LoadRulesAsync(conn, ct)).Any(r => string.Equals(r.RuleCode, code, StringComparison.OrdinalIgnoreCase)))
                return Results.Conflict(new { error = $"Mã quy tắc '{code}' đã có. Hãy dùng mã khác." });

            var id = await InsertRuleAsync(conn, isPg, code, req.DocType.Trim().ToUpperInvariant(),
                req.Name.Trim(), req.MinAmount, req.MaxAmount, steps,
                req.SlaHours > 0 ? req.SlaHours : 12,
                string.IsNullOrWhiteSpace(req.EscalateToRole) ? "Tổng Giám đốc" : req.EscalateToRole.Trim(),
                TrimOrNull(req.DelegateFrom), TrimOrNull(req.DelegateTo),
                TrimOrNull(req.DelegateUntilUtc), TrimOrNull(req.DelegateReason),
                req.IsActive ?? true, now, ct);

            var created = await GetRuleByIdAsync(conn, id, ct);
            return Results.Ok(new { ok = true, item = created });
        });

        group.MapPut("/rules/{id:long}", async (long id, UpsertRuleRequest req, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.DocType))
                return Results.BadRequest(new { error = "Cần nhập tên quy tắc và loại chứng từ." });

            var steps = NormalizeSteps(req.Steps);
            if (steps.Count == 0)
                return Results.BadRequest(new { error = "Cần cấu hình ít nhất 1 cấp phê duyệt." });

            if (req.MaxAmount.HasValue && req.MaxAmount.Value < req.MinAmount)
                return Results.BadRequest(new { error = "Hạn mức tối đa phải lớn hơn hoặc bằng hạn mức tối thiểu." });

            await EnsureInitializedAsync(connectionString, ct);
            await using var conn = await OpenConnectionAsync(connectionString, ct);
            var existing = await GetRuleByIdAsync(conn, id, ct);
            if (existing is null)
                return Results.NotFound(new { error = "Không tìm thấy quy tắc phê duyệt." });

            var now = DateTime.UtcNow.ToString("O");
            await using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
UPDATE VinaApprovalRules
SET RuleCode = @RuleCode,
    DocType = @DocType,
    Name = @Name,
    MinAmount = @MinAmount,
    MaxAmount = @MaxAmount,
    StepsJson = @StepsJson,
    SlaHours = @SlaHours,
    EscalateToRole = @EscalateToRole,
    DelegateFrom = @DelegateFrom,
    DelegateTo = @DelegateTo,
    DelegateUntilUtc = @DelegateUntilUtc,
    DelegateReason = @DelegateReason,
    IsActive = @IsActive,
    UpdatedAtUtc = @UpdatedAtUtc
WHERE Id = @Id AND AppCode = @AppCode";
                AddParam(cmd, "@RuleCode", string.IsNullOrWhiteSpace(req.RuleCode) ? existing.RuleCode : req.RuleCode.Trim().ToUpperInvariant());
                AddParam(cmd, "@DocType", req.DocType.Trim().ToUpperInvariant());
                AddParam(cmd, "@Name", req.Name.Trim());
                AddParam(cmd, "@MinAmount", req.MinAmount);
                AddParam(cmd, "@MaxAmount", (object?)req.MaxAmount ?? DBNull.Value);
                AddParam(cmd, "@StepsJson", JsonSerializer.Serialize(steps, JsonOpts));
                AddParam(cmd, "@SlaHours", req.SlaHours > 0 ? req.SlaHours : existing.SlaHours);
                AddParam(cmd, "@EscalateToRole", string.IsNullOrWhiteSpace(req.EscalateToRole) ? existing.EscalateToRole : req.EscalateToRole.Trim());
                AddParam(cmd, "@DelegateFrom", (object?)TrimOrNull(req.DelegateFrom) ?? DBNull.Value);
                AddParam(cmd, "@DelegateTo", (object?)TrimOrNull(req.DelegateTo) ?? DBNull.Value);
                AddParam(cmd, "@DelegateUntilUtc", (object?)TrimOrNull(req.DelegateUntilUtc) ?? DBNull.Value);
                AddParam(cmd, "@DelegateReason", (object?)TrimOrNull(req.DelegateReason) ?? DBNull.Value);
                AddParam(cmd, "@IsActive", (req.IsActive ?? existing.IsActive) ? 1 : 0);
                AddParam(cmd, "@UpdatedAtUtc", now);
                AddParam(cmd, "@Id", id);
                AddParam(cmd, "@AppCode", AppCode);
                await cmd.ExecuteNonQueryAsync(ct);
            }

            var updated = await GetRuleByIdAsync(conn, id, ct);
            if (updated is not null)
            {
                await using var syncCmd = conn.CreateCommand();
                syncCmd.CommandText = @"
UPDATE VinaApprovalRequests
SET DelegatedTo = @DelegatedTo, UpdatedAtUtc = @UpdatedAtUtc
WHERE RuleId = @RuleId AND AppCode = @AppCode AND Status IN ('Pending', 'Escalated')";
                AddParam(syncCmd, "@DelegatedTo", updated.DelegationActive ? (object?)updated.DelegateTo ?? DBNull.Value : DBNull.Value);
                AddParam(syncCmd, "@UpdatedAtUtc", now);
                AddParam(syncCmd, "@RuleId", id);
                AddParam(syncCmd, "@AppCode", AppCode);
                await syncCmd.ExecuteNonQueryAsync(ct);
            }

            return Results.Ok(new { ok = true, item = updated });
        });

        group.MapGet("/requests", async (string? q, string? status, int? level, bool? overdueOnly, string? docType, CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            await using var conn = await OpenConnectionAsync(connectionString, ct);
            var rules = await LoadRulesAsync(conn, ct);
            var ruleById = rules.ToDictionary(r => r.Id);
            var allReqs = await LoadRequestsAsync(conn, ruleById, ct);

            var todayUtc = DateTime.UtcNow.Date;
            var summary = new
            {
                pendingCount = allReqs.Count(r => r.Status == "Pending"),
                escalatedCount = allReqs.Count(r => r.Status == "Escalated"),
                overdueCount = allReqs.Count(r => r.IsOverdue),
                approvedTodayCount = allReqs.Count(r => r.Status == "Approved" && ParseUtc(r.DecidedAtUtc)?.Date == todayUtc),
                rejectedCount = allReqs.Count(r => r.Status == "Rejected"),
                activeRulesCount = rules.Count(r => r.IsActive),
                delegatedRulesCount = rules.Count(r => r.IsActive && r.DelegationActive)
            };

            IEnumerable<ApprovalRequestRow> filtered = allReqs;
            if (!string.IsNullOrWhiteSpace(q))
            {
                var kw = q.Trim();
                filtered = filtered.Where(r =>
                    r.RequestCode.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    r.DocNo.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    r.Title.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    r.Summary.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    r.RequesterName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    r.CurrentApproverName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    r.CurrentApproverRole.Contains(kw, StringComparison.OrdinalIgnoreCase));
            }
            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(r => string.Equals(r.Status, status.Trim(), StringComparison.OrdinalIgnoreCase));
            }
            if (level.HasValue && level.Value > 0)
            {
                filtered = filtered.Where(r => r.CurrentLevel == level.Value);
            }
            if (overdueOnly == true)
            {
                filtered = filtered.Where(r => r.IsOverdue);
            }
            if (!string.IsNullOrWhiteSpace(docType) && !string.Equals(docType, "all", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(r => string.Equals(r.DocType, docType.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            var list = filtered.ToList();
            return Results.Ok(new { items = list, total = list.Count, summary });
        });

        group.MapPost("/requests", async (CreateRequestPayload req, ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.DocType) || string.IsNullOrWhiteSpace(req.Title))
                return Results.BadRequest(new { error = "Cần chọn loại chứng từ và tiêu đề hồ sơ trình duyệt." });

            await EnsureInitializedAsync(connectionString, ct);
            await using var conn = await OpenConnectionAsync(connectionString, ct);
            var isPg = DbUtil.IsPostgres(connectionString);
            var rules = await LoadRulesAsync(conn, ct);
            var docType = req.DocType.Trim().ToUpperInvariant();
            var matched = rules.FirstOrDefault(r =>
                r.IsActive &&
                string.Equals(r.DocType, docType, StringComparison.OrdinalIgnoreCase) &&
                req.Amount >= r.MinAmount &&
                (!r.MaxAmount.HasValue || req.Amount <= r.MaxAmount.Value))
                ?? rules.FirstOrDefault(r => r.IsActive && string.Equals(r.DocType, docType, StringComparison.OrdinalIgnoreCase))
                ?? rules.First();

            var now = DateTime.UtcNow;
            var steps = matched.Steps.Select(s => s with { Status = "Pending", ActedBy = null, ActedAtUtc = null, Comment = null, ActedById = null }).ToList();
            var first = steps[0];
            var reqCode = $"APR-PRT-{now:yyMMdd}-{Random.Shared.Next(100, 999)}";
            var actor = ResolveActorName(user);
            var docNo = string.IsNullOrWhiteSpace(req.DocNo) ? $"PO-{now:HHmmss}" : req.DocNo.Trim();
            var slaDeadline = now.AddHours(first.SlaHours > 0 ? first.SlaHours : matched.SlaHours).ToString("O");

            var newId = await InsertRequestAsync(conn, isPg,
                reqCode, matched.Id, docType, docNo, req.Title.Trim(), req.Summary?.Trim() ?? "",
                req.Amount, actor, string.IsNullOrWhiteSpace(req.RequesterDept) ? "Kho & Mua hàng Phụ tùng" : req.RequesterDept.Trim(),
                1, steps.Count, first.Role, first.ApproverName,
                matched.DelegationActive ? matched.DelegateTo : null,
                "Pending", slaDeadline, steps, "Khởi tạo yêu cầu phê duyệt", null, now.ToString("O"), now.ToString("O"), ct);

            await InsertAuditAsync(conn, newId, "Tạo hồ sơ duyệt", actor, "Chuyên viên Mua hàng",
                $"Khởi tạo hồ sơ theo quy tắc {matched.RuleCode} ({steps.Count} cấp duyệt)",
                new Dictionary<string, object?> { ["status"] = "Draft", ["currentLevel"] = 0 },
                new Dictionary<string, object?>
                {
                    ["status"] = "Pending",
                    ["currentLevel"] = 1,
                    ["currentApproverRole"] = first.Role,
                    ["currentApproverName"] = first.ApproverName,
                    ["amount"] = req.Amount,
                    ["slaDeadlineUtc"] = slaDeadline,
                    [RequesterIdKey] = ResolveActorId(user)
                },
                now.ToString("O"), ct);

            var ruleById = rules.ToDictionary(r => r.Id);
            var item = (await LoadRequestsAsync(conn, ruleById, ct)).First(x => x.Id == newId);
            return Results.Ok(new { ok = true, item });
        });

        group.MapPost("/requests/{id:long}/decide", async (long id, DecidePayload payload, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var action = (payload.Action ?? string.Empty).Trim().ToLowerInvariant();
            if (action is not ("approve" or "reject" or "escalate"))
                return Results.BadRequest(new { error = "Hành động không hợp lệ. Chỉ chấp nhận approve, reject hoặc escalate." });

            await EnsureInitializedAsync(connectionString, ct);
            await using var conn = await OpenConnectionAsync(connectionString, ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            var rules = await LoadRulesAsync(conn, ct, tx);
            var ruleById = rules.ToDictionary(r => r.Id);
            var target = (await LoadRequestsAsync(conn, ruleById, ct, tx)).FirstOrDefault(r => r.Id == id);
            if (target is null)
                return Results.NotFound(new { error = "Không tìm thấy hồ sơ phê duyệt." });

            if (target.Status is "Approved" or "Rejected")
                return Results.BadRequest(new { error = $"Hồ sơ {target.RequestCode} đã kết thúc ở trạng thái {target.Status}." });

            var (denied, byAdmin) = await CheckApproverAsync(conn, tx, target, action, user, ct);
            if (denied is not null)
                return Results.Json(new { error = denied }, statusCode: StatusCodes.Status403Forbidden);

            var actor = ResolveActorName(user);
            var actorRole = ResolveActorRole(user);
            var comment = string.IsNullOrWhiteSpace(payload.Comment)
                ? action switch
                {
                    "approve" => "Đã đối chiếu định mức ROP, báo giá nhà cung cấp và phê duyệt.",
                    "reject" => "Từ chối — cần đính kèm báo giá so sánh hoặc biên bản kiểm kê kệ Bin.",
                    _ => "Leo thang vượt cấp do cận/quá hạn SLA xử lý."
                }
                : payload.Comment.Trim();
            if (byAdmin) comment += AdminOverrideNote;

            var updated = await ApplyDecisionAsync(conn, tx, target, ruleById.GetValueOrDefault(target.RuleId), action, comment, actor, ResolveActorId(user), actorRole, isBatch: false, ct);
            await tx.CommitAsync(ct);

            return Results.Ok(new { ok = true, item = updated });
        });

        group.MapPost("/requests/batch-approve", async (BatchApprovePayload payload, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var ids = (payload.Ids ?? new List<long>()).Distinct().ToList();
            if (ids.Count == 0)
                return Results.BadRequest(new { error = "Vui lòng chọn ít nhất 1 hồ sơ để phê duyệt hàng loạt." });

            await EnsureInitializedAsync(connectionString, ct);
            await using var conn = await OpenConnectionAsync(connectionString, ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            var rules = await LoadRulesAsync(conn, ct, tx);
            var ruleById = rules.ToDictionary(r => r.Id);
            var allReqs = await LoadRequestsAsync(conn, ruleById, ct, tx);
            var reqMap = allReqs.ToDictionary(r => r.Id);

            var actor = ResolveActorName(user);
            var comment = string.IsNullOrWhiteSpace(payload.Comment)
                ? "Phê duyệt hàng loạt từ hàng đợi Ma trận Duyệt đa cấp Phụ tùng."
                : payload.Comment.Trim();

            var updatedItems = new List<ApprovalRequestRow>();
            var skippedIds = new List<long>();
            string? skippedReason = null;

            foreach (var id in ids)
            {
                if (!reqMap.TryGetValue(id, out var target) || target.Status is "Approved" or "Rejected")
                {
                    skippedIds.Add(id);
                    continue;
                }
                var (denied, byAdmin) = await CheckApproverAsync(conn, tx, target, "approve", user, ct);
                if (denied is not null)
                {
                    skippedIds.Add(id);
                    skippedReason ??= denied;
                    continue;
                }
                var actorRole = ResolveActorRole(user);
                var updated = await ApplyDecisionAsync(conn, tx, target, ruleById.GetValueOrDefault(target.RuleId), "approve", byAdmin ? comment + AdminOverrideNote : comment, actor, ResolveActorId(user), actorRole, isBatch: true, ct);
                updatedItems.Add(updated);
            }

            await tx.CommitAsync(ct);
            if (updatedItems.Count == 0 && skippedReason is not null)
                return Results.Json(new { error = skippedReason }, statusCode: StatusCodes.Status403Forbidden);
            return Results.Ok(new
            {
                ok = true,
                skippedReason,
                approvedCount = updatedItems.Count,
                skippedCount = skippedIds.Count,
                items = updatedItems
            });
        });

        group.MapGet("/requests/{id:long}/audit", async (long id, CancellationToken ct) =>
        {
            await EnsureInitializedAsync(connectionString, ct);
            await using var conn = await OpenConnectionAsync(connectionString, ct);

            string? reqCode = null;
            string? title = null;
            await using (var headCmd = conn.CreateCommand())
            {
                headCmd.CommandText = "SELECT RequestCode, Title FROM VinaApprovalRequests WHERE Id = @Id AND AppCode = @AppCode";
                AddParam(headCmd, "@Id", id);
                AddParam(headCmd, "@AppCode", AppCode);
                await using var r = await headCmd.ExecuteReaderAsync(ct);
                if (!await r.ReadAsync(ct))
                    return Results.NotFound(new { error = "Không tìm thấy hồ sơ phê duyệt." });
                reqCode = r.GetString(0);
                title = r.GetString(1);
            }

            var entries = new List<object>();
            await using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
SELECT Id, Action, Actor, ActorRole, Note, BeforeJson, AfterJson, CreatedAtUtc
FROM VinaApprovalAudit
WHERE RequestId = @RequestId
ORDER BY Id DESC";
                AddParam(cmd, "@RequestId", id);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct))
                {
                    var beforeJson = r.IsDBNull(5) ? "{}" : r.GetString(5);
                    var afterJson = r.IsDBNull(6) ? "{}" : r.GetString(6);
                    entries.Add(new
                    {
                        id = $"aud_{r.GetInt64(0)}",
                        actionLabel = r.GetString(1),
                        actor = r.GetString(2),
                        actorRole = r.IsDBNull(3) ? "" : r.GetString(3),
                        note = r.IsDBNull(4) ? "" : r.GetString(4),
                        before = ParseJsonObject(beforeJson),
                        after = ParseJsonObject(afterJson),
                        timestamp = r.GetString(7)
                    });
                }
            }

            return Results.Ok(new { requestId = id, requestCode = reqCode, title, entries });
        });
    }

    private sealed record ApprovalRequestRow(
        long Id,
        string RequestCode,
        long RuleId,
        string RuleCode,
        string RuleName,
        string DocType,
        string DocNo,
        string Title,
        string Summary,
        decimal Amount,
        string RequesterName,
        string RequesterDept,
        int CurrentLevel,
        int TotalLevels,
        string CurrentApproverRole,
        string CurrentApproverName,
        string? DelegatedTo,
        string Status,
        string SlaDeadlineUtc,
        bool IsOverdue,
        double OverdueHours,
        string EscalateToRole,
        List<ApprovalStepDto> Steps,
        string LastDecisionNote,
        string? DecidedAtUtc,
        string CreatedAtUtc,
        string UpdatedAtUtc);

    private const string RequesterIdKey = "requesterId";
    private const string AdminOverrideNote = " (Quản trị viên duyệt thay)";

    /// <summary>
    /// Luật tối thiểu: phải có vai trò nghiệp vụ; người lập không tự duyệt; một người không duyệt hai cấp liền nhau.
    /// Quản trị viên được làm thay và nhật ký ghi rõ. Cấp nào ứng với vai nào thì chưa ràng buộc.
    /// </summary>
    private static async Task<(string? Denied, bool ByAdmin)> CheckApproverAsync(
        DbConnection conn, DbTransaction tx, ApprovalRequestRow target, string action, ClaimsPrincipal user, CancellationToken ct)
    {
        if (VinaCore.Core.Security.VinaScreenRbacEndpoints.ExtractRoles(user).All(r => r.ToUpperInvariant() is "USER" or "VIEWER" or "GUEST"))
            return ("Tài khoản chưa có vai trò nghiệp vụ nên không được xử lý hồ sơ phê duyệt. Hãy nhờ quản trị viên cấp vai trò.", false);
        if (action != "approve") return (null, false);

        string? requesterId = null;
        await using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SELECT AfterJson FROM VinaApprovalAudit WHERE RequestId = @RequestId ORDER BY Id LIMIT 1";
            AddParam(cmd, "@RequestId", target.Id);
            if (await cmd.ExecuteScalarAsync(ct) is string json && JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json, JsonOpts) is { } first
                && first.TryGetValue(RequesterIdKey, out var saved))
                requesterId = saved.GetString();
        }

        // Hồ sơ cũ chưa lưu mã người dùng thì so theo tên.
        var (me, myName) = (ResolveActorId(user), ResolveActorName(user));
        bool IsMe(string? id, string? name) => string.IsNullOrEmpty(id)
            ? string.Equals(name, myName, StringComparison.OrdinalIgnoreCase)
            : string.Equals(id, me, StringComparison.OrdinalIgnoreCase);
        var previous = target.Steps.ElementAtOrDefault(target.CurrentLevel - 2);

        var reason = IsMe(requesterId, target.RequesterName) ? (string.IsNullOrEmpty(requesterId) ? "Tên người lập hồ sơ trùng với tên của bạn" : "Bạn là người lập hồ sơ này") + " nên không tự duyệt được. Hãy nhờ người khác hoặc quản trị viên duyệt."
            : previous?.ActedBy is not null && IsMe(previous.ActedById, previous.ActedBy) ? "Bạn đã xử lý cấp trước của hồ sơ này; cấp tiếp theo phải do người khác duyệt. Hãy nhờ người khác hoặc quản trị viên duyệt."
            : null;
        return reason is not null && VinaCore.Core.Security.VinaScreenRbacEndpoints.IsAdminPrincipal(user) ? (null, true) : (reason, false);
    }

    private static async Task<ApprovalRequestRow> ApplyDecisionAsync(
        DbConnection conn,
        DbTransaction tx,
        ApprovalRequestRow current,
        ApprovalRuleDto? rule,
        string action,
        string comment,
        string actor,
        string actorId,
        string actorRole,
        bool isBatch,
        CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var nowStr = now.ToString("O");
        var steps = current.Steps.Select(s => s).ToList();

        var before = new Dictionary<string, object?>
        {
            ["status"] = current.Status,
            ["currentLevel"] = current.CurrentLevel,
            ["currentApproverRole"] = current.CurrentApproverRole,
            ["currentApproverName"] = current.CurrentApproverName,
            ["delegatedTo"] = current.DelegatedTo,
            ["slaDeadlineUtc"] = current.SlaDeadlineUtc,
            ["lastDecisionNote"] = current.LastDecisionNote
        };

        int nextLevel = current.CurrentLevel;
        string nextRole = current.CurrentApproverRole;
        string nextApprover = current.CurrentApproverName;
        string? nextDelegate = current.DelegatedTo;
        string nextStatus = current.Status;
        string nextSla = current.SlaDeadlineUtc;
        string? decidedAt = current.DecidedAtUtc;
        string auditAction;

        var stepIdx = Math.Clamp(current.CurrentLevel - 1, 0, Math.Max(0, steps.Count - 1));
        if (action == "approve")
        {
            if (steps.Count > 0)
            {
                steps[stepIdx] = steps[stepIdx] with
                {
                    Status = "Approved",
                    ActedBy = actor,
                    ActedById = actorId,
                    ActedAtUtc = nowStr,
                    Comment = comment
                };
            }

            if (current.CurrentLevel < current.TotalLevels && current.CurrentLevel < steps.Count)
            {
                nextLevel = current.CurrentLevel + 1;
                var nextStep = steps[nextLevel - 1];
                nextRole = nextStep.Role;
                nextApprover = nextStep.ApproverName;
                nextDelegate = (rule is not null && rule.DelegationActive) ? rule.DelegateTo : null;
                nextStatus = "Pending";
                nextSla = now.AddHours(nextStep.SlaHours > 0 ? nextStep.SlaHours : (rule?.SlaHours ?? 12)).ToString("O");
                auditAction = isBatch
                    ? $"Phê duyệt hàng loạt (chuyển Cấp {nextLevel})"
                    : $"Phê duyệt Cấp {current.CurrentLevel} → Cấp {nextLevel}";
            }
            else
            {
                nextStatus = "Approved";
                decidedAt = nowStr;
                auditAction = isBatch ? "Phê duyệt hàng loạt (Hoàn tất)" : "Phê duyệt hoàn tất";
            }
        }
        else if (action == "reject")
        {
            if (steps.Count > 0)
            {
                steps[stepIdx] = steps[stepIdx] with
                {
                    Status = "Rejected",
                    ActedBy = actor,
                    ActedById = actorId,
                    ActedAtUtc = nowStr,
                    Comment = comment
                };
            }
            nextStatus = "Rejected";
            decidedAt = nowStr;
            auditAction = $"Từ chối tại Cấp {current.CurrentLevel}";
        }
        else
        {
            if (steps.Count > 0)
            {
                steps[stepIdx] = steps[stepIdx] with
                {
                    Status = "Escalated",
                    ActedBy = actor,
                    ActedById = actorId,
                    ActedAtUtc = nowStr,
                    Comment = comment
                };
            }
            if (current.CurrentLevel < current.TotalLevels && current.CurrentLevel < steps.Count)
            {
                nextLevel = current.CurrentLevel + 1;
                var nextStep = steps[nextLevel - 1];
                nextRole = nextStep.Role;
                nextApprover = nextStep.ApproverName;
            }
            else
            {
                nextRole = !string.IsNullOrWhiteSpace(rule?.EscalateToRole) ? rule!.EscalateToRole : "Tổng Giám đốc";
                nextApprover = $"Cấp leo thang · {nextRole}";
            }
            nextStatus = "Escalated";
            nextSla = now.AddHours(6).ToString("O");
            auditAction = $"Leo thang vượt cấp → {nextRole}";
        }

        await using (var upd = conn.CreateCommand())
        {
            upd.Transaction = tx;
            upd.CommandText = @"
UPDATE VinaApprovalRequests
SET CurrentLevel = @CurrentLevel,
    CurrentApproverRole = @CurrentApproverRole,
    CurrentApproverName = @CurrentApproverName,
    DelegatedTo = @DelegatedTo,
    Status = @Status,
    SlaDeadlineUtc = @SlaDeadlineUtc,
    StepsJson = @StepsJson,
    LastDecisionNote = @LastDecisionNote,
    DecidedAtUtc = @DecidedAtUtc,
    UpdatedAtUtc = @UpdatedAtUtc
WHERE Id = @Id AND AppCode = @AppCode";
            AddParam(upd, "@CurrentLevel", nextLevel);
            AddParam(upd, "@CurrentApproverRole", nextRole);
            AddParam(upd, "@CurrentApproverName", nextApprover);
            AddParam(upd, "@DelegatedTo", (object?)nextDelegate ?? DBNull.Value);
            AddParam(upd, "@Status", nextStatus);
            AddParam(upd, "@SlaDeadlineUtc", nextSla);
            AddParam(upd, "@StepsJson", JsonSerializer.Serialize(steps, JsonOpts));
            AddParam(upd, "@LastDecisionNote", comment);
            AddParam(upd, "@DecidedAtUtc", (object?)decidedAt ?? DBNull.Value);
            AddParam(upd, "@UpdatedAtUtc", nowStr);
            AddParam(upd, "@Id", current.Id);
            AddParam(upd, "@AppCode", AppCode);
            await upd.ExecuteNonQueryAsync(ct);
        }

        var after = new Dictionary<string, object?>
        {
            ["status"] = nextStatus,
            ["currentLevel"] = nextLevel,
            ["currentApproverRole"] = nextRole,
            ["currentApproverName"] = nextApprover,
            ["delegatedTo"] = nextDelegate,
            ["slaDeadlineUtc"] = nextSla,
            ["lastDecisionNote"] = comment
        };

        await InsertAuditAsync(conn, current.Id, auditAction, actor, actorRole, comment, before, after, nowStr, ct, tx);

        var slaDt = ParseUtc(nextSla);
        var isOverdue = (nextStatus is "Pending" or "Escalated") && slaDt.HasValue && slaDt.Value < now;
        var overdueHours = isOverdue && slaDt.HasValue ? Math.Round((now - slaDt.Value).TotalHours, 1) : 0;

        return current with
        {
            CurrentLevel = nextLevel,
            CurrentApproverRole = nextRole,
            CurrentApproverName = nextApprover,
            DelegatedTo = nextDelegate,
            Status = nextStatus,
            SlaDeadlineUtc = nextSla,
            IsOverdue = isOverdue,
            OverdueHours = overdueHours,
            Steps = steps,
            LastDecisionNote = comment,
            DecidedAtUtc = decidedAt,
            UpdatedAtUtc = nowStr
        };
    }

    private static async Task EnsureInitializedAsync(string connectionString, CancellationToken ct)
    {
        if (InitializedConns.Contains(connectionString)) return;
        await InitGate.WaitAsync(ct);
        try
        {
            if (InitializedConns.Contains(connectionString)) return;
            await using var conn = await OpenConnectionAsync(connectionString, ct);
            var isPg = DbUtil.IsPostgres(connectionString);

            var ddl = isPg
                ? @"
CREATE TABLE IF NOT EXISTS VinaApprovalRules (
    Id BIGSERIAL PRIMARY KEY,
    AppCode TEXT NOT NULL,
    RuleCode TEXT NOT NULL UNIQUE,
    DocType TEXT NOT NULL,
    Name TEXT NOT NULL,
    MinAmount NUMERIC(18,2) NOT NULL DEFAULT 0,
    MaxAmount NUMERIC(18,2) NULL,
    StepsJson TEXT NOT NULL,
    SlaHours INTEGER NOT NULL DEFAULT 12,
    EscalateToRole TEXT NOT NULL,
    DelegateFrom TEXT NULL,
    DelegateTo TEXT NULL,
    DelegateUntilUtc TEXT NULL,
    DelegateReason TEXT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1,
    UpdatedAtUtc TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS VinaApprovalRequests (
    Id BIGSERIAL PRIMARY KEY,
    AppCode TEXT NOT NULL,
    RequestCode TEXT NOT NULL UNIQUE,
    RuleId BIGINT NOT NULL,
    DocType TEXT NOT NULL,
    DocNo TEXT NOT NULL,
    Title TEXT NOT NULL,
    Summary TEXT NOT NULL DEFAULT '',
    Amount NUMERIC(18,2) NOT NULL DEFAULT 0,
    RequesterName TEXT NOT NULL,
    RequesterDept TEXT NOT NULL,
    CurrentLevel INTEGER NOT NULL DEFAULT 1,
    TotalLevels INTEGER NOT NULL DEFAULT 1,
    CurrentApproverRole TEXT NOT NULL,
    CurrentApproverName TEXT NOT NULL,
    DelegatedTo TEXT NULL,
    Status TEXT NOT NULL DEFAULT 'Pending',
    SlaDeadlineUtc TEXT NOT NULL,
    StepsJson TEXT NOT NULL,
    LastDecisionNote TEXT NOT NULL DEFAULT '',
    DecidedAtUtc TEXT NULL,
    CreatedAtUtc TEXT NOT NULL,
    UpdatedAtUtc TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS VinaApprovalAudit (
    Id BIGSERIAL PRIMARY KEY,
    RequestId BIGINT NOT NULL,
    Action TEXT NOT NULL,
    Actor TEXT NOT NULL,
    ActorRole TEXT NOT NULL DEFAULT '',
    Note TEXT NOT NULL DEFAULT '',
    BeforeJson TEXT NOT NULL DEFAULT '{}',
    AfterJson TEXT NOT NULL DEFAULT '{}',
    CreatedAtUtc TEXT NOT NULL
);"
                : @"
CREATE TABLE IF NOT EXISTS VinaApprovalRules (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    AppCode TEXT NOT NULL,
    RuleCode TEXT NOT NULL UNIQUE,
    DocType TEXT NOT NULL,
    Name TEXT NOT NULL,
    MinAmount REAL NOT NULL DEFAULT 0,
    MaxAmount REAL NULL,
    StepsJson TEXT NOT NULL,
    SlaHours INTEGER NOT NULL DEFAULT 12,
    EscalateToRole TEXT NOT NULL,
    DelegateFrom TEXT NULL,
    DelegateTo TEXT NULL,
    DelegateUntilUtc TEXT NULL,
    DelegateReason TEXT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1,
    UpdatedAtUtc TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS VinaApprovalRequests (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    AppCode TEXT NOT NULL,
    RequestCode TEXT NOT NULL UNIQUE,
    RuleId INTEGER NOT NULL,
    DocType TEXT NOT NULL,
    DocNo TEXT NOT NULL,
    Title TEXT NOT NULL,
    Summary TEXT NOT NULL DEFAULT '',
    Amount REAL NOT NULL DEFAULT 0,
    RequesterName TEXT NOT NULL,
    RequesterDept TEXT NOT NULL,
    CurrentLevel INTEGER NOT NULL DEFAULT 1,
    TotalLevels INTEGER NOT NULL DEFAULT 1,
    CurrentApproverRole TEXT NOT NULL,
    CurrentApproverName TEXT NOT NULL,
    DelegatedTo TEXT NULL,
    Status TEXT NOT NULL DEFAULT 'Pending',
    SlaDeadlineUtc TEXT NOT NULL,
    StepsJson TEXT NOT NULL,
    LastDecisionNote TEXT NOT NULL DEFAULT '',
    DecidedAtUtc TEXT NULL,
    CreatedAtUtc TEXT NOT NULL,
    UpdatedAtUtc TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS VinaApprovalAudit (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    RequestId INTEGER NOT NULL,
    Action TEXT NOT NULL,
    Actor TEXT NOT NULL,
    ActorRole TEXT NOT NULL DEFAULT '',
    Note TEXT NOT NULL DEFAULT '',
    BeforeJson TEXT NOT NULL DEFAULT '{}',
    AfterJson TEXT NOT NULL DEFAULT '{}',
    CreatedAtUtc TEXT NOT NULL
);";

            await using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = ddl;
                await cmd.ExecuteNonQueryAsync(ct);
            }

            long count = 0;
            await using (var cntCmd = conn.CreateCommand())
            {
                cntCmd.CommandText = "SELECT COUNT(*) FROM VinaApprovalRules WHERE AppCode = @AppCode";
                AddParam(cntCmd, "@AppCode", AppCode);
                count = Convert.ToInt64(await cntCmd.ExecuteScalarAsync(ct));
            }

            if (count == 0)
            {
                await SeedDomainDataAsync(conn, isPg, ct);
            }

            InitializedConns.Add(connectionString);
        }
        finally
        {
            InitGate.Release();
        }
    }

    private static async Task SeedDomainDataAsync(DbConnection conn, bool isPg, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var nowStr = now.ToString("O");

        var rPo1 = await InsertRuleAsync(conn, isPg, "PRT-PO-L1", "PARTS_PO",
            "Phiếu mua phụ tùng (PO) hạn mức < 30 triệu", 0m, 30_000_000m,
            new List<ApprovalStepDto>
            {
                new(1, "Trưởng bộ phận Mua hàng", "Nguyễn Văn Sơn", "son.nv@miniparts.vn", 8)
            },
            8, "Giám đốc Dịch vụ & Phụ tùng", null, null, null, null, true, nowStr, ct);

        var rPo2 = await InsertRuleAsync(conn, isPg, "PRT-PO-L2", "PARTS_PO",
            "Phiếu mua phụ tùng (PO) hạn mức 30 - 150 triệu", 30_000_000m, 150_000_000m,
            new List<ApprovalStepDto>
            {
                new(1, "Trưởng bộ phận Mua hàng", "Nguyễn Văn Sơn", "son.nv@miniparts.vn", 8),
                new(2, "Giám đốc Dịch vụ & Phụ tùng", "Trần Thế Dũng", "dung.tt@miniparts.vn", 12)
            },
            12, "Tổng Giám đốc", "Trần Thế Dũng", "Phạm Minh Châu (Phó GĐ Hậu mãi)",
            now.AddDays(6).ToString("O"), "Nghỉ phép — ủy quyền duyệt PO phụ tùng 30-150tr", true, nowStr, ct);

        var rPo3 = await InsertRuleAsync(conn, isPg, "PRT-PO-L3", "PARTS_PO",
            "Phiếu mua phụ tùng (PO) hạn mức > 150 triệu", 150_000_000m, null,
            new List<ApprovalStepDto>
            {
                new(1, "Trưởng bộ phận Mua hàng", "Nguyễn Văn Sơn", "son.nv@miniparts.vn", 6),
                new(2, "Giám đốc Dịch vụ & Phụ tùng", "Trần Thế Dũng", "dung.tt@miniparts.vn", 12),
                new(3, "Tổng Giám đốc", "Lê Quang Khải", "khai.lq@miniparts.vn", 24)
            },
            24, "Hội đồng Quản trị", null, null, null, null, true, nowStr, ct);

        var rAdj = await InsertRuleAsync(conn, isPg, "PRT-ADJ-INV", "STOCK_ADJUST",
            "Duyệt điều chỉnh kiểm kê tồn kho & Chênh lệch kệ Bin", 0m, null,
            new List<ApprovalStepDto>
            {
                new(1, "Thủ kho Trưởng", "Phạm Hữu Nghị", "nghi.ph@miniparts.vn", 6),
                new(2, "Kế toán Kho & Kiểm soát nội bộ", "Vũ Thị Lan Anh", "anh.vtl@miniparts.vn", 10)
            },
            10, "Giám đốc Dịch vụ & Phụ tùng", null, null, null, null, true, nowStr, ct);

        var rWar = await InsertRuleAsync(conn, isPg, "PRT-WAR-CLM", "PARTS_WARRANTY",
            "Duyệt Bảo hành phụ tùng chính hãng & Thu hồi xác cũ", 0m, null,
            new List<ApprovalStepDto>
            {
                new(1, "Kỹ thuật trưởng Bảo hành", "Đặng Quốc Khánh", "khanh.dq@miniparts.vn", 8),
                new(2, "Giám đốc Dịch vụ & Phụ tùng", "Trần Thế Dũng", "dung.tt@miniparts.vn", 16)
            },
            16, "Tổng Giám đốc", null, null, null, null, true, nowStr, ct);

        // Seed 6 realistic MiniParts requests
        var req1Steps = new List<ApprovalStepDto>
        {
            new(1, "Trưởng bộ phận Mua hàng", "Nguyễn Văn Sơn", "son.nv@miniparts.vn", 8, "Approved", "Nguyễn Văn Sơn", now.AddHours(-11).ToString("O"), "Đặt bổ sung theo cảnh báo dưới định mức ROP."),
            new(2, "Giám đốc Dịch vụ & Phụ tùng", "Trần Thế Dũng", "dung.tt@miniparts.vn", 12, "Pending")
        };
        var id1 = await InsertRequestAsync(conn, isPg, "APR-PRT-4201", rPo2, "PARTS_PO", "PO-OEM-2026-814",
            "Phiếu mua phụ tùng Bosch & Mobis bổ sung định mức ROP (96,5tr)",
            "Đặt 180 bộ má phanh PT-BRAKE-PAD, 240 lọc dầu và 60 cảm biến ABS cho kho tổng HN.",
            96_500_000m, "Hoàng Hải Yến", "Mua hàng Phụ tùng",
            2, 2, "Giám đốc Dịch vụ & Phụ tùng", "Trần Thế Dũng", "Phạm Minh Châu (Phó GĐ Hậu mãi)",
            "Pending", now.AddHours(-2.5).ToString("O"), req1Steps,
            "Đã qua Cấp 1 — chuyển Cấp 2 (ủy quyền Phạm Minh Châu).", null, now.AddHours(-17).ToString("O"), now.AddHours(-11).ToString("O"), ct);
        await InsertAuditAsync(conn, id1, "Phê duyệt Cấp 1 → Cấp 2", "Nguyễn Văn Sơn", "Trưởng bộ phận Mua hàng",
            "Đặt bổ sung theo cảnh báo dưới định mức ROP — chuyển GĐ Dịch vụ (ủy quyền Phạm Minh Châu).",
            new Dictionary<string, object?> { ["status"] = "Pending", ["currentLevel"] = 1, ["currentApproverRole"] = "Trưởng bộ phận Mua hàng", ["currentApproverName"] = "Nguyễn Văn Sơn" },
            new Dictionary<string, object?> { ["status"] = "Pending", ["currentLevel"] = 2, ["currentApproverRole"] = "Giám đốc Dịch vụ & Phụ tùng", ["currentApproverName"] = "Trần Thế Dũng", ["delegatedTo"] = "Phạm Minh Châu (Phó GĐ Hậu mãi)" },
            now.AddHours(-11).ToString("O"), ct);

        var req2Steps = new List<ApprovalStepDto>
        {
            new(1, "Thủ kho Trưởng", "Phạm Hữu Nghị", "nghi.ph@miniparts.vn", 6, "Pending"),
            new(2, "Kế toán Kho & Kiểm soát nội bộ", "Vũ Thị Lan Anh", "anh.vtl@miniparts.vn", 10, "Pending")
        };
        var id2 = await InsertRequestAsync(conn, isPg, "APR-PRT-4202", rAdj, "STOCK_ADJUST", "CC-2026-049",
            "Điều chỉnh kiểm kê mù Kho A — Chênh lệch -4 bộ giảm xóc kệ B2-04",
            "Kiểm kê định kỳ phát hiện lệch 4 giảm xóc trước (giá trị 18,4 triệu VNĐ), đã khóa kệ xác minh.",
            18_400_000m, "Lê Trọng Nghĩa", "Kho Phụ tùng HN",
            1, 2, "Thủ kho Trưởng", "Phạm Hữu Nghị", null,
            "Pending", now.AddHours(4).ToString("O"), req2Steps,
            "Chờ Thủ kho Trưởng đối chiếu phiếu xuất xưởng RO.", null, now.AddHours(-2).ToString("O"), now.AddHours(-2).ToString("O"), ct);
        await InsertAuditAsync(conn, id2, "Tạo hồ sơ duyệt", "Lê Trọng Nghĩa", "Nhân viên Kiểm kê",
            "Lập biên bản chênh lệch kiểm kê CC-2026-049",
            new Dictionary<string, object?> { ["status"] = "Draft", ["currentLevel"] = 0 },
            new Dictionary<string, object?> { ["status"] = "Pending", ["currentLevel"] = 1, ["currentApproverRole"] = "Thủ kho Trưởng", ["amount"] = 18_400_000m },
            now.AddHours(-2).ToString("O"), ct);

        var req3Steps = new List<ApprovalStepDto>
        {
            new(1, "Trưởng bộ phận Mua hàng", "Nguyễn Văn Sơn", "son.nv@miniparts.vn", 6, "Approved", "Nguyễn Văn Sơn", now.AddHours(-24).ToString("O"), "Đơn hàng container nhập khẩu trực tiếp Hàn Quốc."),
            new(2, "Giám đốc Dịch vụ & Phụ tùng", "Trần Thế Dũng", "dung.tt@miniparts.vn", 12, "Escalated", "Hệ thống SLA", now.AddHours(-3).ToString("O"), "Quá hạn SLA 12h — leo thang Tổng Giám đốc."),
            new(3, "Tổng Giám đốc", "Lê Quang Khải", "khai.lq@miniparts.vn", 24, "Pending")
        };
        var id3 = await InsertRequestAsync(conn, isPg, "APR-PRT-4203", rPo3, "PARTS_PO", "PO-IMP-2026-102",
            "Phiếu mua phụ tùng Nhập khẩu OEM lô Q4 (285 triệu VNĐ)",
            "Nhập lô 450 mã phụ tùng thân vỏ và hộp số tự động Hyundai Mobis — vượt ngưỡng 150 triệu.",
            285_000_000m, "Hoàng Hải Yến", "Mua hàng Nhập khẩu",
            3, 3, "Tổng Giám đốc", "Lê Quang Khải", null,
            "Escalated", now.AddHours(-1).ToString("O"), req3Steps,
            "Đã leo thang Cấp 3 — Tổng Giám đốc phê duyệt khẩn lịch tàu.", null, now.AddHours(-29).ToString("O"), now.AddHours(-3).ToString("O"), ct);
        await InsertAuditAsync(conn, id3, "Leo thang vượt cấp → Tổng Giám đốc", "Hệ thống Giám sát SLA", "SLA Escalator",
            "Quá hạn SLA Cấp 2 (12h) — tự động chuyển Tổng Giám đốc.",
            new Dictionary<string, object?> { ["status"] = "Pending", ["currentLevel"] = 2, ["currentApproverRole"] = "Giám đốc Dịch vụ & Phụ tùng" },
            new Dictionary<string, object?> { ["status"] = "Escalated", ["currentLevel"] = 3, ["currentApproverRole"] = "Tổng Giám đốc", ["currentApproverName"] = "Lê Quang Khải" },
            now.AddHours(-3).ToString("O"), ct);

        var req4Steps = new List<ApprovalStepDto>
        {
            new(1, "Kỹ thuật trưởng Bảo hành", "Đặng Quốc Khánh", "khanh.dq@miniparts.vn", 8, "Pending"),
            new(2, "Giám đốc Dịch vụ & Phụ tùng", "Trần Thế Dũng", "dung.tt@miniparts.vn", 16, "Pending")
        };
        var id4 = await InsertRequestAsync(conn, isPg, "APR-PRT-4204", rWar, "PARTS_WARRANTY", "WAR-CLM-558",
            "Bảo hành phụ tùng Cụm bơm nhiên liệu cao áp (RO-2026-991)",
            "Phụ tùng lỗi áp suất sau 4.200km còn hạn bảo hành 12 tháng, đề xuất cấp mới & thu hồi lõi.",
            22_800_000m, "Trần Đức Minh", "Cố vấn Dịch vụ",
            1, 2, "Kỹ thuật trưởng Bảo hành", "Đặng Quốc Khánh", null,
            "Pending", now.AddHours(6).ToString("O"), req4Steps,
            "Đã đính kèm ảnh chụp số seri và log chẩn đoán GDS.", null, now.AddHours(-1.5).ToString("O"), now.AddHours(-1.5).ToString("O"), ct);
        await InsertAuditAsync(conn, id4, "Tạo hồ sơ duyệt", "Trần Đức Minh", "Cố vấn Dịch vụ",
            "Trình duyệt bảo hành phụ tùng WAR-CLM-558",
            new Dictionary<string, object?> { ["status"] = "Draft", ["currentLevel"] = 0 },
            new Dictionary<string, object?> { ["status"] = "Pending", ["currentLevel"] = 1, ["currentApproverRole"] = "Kỹ thuật trưởng Bảo hành", ["amount"] = 22_800_000m },
            now.AddHours(-1.5).ToString("O"), ct);

        var req5Steps = new List<ApprovalStepDto>
        {
            new(1, "Trưởng bộ phận Mua hàng", "Nguyễn Văn Sơn", "son.nv@miniparts.vn", 8, "Approved", "Nguyễn Văn Sơn", now.AddHours(-1).ToString("O"), "Duyệt nhanh PO dưới 30 triệu giao trong ngày.")
        };
        var id5 = await InsertRequestAsync(conn, isPg, "APR-PRT-4205", rPo1, "PARTS_PO", "PO-LOC-2026-309",
            "Phiếu mua khẩn 40 bình ắc quy Varta & Dầu hộp số ATF (26,2tr)",
            "Bổ sung nhanh vật tư tiêu hao phục vụ xưởng dịch vụ cuối tuần — hạn mức dưới 30 triệu.",
            26_200_000m, "Hoàng Hải Yến", "Mua hàng Phụ tùng",
            1, 1, "Trưởng bộ phận Mua hàng", "Nguyễn Văn Sơn", null,
            "Approved", now.AddHours(5).ToString("O"), req5Steps,
            "Duyệt nhanh PO dưới 30 triệu giao trong ngày.", now.AddHours(-1).ToString("O"), now.AddHours(-3).ToString("O"), now.AddHours(-1).ToString("O"), ct);
        await InsertAuditAsync(conn, id5, "Phê duyệt hoàn tất", "Nguyễn Văn Sơn", "Trưởng bộ phận Mua hàng",
            "Duyệt nhanh PO dưới 30 triệu giao trong ngày.",
            new Dictionary<string, object?> { ["status"] = "Pending", ["currentLevel"] = 1 },
            new Dictionary<string, object?> { ["status"] = "Approved", ["currentLevel"] = 1, ["lastDecisionNote"] = "Duyệt nhanh PO dưới 30 triệu giao trong ngày." },
            now.AddHours(-1).ToString("O"), ct);
    }

    private static async Task<long> InsertRuleAsync(
        DbConnection conn, bool isPg,
        string ruleCode, string docType, string name,
        decimal minAmount, decimal? maxAmount, List<ApprovalStepDto> steps,
        int slaHours, string escalateToRole,
        string? delegateFrom, string? delegateTo, string? delegateUntilUtc, string? delegateReason,
        bool isActive, string updatedAtUtc, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = isPg
            ? @"
INSERT INTO VinaApprovalRules
(AppCode, RuleCode, DocType, Name, MinAmount, MaxAmount, StepsJson, SlaHours, EscalateToRole, DelegateFrom, DelegateTo, DelegateUntilUtc, DelegateReason, IsActive, UpdatedAtUtc)
VALUES
(@AppCode, @RuleCode, @DocType, @Name, @MinAmount, @MaxAmount, @StepsJson, @SlaHours, @EscalateToRole, @DelegateFrom, @DelegateTo, @DelegateUntilUtc, @DelegateReason, @IsActive, @UpdatedAtUtc)
RETURNING Id;"
            : @"
INSERT INTO VinaApprovalRules
(AppCode, RuleCode, DocType, Name, MinAmount, MaxAmount, StepsJson, SlaHours, EscalateToRole, DelegateFrom, DelegateTo, DelegateUntilUtc, DelegateReason, IsActive, UpdatedAtUtc)
VALUES
(@AppCode, @RuleCode, @DocType, @Name, @MinAmount, @MaxAmount, @StepsJson, @SlaHours, @EscalateToRole, @DelegateFrom, @DelegateTo, @DelegateUntilUtc, @DelegateReason, @IsActive, @UpdatedAtUtc);
SELECT last_insert_rowid();";

        AddParam(cmd, "@AppCode", AppCode);
        AddParam(cmd, "@RuleCode", ruleCode);
        AddParam(cmd, "@DocType", docType);
        AddParam(cmd, "@Name", name);
        AddParam(cmd, "@MinAmount", minAmount);
        AddParam(cmd, "@MaxAmount", (object?)maxAmount ?? DBNull.Value);
        AddParam(cmd, "@StepsJson", JsonSerializer.Serialize(steps, JsonOpts));
        AddParam(cmd, "@SlaHours", slaHours);
        AddParam(cmd, "@EscalateToRole", escalateToRole);
        AddParam(cmd, "@DelegateFrom", (object?)delegateFrom ?? DBNull.Value);
        AddParam(cmd, "@DelegateTo", (object?)delegateTo ?? DBNull.Value);
        AddParam(cmd, "@DelegateUntilUtc", (object?)delegateUntilUtc ?? DBNull.Value);
        AddParam(cmd, "@DelegateReason", (object?)delegateReason ?? DBNull.Value);
        AddParam(cmd, "@IsActive", isActive ? 1 : 0);
        AddParam(cmd, "@UpdatedAtUtc", updatedAtUtc);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct));
    }

    private static async Task<long> InsertRequestAsync(
        DbConnection conn, bool isPg,
        string requestCode, long ruleId, string docType, string docNo, string title, string summary,
        decimal amount, string requesterName, string requesterDept,
        int currentLevel, int totalLevels, string currentApproverRole, string currentApproverName,
        string? delegatedTo, string status, string slaDeadlineUtc, List<ApprovalStepDto> steps,
        string lastDecisionNote, string? decidedAtUtc, string createdAtUtc, string updatedAtUtc, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = isPg
            ? @"
INSERT INTO VinaApprovalRequests
(AppCode, RequestCode, RuleId, DocType, DocNo, Title, Summary, Amount, RequesterName, RequesterDept, CurrentLevel, TotalLevels, CurrentApproverRole, CurrentApproverName, DelegatedTo, Status, SlaDeadlineUtc, StepsJson, LastDecisionNote, DecidedAtUtc, CreatedAtUtc, UpdatedAtUtc)
VALUES
(@AppCode, @RequestCode, @RuleId, @DocType, @DocNo, @Title, @Summary, @Amount, @RequesterName, @RequesterDept, @CurrentLevel, @TotalLevels, @CurrentApproverRole, @CurrentApproverName, @DelegatedTo, @Status, @SlaDeadlineUtc, @StepsJson, @LastDecisionNote, @DecidedAtUtc, @CreatedAtUtc, @UpdatedAtUtc)
RETURNING Id;"
            : @"
INSERT INTO VinaApprovalRequests
(AppCode, RequestCode, RuleId, DocType, DocNo, Title, Summary, Amount, RequesterName, RequesterDept, CurrentLevel, TotalLevels, CurrentApproverRole, CurrentApproverName, DelegatedTo, Status, SlaDeadlineUtc, StepsJson, LastDecisionNote, DecidedAtUtc, CreatedAtUtc, UpdatedAtUtc)
VALUES
(@AppCode, @RequestCode, @RuleId, @DocType, @DocNo, @Title, @Summary, @Amount, @RequesterName, @RequesterDept, @CurrentLevel, @TotalLevels, @CurrentApproverRole, @CurrentApproverName, @DelegatedTo, @Status, @SlaDeadlineUtc, @StepsJson, @LastDecisionNote, @DecidedAtUtc, @CreatedAtUtc, @UpdatedAtUtc);
SELECT last_insert_rowid();";

        AddParam(cmd, "@AppCode", AppCode);
        AddParam(cmd, "@RequestCode", requestCode);
        AddParam(cmd, "@RuleId", ruleId);
        AddParam(cmd, "@DocType", docType);
        AddParam(cmd, "@DocNo", docNo);
        AddParam(cmd, "@Title", title);
        AddParam(cmd, "@Summary", summary);
        AddParam(cmd, "@Amount", amount);
        AddParam(cmd, "@RequesterName", requesterName);
        AddParam(cmd, "@RequesterDept", requesterDept);
        AddParam(cmd, "@CurrentLevel", currentLevel);
        AddParam(cmd, "@TotalLevels", totalLevels);
        AddParam(cmd, "@CurrentApproverRole", currentApproverRole);
        AddParam(cmd, "@CurrentApproverName", currentApproverName);
        AddParam(cmd, "@DelegatedTo", (object?)delegatedTo ?? DBNull.Value);
        AddParam(cmd, "@Status", status);
        AddParam(cmd, "@SlaDeadlineUtc", slaDeadlineUtc);
        AddParam(cmd, "@StepsJson", JsonSerializer.Serialize(steps, JsonOpts));
        AddParam(cmd, "@LastDecisionNote", lastDecisionNote);
        AddParam(cmd, "@DecidedAtUtc", (object?)decidedAtUtc ?? DBNull.Value);
        AddParam(cmd, "@CreatedAtUtc", createdAtUtc);
        AddParam(cmd, "@UpdatedAtUtc", updatedAtUtc);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct));
    }

    private static async Task InsertAuditAsync(
        DbConnection conn, long requestId, string action, string actor, string actorRole, string note,
        Dictionary<string, object?> beforeObj, Dictionary<string, object?> afterObj, string createdAtUtc,
        CancellationToken ct, DbTransaction? tx = null)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"
INSERT INTO VinaApprovalAudit (RequestId, Action, Actor, ActorRole, Note, BeforeJson, AfterJson, CreatedAtUtc)
VALUES (@RequestId, @Action, @Actor, @ActorRole, @Note, @BeforeJson, @AfterJson, @CreatedAtUtc)";
        AddParam(cmd, "@RequestId", requestId);
        AddParam(cmd, "@Action", action);
        AddParam(cmd, "@Actor", actor);
        AddParam(cmd, "@ActorRole", actorRole);
        AddParam(cmd, "@Note", note);
        AddParam(cmd, "@BeforeJson", JsonSerializer.Serialize(beforeObj, JsonOpts));
        AddParam(cmd, "@AfterJson", JsonSerializer.Serialize(afterObj, JsonOpts));
        AddParam(cmd, "@CreatedAtUtc", createdAtUtc);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<List<ApprovalRuleDto>> LoadRulesAsync(DbConnection conn, CancellationToken ct, DbTransaction? tx = null)
    {
        var list = new List<ApprovalRuleDto>();
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"
SELECT Id, RuleCode, DocType, Name, MinAmount, MaxAmount, StepsJson, SlaHours, EscalateToRole,
       DelegateFrom, DelegateTo, DelegateUntilUtc, DelegateReason, IsActive, UpdatedAtUtc
FROM VinaApprovalRules
WHERE AppCode = @AppCode
ORDER BY DocType, MinAmount, Id";
        AddParam(cmd, "@AppCode", AppCode);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            list.Add(ReadRule(r));
        }
        return list;
    }

    private static async Task<ApprovalRuleDto?> GetRuleByIdAsync(DbConnection conn, long id, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
SELECT Id, RuleCode, DocType, Name, MinAmount, MaxAmount, StepsJson, SlaHours, EscalateToRole,
       DelegateFrom, DelegateTo, DelegateUntilUtc, DelegateReason, IsActive, UpdatedAtUtc
FROM VinaApprovalRules
WHERE Id = @Id AND AppCode = @AppCode";
        AddParam(cmd, "@Id", id);
        AddParam(cmd, "@AppCode", AppCode);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct) ? ReadRule(r) : null;
    }

    private static ApprovalRuleDto ReadRule(DbDataReader r)
    {
        var steps = ParseSteps(r.GetString(6));
        var delegateTo = r.IsDBNull(10) ? null : r.GetString(10);
        var delegateUntil = r.IsDBNull(11) ? null : r.GetString(11);
        var untilDt = ParseUtc(delegateUntil);
        var delegationActive = !string.IsNullOrWhiteSpace(delegateTo) && (!untilDt.HasValue || untilDt.Value >= DateTime.UtcNow);
        return new ApprovalRuleDto(
            Id: r.GetInt64(0),
            RuleCode: r.GetString(1),
            DocType: r.GetString(2),
            Name: r.GetString(3),
            MinAmount: Convert.ToDecimal(r.GetValue(4), CultureInfo.InvariantCulture),
            MaxAmount: r.IsDBNull(5) ? null : Convert.ToDecimal(r.GetValue(5), CultureInfo.InvariantCulture),
            Steps: steps,
            SlaHours: r.GetInt32(7),
            EscalateToRole: r.GetString(8),
            DelegateFrom: r.IsDBNull(9) ? null : r.GetString(9),
            DelegateTo: delegateTo,
            DelegateUntilUtc: delegateUntil,
            DelegateReason: r.IsDBNull(12) ? null : r.GetString(12),
            DelegationActive: delegationActive,
            IsActive: r.GetInt32(13) == 1,
            UpdatedAtUtc: r.GetString(14));
    }

    private static async Task<List<ApprovalRequestRow>> LoadRequestsAsync(
        DbConnection conn,
        Dictionary<long, ApprovalRuleDto> ruleById,
        CancellationToken ct,
        DbTransaction? tx = null)
    {
        var list = new List<ApprovalRequestRow>();
        var now = DateTime.UtcNow;
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"
SELECT Id, RequestCode, RuleId, DocType, DocNo, Title, Summary, Amount, RequesterName, RequesterDept,
       CurrentLevel, TotalLevels, CurrentApproverRole, CurrentApproverName, DelegatedTo, Status,
       SlaDeadlineUtc, StepsJson, LastDecisionNote, DecidedAtUtc, CreatedAtUtc, UpdatedAtUtc
FROM VinaApprovalRequests
WHERE AppCode = @AppCode
ORDER BY CASE Status WHEN 'Escalated' THEN 0 WHEN 'Pending' THEN 1 WHEN 'Approved' THEN 2 ELSE 3 END, Id DESC";
        AddParam(cmd, "@AppCode", AppCode);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var ruleId = r.GetInt64(2);
            var rule = ruleById.GetValueOrDefault(ruleId);
            var status = r.GetString(15);
            var slaStr = r.GetString(16);
            var slaDt = ParseUtc(slaStr);
            var isOverdue = (status is "Pending" or "Escalated") && slaDt.HasValue && slaDt.Value < now;
            var overdueHours = isOverdue && slaDt.HasValue ? Math.Round((now - slaDt.Value).TotalHours, 1) : 0;

            list.Add(new ApprovalRequestRow(
                Id: r.GetInt64(0),
                RequestCode: r.GetString(1),
                RuleId: ruleId,
                RuleCode: rule?.RuleCode ?? "",
                RuleName: rule?.Name ?? "",
                DocType: r.GetString(3),
                DocNo: r.GetString(4),
                Title: r.GetString(5),
                Summary: r.IsDBNull(6) ? "" : r.GetString(6),
                Amount: Convert.ToDecimal(r.GetValue(7), CultureInfo.InvariantCulture),
                RequesterName: r.GetString(8),
                RequesterDept: r.GetString(9),
                CurrentLevel: r.GetInt32(10),
                TotalLevels: r.GetInt32(11),
                CurrentApproverRole: r.GetString(12),
                CurrentApproverName: r.GetString(13),
                DelegatedTo: r.IsDBNull(14) ? null : r.GetString(14),
                Status: status,
                SlaDeadlineUtc: slaStr,
                IsOverdue: isOverdue,
                OverdueHours: overdueHours,
                EscalateToRole: rule?.EscalateToRole ?? "Tổng Giám đốc",
                Steps: ParseSteps(r.GetString(17)),
                LastDecisionNote: r.IsDBNull(18) ? "" : r.GetString(18),
                DecidedAtUtc: r.IsDBNull(19) ? null : r.GetString(19),
                CreatedAtUtc: r.GetString(20),
                UpdatedAtUtc: r.GetString(21)));
        }
        return list;
    }

    private static async Task<DbConnection> OpenConnectionAsync(string connectionString, CancellationToken ct)
    {
        DbConnection conn = DbUtil.IsPostgres(connectionString)
            ? new NpgsqlConnection(DbUtil.ToNpgsql(connectionString))
            : new SqliteConnection(connectionString);
        await conn.OpenAsync(ct);
        return conn;
    }

    private static void AddParam(DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }

    private static List<ApprovalStepDto> NormalizeSteps(List<ApprovalStepDto>? steps)
    {
        if (steps is null || steps.Count == 0) return new List<ApprovalStepDto>();
        return steps
            .Where(s => !string.IsNullOrWhiteSpace(s.Role))
            .Select((s, idx) => new ApprovalStepDto(
                Level: idx + 1,
                Role: s.Role.Trim(),
                ApproverName: string.IsNullOrWhiteSpace(s.ApproverName) ? s.Role.Trim() : s.ApproverName.Trim(),
                ApproverEmail: TrimOrNull(s.ApproverEmail),
                SlaHours: s.SlaHours > 0 ? s.SlaHours : 8,
                Status: s.Status ?? "Pending"))
            .ToList();
    }

    private static List<ApprovalStepDto> ParseSteps(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<ApprovalStepDto>>(json, JsonOpts) ?? new List<ApprovalStepDto>();
        }
        catch
        {
            return new List<ApprovalStepDto>();
        }
    }

    private static Dictionary<string, object?> ParseJsonObject(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            var dict = new Dictionary<string, object?>();
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return dict;
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                dict[p.Name] = p.Value.ValueKind switch
                {
                    JsonValueKind.String => p.Value.GetString(),
                    JsonValueKind.Number => p.Value.TryGetInt64(out var l) ? l : p.Value.GetDecimal(),
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    JsonValueKind.Null => null,
                    _ => p.Value.GetRawText()
                };
            }
            return dict;
        }
        catch
        {
            return new Dictionary<string, object?>();
        }
    }

    private static DateTime? ParseUtc(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var dt)
            ? dt
            : null;
    }

    private static string? TrimOrNull(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // Người và vai ghi vào nhật ký phê duyệt lấy từ phiên đăng nhập, không lấy từ dữ liệu client gửi lên.
    private static string ResolveActorName(ClaimsPrincipal user)
    {
        return user.FindFirst("name")?.Value
            ?? user.Identity?.Name
            ?? user.FindFirst("email")?.Value
            ?? "Quản lý Kho Phụ tùng";
    }

    private static string ResolveActorId(ClaimsPrincipal user) =>
        user.FindFirst("sub")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("email")?.Value ?? "";

    private static string ResolveActorRole(ClaimsPrincipal user)
    {
        var roles = user.FindAll("role").Concat(user.FindAll(ClaimTypes.Role)).Select(c => c.Value).Distinct().ToList();
        return roles.Count > 0 ? string.Join(", ", roles) : "Chưa có vai trò";
    }
}
