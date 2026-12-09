using System.Security.Claims;

namespace MiniParts.Data;

public interface IActorContext
{
    string ActorId { get; set; }
    string ActorName { get; set; }
    string ActorEmail { get; set; }
    IReadOnlyList<string> Roles { get; set; }
    bool IsHttpRequest { get; set; }
    bool HasAnyRole(params string[] allowedRoles);
    void EnsureRole(string actionLabel, params string[] allowedRoles);
    void EnsureMakerNotChecker(string? createdBy, string docLabel);
}

public sealed class ActorContext : IActorContext
{
    public string ActorId { get; set; } = "system";
    public string ActorName { get; set; } = "system";
    public string ActorEmail { get; set; } = "system@vinacore.local";
    public IReadOnlyList<string> Roles { get; set; } = ["Admin"];
    public bool IsHttpRequest { get; set; } = false;

    public bool HasAnyRole(params string[] allowedRoles)
    {
        if (allowedRoles is null || allowedRoles.Length == 0) return true;
        foreach (var r in Roles)
        {
            if (string.Equals(r, "Admin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(r, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
                return true;
            if (allowedRoles.Any(a => string.Equals(a, r, StringComparison.OrdinalIgnoreCase)))
                return true;
        }
        return false;
    }

    public void EnsureRole(string actionLabel, params string[] allowedRoles)
    {
        if (!HasAnyRole(allowedRoles))
            throw new UnauthorizedAccessException($"Không đủ quyền thực hiện '{actionLabel}'. Yêu cầu vai trò: {string.Join(" / ", allowedRoles)}.");
    }

    public void EnsureMakerNotChecker(string? createdBy, string docLabel)
    {
        if (string.IsNullOrWhiteSpace(createdBy)) return;
        var maker = createdBy.Trim();
        var checkerEmail = (ActorEmail ?? "").Trim();
        var checkerName = (ActorName ?? "").Trim();
        var checkerId = (ActorId ?? "").Trim();

        // In unit tests without HTTP context and default "system", allow if maker is a different label,
        // otherwise strictly block whenever maker matches current actor email/name/id!
        bool same = (!string.IsNullOrEmpty(checkerEmail) && string.Equals(maker, checkerEmail, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(checkerName) && string.Equals(maker, checkerName, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(checkerId) && string.Equals(maker, checkerId, StringComparison.OrdinalIgnoreCase));

        if (same)
            throw new InvalidOperationException($"Vi phạm kiểm soát Maker ≠ Checker trên {docLabel}: người lập ({maker}) không được tự duyệt chứng từ của chính mình.");
    }

    public void PopulateFromPrincipal(ClaimsPrincipal? principal)
    {
        IsHttpRequest = true;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            ActorId = "anonymous";
            ActorName = "anonymous";
            ActorEmail = "";
            Roles = [];
            return;
        }

        ActorEmail = principal.FindFirst("email")?.Value
            ?? principal.FindFirst(ClaimTypes.Email)?.Value
            ?? "";
        ActorName = principal.FindFirst("name")?.Value
            ?? principal.Identity?.Name
            ?? ActorEmail
            ?? "authenticated-user";
        ActorId = !string.IsNullOrWhiteSpace(ActorEmail)
            ? ActorEmail
            : (principal.FindFirst("sub")?.Value ?? ActorName);

        var roles = principal.FindAll("role")
            .Concat(principal.FindAll(ClaimTypes.Role))
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Standard VinaCore admin accounts always receive Admin role if claim missing
        if (roles.Count == 0 && (
            ActorEmail.Equals("kientlt59@mmail.com", StringComparison.OrdinalIgnoreCase) ||
            ActorEmail.Equals("tltkien1705@gmail.com", StringComparison.OrdinalIgnoreCase) ||
            ActorEmail.Equals("vun75584@gmail.com", StringComparison.OrdinalIgnoreCase)))
        {
            roles.Add("Admin");
        }
        if (roles.Count == 0) roles.Add("Staff");
        Roles = roles;
    }
}
