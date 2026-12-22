import math
import struct
import io
import os
import numpy as np
from PIL import Image, ImageFilter


def clamp(a, lo=0.0, hi=1.0):
    return np.clip(a, lo, hi)


def smoothstep(edge0, edge1, x):
    t = clamp((x - edge0) / (edge1 - edge0))
    return t * t * (3.0 - 2.0 * t)


def sd_rounded_box(px, py, bx, by, r):
    qx = np.abs(px) - bx + r
    qy = np.abs(py) - by + r
    outside = np.sqrt(np.maximum(qx, 0.0) ** 2 + np.maximum(qy, 0.0) ** 2)
    inside = np.minimum(np.maximum(qx, qy), 0.0)
    return outside + inside - r


def sd_four_point_star(px, py, cx, cy, r_outer, sharpness=2.4):
    dx = np.abs(px - cx) / r_outer
    dy = np.abs(py - cy) / r_outer
    # Superellipse star |x|^(1/s) + |y|^(1/s) <= 1
    p = 1.0 / sharpness
    val = (dx ** p + dy ** p) ** sharpness
    return (val - 1.0) * r_outer * 0.45


def alpha_over(dst, src_rgb, src_a):
    """Composite premultiplied-like RGB + alpha onto RGBA float array (H, W, 4)."""
    sa = clamp(src_a)[..., None]
    da = dst[..., 3:4]
    out_a = sa + da * (1.0 - sa)
    safe_a = np.where(out_a > 1e-6, out_a, 1.0)
    out_rgb = (src_rgb * sa + dst[..., :3] * da * (1.0 - sa)) / safe_a
    return np.concatenate([out_rgb, out_a], axis=-1)


def render_icon(size=1024):
    coords = np.linspace(-1.0, 1.0, size, dtype=np.float32)
    xx, yy = np.meshgrid(coords, coords)

    canvas = np.zeros((size, size, 4), dtype=np.float32)

    # 1. Outer rounded squircle container (slight margin for shadow/clean edges)
    box_half = 0.87
    box_rad = 0.27
    d_box = sd_rounded_box(xx, yy, box_half, box_half, box_rad)
    aa = 2.4 / size
    mask_box = 1.0 - smoothstep(-aa, aa, d_box)

    # Soft drop shadow under badge (subtle, stays inside canvas)
    d_shadow = sd_rounded_box(xx, yy - 0.035, box_half * 0.99, box_half * 0.99, box_rad)
    shadow_a = (1.0 - smoothstep(-0.02, 0.10, d_shadow)) * 0.42
    shadow_rgb = np.zeros((size, size, 3), dtype=np.float32)
    shadow_rgb[..., 0] = 0.02
    shadow_rgb[..., 1] = 0.03
    shadow_rgb[..., 2] = 0.09
    canvas = alpha_over(canvas, shadow_rgb, shadow_a)

    # 2. Rich midnight sky gradient inside squircle
    t_diag = clamp((xx * 0.42 + yy * 0.58 + 1.0) * 0.5)
    c_top = np.array([0.075, 0.118, 0.275], dtype=np.float32)   # Deep sapphire midnight
    c_mid = np.array([0.055, 0.082, 0.196], dtype=np.float32)   # Obsidian navy
    c_bot = np.array([0.125, 0.088, 0.235], dtype=np.float32)   # Twilight indigo-violet

    bg = np.where(
        t_diag[..., None] < 0.52,
        c_top * (1.0 - t_diag[..., None] / 0.52) + c_mid * (t_diag[..., None] / 0.52),
        c_mid * (1.0 - (t_diag[..., None] - 0.52) / 0.48) + c_bot * ((t_diag[..., None] - 0.52) / 0.48),
    )

    # Ambient nebula / aurora light blooms inside background
    r_glow1 = np.sqrt((xx - 0.34) ** 2 + (yy + 0.38) ** 2)
    glow1 = np.exp(-(r_glow1 ** 2) / 0.36)[..., None] * np.array([0.16, 0.44, 0.62], dtype=np.float32)

    r_glow2 = np.sqrt((xx + 0.38) ** 2 + (yy - 0.32) ** 2)
    glow2 = np.exp(-(r_glow2 ** 2) / 0.40)[..., None] * np.array([0.28, 0.16, 0.46], dtype=np.float32)

    r_glow_center = np.sqrt((xx + 0.04) ** 2 + (yy + 0.02) ** 2)
    glow_c = np.exp(-(r_glow_center ** 2) / 0.28)[..., None] * np.array([0.12, 0.18, 0.34], dtype=np.float32)

    bg = clamp(bg + glow1 * 0.85 + glow2 * 0.72 + glow_c * 0.65)

    # Subtle distant horizon mountain curve at bottom of icon
    hill_y = 0.56 - 0.10 * np.sin((xx + 0.65) * 2.7) - 0.05 * np.cos(xx * 5.2)
    hill_mask = smoothstep(-0.012, 0.012, yy - hill_y)
    hill_col = np.array([0.045, 0.062, 0.155], dtype=np.float32)
    bg = bg * (1.0 - hill_mask[..., None] * 0.58) + hill_col * (hill_mask[..., None] * 0.58)

    # Glass bevel top-left sheen
    sheen = clamp(1.0 - ((xx + 0.55) ** 2 + (yy + 0.75) ** 2) * 1.15) * 0.14
    bg = clamp(bg + sheen[..., None] * np.array([0.65, 0.80, 1.0], dtype=np.float32))

    # Crisp luminous glass rim (1px-like inner border)
    rim = (1.0 - smoothstep(0.0, 0.028, np.abs(d_box + 0.015))) * mask_box
    rim_t = clamp((1.0 - (xx * 0.5 + yy * 0.5 + 0.5)) * 0.9 + 0.15)
    rim_col = np.array([0.55, 0.76, 1.0], dtype=np.float32) * rim_t[..., None]
    bg = clamp(bg + rim[..., None] * rim_col * 0.48)

    canvas = alpha_over(canvas, bg, mask_box)

    # 3. Precision Timer Dial Arc (275 deg glowing cyan-to-indigo ring with rounded caps)
    rc = np.sqrt(xx ** 2 + yy ** 2)
    ang = np.arctan2(yy, xx)  # -pi..pi, 0 is right, -pi/2 is top
    # Open gap in upper-right quadrant: between -62 deg (-1.08 rad) and +12 deg (+0.21 rad)
    gap_start = math.radians(-64.0)
    gap_end = math.radians(14.0)

    ring_r = 0.565
    ring_half_w = 0.056

    in_gap = (ang > gap_start) & (ang < gap_end)
    d_ring_radial = np.abs(rc - ring_r) - ring_half_w

    # Rounded endcaps at gap_start and gap_end
    cap1_x, cap1_y = ring_r * math.cos(gap_start), ring_r * math.sin(gap_start)
    cap2_x, cap2_y = ring_r * math.cos(gap_end), ring_r * math.sin(gap_end)
    d_cap1 = np.sqrt((xx - cap1_x) ** 2 + (yy - cap1_y) ** 2) - ring_half_w
    d_cap2 = np.sqrt((xx - cap2_x) ** 2 + (yy - cap2_y) ** 2) - ring_half_w

    d_arc = np.where(in_gap, np.minimum(d_cap1, d_cap2), d_ring_radial)

    # Ambient cyan-blue halo behind dial arc
    arc_glow_a = np.exp(-np.maximum(d_arc, 0.0) ** 2 / 0.0085) * 0.42 * mask_box
    arc_t = clamp((xx * 0.5 - yy * 0.5 + 0.65) / 1.3)
    c_arc_a = np.array([0.27, 0.90, 0.82], dtype=np.float32)  # Luminous aurora teal
    c_arc_b = np.array([0.38, 0.53, 1.00], dtype=np.float32)  # Electric starlight indigo
    c_arc_c = np.array([0.62, 0.44, 1.00], dtype=np.float32)  # Soft twilight violet
    arc_col = np.where(
        arc_t[..., None] < 0.5,
        c_arc_c * (1.0 - arc_t[..., None] * 2.0) + c_arc_b * (arc_t[..., None] * 2.0),
        c_arc_b * (1.0 - (arc_t[..., None] - 0.5) * 2.0) + c_arc_a * ((arc_t[..., None] - 0.5) * 2.0),
    )
    canvas = alpha_over(canvas, arc_col, arc_glow_a)

    # Solid crisp dial arc with subtle inner specular highlight
    arc_mask = (1.0 - smoothstep(-aa, aa, d_arc)) * mask_box
    arc_spec = (1.0 - smoothstep(0.0, ring_half_w * 0.9, np.abs(rc - (ring_r - 0.015)))) * 0.25
    arc_final_rgb = clamp(arc_col + arc_spec[..., None] * np.array([0.55, 0.75, 0.95], dtype=np.float32))
    canvas = alpha_over(canvas, arc_final_rgb, arc_mask)

    # Delicate tick marks at 12, 6, 9 o'clock outside the ring for timer feel
    for deg in (-90, 90, 180):
        rad = math.radians(deg)
        tx, ty = 0.705 * math.cos(rad), 0.705 * math.sin(rad)
        d_tick = np.sqrt((xx - tx) ** 2 + (yy - ty) ** 2) - 0.024
        tick_a = (1.0 - smoothstep(-aa, aa, d_tick)) * 0.68 * mask_box
        tick_rgb = np.full((size, size, 3), 0.0, dtype=np.float32)
        tick_rgb[..., 0] = 0.64
        tick_rgb[..., 1] = 0.84
        tick_rgb[..., 2] = 1.00
        canvas = alpha_over(canvas, tick_rgb, tick_a)

    # 4. Hero Golden-Pearl Crescent Moon (centered slightly down-left inside arc)
    mx, my = -0.045, 0.035
    r_moon = 0.335
    cut_x, cut_y = mx + 0.165, my - 0.125
    r_cut = 0.280

    d_outer = np.sqrt((xx - mx) ** 2 + (yy - my) ** 2) - r_moon
    d_inner = np.sqrt((xx - cut_x) ** 2 + (yy - cut_y) ** 2) - r_cut
    d_moon = np.maximum(d_outer, -d_inner)

    # Warm golden moonlight aura
    moon_glow_a = np.exp(-np.maximum(d_moon, 0.0) ** 2 / 0.016) * 0.50 * mask_box
    moon_glow_col = np.zeros((size, size, 3), dtype=np.float32)
    moon_glow_col[..., 0] = 1.00
    moon_glow_col[..., 1] = 0.82
    moon_glow_col[..., 2] = 0.42
    canvas = alpha_over(canvas, moon_glow_col, moon_glow_a)

    # Crisp moon body with warm pearl-to-amber gradient
    moon_mask = (1.0 - smoothstep(-aa, aa, d_moon)) * mask_box
    mt = clamp(((xx - mx) * 0.45 + (yy - my) * 0.75 + r_moon) / (2.0 * r_moon))
    m_top = np.array([1.00, 0.96, 0.80], dtype=np.float32)  # Luminous warm pearl
    m_bot = np.array([0.95, 0.69, 0.28], dtype=np.float32)  # Rich golden amber
    moon_rgb = m_top * (1.0 - mt[..., None]) + m_bot * mt[..., None]
    canvas = alpha_over(canvas, moon_rgb, moon_mask)

    # 5. Crisp 4-point starlight sparkles in the open upper-right quadrant
    star_specs = [
        (0.285, -0.235, 0.155, 2.35, np.array([1.00, 0.96, 0.82], dtype=np.float32), 0.98),
        (0.495, -0.410, 0.088, 2.30, np.array([0.65, 0.96, 0.96], dtype=np.float32), 0.92),
        (0.105, -0.355, 0.058, 2.25, np.array([0.85, 0.91, 1.00], dtype=np.float32), 0.85),
    ]
    for sx, sy, sr, sh, scol, sa in star_specs:
        d_st = sd_four_point_star(xx, yy, sx, sy, sr, sh)
        st_glow = np.exp(-np.maximum(d_st, 0.0) ** 2 / 0.0028) * 0.55 * sa * mask_box
        canvas = alpha_over(canvas, scol[None, None, :], st_glow)
        st_m = (1.0 - smoothstep(-aa, aa, d_st)) * sa * mask_box
        canvas = alpha_over(canvas, scol[None, None, :], st_m)

    # Tiny ambient constellation pinpoints
    dots = [
        (-0.56, -0.58, 0.018, 0.55),
        (-0.34, -0.68, 0.014, 0.45),
        (0.64, -0.14, 0.016, 0.50),
        (0.56, 0.54, 0.015, 0.40),
        (-0.62, 0.44, 0.014, 0.35),
    ]
    dot_col = np.array([0.88, 0.94, 1.00], dtype=np.float32)
    for dx, dy, dr, da in dots:
        dd = np.sqrt((xx - dx) ** 2 + (yy - dy) ** 2) - dr
        dm = (1.0 - smoothstep(-aa, aa, dd)) * da * mask_box
        canvas = alpha_over(canvas, dot_col[None, None, :], dm)

    img_u8 = (clamp(canvas) * 255.0 + 0.5).astype(np.uint8)
    return Image.fromarray(img_u8, mode="RGBA")


def save_multi_size_ico(master_img, ico_path):
    sizes = [256, 128, 64, 48, 32, 24, 16]
    png_blobs = []
    for s in sizes:
        resized = master_img.resize((s, s), Image.Resampling.LANCZOS)
        buf = io.BytesIO()
        resized.save(buf, format="PNG", optimize=True)
        png_blobs.append((s, buf.getvalue()))

    count = len(png_blobs)
    header = struct.pack("<HHH", 0, 1, count)
    entries = bytearray()
    offset = 6 + 16 * count
    for s, blob in png_blobs:
        w_byte = 0 if s >= 256 else s
        h_byte = 0 if s >= 256 else s
        entries += struct.pack("<BBBBHHII", w_byte, h_byte, 0, 0, 1, 32, len(blob), offset)
        offset += len(blob)

    with open(ico_path, "wb") as f:
        f.write(header)
        f.write(entries)
        for _, blob in png_blobs:
            f.write(blob)


if __name__ == "__main__":
    out_dir = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    ico_out = os.path.join(out_dir, "app.ico")
    preview_out = os.path.join(out_dir, "_preview_icon.png")

    master = render_icon(1024)
    save_multi_size_ico(master, ico_out)

    # Create a contact sheet showing 256px + 64px + 32px + 16px on dark & light backgrounds
    sheet = Image.new("RGBA", (620, 310), (18, 22, 34, 255))
    # Right half light background strip for icon contrast check
    light_bg = Image.new("RGBA", (310, 310), (236, 240, 248, 255))
    sheet.paste(light_bg, (310, 0))

    p256 = master.resize((220, 220), Image.Resampling.LANCZOS)
    sheet.alpha_composite(p256, (45, 45))
    for i, s in enumerate([96, 48, 32, 16]):
        im = master.resize((s, s), Image.Resampling.LANCZOS)
        sheet.alpha_composite(im, (340 + i * 62 if i < 2 else 340 + (i - 2) * 56, 55 if i < 2 else 185))
    sheet.save(preview_out)
    print(f"Generated {ico_out} ({os.path.getsize(ico_out)} bytes) and {preview_out}")
