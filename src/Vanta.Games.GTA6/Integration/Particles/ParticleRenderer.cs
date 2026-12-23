#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace Vanta.Games.GTA6.Integration.Particles;

/// <summary>A decoded sprite sheet: straight RGBA8 rows, top to bottom, cut into <see cref="Columns"/> x <see cref="Rows"/> frames.</summary>
public sealed class ParticleImage
{
    public int Width { get; init; }
    public int Height { get; init; }
    public byte[] Rgba { get; init; } = Array.Empty<byte>();
    public int Columns { get; set; } = 1;
    public int Rows { get; set; } = 1;
    /// <summary>Opaque greyscale sheet (masks, BC4): luminance is used as coverage.</summary>
    public bool LuminanceAlpha { get; init; }

    public static ParticleImage FromRgba(byte[] rgba, int width, int height)
    {
        // Opaque greyscale or red-only sheets (BC4) are coverage masks; opaque sheets with a flat blue channel
        // around 128 and a varying red/green pair are normal maps (BC5), which are not drawn as colour.
        bool opaque = true, grey = true, redOnly = true, flatBlue = true, varies = false;
        for (int i = 0; i + 3 < rgba.Length; i += 4)
        {
            byte r = rgba[i], g = rgba[i + 1], b = rgba[i + 2];
            if (rgba[i + 3] != 255) { opaque = false; break; }
            if (r != g || r != b) grey = false;
            if (g != 0 || b != 0) redOnly = false;
            if (b < 112 || b > 144) flatBlue = false;
            if (!varies && (r != rgba[0] || g != rgba[1])) varies = true;
        }
        return new ParticleImage
        {
            Width = width, Height = height, Rgba = rgba,
            LuminanceAlpha = opaque && (grey || redOnly),
            NormalMap = opaque && flatBlue && !grey && varies,
        };
    }

    /// <summary>Opaque two-channel normal map: not usable as the sprite's colour.</summary>
    public bool NormalMap { get; init; }

    /// <summary>A strip a few pixels high or wide (colour ramps, lookup tables): not a sprite.</summary>
    public bool Ramp => Width <= 8 || Height <= 8;

    /// <summary>Usable as the sprite's colour or coverage.</summary>
    public bool Drawable => !NormalMap && !Ramp && Rgba.Length > 0;
}

/// <summary>Orbit camera and frame options of the particle view (Z-up, metres, angles in degrees).</summary>
public sealed class ParticleCamera
{
    public Vector3 Target { get; set; } = new(0, 0, 1);
    public float Yaw { get; set; } = 35;
    public float Pitch { get; set; } = 18;
    public float Distance { get; set; } = 6;
    public float FovDegrees { get; set; } = 50;
    public bool Grid { get; set; } = true;
    /// <summary>Transparent background (exports): no background colour, alpha kept.</summary>
    public bool Transparent { get; set; }
    /// <summary>Background colour as 0xRRGGBB.</summary>
    public uint Background { get; set; } = 0x2B2E33;

    public Vector3 Eye
    {
        get
        {
            float y = Yaw * MathF.PI / 180, p = Math.Clamp(Pitch, -89, 89) * MathF.PI / 180;
            return Target + Distance * new Vector3(MathF.Cos(p) * MathF.Cos(y), MathF.Cos(p) * MathF.Sin(y), MathF.Sin(p));
        }
    }

    /// <summary>Fit the camera on a box.</summary>
    public void Frame(Vector3 min, Vector3 max)
    {
        Target = (min + max) * 0.5f;
        float radius = Math.Max(0.5f, (max - min).Length() * 0.5f);
        Distance = Math.Clamp(radius / MathF.Tan(FovDegrees * MathF.PI / 360) * 1.15f, 1.5f, 400f);
    }
}

/// <summary>
/// Software renderer of a particle frame: ground grid, then camera-facing sprites sorted far to near, textured with
/// their sheet's frame, tinted, alpha or additive blended. Draws into premultiplied float RGBA and converts to BGRA
/// (display) or straight RGBA (PNG). Bands of rows render in parallel; each band keeps the far-to-near order.
/// </summary>
public static class ParticleRenderer
{
    public readonly record struct Projected(float X, float Y, float Depth);

    sealed class View
    {
        public Matrix4x4 ViewMatrix;
        public float Focal, Cx, Cy;
        public int W, H;
        public bool Project(Vector3 p, out Projected s)
        {
            var v = Vector3.Transform(p, ViewMatrix);
            float depth = -v.Z;
            if (depth < 0.05f) { s = default; return false; }
            s = new Projected(Cx + v.X * Focal / depth, Cy - v.Y * Focal / depth, depth);
            return true;
        }
    }

    static View MakeView(ParticleCamera cam, int w, int h)
    {
        var eye = cam.Eye;
        var up = MathF.Abs(cam.Pitch) > 89 ? Vector3.UnitY : Vector3.UnitZ;
        return new View
        {
            ViewMatrix = Matrix4x4.CreateLookAt(eye, cam.Target, up), W = w, H = h,
            Focal = h * 0.5f / MathF.Tan(cam.FovDegrees * MathF.PI / 360), Cx = w * 0.5f, Cy = h * 0.5f,
        };
    }

    /// <summary>Screen position and depth of a world point (null behind the camera).</summary>
    public static Projected? Project(ParticleCamera cam, int w, int h, Vector3 p) =>
        MakeView(cam, w, h).Project(p, out var s) ? s : null;

    /// <summary>Render to straight RGBA8 (rows top to bottom).</summary>
    public static byte[] RenderRgba(IReadOnlyList<ParticleSprite> sprites, Func<int, ParticleImage?> imageForEmitter, ParticleCamera cam, int w, int h)
    {
        var buf = RenderFloat(sprites, imageForEmitter, cam, w, h);
        var rgba = new byte[w * h * 4];
        for (int i = 0; i < w * h; i++)
        {
            float a = buf[i * 4 + 3];
            float inv = cam.Transparent ? (a > 1e-4f ? 1 / a : 0) : 1;
            rgba[i * 4] = ToByte(buf[i * 4] * inv);
            rgba[i * 4 + 1] = ToByte(buf[i * 4 + 1] * inv);
            rgba[i * 4 + 2] = ToByte(buf[i * 4 + 2] * inv);
            rgba[i * 4 + 3] = cam.Transparent ? ToByte(a) : (byte)255;
        }
        return rgba;
    }

    /// <summary>Render into 32-bit BGRA pixels (Format32bppArgb as an int per pixel), always opaque.</summary>
    public static void RenderBgra(IReadOnlyList<ParticleSprite> sprites, Func<int, ParticleImage?> imageForEmitter, ParticleCamera cam, int w, int h, int[] target)
    {
        bool transparent = cam.Transparent;
        cam.Transparent = false;
        try
        {
            var buf = RenderFloat(sprites, imageForEmitter, cam, w, h);
            for (int i = 0; i < w * h; i++)
                target[i] = unchecked((int)(0xFF000000u | (uint)ToByte(buf[i * 4]) << 16 | (uint)ToByte(buf[i * 4 + 1]) << 8 | ToByte(buf[i * 4 + 2])));
        }
        finally { cam.Transparent = transparent; }
    }

    static byte ToByte(float v) => (byte)Math.Clamp((int)(MathF.Pow(Math.Clamp(v, 0, 1), 1 / 2.2f) * 255 + 0.5f), 0, 255);
    static float Linear(byte b) => SrgbToLinear[b];
    static readonly float[] SrgbToLinear = Enumerable.Range(0, 256).Select(i => MathF.Pow(i / 255f, 2.2f)).ToArray();

    /// <summary>Premultiplied linear RGBA floats.</summary>
    public static float[] RenderFloat(IReadOnlyList<ParticleSprite> sprites, Func<int, ParticleImage?> imageForEmitter, ParticleCamera cam, int w, int h)
    {
        if (w <= 0 || h <= 0) throw new ArgumentOutOfRangeException(nameof(w));
        var buf = new float[w * h * 4];
        var view = MakeView(cam, w, h);
        if (!cam.Transparent)
        {
            float r = Linear((byte)(cam.Background >> 16)), g = Linear((byte)(cam.Background >> 8)), b = Linear((byte)cam.Background);
            for (int i = 0; i < w * h; i++)
            {
                // a slight vertical gradient so depth reads better
                float k = 1.15f - 0.3f * (i / w) / (float)h;
                buf[i * 4] = r * k; buf[i * 4 + 1] = g * k; buf[i * 4 + 2] = b * k; buf[i * 4 + 3] = 1;
            }
        }
        if (cam.Grid) DrawGrid(buf, view, cam);

        var items = new List<(Projected P, ParticleSprite S)>(sprites.Count);
        foreach (var s in sprites)
            if (view.Project(s.Position, out var p)) items.Add((p, s));
        items.Sort((a, b) => b.P.Depth.CompareTo(a.P.Depth));
        if (items.Count == 0) return buf;

        int bands = Math.Clamp(Environment.ProcessorCount, 1, 16);
        int bandH = (h + bands - 1) / bands;
        Parallel.For(0, bands, band =>
        {
            int y0 = band * bandH, y1 = Math.Min(h, y0 + bandH);
            foreach (var (p, s) in items) DrawSprite(buf, view, p, s, imageForEmitter(s.Emitter), y0, y1);
        });
        return buf;
    }

    static void DrawSprite(float[] buf, View v, Projected p, ParticleSprite s, ParticleImage? img, int y0, int y1)
    {
        float hw = MathF.Max(0.25f, s.Width * 0.5f * v.Focal / p.Depth), hh = MathF.Max(0.25f, s.Height * 0.5f * v.Focal / p.Depth);
        if (hw > v.W * 4 || hh > v.H * 4) return;
        float cos = MathF.Cos(s.Angle), sin = MathF.Sin(s.Angle);
        float ex = MathF.Abs(cos) * hw + MathF.Abs(sin) * hh, ey = MathF.Abs(sin) * hw + MathF.Abs(cos) * hh;
        int minX = Math.Max(0, (int)MathF.Floor(p.X - ex)), maxX = Math.Min(v.W - 1, (int)MathF.Ceiling(p.X + ex));
        int minY = Math.Max(y0, (int)MathF.Floor(p.Y - ey)), maxY = Math.Min(y1 - 1, (int)MathF.Ceiling(p.Y + ey));
        if (minX > maxX || minY > maxY) return;
        var c = s.Colour;
        if (c.W <= 0.002f) return;
        bool additive = s.Blend == ParticleBlend.Additive;
        int cols = Math.Max(1, img?.Columns ?? 1), rows = Math.Max(1, img?.Rows ?? 1);
        int frame = Math.Clamp(s.Frame, 0, cols * rows - 1);
        float cellW = img != null ? img.Width / (float)cols : 1, cellH = img != null ? img.Height / (float)rows : 1;
        float cellX = img != null ? (frame % cols) * cellW : 0, cellY = img != null ? (frame / cols) * cellH : 0;
        for (int y = minY; y <= maxY; y++)
        {
            float dy = y + 0.5f - p.Y;
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x + 0.5f - p.X;
                // screen -> sprite local (u right, v down), -1..1
                float lu = (dx * cos + dy * sin) / hw, lv = (-dx * sin + dy * cos) / hh;
                if (lu < -1 || lu > 1 || lv < -1 || lv > 1) continue;
                float sr, sg, sb, sa;
                if (img == null)
                {
                    float d = 1 - (lu * lu + lv * lv);
                    if (d <= 0) continue;
                    sr = sg = sb = 1; sa = s.IsModel ? (d > 0.15f ? 1 : d / 0.15f) : d * d;
                    if (s.IsModel) { float shade = 0.55f + 0.45f * MathF.Max(0, -lu * 0.4f - lv * 0.6f + 0.5f); sr = sg = sb = shade; }
                }
                else Sample(img, cellX + (lu * 0.5f + 0.5f) * cellW, cellY + (lv * 0.5f + 0.5f) * cellH, cellX, cellY, cellW, cellH, out sr, out sg, out sb, out sa);
                float a = sa * c.W;
                if (a <= 0.001f) continue;
                int o = (y * v.W + x) * 4;
                float r = sr * c.X, g = sg * c.Y, b = sb * c.Z;
                if (additive)
                {
                    buf[o] += r * a; buf[o + 1] += g * a; buf[o + 2] += b * a;
                    buf[o + 3] = MathF.Min(1, buf[o + 3] + a * MathF.Min(1, (r + g + b) / 3) * (1 - buf[o + 3]));
                }
                else
                {
                    float k = 1 - MathF.Min(1, a);
                    buf[o] = r * a + buf[o] * k; buf[o + 1] = g * a + buf[o + 1] * k; buf[o + 2] = b * a + buf[o + 2] * k;
                    buf[o + 3] = MathF.Min(1, a) + buf[o + 3] * k;
                }
            }
        }
    }

    /// <summary>Bilinear sample inside one flipbook cell (clamped to the cell), linear colour.</summary>
    static void Sample(ParticleImage img, float fx, float fy, float cx, float cy, float cw, float ch, out float r, out float g, out float b, out float a)
    {
        fx = Math.Clamp(fx - 0.5f, cx, cx + cw - 1); fy = Math.Clamp(fy - 0.5f, cy, cy + ch - 1);
        int x0 = Math.Clamp((int)fx, 0, img.Width - 1), y0 = Math.Clamp((int)fy, 0, img.Height - 1);
        int x1 = Math.Min(x0 + 1, img.Width - 1), y1 = Math.Min(y0 + 1, img.Height - 1);
        float tx = fx - x0, ty = fy - y0;
        var d = img.Rgba;
        int w = img.Width;
        int o00 = (y0 * w + x0) * 4, o10 = (y0 * w + x1) * 4, o01 = (y1 * w + x0) * 4, o11 = (y1 * w + x1) * 4;
        float w00 = (1 - tx) * (1 - ty), w10 = tx * (1 - ty), w01 = (1 - tx) * ty, w11 = tx * ty;
        r = Linear(d[o00]) * w00 + Linear(d[o10]) * w10 + Linear(d[o01]) * w01 + Linear(d[o11]) * w11;
        g = Linear(d[o00 + 1]) * w00 + Linear(d[o10 + 1]) * w10 + Linear(d[o01 + 1]) * w01 + Linear(d[o11 + 1]) * w11;
        b = Linear(d[o00 + 2]) * w00 + Linear(d[o10 + 2]) * w10 + Linear(d[o01 + 2]) * w01 + Linear(d[o11 + 2]) * w11;
        a = (d[o00 + 3] * w00 + d[o10 + 3] * w10 + d[o01 + 3] * w01 + d[o11 + 3] * w11) / 255f;
        if (img.LuminanceAlpha) { a = MathF.Pow(r, 1 / 2.2f); r = g = b = 1; }
    }

    static void DrawGrid(float[] buf, View v, ParticleCamera cam)
    {
        int n = (int)Math.Clamp(MathF.Ceiling(cam.Distance * 1.5f), 5, 60);
        float cx = MathF.Round(cam.Target.X), cy = MathF.Round(cam.Target.Y);
        for (int i = -n; i <= n; i++)
        {
            bool major = ((int)(cx + i)) % 5 == 0, majorY = ((int)(cy + i)) % 5 == 0;
            Line(buf, v, new Vector3(cx + i, cy - n, 0), new Vector3(cx + i, cy + n, 0), cx + i == 0 ? new Vector3(0.1f, 0.65f, 0.15f) : new Vector3(0.45f), major ? 0.45f : 0.2f);
            Line(buf, v, new Vector3(cx - n, cy + i, 0), new Vector3(cx + n, cy + i, 0), cy + i == 0 ? new Vector3(0.75f, 0.12f, 0.1f) : new Vector3(0.45f), majorY ? 0.45f : 0.2f);
        }
        // up axis at the origin
        Line(buf, v, Vector3.Zero, new Vector3(0, 0, 1), new Vector3(0.15f, 0.3f, 0.9f), 0.7f);
    }

    static void Line(float[] buf, View v, Vector3 a, Vector3 b, Vector3 colour, float alpha)
    {
        // clip against the near plane in view space
        var va = Vector3.Transform(a, v.ViewMatrix); var vb = Vector3.Transform(b, v.ViewMatrix);
        const float near = -0.1f;
        if (va.Z > near && vb.Z > near) return;
        if (va.Z > near) va = Vector3.Lerp(va, vb, (va.Z - near) / (va.Z - vb.Z));
        else if (vb.Z > near) vb = Vector3.Lerp(vb, va, (vb.Z - near) / (vb.Z - va.Z));
        float ax = v.Cx + va.X * v.Focal / -va.Z, ay = v.Cy - va.Y * v.Focal / -va.Z;
        float bx = v.Cx + vb.X * v.Focal / -vb.Z, by = v.Cy - vb.Y * v.Focal / -vb.Z;
        float len = MathF.Max(MathF.Abs(bx - ax), MathF.Abs(by - ay));
        if (!float.IsFinite(len) || len > 20000) return;
        int steps = Math.Max(1, (int)len);
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            int x = (int)(ax + (bx - ax) * t), y = (int)(ay + (by - ay) * t);
            if ((uint)x >= (uint)v.W || (uint)y >= (uint)v.H) continue;
            int o = (y * v.W + x) * 4;
            float k = 1 - alpha;
            buf[o] = colour.X * alpha + buf[o] * k; buf[o + 1] = colour.Y * alpha + buf[o + 1] * k; buf[o + 2] = colour.Z * alpha + buf[o + 2] * k;
            buf[o + 3] = alpha + buf[o + 3] * k;
        }
    }

    /// <summary>
    /// Flipbook layout guess for a sheet of <paramref name="frames"/> frames: among grids that divide the image evenly with
    /// frames &lt;= cells &lt;= 1.6 * frames + 1 (at most 16 x 16), the one whose consecutive frames differ least relative
    /// to unrelated frame pairs. The sheet's grid is not stored in the particle data.
    /// </summary>
    public static (int Columns, int Rows) GuessGrid(ParticleImage img, int frames)
    {
        if (frames < 2 || img.Width < 8 || img.Height < 8) return (1, 1);
        (int, int, float)? best = null;
        for (int c = 1; c <= 16; c++)
            for (int r = 1; r <= 16; r++)
            {
                int cells = c * r;
                if (cells < frames || cells > frames * 1.6f + 1 || img.Width % c != 0 || img.Height % r != 0) continue;
                int fw = img.Width / c, fh = img.Height / r;
                int step = Math.Max(1, Math.Min(fw, fh) / 24);
                float Diff(int a, int b)
                {
                    int ax = a % c * fw, ay = a / c * fh, bx = b % c * fw, by = b / c * fh;
                    long sum = 0, n = 0;
                    for (int y = 0; y < fh; y += step)
                        for (int x = 0; x < fw; x += step)
                        {
                            int pa = ((ay + y) * img.Width + ax + x) * 4, pb = ((by + y) * img.Width + bx + x) * 4;
                            for (int k = 0; k < 4; k++) sum += Math.Abs(img.Rgba[pa + k] - img.Rgba[pb + k]);
                            n += 4;
                        }
                    return sum / (float)Math.Max(1, n);
                }
                float adj = 0, shuf = 0;
                for (int i = 0; i < frames - 1; i++) adj += Diff(i, i + 1);
                for (int i = 0; i < frames; i++) shuf += Diff(i, (i * 7 + 3) % frames);
                float score = adj / (frames - 1) / (shuf / frames + 1e-3f);
                if (best is null || score < best.Value.Item3) best = (c, r, score);
            }
        return best is { } b ? (b.Item1, b.Item2) : (1, 1);
    }
}
