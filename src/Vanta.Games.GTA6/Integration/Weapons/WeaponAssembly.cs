#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Vanta.Games.GTA6.Integration.Vehicles;

namespace Vanta.Games.GTA6.Integration.Weapons;

/// <summary>A part model to mount: its name and decoded drawable.</summary>
public sealed record WeaponPart(string Name, Gta6DecodedDrawable Drawable);

/// <summary>A mount point of the weapon being built: a <c>WAP_*</c> bone (or the magazine's follower locator) of a model already in place.</summary>
/// <param name="Key">Unique key: the bone name, with <c>#2</c>, <c>#3</c> ... when several models expose the same bone.</param>
/// <param name="Bone">The bone's name.</param>
/// <param name="Owner">The model the bone belongs to.</param>
public sealed record WeaponSocket(string Key, string Bone, string Owner);

/// <summary>What the assembly did with one part.</summary>
public sealed record WeaponMount(string Part, string SocketKey, string Owner, string Root, bool Fits, int Triangles);

public sealed class WeaponAssemblyResult
{
    public Gta6DecodedDrawable Drawable { get; init; } = new();
    /// <summary>Every socket met while building, in order (filled or not).</summary>
    public List<WeaponSocket> Sockets { get; } = new();
    public List<WeaponMount> Mounts { get; } = new();
    public List<string> Warnings { get; } = new();
    /// <summary>The base model's rough placeholder shell was left out because parts were mounted.</summary>
    public bool ShellHidden { get; set; }
}

/// <summary>
/// Builds a GTA VI weapon from its base model and part models (approach of SixNG weaponexport.rs / openrage guns.rs):
/// every part has a root bone <c>AAP_&lt;slot&gt;</c> and is mounted so that root lands on a socket bone <c>WAP_&lt;slot&gt;</c>
/// of a model already in place (the base exposes <c>WAP_Receiver</c> / <c>WAP_Frame</c>, the receiver exposes
/// <c>WAP_Barrel</c>, <c>WAP_Mag</c>, <c>WAP_Stock</c> ..., the barrel <c>WAP_Muzzle</c> ...); a few slots go on another socket
/// (suppressor on the muzzle, optics on the optic rail, grips and lights on rail adaptors: <see cref="FitRank"/>).
/// The result is one drawable whose skeleton is the base's with each part's bones hung under its socket, so the parts'
/// own animated bones (bolt, magazine, trigger, safety ...) are kept for clips and the GLB rig. The base's placeholder
/// shell is dropped once any part is mounted.
/// </summary>
public static class WeaponAssembler
{
    static readonly Regex TrailingNumber = new(@"_\d+$", RegexOptions.Compiled);

    /// <summary>A bone parts can be mounted on.</summary>
    public static bool IsSocket(string bone) =>
        bone.StartsWith("WAP_", StringComparison.OrdinalIgnoreCase)
        || string.Equals(bone, "Wpn_LOC_Follower_01", StringComparison.OrdinalIgnoreCase);

    /// <summary>The root bone of a part model (its first parentless bone), or null without a skeleton.</summary>
    public static string? RootName(Gta6DecodedDrawable d) =>
        d.Skeleton?.Bones.FirstOrDefault(b => b.ParentIndex < 0)?.Name;

    static string Slot(string bone, string prefix) =>
        (bone.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? bone[prefix.Length..] : bone).ToLowerInvariant();

    /// <summary>Sockets a part slot also fits, in order of preference (after the exact <c>WAP_&lt;slot&gt;</c>).</summary>
    static IEnumerable<string> Aliases(string slot)
    {
        bool Has(params string[] w) => w.Any(slot.Contains);
        if (Has("suppressor", "supp", "muzzle", "choke")) foreach (var s in new[] { "muzzle", "suppressor", "supp" }) yield return s;
        if (Has("riser")) foreach (var s in new[] { "rail_optics", "rail_optics_2", "rail_front_top" }) yield return s;
        else if (Has("scope", "optic", "dot", "holo", "sight_r_optic"))
            foreach (var s in new[] { "rail_optics", "riser_rail", "rail_optics_2", "optics", "optic", "sight", "sight_r", "ironsight_r", "rail_front_top", "scope" }) yield return s;
        if (Has("railmount", "reflexmount", "railplate", "opticmount"))
            foreach (var s in new[] { "railmount", "reflexmount", "optics_mount", "sight_r", "rail_optics" }) yield return s;
        if (Has("rail_bottom", "rail_bot")) foreach (var s in new[] { "rail_front_bot", "rail_bot", "rail_bottom", "frontgrip" }) yield return s;
        if (Has("rail_side")) foreach (var s in new[] { "rail_front_side_1", "rail_side", "rail_side_01" }) yield return s;
        if (Has("frontgrip", "vertgrip", "angledgrip", "foregrip"))
            foreach (var s in new[] { "frontgrip", "rail_adaptor_bot_01", "rail_front_bot", "rail_bot" }) yield return s;
        if (Has("flashlight") && !Has("torch"))
            foreach (var s in new[] { "flashlight", "rail_adaptor_side_01", "rail_front_side_1", "rail_side" }) yield return s;
        if (Has("follower")) foreach (var s in new[] { "follower", "wpn_loc_follower_01" }) yield return s;
    }

    /// <summary>
    /// How well a part with root bone <paramref name="root"/> fits socket <paramref name="socketBone"/>: 0 = exact
    /// (<c>AAP_Mag</c> on <c>WAP_Mag</c>, numbers ignored), 1.. = an alias (lower is better), -1 = it does not fit.
    /// </summary>
    public static int FitRank(string? root, string socketBone)
    {
        if (string.IsNullOrEmpty(root)) return -1;
        string part = Slot(root, "AAP_");
        string sock = socketBone.StartsWith("WAP_", StringComparison.OrdinalIgnoreCase) ? Slot(socketBone, "WAP_") : socketBone.ToLowerInvariant();
        if (part == sock || TrailingNumber.Replace(part, "") == TrailingNumber.Replace(sock, "")) return 0;
        if (root.StartsWith("Wpn_LOC_Follower", StringComparison.OrdinalIgnoreCase)) part = "follower";
        int i = 1;
        foreach (var a in Aliases(part))
        {
            if (a == sock) return i;
            i++;
        }
        return -1;
    }

    static Matrix4x4 Local(Gta6DecodedBone b) =>
        Matrix4x4.CreateScale(b.Scale) * Matrix4x4.CreateFromQuaternion(b.Rotation) * Matrix4x4.CreateTranslation(b.Position);

    /// <summary>
    /// Assemble <paramref name="model"/>: starting from the base's sockets, ask <paramref name="choose"/> which part (or
    /// none) goes on each socket; a mounted part's own sockets are asked next. Each socket is asked once.
    /// </summary>
    public static WeaponAssemblyResult Assemble(string model, Gta6DecodedDrawable baseModel, Func<WeaponSocket, WeaponPart?> choose, bool keepShell = false)
    {
        var sk = new Gta6DecodedSkeleton { Name = model };
        var merged = new Gta6DecodedDrawable { Name = model, LayoutKind = "weapon_assembly", Skeleton = sk };
        var res = new WeaponAssemblyResult { Drawable = merged };
        var shaders = new VehicleAssembler.ShaderMerger(merged);
        var world = new List<Matrix4x4>();
        var used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<(WeaponSocket Socket, int Bone)>();

        void AddBone(Gta6DecodedBone src, int parent, Matrix4x4 w, bool asRoot)
        {
            int idx = sk.Bones.Count;
            Matrix4x4.Invert(w, out var inv);
            sk.Bones.Add(new Gta6DecodedBone
            {
                Index = idx, Name = src.Name, Hash32 = src.Hash32, Tag16 = src.Tag16, ParentIndex = parent,
                Position = asRoot ? Vector3.Zero : src.Position, Rotation = asRoot ? Quaternion.Identity : src.Rotation,
                Scale = asRoot ? Vector3.One : src.Scale, BindPoseInv = inv,
            });
            sk.HashToIndex.TryAdd(src.Hash32, idx);
            world.Add(w);
        }
        void Offer(string bone, int index, string owner)
        {
            if (!IsSocket(bone)) return;
            int n = used.TryGetValue(bone, out var c) ? c + 1 : 1;
            used[bone] = n;
            var s = new WeaponSocket(n == 1 ? bone : $"{bone}#{n}", bone, owner);
            res.Sockets.Add(s);
            queue.Enqueue((s, index));
        }

        // ---- base skeleton
        var baseWorld = VehicleAssembler.BindWorld(baseModel.Skeleton);
        if (baseModel.Skeleton is { } bsk)
            for (int i = 0; i < bsk.Bones.Count; i++)
            {
                var b = bsk.Bones[i];
                AddBone(b, b.ParentIndex, baseWorld[i], false);
                // keep the stored locals of the base (AddBone with asRoot=false copies them)
            }
        else
            AddBone(new Gta6DecodedBone { Name = "Wpn_Root" }, -1, Matrix4x4.Identity, true);
        for (int i = 0; i < sk.Bones.Count; i++) Offer(sk.Bones[i].Name, i, model);

        // ---- parts, socket by socket
        var parts = new List<(WeaponPart Part, Matrix4x4 T, int[] BoneMap, int Pin)>();
        while (queue.Count > 0)
        {
            var (socket, sb) = queue.Dequeue();
            var part = choose(socket);
            if (part == null || part.Drawable.Geometries.Count == 0 && part.Drawable.Skeleton == null) continue;
            var psk = part.Drawable.Skeleton;
            string? root = RootName(part.Drawable);
            int rank = FitRank(root, socket.Bone);
            if (rank < 0) res.Warnings.Add($"{part.Name}: root {root ?? "(none)"} does not match {socket.Bone}; mounted there as chosen");
            int offset = sk.Bones.Count;
            Matrix4x4 T;
            int[] map;
            if (psk is { Bones.Count: > 0 })
            {
                var pw = VehicleAssembler.BindWorld(psk);
                int ri = Math.Max(0, psk.Bones.FindIndex(b => b.ParentIndex < 0));
                Matrix4x4.Invert(pw[ri], out var rootInv);
                T = rootInv * world[sb];
                map = new int[psk.Bones.Count];
                for (int i = 0; i < psk.Bones.Count; i++) map[i] = offset + i;
                for (int i = 0; i < psk.Bones.Count; i++)
                {
                    var b = psk.Bones[i];
                    bool isRoot = b.ParentIndex < 0 || b.ParentIndex >= psk.Bones.Count;
                    AddBone(b, isRoot ? sb : offset + b.ParentIndex, pw[i] * T, isRoot && i == ri);
                }
                for (int i = 0; i < psk.Bones.Count; i++) Offer(psk.Bones[i].Name, offset + i, part.Name);
            }
            else
            {
                T = world[sb];
                map = Array.Empty<int>();
            }
            parts.Add((part, T, map, psk is { Bones.Count: > 0 } ? offset : sb));
            res.Mounts.Add(new WeaponMount(part.Name, socket.Key, socket.Owner, root ?? "(none)", rank >= 0,
                VehicleAssembler.Top(part.Drawable).Sum(g => g.Indices.Length / 3)));
        }

        // ---- geometry: the base shell only when nothing was mounted
        if (parts.Count == 0 || keepShell)
        {
            var geoms = VehicleAssembler.Top(baseModel);
            var smap = shaders.Add(baseModel, geoms);
            int gi = 0;
            foreach (var g in geoms) merged.Geometries.Add(Move(g, $"{model}/geom{gi++:00}", smap[g.ShaderIndex], Matrix4x4.Identity, null, 0, null));
        }
        else res.ShellHidden = baseModel.Geometries.Count > 0;
        foreach (var (part, T, map, pin) in parts)
        {
            var geoms = VehicleAssembler.Top(part.Drawable);
            if (geoms.Count == 0) continue;
            var smap = shaders.Add(part.Drawable, geoms);
            int gi = 0;
            foreach (var g in geoms) merged.Geometries.Add(Move(g, $"{part.Name}/geom{gi++:00}", smap[g.ShaderIndex], T, map, pin, part.Drawable.Skeleton));
        }
        if (merged.Geometries.Count == 0) res.Warnings.Add("nothing to show: the base has no geometry and no part was mounted");
        return res;
    }

    /// <summary>
    /// A copy of <paramref name="g"/> moved by <paramref name="m"/>, its joints renumbered through <paramref name="map"/>
    /// (part bone -&gt; merged bone; a bone-id palette is resolved against <paramref name="own"/>); without joints, every
    /// vertex is pinned to <paramref name="pin"/>.
    /// </summary>
    static Gta6DecodedGeometry Move(Gta6DecodedGeometry g, string name, int shader, Matrix4x4 m, int[]? map, int pin, Gta6DecodedSkeleton? own)
    {
        var moved = VehicleAssembler.Place(g, name, shader, m, false, -1);
        int n = moved.Positions.Length;
        var j0 = new ushort[n * 4];
        var w0 = new byte[n * 4];
        ushort[]? j1 = null; byte[]? w1 = null;
        bool hasJoints = g.Joints0 is { } js && js.Length >= n * 4 && g.Weights0 is { } ws && ws.Length >= n * 4;
        int Resolve(int j)
        {
            if (map == null || map.Length == 0) return pin;
            if (g.BonePalette is { Length: > 0 } pal)
            {
                if ((uint)j >= (uint)pal.Length || own == null) return pin;
                uint id = pal[j];
                int k = own.Bones.FindIndex(b => b.Hash32 == id || b.Tag16 == id);
                return k >= 0 && k < map.Length ? map[k] : pin;
            }
            return (uint)j < (uint)map.Length ? map[j] : pin;
        }
        if (hasJoints)
        {
            for (int i = 0; i < n * 4; i++) { j0[i] = (ushort)Resolve(g.Joints0![i]); w0[i] = g.Weights0![i]; }
            if (g.Joints1 is { } a1 && g.Weights1 is { } b1 && a1.Length >= n * 4 && b1.Length >= n * 4)
            {
                j1 = new ushort[n * 4]; w1 = new byte[n * 4];
                for (int i = 0; i < n * 4; i++) { j1[i] = (ushort)Resolve(a1[i]); w1[i] = b1[i]; }
            }
        }
        else
            for (int v = 0; v < n; v++) { j0[v * 4] = (ushort)pin; w0[v * 4] = 255; }
        moved.BonePalette = null;
        moved.Joints0 = j0;
        moved.Weights0 = w0;
        return new Gta6DecodedGeometry
        {
            Name = moved.Name, LodIndex = 0, NativeModelIndex = moved.NativeModelIndex, NativeModelMask = moved.NativeModelMask,
            NativeModelGeometryCount = moved.NativeModelGeometryCount, GeomIndex = moved.GeomIndex, ShaderIndex = shader,
            RenderBucket = moved.RenderBucket, MinorAxis = moved.MinorAxis, Positions = moved.Positions, Normals = moved.Normals,
            Tangents = moved.Tangents, NormalsFromGame = moved.NormalsFromGame, Uv0 = moved.Uv0, Colors0 = moved.Colors0,
            Colors1 = moved.Colors1, Uv1 = moved.Uv1, Indices = moved.Indices, HasSkinning = true, Joints0 = j0, Weights0 = w0,
            Joints1 = j1, Weights1 = w1,
        };
    }

    public static string Report(WeaponAssemblyResult r)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"skeleton: {r.Drawable.Skeleton?.Bones.Count ?? 0} bones; {r.Drawable.Geometries.Count} geometries, {r.Drawable.Geometries.Sum(g => g.Indices.Length / 3)} triangles");
        if (r.ShellHidden) sb.AppendLine("base: placeholder shell hidden (parts mounted)");
        foreach (var m in r.Mounts)
            sb.AppendLine($"{m.Part} ({m.Root}) on {m.SocketKey} of {m.Owner}{(m.Fits ? "" : " [forced]")}; {m.Triangles} triangles");
        var filled = new HashSet<string>(r.Mounts.Select(m => m.SocketKey));
        var open = r.Sockets.Where(s => !filled.Contains(s.Key)).Select(s => s.Key).ToList();
        if (open.Count > 0) sb.AppendLine("empty sockets: " + string.Join(", ", open));
        foreach (var w in r.Warnings) sb.AppendLine("warning: " + w);
        return sb.ToString();
    }
}
