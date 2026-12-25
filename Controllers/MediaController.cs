using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;
using MiniParts.Services;

namespace MiniParts.Controllers;

public sealed record MediaUploadDto(string? OwnerType, string? OwnerId, string? FileName, string? DataUrl);

[ApiController]
[Route("api/v1/media")]
public sealed class MediaController(AppDbContext db, ITenantContext tenant) : ControllerBase
{
    private const int MaxBase64Chars = 7_000_000; // ~5MB nhị phân
    private static readonly Regex DataUrlRx = new(@"^data:(image/(?:png|jpeg|webp|gif|svg\+xml));base64,([A-Za-z0-9+/=\r\n]+)$", RegexOptions.Compiled);

    [HttpPost("upload")]
    [Authorize]
    public async Task<IActionResult> Upload([FromBody] MediaUploadDto dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.OwnerType)) return BadRequest(new { error = "Cần ownerType." });
        var m = DataUrlRx.Match(dto.DataUrl ?? "");
        if (!m.Success) return BadRequest(new { error = "dataUrl phải là ảnh PNG/JPEG/WebP/GIF/SVG dạng base64." });
        var b64 = m.Groups[2].Value;
        if (b64.Length > MaxBase64Chars) return BadRequest(new { error = "Ảnh vượt quá 5MB." });

        var asset = new MediaAsset
        {
            OwnerType = dto.OwnerType.Trim().ToLowerInvariant(),
            OwnerId = dto.OwnerId?.Trim() ?? "",
            ContentType = m.Groups[1].Value,
            Base64Data = b64,
            UpdatedAtUtc = DateTime.UtcNow
        };
        db.MediaAssets.Add(asset);
        await db.SaveChangesAsync(ct);
        return Ok(new { id = asset.Id, url = "/api/v1/media/" + asset.Id });
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var a = await db.MediaAssets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a is null) return NotFound();
        // SVG do người dùng tải lên có thể chứa script: chặn thực thi khi mở trực tiếp.
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; sandbox";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "public, max-age=86400";
        return File(Convert.FromBase64String(a.Base64Data), a.ContentType);
    }

    [HttpDelete("{id:guid}")]
    [Authorize]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        // Bảng ảnh không có cột tổ chức nên không biết ảnh của ai: chỉ tổ chức gốc được xóa.
        if (tenant.OrgId != TenantContext.DefaultOrgId) return StatusCode(StatusCodes.Status403Forbidden, new { error = SessionTenant.HomeMessage });
        var a = await db.MediaAssets.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a is null) return NotFound();
        db.MediaAssets.Remove(a);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
