#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Vehicles;

/// <summary>A tuning part to fit: its decoded model and the bone to mount it on (null = choose by fit).
/// <paramref name="Exact"/>: the mount comes from the game data (<paramref name="MountBone"/> null = the vehicle's space) and
/// <paramref name="Hides"/> names the body bones the part replaces.</summary>
public sealed record VehiclePartInput(string Name, string Kind, Gta6DecodedDrawable Drawable, string? MountBone = null,
    bool Exact = false, IReadOnlyList<string>? Hides = null);

public sealed class VehicleAssemblyOptions
{
    public bool Body { get; init; } = true;
    public bool Wheels { get; init; } = true;
    public Gta6DecodedDrawable? Rim { get; init; }
    public Gta6DecodedDrawable? Tyre { get; init; }
    /// <summary>Wheel collision discs of the body fragment (<see cref="VehicleWheelDiscs.Scan"/>).</summary>
    public IReadOnlyList<WheelDisc> Discs { get; init; } = Array.Empty<WheelDisc>();
    /// <summary>Game data wheel fits per axle (0 front, 1 rear): moved out (m) and widened (m); null = none.</summary>
    public float[]? WheelOut { get; init; }
    public float[]? WheelWide { get; init; }
    /// <summary>Rim radius / tyre radius of the fitted rim (0 = the models' own).</summary>
    public float RimRatio { get; init; }
    /// <summary>Brake discs and calipers (models around a unit disc of radius 0.5), per axle.</summary>
    public Gta6DecodedDrawable? BrakeDiscFront { get; init; }
    public Gta6DecodedDrawable? BrakeDiscRear { get; init; }
    public Gta6DecodedDrawable? CaliperFront { get; init; }
    public Gta6DecodedDrawable? CaliperRear { get; init; }
}

/// <summary>What the assembly did with one tuning part.</summary>
public sealed record VehiclePartReport(string Name, string Kind, string Mount, string How, float Fit, string? Replaces, int Triangles);

public sealed class VehicleAssemblyResult
{
    public Gta6DecodedDrawable Drawable { get; init; } = new();
    public List<VehiclePartReport> Parts { get; } = new();
    public List<string> Wheels { get; } = new();
    public List<string> Warnings { get; } = new();
    public int HiddenBodyTriangles { get; set; }
}

/// <summary>
/// Assemble a vehicle into one drawable rigged to the body's skeleton:
/// <list type="bullet">
/// <item>the body's geometry stays as it is (model space, each vertex on its own bone);</item>
/// <item>wheels: the rim and tyre models on every wheel bone, at the centre and radius of the wheel's collision disc,
/// mirrored on the right (x &gt; 0); rim and tyre are scaled alike, to the tyre's radius, so the rim's share of the wheel is
/// the models' own; a wheel bone without its disc gets a radius estimated from the body's height,
/// reported; a body without any disc (aircraft, boats) gets no wheels;</item>
/// <item>tuning parts: modelled around the bone they hang on (or the vehicle's own space). The bone is taken from the user,
/// else chosen by fit: the frame whose placement best overlaps the body's own piece on that bone (bounding-box IoU).
/// A good fit (IoU &gt;= <see cref="ReplaceFit"/>) replaces that piece: its body triangles are dropped. A poor fit falls back to the
/// table of part kinds (bonnet -&gt; bonnet bone, bumf -&gt; bumper_f ...), else the vehicle's space;</item>
/// <item>parts and wheels are skinned rigidly to their bone, so the GLB's doors, bonnet and wheels move with the rig.</item>
/// </list>
/// </summary>
public static class VehicleAssembler
{
    public const float ReplaceFit = 0.45f;
    const float MinFit = 0.15f;

    /// <summary>The bone a part kind is built around, when the fit does not tell (right parts take the right bone).</summary>
    static readonly Dictionary<string, (string[] Bones, string? Right)> KindBones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["bonnet"] = (new[] { "bonnet" }, null),
        ["scoop"] = (new[] { "bonnet" }, null),
        ["bumf"] = (new[] { "bumper_f" }, null),
        ["bumr"] = (new[] { "bumper_r" }, null),
        ["splitter"] = (new[] { "bumper_f" }, null),
        ["grille"] = (new[] { "bumper_f" }, null),
        ["bullbar"] = (new[] { "bumper_f" }, null),
        ["exhaust"] = (new[] { "exhaust" }, "exhaust_2"),
        ["exh"] = (new[] { "exhaust" }, "exhaust_2"),
    };

    /// <summary>Part kinds that take the place of a body panel ; others are added on top.</summary>
    public static bool Replacing(string kind) => kind is "bonnet" or "bumf" or "bumr" or "exhaust" or "exh";

    public readonly record struct Box(Vector3 Min, Vector3 Max)
    {
        public static readonly Box Empty = new(new Vector3(float.MaxValue), new Vector3(float.MinValue));
        public bool IsEmpty => Min.X > Max.X;
        public Box With(Vector3 p) => new(Vector3.Min(Min, p), Vector3.Max(Max, p));
        public Box With(Box b) => b.IsEmpty ? this : IsEmpty ? b : new(Vector3.Min(Min, b.Min), Vector3.Max(Max, b.Max));
        public float Volume => IsEmpty ? 0 : MathF.Max(Max.X - Min.X, 1e-3f) * MathF.Max(Max.Y - Min.Y, 1e-3f) * MathF.Max(Max.Z - Min.Z, 1e-3f);

        public Box Transformed(Matrix4x4 m)
        {
            if (IsEmpty) return this;
            var b = Empty;
            for (int i = 0; i < 8; i++)
                b = b.With(Vector3.Transform(new Vector3((i & 1) == 0 ? Min.X : Max.X, (i & 2) == 0 ? Min.Y : Max.Y, (i & 4) == 0 ? Min.Z : Max.Z), m));
            return b;
        }

        /// <summary>Intersection over union (thin boxes padded to 1 mm).</summary>
        public static float IoU(Box a, Box b)
        {
            if (a.IsEmpty || b.IsEmpty) return 0;
            var lo = Vector3.Max(a.Min, b.Min);
            var hi = Vector3.Min(a.Max, b.Max);
            if (lo.X > hi.X + 1e-3f || lo.Y > hi.Y + 1e-3f || lo.Z > hi.Z + 1e-3f) return 0;
            float inter = MathF.Max(hi.X - lo.X, 1e-3f) * MathF.Max(hi.Y - lo.Y, 1e-3f) * MathF.Max(hi.Z - lo.Z, 1e-3f);
            return inter / (a.Volume + b.Volume - inter);
        }
    }

    /// <summary>Bind-pose world matrix of each bone (inverse of its stored inverse bind; composed from the locals when that fails).</summary>
    public static Matrix4x4[] BindWorld(Gta6DecodedSkeleton? sk)
    {
        if (sk is null) return Array.Empty<Matrix4x4>();
        var w = new Matrix4x4[sk.Bones.Count];
        for (int i = 0; i < w.Length; i++)
        {
            var b = sk.Bones[i];
            var local = Matrix4x4.CreateScale(b.Scale) * Matrix4x4.CreateFromQuaternion(b.Rotation) * Matrix4x4.CreateTranslation(b.Position);
            var composed = b.ParentIndex >= 0 && b.ParentIndex < i ? local * w[b.ParentIndex] : local;
            w[i] = !b.BindPoseInv.IsIdentity && Matrix4x4.Invert(b.BindPoseInv, out var inv) ? inv : composed;
        }
        return w;
    }

    /// <summary>The dominant bone of each vertex of a geometry (its largest influence; 0 when the geometry is not skinned).</summary>
    static int Dominant(Gta6DecodedGeometry g, int v)
    {
        if (g.Joints0 is null || g.Joints0.Length < (v + 1) * 4) return 0;
        int best = 0;
        if (g.Weights0 is { } w && w.Length >= (v + 1) * 4)
            for (int k = 1; k < 4; k++) if (w[v * 4 + k] > w[v * 4 + best]) best = k;
        int j = g.Joints0[v * 4 + best];
        if (g.BonePalette is { Length: > 0 } pal) return -1; // palette joints are resolved by the caller when needed
        return j;
    }

    /// <summary>Bounds of the body's vertices per bone subtree (index: bone; empty where no vertex hangs below it).</summary>
    public static Box[] SubtreeBoxes(Gta6DecodedDrawable body)
    {
        var sk = body.Skeleton;
        int n = sk?.Bones.Count ?? 0;
        var boxes = Enumerable.Repeat(Box.Empty, n).ToArray();
        if (n == 0) return boxes;
        var own = Enumerable.Repeat(Box.Empty, n).ToArray();
        foreach (var g in body.Geometries)
            for (int v = 0; v < g.Positions.Length; v++)
            {
                int b = Dominant(g, v);
                if (b >= 0 && b < n) own[b] = own[b].With(g.Positions[v]);
            }
        for (int i = 0; i < n; i++)
        {
            if (own[i].IsEmpty) continue;
            for (int b = i, guard = 0; b >= 0 && b < n && guard < 256; b = sk!.Bones[b].ParentIndex, guard++)
                boxes[b] = boxes[b].With(own[i]);
        }
        return boxes;
    }

    static Box ModelBox(Gta6DecodedDrawable d)
    {
        var b = Box.Empty;
        foreach (var g in d.Geometries) foreach (var p in g.Positions) b = b.With(p);
        return b;
    }

    /// <summary>Side of a part from its name: -1 left (<c>_l_</c>, <c>_l</c>), +1 right, 0 none.</summary>
    public static int Side(string name)
    {
        var n = name.ToLowerInvariant();
        if (n.Contains("_l_") || n.EndsWith("_l")) return -1;
        if (n.Contains("_r_") || n.EndsWith("_r")) return 1;
        return 0;
    }

    static bool NotAMount(string name) =>
        name is "chassis" or "bodyshell" or "chassis_dummy" || VehicleCatalog.IsWheelBone(name)
        || name.StartsWith("hub_", StringComparison.Ordinal) || name.StartsWith("wheel_", StringComparison.Ordinal)
        || name.StartsWith("suspension_", StringComparison.Ordinal);

    /// <summary>
    /// Where a part goes: (bone or -1 for the vehicle's space, how, fit, the body bone it replaces or -1).
    /// </summary>
    public static (int Bone, string How, float Fit, int Replaces) ChooseMount(Gta6DecodedDrawable body, Matrix4x4[] world, Box[] boxes,
        string partName, string kind, Box partBox, string? userBone)
    {
        var sk = body.Skeleton;
        int Find(string n) => sk?.Bones.FindIndex(b => string.Equals(b.Name, n, StringComparison.OrdinalIgnoreCase)) ?? -1;
        if (!string.IsNullOrEmpty(userBone))
        {
            if (userBone == "(vehicle)") return (-1, "chosen: vehicle space", 0, -1);
            int ub = Find(userBone);
            if (ub >= 0)
            {
                float f = Box.IoU(partBox.Transformed(world[ub]), boxes[ub]);
                return (ub, "chosen", f, f >= ReplaceFit && Replacing(kind) ? ub : -1);
            }
        }
        // exhausts come as left/right kits: fit only among the exhaust bones on the part's side (left = -x)
        if (kind is "exhaust" or "exh" && sk != null)
        {
            int side = Side(partName);
            int eb = -1; float ef = -1;
            for (int b = 0; b < sk.Bones.Count; b++)
            {
                if (!sk.Bones[b].Name.StartsWith("exhaust", StringComparison.OrdinalIgnoreCase) || boxes[b].IsEmpty) continue;
                float x = world[b].Translation.X;
                if (side < 0 && x > 0.05f || side > 0 && x < -0.05f) continue;
                float f = Box.IoU(partBox.Transformed(world[b]), boxes[b]);
                if (f > ef) { ef = f; eb = b; }
            }
            if (eb >= 0 && ef >= MinFit) return (eb, "fit (exhaust side)", ef, ef >= ReplaceFit ? eb : -1);
        }
        int bestBone = -1, bestTarget = -1; float best = 0;
        if (sk != null)
        {
            for (int b = 0; b < sk.Bones.Count; b++)
            {
                if (boxes[b].IsEmpty || NotAMount(sk.Bones[b].Name)) continue;
                // the part built around bone b, against the body's piece on b
                float f = Box.IoU(partBox.Transformed(world[b]), boxes[b]);
                if (f > best) { best = f; bestBone = b; bestTarget = b; }
                // the part built in the vehicle's space, against the body's piece on b
                float g = Box.IoU(partBox, boxes[b]);
                if (g > best) { best = g; bestBone = -1; bestTarget = b; }
            }
        }
        if (best >= MinFit)
            return (bestBone, "fit", best, best >= ReplaceFit && Replacing(kind) ? bestTarget : -1);
        if (KindBones.TryGetValue(kind, out var kb))
        {
            bool right = partName.Contains("_r_", StringComparison.OrdinalIgnoreCase) || partName.EndsWith("_r", StringComparison.OrdinalIgnoreCase);
            if (right && kb.Right != null && Find(kb.Right) is int r and >= 0) return (r, "part kind", best, -1);
            foreach (var n in kb.Bones) if (Find(n) is int k and >= 0) return (k, "part kind", best, -1);
        }
        return (-1, "vehicle space", best, -1);
    }

    /// <summary>The game data's mount: the named bone (or the vehicle's space), its fit reported.</summary>
    static (int Bone, string How, float Fit, int Replaces) DataMount(Gta6DecodedDrawable body, Matrix4x4[] world, Box[] boxes, VehiclePartInput p, Box partBox)
    {
        var sk = body.Skeleton;
        if (string.IsNullOrEmpty(p.MountBone) || p.MountBone == "(vehicle)" || sk == null) return (-1, "game data: vehicle space", Box.IoU(partBox, boxes.Length > 0 ? boxes[0] : Box.Empty), -1);
        int b = sk.Bones.FindIndex(x => string.Equals(x.Name, p.MountBone, StringComparison.OrdinalIgnoreCase));
        if (b < 0) return (-1, $"game data: bone {p.MountBone} missing, vehicle space", 0, -1);
        return (b, "game data", Box.IoU(partBox.Transformed(world[b]), boxes[b]), -1);
    }

    internal sealed class ShaderMerger
    {
        public readonly Gta6DecodedDrawable Into;
        int _base;
        public ShaderMerger(Gta6DecodedDrawable into) { Into = into; }

        public Dictionary<int, int> Add(Gta6DecodedDrawable d, IEnumerable<Gta6DecodedGeometry> geoms)
        {
            var map = new Dictionary<int, int>();
            foreach (var si in geoms.Select(g => g.ShaderIndex).Distinct().OrderBy(x => x))
            {
                int ns = _base + map.Count;
                map[si] = ns;
                if (d.ShaderSamplers.TryGetValue(si, out var smp)) Into.ShaderSamplers[ns] = new Dictionary<int, ulong>(smp);
                if (d.ShaderEffects.TryGetValue(si, out var fx)) Into.ShaderEffects[ns] = fx;
                if (d.ShaderRecords.TryGetValue(si, out var rec)) Into.ShaderRecords[ns] = rec;
                if (d.TwoLayerParameters.TryGetValue(si, out var tl)) Into.TwoLayerParameters[ns] = tl;
                if (d.StandardDirtConstants.TryGetValue(si, out var sd)) Into.StandardDirtConstants[ns] = sd;
                if (d.StandardPrimaryPbrControls.Contains(si)) Into.StandardPrimaryPbrControls.Add(ns);
                if (d.FourLayerUv.TryGetValue(si, out var fu)) Into.FourLayerUv[ns] = fu;
                if (d.FourLayerHeight.TryGetValue(si, out var fh)) Into.FourLayerHeight[ns] = fh;
                if (d.FourLayerTint.TryGetValue(si, out var ft)) Into.FourLayerTint[ns] = ft;
            }
            _base += map.Count;
            foreach (var (h, t) in d.EmbeddedTextures) Into.EmbeddedTextures.TryAdd(h, t);
            return map;
        }
    }

    /// <summary>LOD 0 of a drawable (the lowest LOD index it has).</summary>
    internal static List<Gta6DecodedGeometry> Top(Gta6DecodedDrawable d)
    {
        if (d.Geometries.Count == 0) return new();
        int lod = d.Geometries.Min(g => g.LodIndex);
        return d.Geometries.Where(g => g.LodIndex == lod).ToList();
    }

    /// <summary>
    /// A copy of <paramref name="g"/> moved by <paramref name="m"/> (rotation, uniform scale, translation; a mirror on X when
    /// <paramref name="mirror"/>, which also turns the triangles round) and pinned to <paramref name="bone"/> (-1: left as is).
    /// <paramref name="keep"/>: triangles to keep (null = all).
    /// </summary>
    public static Gta6DecodedGeometry Place(Gta6DecodedGeometry g, string name, int shader, Matrix4x4 m, bool mirror, int bone, bool[]? keep = null, bool dropSkin = false)
    {
        bool identity = m.IsIdentity && !mirror;
        var rot = m with { M41 = 0, M42 = 0, M43 = 0 };
        Vector3 Dir(Vector3 v)
        {
            var r = Vector3.TransformNormal(v, rot);
            float l = r.Length();
            return l > 1e-12f ? r / l : v;
        }
        var pos = identity ? g.Positions : g.Positions.Select(p => Vector3.Transform(p, m)).ToArray();
        var nrm = identity || g.Normals is null ? g.Normals : g.Normals.Select(Dir).ToArray();
        var tan = identity || g.Tangents is null ? g.Tangents
            : g.Tangents.Select(t => { var d = Dir(new Vector3(t.X, t.Y, t.Z)); return new Vector4(d, mirror ? -t.W : t.W); }).ToArray();
        var idx = g.Indices;
        if (mirror || keep != null)
        {
            var list = new List<ushort>(idx.Length);
            for (int t = 0; t + 2 < idx.Length; t += 3)
            {
                if (keep != null && !keep[t / 3]) continue;
                if (mirror) { list.Add(idx[t]); list.Add(idx[t + 2]); list.Add(idx[t + 1]); }
                else { list.Add(idx[t]); list.Add(idx[t + 1]); list.Add(idx[t + 2]); }
            }
            idx = list.ToArray();
        }
        ushort[]? j0 = g.Joints0; byte[]? w0 = g.Weights0; ushort[]? j1 = g.Joints1; byte[]? w1 = g.Weights1; uint[]? pal = g.BonePalette;
        bool skinned = g.HasSkinning;
        if (bone >= 0)
        {
            int n = pos.Length;
            j0 = new ushort[n * 4]; w0 = new byte[n * 4];
            for (int v = 0; v < n; v++) { j0[v * 4] = (ushort)bone; w0[v * 4] = 255; }
            j1 = null; w1 = null; pal = null; skinned = true;
        }
        else if (dropSkin) { j0 = j1 = null; w0 = w1 = null; pal = null; skinned = false; }
        return new Gta6DecodedGeometry
        {
            Name = name, LodIndex = 0, NativeModelIndex = g.NativeModelIndex, NativeModelMask = g.NativeModelMask,
            NativeModelGeometryCount = g.NativeModelGeometryCount, GeomIndex = g.GeomIndex, ShaderIndex = shader,
            RenderBucket = g.RenderBucket, MinorAxis = g.MinorAxis, Positions = pos, Normals = nrm ?? Array.Empty<Vector3>(), Tangents = tan,
            NormalsFromGame = g.NormalsFromGame, Uv0 = g.Uv0, Colors0 = g.Colors0, Colors1 = g.Colors1, Uv1 = g.Uv1, Uv2 = g.Uv2, Uv3 = g.Uv3, Indices = idx,
            HasSkinning = skinned, BonePalette = pal, Joints0 = j0, Weights0 = w0, Joints1 = j1, Weights1 = w1,
        };
    }

    /// <summary>
    /// A wheel geometry resized for a rim ratio: the rim's Y and Z scaled by <paramref name="f"/>; the tyre's scaled by
    /// <c>f (1 - t) + t</c>, t going from 0 at the rim's radius to 1 at the tread, so the tread keeps the tyre's radius.
    /// </summary>
    static Gta6DecodedGeometry RimFit(Gta6DecodedGeometry g, bool rim, float f, float rimR, float unit)
    {
        var pos = new Vector3[g.Positions.Length];
        for (int i = 0; i < pos.Length; i++)
        {
            var p = g.Positions[i];
            float k = f;
            if (!rim)
            {
                float rho = MathF.Sqrt(p.Y * p.Y + p.Z * p.Z);
                float t = unit > rimR ? Math.Clamp((rho - rimR) / (unit - rimR), 0f, 1f) : 1f;
                k = f * (1 - t) + t;
            }
            pos[i] = new Vector3(p.X, p.Y * k, p.Z * k);
        }
        return new Gta6DecodedGeometry
        {
            Name = g.Name, LodIndex = g.LodIndex, NativeModelIndex = g.NativeModelIndex, NativeModelMask = g.NativeModelMask,
            NativeModelGeometryCount = g.NativeModelGeometryCount, GeomIndex = g.GeomIndex, ShaderIndex = g.ShaderIndex,
            RenderBucket = g.RenderBucket, MinorAxis = g.MinorAxis, Positions = pos, Normals = g.Normals, Tangents = g.Tangents,
            NormalsFromGame = g.NormalsFromGame, Uv0 = g.Uv0, Colors0 = g.Colors0, Colors1 = g.Colors1, Uv1 = g.Uv1, Uv2 = g.Uv2, Uv3 = g.Uv3, Indices = g.Indices,
            HasSkinning = g.HasSkinning, BonePalette = g.BonePalette, Joints0 = g.Joints0, Weights0 = g.Weights0, Joints1 = g.Joints1, Weights1 = g.Weights1,
        };
    }

    /// <summary>The radius of a wheel model about its axle (X): the largest |y| or |z|.</summary>
    public static float WheelRadius(Gta6DecodedDrawable d) =>
        Top(d).SelectMany(g => g.Positions).Select(p => MathF.Max(MathF.Abs(p.Y), MathF.Abs(p.Z))).DefaultIfEmpty(0).Max();

    public static VehicleAssemblyResult Assemble(string model, Gta6DecodedDrawable body, IReadOnlyList<VehiclePartInput> parts, VehicleAssemblyOptions options)
    {
        var merged = new Gta6DecodedDrawable { Name = model, LayoutKind = "vehicle_assembly", Skeleton = body.Skeleton };
        var res = new VehicleAssemblyResult { Drawable = merged };
        var shaders = new ShaderMerger(merged);
        var sk = body.Skeleton;
        var world = BindWorld(sk);
        var boxes = SubtreeBoxes(body);
        if (sk is null) res.Warnings.Add("the body has no skeleton: parts go in the vehicle's space and no wheel bone is known");

        // ---- tuning parts first: they decide which body pieces are replaced
        var hidden = new HashSet<int>();
        var placedParts = new List<(VehiclePartInput P, int Bone, Matrix4x4 M)>();
        foreach (var p in parts)
        {
            var box = ModelBox(p.Drawable);
            if (box.IsEmpty) { res.Warnings.Add($"{p.Name}: no geometry"); continue; }
            var (bone, how, fit, rep) = p.Exact ? DataMount(body, world, boxes, p, box) : ChooseMount(body, world, boxes, p.Name, p.Kind, box, p.MountBone);
            if (rep >= 0) hidden.Add(rep);
            if (p.Hides != null && sk != null)
                foreach (var h in p.Hides)
                    if (sk.Bones.FindIndex(b => string.Equals(b.Name, h, StringComparison.OrdinalIgnoreCase)) is int hb and >= 0)
                    { hidden.Add(hb); rep = rep >= 0 ? rep : hb; }
            var m = bone >= 0 ? world[bone] : Matrix4x4.Identity;
            placedParts.Add((p, bone, m));
            res.Parts.Add(new VehiclePartReport(p.Name, p.Kind, bone >= 0 ? sk!.Bones[bone].Name : "(vehicle)", how, fit,
                rep >= 0 ? sk!.Bones[rep].Name : null, Top(p.Drawable).Sum(g => g.Indices.Length / 3)));
        }

        // ---- body (without the pieces a fitted part replaces)
        if (options.Body)
        {
            var geoms = Top(body);
            var map = shaders.Add(body, geoms);
            bool HiddenBone(int b)
            {
                for (int guard = 0; b >= 0 && sk != null && b < sk.Bones.Count && guard < 256; b = sk.Bones[b].ParentIndex, guard++)
                    if (hidden.Contains(b)) return true;
                return false;
            }
            int gi = 0;
            foreach (var g in geoms)
            {
                bool[]? keep = null;
                if (hidden.Count > 0 && g.Joints0 != null && g.BonePalette is not { Length: > 0 })
                {
                    keep = new bool[g.Indices.Length / 3];
                    for (int t = 0; t < keep.Length; t++)
                    {
                        bool h = HiddenBone(Dominant(g, g.Indices[t * 3])) && HiddenBone(Dominant(g, g.Indices[t * 3 + 1])) && HiddenBone(Dominant(g, g.Indices[t * 3 + 2]));
                        keep[t] = !h;
                        if (h) res.HiddenBodyTriangles++;
                    }
                }
                var c = Place(g, $"{body.Name}/geom{gi++:00}", map[g.ShaderIndex], Matrix4x4.Identity, false, -1, keep);
                if (c.Indices.Length > 0) merged.Geometries.Add(c);
            }
        }

        foreach (var (p, bone, m) in placedParts)
        {
            var geoms = Top(p.Drawable);
            var map = shaders.Add(p.Drawable, geoms);
            int gi = 0;
            foreach (var g in geoms) merged.Geometries.Add(Place(g, $"{p.Name}/geom{gi++:00}", map[g.ShaderIndex], m, false, Math.Max(bone, 0)));
        }

        // ---- wheels
        if (options.Wheels && sk != null)
        {
            var models = new[] { options.Rim, options.Tyre }.Where(d => d is { Geometries.Count: > 0 }).Select(d => d!).ToList();
            float unit = models.Select(WheelRadius).DefaultIfEmpty(0).Max();
            float rimR = models.Count >= 2 ? models.Select(WheelRadius).Min() : unit;
            // a rim ratio from the game data resizes the rim inside the tyre (the tread keeps the tyre's radius)
            float rimFactor = models.Count >= 2 && options.RimRatio > 0 && unit > rimR && rimR > 0
                ? Math.Clamp(options.RimRatio * unit / rimR, 0.5f, 0.97f * unit / rimR) : 1f;
            var bodyBox = boxes.Length > 0 ? boxes[0] : ModelBox(body);
            if (models.Count == 0) res.Wheels.Add("no rim or tyre chosen: no wheels fitted");
            else if (options.Discs.Count == 0)
                res.Wheels.Add("the body has no wheel collision discs (an aircraft or a boat?): no wheels fitted");
            else if (unit <= 0) res.Warnings.Add("the wheel models have no radius: no wheels fitted");
            else
            {
                var maps = models.Select(d => (D: d, Map: shaders.Add(d, Top(d)))).ToList();
                var brakeModels = new[] { options.BrakeDiscFront, options.BrakeDiscRear, options.CaliperFront, options.CaliperRear }
                    .Where(d => d is { Geometries.Count: > 0 }).Select(d => d!).Distinct().ToDictionary(d => d, d => shaders.Add(d, Top(d)));
                if (rimFactor != 1f) res.Wheels.Add($"rim ratio {options.RimRatio:0.###}: rim scaled by {rimFactor:0.###} inside the tyre");
                for (int b = 0; b < sk.Bones.Count; b++)
                {
                    var bn = sk.Bones[b].Name;
                    if (!VehicleCatalog.IsWheelBone(bn)) continue;
                    int axle = bn.Length >= 8 && bn[7] == 'f' ? 0 : 1;
                    var pivot = world[b].Translation;
                    var disc = VehicleWheelDiscs.ForPivot(options.Discs, pivot);
                    float r, hw; Vector3 c; string how;
                    if (disc is { } d0) { r = d0.Radius; c = d0.Centre; hw = d0.HalfWidth; how = $"collision disc r={r:0.###} m"; }
                    else
                    {
                        float h = bodyBox.IsEmpty ? 1.3f : bodyBox.Max.Z - bodyBox.Min.Z;
                        r = Math.Clamp(h * 0.26f + 0.08f, 0.28f, 0.6f); c = pivot; hw = 0.12f;
                        how = $"no collision disc: radius estimated {r:0.###} m from the body's height";
                    }
                    float s = r / unit;
                    bool right = c.X > 0;
                    float outM = options.WheelOut is { Length: 2 } o ? o[axle] : 0, wide = options.WheelWide is { Length: 2 } w ? w[axle] : 0;
                    float sx = hw > 1e-3f ? s * (hw + wide / 2) / hw : s;
                    var cOut = c with { X = c.X + (c.X >= 0 ? outM : -outM) };
                    var m = Matrix4x4.CreateScale(right ? -sx : sx, s, s) * Matrix4x4.CreateTranslation(cOut);
                    foreach (var (d, map) in maps)
                    {
                        bool isRim = d == options.Rim;
                        int gi = 0;
                        foreach (var g in Top(d))
                        {
                            var g2 = rimFactor == 1f ? g : RimFit(g, isRim, rimFactor, rimR, unit);
                            merged.Geometries.Add(Place(g2, $"{d.Name}@{bn}/geom{gi++:00}", map[g.ShaderIndex], m, right, b));
                        }
                    }
                    // brakes: on the brake disc of this wheel (the largest disc inside 0.75 x the wheel), models scaled to it
                    var discModel = axle == 0 ? options.BrakeDiscFront : options.BrakeDiscRear ?? options.BrakeDiscFront;
                    var caliper = axle == 0 ? options.CaliperFront : options.CaliperRear;
                    if (discModel != null || caliper != null)
                    {
                        var bd = options.Discs.Where(x => MathF.Abs(x.Centre.X - pivot.X) < 0.15f && MathF.Abs(x.Centre.Y - pivot.Y) < 0.03f
                                && MathF.Abs(x.Centre.Z - pivot.Z) < 0.03f && x.Radius < 0.75f * r)
                            .OrderByDescending(x => x.Radius).Cast<WheelDisc?>().FirstOrDefault();
                        float br = bd?.Radius ?? 0.8f * rimR * rimFactor * s;
                        var bc = (bd?.Centre ?? c) with { X = (bd?.Centre.X ?? c.X) + (c.X >= 0 ? outM : -outM) };
                        float bs = br / 0.5f;
                        var bm = Matrix4x4.CreateScale(right ? -bs : bs, bs, bs) * Matrix4x4.CreateTranslation(bc);
                        foreach (var bmod in new[] { discModel, caliper })
                        {
                            if (bmod == null || !brakeModels.TryGetValue(bmod, out var bmap)) continue;
                            int gi = 0;
                            // calipers do not turn with the wheel: they stay on the wheel's parent (the hub or the chassis)
                            int on = bmod == caliper && sk.Bones[b].ParentIndex >= 0 ? sk.Bones[b].ParentIndex : b;
                            foreach (var g in Top(bmod)) merged.Geometries.Add(Place(g, $"{bmod.Name}@{bn}/geom{gi++:00}", bmap[g.ShaderIndex], bm, right, on));
                        }
                    }
                    res.Wheels.Add($"{bn}: {how}{(right ? ", mirrored" : "")}{(outM != 0 || wide != 0 ? $", fit out {outM:0.###} m wide {wide:0.###} m" : "")}");
                }
                if (res.Wheels.Count == 0) res.Wheels.Add("the skeleton has no wheel bone: no wheels fitted");
            }
        }
        if (merged.Geometries.Count == 0) res.Warnings.Add("nothing to show: every piece is turned off");
        return res;
    }

    public static string Report(VehicleAssemblyResult r)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"skeleton: {r.Drawable.Skeleton?.Bones.Count ?? 0} bones; {r.Drawable.Geometries.Count} geometries, {r.Drawable.Geometries.Sum(g => g.Indices.Length / 3)} triangles");
        foreach (var p in r.Parts)
            sb.AppendLine($"part {p.Name} [{p.Kind}]: on {p.Mount} ({p.How}, fit {p.Fit:0.00}){(p.Replaces != null ? $", replaces the body's {p.Replaces}" : "")}; {p.Triangles} triangles");
        if (r.HiddenBodyTriangles > 0) sb.AppendLine($"body: {r.HiddenBodyTriangles} triangles hidden under fitted parts");
        foreach (var w in r.Wheels) sb.AppendLine("wheel " + w);
        foreach (var w in r.Warnings) sb.AppendLine("warning: " + w);
        return sb.ToString();
    }
}
