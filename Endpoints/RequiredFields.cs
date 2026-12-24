using System.Reflection;

namespace MiniParts.Endpoints;

/// <summary>
/// Minimal API không tự kiểm trường bắt buộc: thân yêu cầu thiếu trường làm service rơi NullReference (HTTP 500).
/// Khi đó tìm trường không được để trống mà đang null và trả 400 kèm tên trường; không có trường nào thì giữ nguyên lỗi.
/// </summary>
public static class RequiredFields
{
    public static async ValueTask<object?> Filter(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        try { return await next(ctx); }
        catch (Exception ex) when (ex is NullReferenceException or ArgumentNullException)
        {
            var missing = ctx.Arguments.Where(a => a?.GetType().Assembly == typeof(RequiredFields).Assembly).SelectMany(a => Missing(a!)).ToList();
            if (missing.Count == 0) throw;
            return Results.BadRequest(new { error = "Thiếu trường bắt buộc: " + string.Join(", ", missing) + "." });
        }
    }

    public static IEnumerable<string> Missing(object dto)
    {
        var nullability = new NullabilityInfoContext();
        return dto.GetType().GetProperties()
            .Where(p => p.CanWrite && !p.PropertyType.IsValueType && nullability.Create(p).WriteState == NullabilityState.NotNull && p.GetValue(dto) is null)
            .Select(p => p.Name);
    }
}
