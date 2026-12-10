using System.Text;
using Microsoft.EntityFrameworkCore;
using MiniParts.Models;

namespace MiniParts.Data;

/// <summary>Seed ảnh SVG phụ tùng ô tô vào MediaAssets cho các mã chưa có ImageUrl (idempotent).</summary>
public static class PartImageSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        var parts = await db.Parts.Where(p => p.ImageUrl == null || p.ImageUrl == "").ToListAsync();
        if (parts.Count == 0) return;
        var cache = new Dictionary<string, MediaAsset>();
        foreach (var p in parts)
        {
            var kind = KindOf(p.Sku);
            if (!cache.TryGetValue(kind, out var asset))
            {
                // Dùng lại ảnh seed đã có từ lần chạy trước (tránh nhân bản mỗi lần khởi động).
                asset = await db.MediaAssets.FirstOrDefaultAsync(a => a.OwnerType == "part-seed" && a.OwnerId == kind);
                if (asset is null)
                {
                    asset = new MediaAsset
                    {
                        OwnerType = "part-seed", OwnerId = kind, ContentType = "image/svg+xml",
                        Base64Data = Convert.ToBase64String(Encoding.UTF8.GetBytes(Svg(kind)))
                    };
                    db.MediaAssets.Add(asset);
                }
                cache[kind] = asset;
            }
            p.ImageUrl = "/api/v1/media/" + asset.Id;
        }
        await db.SaveChangesAsync();
    }

    private static string KindOf(string sku)
    {
        var s = sku.ToUpperInvariant();
        foreach (var (key, kind) in new[]
        {
            ("OIL", "oil"), ("ATF", "oil"), ("COOLANT", "oil"), ("FILT", "filter"), ("HEPA", "filter"), ("CABIN", "filter"),
            ("BRAKE", "pad"), ("ROTOR", "rotor"), ("SPARK", "spark"), ("BATT", "battery"), ("LITHIUM", "battery"),
            ("WIPER", "wiper"), ("BELT", "belt"), ("SHOCK", "shock"), ("LINK", "shock"), ("PUMP", "pump"),
            ("SENS", "sensor"), ("O2", "sensor"), ("TPMS", "sensor"), ("LED", "lamp"), ("MIR", "mirror"),
            ("BOARD", "chip"), ("CHARGER", "chip"), ("MOD", "chip")
        })
            if (s.Contains(key)) return kind;
        return "gear";
    }

    private static string Svg(string kind)
    {
        var (c1, c2, body) = kind switch
        {
            "oil" => ("#fef3c7", "#f59e0b", "<rect x='38' y='30' width='44' height='62' rx='8' fill='#f59e0b' stroke='#92400e' stroke-width='3'/><rect x='50' y='16' width='20' height='16' rx='3' fill='#92400e'/><rect x='44' y='50' width='32' height='22' rx='3' fill='#fff7ed'/><path d='M60 54c-5 6-6 9-6 11a6 6 0 0 0 12 0c0-2-1-5-6-11z' fill='#d97706'/>"),
            "filter" => ("#dbeafe", "#3b82f6", "<rect x='34' y='28' width='52' height='64' rx='7' fill='#2563eb' stroke='#1e3a8a' stroke-width='3'/><rect x='34' y='28' width='52' height='12' rx='5' fill='#1e3a8a'/><path d='M42 48h36M42 58h36M42 68h36M42 78h36' stroke='#bfdbfe' stroke-width='4' stroke-linecap='round'/>"),
            "pad" => ("#fee2e2", "#ef4444", "<path d='M26 78q0-34 34-34t34 34v8H26z' fill='#475569' stroke='#1e293b' stroke-width='3'/><path d='M34 78q0-24 26-24t26 24' fill='none' stroke='#cbd5e1' stroke-width='5'/><circle cx='42' cy='80' r='3' fill='#e2e8f0'/><circle cx='78' cy='80' r='3' fill='#e2e8f0'/>"),
            "rotor" => ("#e2e8f0", "#64748b", "<circle cx='60' cy='60' r='38' fill='#94a3b8' stroke='#334155' stroke-width='3'/><circle cx='60' cy='60' r='26' fill='#cbd5e1'/><circle cx='60' cy='60' r='10' fill='#334155'/><g fill='#334155'><circle cx='60' cy='42' r='3'/><circle cx='78' cy='60' r='3'/><circle cx='60' cy='78' r='3'/><circle cx='42' cy='60' r='3'/></g>"),
            "spark" => ("#fef9c3", "#eab308", "<rect x='52' y='14' width='16' height='34' rx='4' fill='#f8fafc' stroke='#64748b' stroke-width='3'/><rect x='46' y='48' width='28' height='16' fill='#475569'/><rect x='52' y='64' width='16' height='22' fill='#94a3b8'/><path d='M60 86v10M54 96h12' stroke='#1e293b' stroke-width='4' stroke-linecap='round'/>"),
            "battery" => ("#dcfce7", "#22c55e", "<rect x='20' y='38' width='80' height='52' rx='6' fill='#15803d' stroke='#14532d' stroke-width='3'/><rect x='32' y='28' width='14' height='10' fill='#14532d'/><rect x='74' y='28' width='14' height='10' fill='#14532d'/><path d='M64 48l-12 18h10l-4 16 16-22H62z' fill='#fde047'/>"),
            "wiper" => ("#e0f2fe", "#0ea5e9", "<path d='M22 88L98 40' stroke='#0f172a' stroke-width='7' stroke-linecap='round'/><path d='M30 98L102 52' stroke='#334155' stroke-width='4' stroke-linecap='round'/><path d='M20 40q40-26 80 0' fill='none' stroke='#38bdf8' stroke-width='3' stroke-dasharray='5 6'/>"),
            "belt" => ("#f1f5f9", "#475569", "<rect x='22' y='34' width='76' height='52' rx='26' fill='none' stroke='#1e293b' stroke-width='10'/><circle cx='48' cy='60' r='9' fill='#94a3b8'/><circle cx='74' cy='60' r='9' fill='#94a3b8'/>"),
            "shock" => ("#ede9fe", "#8b5cf6", "<rect x='52' y='12' width='16' height='20' rx='3' fill='#334155'/><path d='M60 32v10' stroke='#94a3b8' stroke-width='6'/><path d='M44 42h32l-6 8H50zM44 54h32l-6 8H50zM44 66h32l-6 8H50z' fill='#7c3aed'/><rect x='54' y='76' width='12' height='22' rx='3' fill='#475569'/>"),
            "pump" => ("#cffafe", "#06b6d4", "<circle cx='60' cy='60' r='32' fill='#0e7490' stroke='#164e63' stroke-width='3'/><circle cx='60' cy='60' r='10' fill='#a5f3fc'/><path d='M60 60l0-22M60 60l19 11M60 60l-19 11' stroke='#a5f3fc' stroke-width='6' stroke-linecap='round'/>"),
            "sensor" => ("#fce7f3", "#ec4899", "<rect x='42' y='14' width='36' height='26' rx='5' fill='#475569'/><rect x='50' y='40' width='20' height='36' fill='#94a3b8' stroke='#334155' stroke-width='3'/><path d='M50 56h20M50 64h20' stroke='#334155' stroke-width='3'/><path d='M60 76v16' stroke='#ec4899' stroke-width='6' stroke-linecap='round'/>"),
            "lamp" => ("#fef9c3", "#facc15", "<path d='M22 42q0-14 28-14h20q28 0 28 28t-28 30H50q-28 0-28-14z' fill='#e2e8f0' stroke='#475569' stroke-width='3'/><circle cx='50' cy='60' r='16' fill='#fde047' stroke='#ca8a04' stroke-width='3'/><path d='M76 46h16M76 60h18M76 74h16' stroke='#facc15' stroke-width='4' stroke-linecap='round'/>"),
            "mirror" => ("#e0e7ff", "#6366f1", "<path d='M28 40q0-16 30-16h14q22 0 22 30t-26 30H46q-18 0-18-20z' fill='#1e293b' stroke='#334155' stroke-width='3'/><path d='M38 40q0-8 20-8h12' fill='none' stroke='#93c5fd' stroke-width='4' stroke-linecap='round'/><rect x='18' y='62' width='12' height='10' rx='3' fill='#475569'/>"),
            "chip" => ("#d1fae5", "#10b981", "<rect x='30' y='30' width='60' height='60' rx='6' fill='#065f46' stroke='#022c22' stroke-width='3'/><rect x='46' y='46' width='28' height='28' rx='3' fill='#34d399'/><path d='M40 22v8M60 22v8M80 22v8M40 90v8M60 90v8M80 90v8M22 40h8M22 60h8M22 80h8M90 40h8M90 60h8M90 80h8' stroke='#94a3b8' stroke-width='4' stroke-linecap='round'/>"),
            _ => ("#f1f5f9", "#64748b", "<circle cx='60' cy='60' r='24' fill='#64748b' stroke='#1e293b' stroke-width='3'/><circle cx='60' cy='60' r='9' fill='#f1f5f9'/><path d='M60 20v14M60 86v14M20 60h14M86 60h14M32 32l10 10M78 78l10 10M88 32L78 42M42 78L32 88' stroke='#475569' stroke-width='8' stroke-linecap='round'/>")
        };
        return $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 120 120'><defs><linearGradient id='g' x1='0' y1='0' x2='1' y2='1'><stop offset='0' stop-color='{c1}'/><stop offset='1' stop-color='{c2}' stop-opacity='.55'/></linearGradient></defs><rect width='120' height='120' rx='18' fill='url(#g)'/>{body}</svg>";
    }
}
