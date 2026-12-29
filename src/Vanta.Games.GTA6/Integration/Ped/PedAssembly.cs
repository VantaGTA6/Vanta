using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Ped;

// Native ped assembly: one rigged character from the decoded drawables of its outfit parts.
// Skeletons merge across parts (bones shared by name + parent + bind, else renamed `name.N`); a part's own bones hang
// from the master bone named by the root's parent hash (bind = parent bind x stored local); same-name entries are
// ranked as LODs. Result layout: one skin, `<part>/geomNN` meshes. The rules for what is
// "confirmed" versus "provisional" follow the project's identity policy: a heuristic choice is never presented as proof.

/// <summary>How a part of an outfit was identified.</summary>
public enum PartEvidence
{
    /// <summary>The wardrobe item names the drawable (its name tag, or its asset id = hash of the name) and exactly one archive entry has that name.</summary>
    Confirmed,
    /// <summary>One archive entry, but the drawable was chosen by a heuristic (shared textures, asset table vote, default body part, own head).</summary>
    Provisional,
    /// <summary>The user picked one of several entries with the same name.</summary>
    UserChosen,
    /// <summary>Several archive entries have the drawable's name and nothing tells them apart: not loaded until the user picks one.</summary>
    Ambiguous,
    /// <summary>No archive entry, or the entry does not decode to geometry.</summary>
    Unresolved,
}

/// <summary>An archive entry that may hold a part's drawable.</summary>
public sealed record PedPartCandidate(string ResourceId, string Archive, long Offset, string Name);

/// <summary>One part of the outfit being viewed: the wardrobe data, its archive candidates and the viewer's choices.</summary>
public sealed class PedComponent
{
    public LookPart Part { get; }
    public List<PedPartCandidate> Candidates { get; } = new();
    /// <summary>The candidate loaded; null for Ambiguous/Unresolved until the user (or a ranking, outside strict mode) picks one.</summary>
    public PedPartCandidate? Chosen { get; private set; }
    public bool UserChose { get; private set; }
    /// <summary>Why the loader picked <see cref="Chosen"/> among same-name entries (e.g. "most triangles of 3 same-name entries"); null when it did not.</summary>
    public string? RankedBy { get; private set; }
    public bool Enabled { get; set; } = true;
    /// <summary>Tint palette row to show (row 0 is the default tint); -1 = default.</summary>
    public int TintRow { get; set; } = -1;
    public string? Note { get; set; }
    /// <summary>The covered twin drawn in place of the part (`_cull_00`, `_undertshirt`) when other worn parts hide its layer; null otherwise.</summary>
    public string? DrawnAs { get; set; }

    public PedComponent(LookPart part, IEnumerable<PedPartCandidate> candidates)
    {
        Part = part;
        Candidates.AddRange(candidates);
        if (Candidates.Count == 1) Chosen = Candidates[0];
    }

    public void Choose(PedPartCandidate c)
    {
        if (!Candidates.Contains(c)) throw new ArgumentException("not a candidate of this part", nameof(c));
        Chosen = c;
        UserChose = Candidates.Count > 1;
        RankedBy = null;
    }

    /// <summary>Pick a same-name entry by a ranking (never proof of identity: the part becomes Provisional).</summary>
    public void ChooseByRank(PedPartCandidate c, string rankedBy)
    {
        if (!Candidates.Contains(c)) throw new ArgumentException("not a candidate of this part", nameof(c));
        Chosen = c;
        UserChose = false;
        RankedBy = rankedBy;
    }

    /// <summary>Forget a ranked or user choice (back to Ambiguous when several entries share the name).</summary>
    public void ClearChoice()
    {
        Chosen = Candidates.Count == 1 ? Candidates[0] : null;
        UserChose = false;
        RankedBy = null;
    }

    /// <summary>Wardrobe resolutions that are an explicit reference of the item (see <see cref="PedLook.Build"/>).</summary>
    public static bool IsExplicit(string foundBy) => foundBy is "name" or "asset id (name)";

    public PartEvidence Evidence =>
        Candidates.Count == 0 ? PartEvidence.Unresolved
        : Chosen is null ? PartEvidence.Ambiguous
        : UserChose ? PartEvidence.UserChosen
        : RankedBy is null && IsExplicit(Part.FoundBy) ? PartEvidence.Confirmed
        : PartEvidence.Provisional;

    public string EvidenceText => Evidence switch
    {
        PartEvidence.Confirmed => $"confirmed ({Part.FoundBy})",
        PartEvidence.Provisional => "provisional (" + string.Join("; ", new[]
        {
            IsExplicit(Part.FoundBy) ? $"item named it ({Part.FoundBy})" : $"part chosen by {DescribeFoundBy(Part.FoundBy)}",
            RankedBy is null ? null : $"entry chosen by {RankedBy}",
        }.Where(s => s is not null)) + ")",
        PartEvidence.UserChosen => $"user choice among {Candidates.Count} entries named {Part.Drawable}",
        PartEvidence.Ambiguous => $"ambiguous: {Candidates.Count} entries named {Part.Drawable}; pick one",
        _ => Note ?? "unresolved: no archive entry with this name",
    };

    static string DescribeFoundBy(string by) => by switch
    {
        "textures" => "shared textures",
        "asset id" => "asset table vote",
        "default" => "default body part",
        "own" => "the model's own head",
        "head" => "the head's eyes",
        "user" => "the user (variation picker)",
        "" => "unknown rule",
        _ => by,
    };
}

public sealed class PedAssemblyOptions
{
    /// <summary>LOD to assemble (0 = highest). A part without it falls back to its LOD 0.</summary>
    public int Lod { get; init; }
    /// <summary>Apply the wardrobe's texture remaps (the item's own texture set in place of the drawable's default).</summary>
    public bool ApplyTextureRemaps { get; init; } = true;
    /// <summary>Drop the triangles other worn parts hide (wardrobe hide masks over the vertex region stream), see <see cref="PedHides"/>.</summary>
    public bool ApplyHides { get; init; } = true;
}

/// <summary>What happened to one part during assembly.</summary>
public sealed record PedAssemblyPartReport(string Drawable, string Slot, PartEvidence Evidence, string EvidenceText,
    int Geometries, int Vertices, int Triangles, int OwnBones, int AddedBones, int UnresolvedInfluences, int TintRow, int TintRows,
    List<string> Notes)
{
    /// <summary>Triangles dropped because other worn parts cover them (hide masks).</summary>
    public int HiddenTriangles { get; init; }
}


/// <summary>One part to assemble: wardrobe data, its decoded drawable and its own bone arrays (<see cref="PedOwnBones.Scan"/>).</summary>
public sealed record PedPartInput(PedComponent Component, Gta6DecodedDrawable Drawable, IReadOnlyList<PedOwnBone>? OwnBones = null);

public sealed class PedAssemblyResult
{
    /// <summary>One drawable: every part's geometry, one shader table, the union skeleton.</summary>
    public Gta6DecodedDrawable Drawable { get; init; } = new();
    public List<PedAssemblyPartReport> Parts { get; } = new();
    /// <summary>Bones that are not in the master skeleton (helper bones), as "bone &lt; parent [part]".</summary>
    public List<string> AddedBones { get; } = new();
    public List<string> Warnings { get; } = new();
    public string MasterSkeleton { get; set; } = "";
    public int MasterBones { get; set; }
    /// <summary>The outfit part each shader of <see cref="Drawable"/> belongs to (its colours: preset, tint, skins).</summary>
    public Dictionary<int, LookPart> ShaderParts { get; } = new();
    public int UnresolvedInfluences => Parts.Sum(p => p.UnresolvedInfluences);
}

public static class PedAssembler
{
    /// <summary>Key of a bone: joaat of its name (the hash bone palettes carry; equals the record's hash for ped skeletons).</summary>
    public static uint BoneKey(Gta6DecodedBone b) => NameHash.Joaat(b.Name);

    /// <summary>
    /// Merge the enabled parts into one rigged drawable.
    /// Skeleton: the <paramref name="master"/> ped skeleton (body fragment), then each part's own bones.
    /// Helper-bone attach: an own root names its shared parent by joaat (parent_hash); the root
    /// is parented to that master bone and every own bone of that tree gets bind = parentBind * storedBind (column vectors;
    /// here local * parentBind with row vectors). Own trees whose parent_hash is unknown keep their stored bind (unattached).
    /// Across parts a bone is shared when name, parent name and bind (1e-4) agree,
    /// otherwise it is added again as "name.partIndex".
    /// Palettes are rewritten to joaat(union bone name): master bone first, then the part's own bone, else 0 (unresolved).
    /// </summary>
    public static PedAssemblyResult Assemble(string model, Gta6DecodedSkeleton? master, IReadOnlyList<PedPartInput> parts, PedAssemblyOptions? options = null)
    {
        options ??= new PedAssemblyOptions();
        var used = parts.Where(p => p.Component.Enabled && p.Drawable is not null && p.Drawable.Geometries.Count > 0).ToList();
        var merged = new Gta6DecodedDrawable { Name = model, LayoutKind = "ped_assembly" };
        var res = new PedAssemblyResult { Drawable = merged };
        if (used.Count == 0)
        {
            res.Warnings.Add("no part with geometry to assemble");
            return res;
        }

        // ---- master skeleton (a part's own drawable skeleton stands in when there is none, e.g. a self-contained model)
        master ??= used.Select(p => p.Drawable.Skeleton).Where(s => s?.Bones.Count > 0)
            .OrderByDescending(s => s!.Bones.Count).ThenBy(s => s!.Name, StringComparer.Ordinal).FirstOrDefault();
        var skel = new Gta6DecodedSkeleton { Name = model };
        var masterKey = new Dictionary<uint, int>();
        var byName = new Dictionary<string, int>(StringComparer.Ordinal);
        if (master is not null)
        {
            res.MasterSkeleton = master.Name;
            res.MasterBones = master.Bones.Count;
            foreach (var b in master.Bones)
            {
                int i = skel.Bones.Count;
                skel.Bones.Add(Clone(b, i, b.Name, b.ParentIndex, b.BindPoseInv));
                skel.HashToIndex.TryAdd(b.Hash32, i);
                masterKey.TryAdd(BoneKey(b), i);
                byName.TryAdd(b.Name, i);
            }
        }
        else res.Warnings.Add("no master skeleton: the character is assembled without a rig");

        // ---- geometry and shaders
        int shaderBase = 0, partIndex = 0;
        var worn = used.Select(p => p.Component.Part).ToList();
        foreach (var (c, d, own) in used)
        {
            var notes = new List<string>();
            var masks = options.ApplyHides ? PedHides.MasksFor(worn, partIndex, options.Lod) : new PedHideMasks(Array.Empty<string>(), Array.Empty<string>());
            var crossTable = PedHides.Table(masks.Cross);
            var selfTable = PedHides.Table(masks.Self);
            int hidden = 0, noRegions = 0;
            var ownMap = AttachOwnBones(skel, masterKey, byName, own, partIndex, d.Name, res, notes, out int added);
            int lod = d.Geometries.Any(g => g.LodIndex == options.Lod) ? options.Lod : 0;
            if (lod != options.Lod) notes.Add($"LOD {options.Lod} absent inside the drawable: its LOD 0 used");
            var geoms = d.Geometries.Where(g => g.LodIndex == lod).ToList();
            if (geoms.Count == 0) geoms = d.Geometries.Where(g => g.LodIndex == d.Geometries.Min(x => x.LodIndex)).ToList();

            // texture remaps of this item: old 64-bit store hash -> new
            var remap = new Dictionary<ulong, ulong>();
            if (options.ApplyTextureRemaps)
                foreach (var (o, n) in c.Part.TexRemap)
                    if (ulong.TryParse(o, NumberStyles.HexNumber, null, out var oh) && ulong.TryParse(n, NumberStyles.HexNumber, null, out var nh))
                        remap[oh] = nh;
            int remapped = 0;

            var shaderMap = new Dictionary<int, int>();
            foreach (var si in geoms.Select(g => g.ShaderIndex).Distinct().OrderBy(x => x))
            {
                int ns = shaderBase + shaderMap.Count;
                shaderMap[si] = ns;
                res.ShaderParts[ns] = c.Part;
                if (d.ShaderSamplers.TryGetValue(si, out var smp))
                {
                    var copy = new Dictionary<int, ulong>();
                    foreach (var (k, v) in smp)
                    {
                        if (remap.TryGetValue(v, out var nv)) { copy[k] = nv; remapped++; }
                        else copy[k] = v;
                    }
                    merged.ShaderSamplers[ns] = copy;
                }
                if (d.ShaderEffects.TryGetValue(si, out var fx)) merged.ShaderEffects[ns] = fx;
                if (d.ShaderRecords.TryGetValue(si, out var rec)) merged.ShaderRecords[ns] = rec;
                if (d.TwoLayerParameters.TryGetValue(si, out var tl)) merged.TwoLayerParameters[ns] = tl;
                if (d.StandardDirtConstants.TryGetValue(si, out var sd)) merged.StandardDirtConstants[ns] = sd;
                if (d.StandardPrimaryPbrControls.Contains(si)) merged.StandardPrimaryPbrControls.Add(ns);
                if (d.FourLayerUv.TryGetValue(si, out var fu)) merged.FourLayerUv[ns] = fu;
                if (d.FourLayerHeight.TryGetValue(si, out var fh)) merged.FourLayerHeight[ns] = fh;
                if (d.FourLayerTint.TryGetValue(si, out var ft)) merged.FourLayerTint[ns] = ft;
            }
            shaderBase += shaderMap.Count;
            if (remap.Count > 0) notes.Add($"texture remap: {remapped} slot(s) changed by {remap.Count} remap(s)");

            // embedded textures (tint palettes): a chosen row is copied into row 0, the row the default tint reads
            int tintRows = 0;
            var partSamplers = shaderMap.Values.Where(merged.ShaderSamplers.ContainsKey).SelectMany(s => merged.ShaderSamplers[s].Values).ToHashSet();
            foreach (var (h, t) in d.EmbeddedTextures)
            {
                var tex = t;
                if (partSamplers.Contains(h) && t.Height > 1)
                {
                    tintRows = Math.Max(tintRows, t.Height);
                    if (c.TintRow > 0 && c.TintRow < t.Height) tex = WithRowFirst(t, c.TintRow);
                }
                if (merged.EmbeddedTextures.TryGetValue(h, out var prev) && !prev.Rgba.AsSpan().SequenceEqual(tex.Rgba))
                    notes.Add($"embedded texture {h:x16} is shared with another part; this part's version is used");
                merged.EmbeddedTextures[h] = tex;
            }

            // no layer data: what the garments over this part cover is found by shape
            var over = new PedCover.Surface();
            if (options.ApplyHides && c.Part.Layer is null)
                foreach (var o in used)
                    if (!ReferenceEquals(o.Component, c) && PedCover.IsOver(o.Component.Part.Slot, c.Part.Slot))
                        foreach (var g in o.Drawable.Geometries.Where(g => g.LodIndex == 0)) over.Add(g.Positions, g.Normals, g.Indices);
            int underShape = 0;

            int unresolved = 0, verts = 0, tris = 0, gi = 0;
            var onWrist = OnWrist(skel, own, notes);
            foreach (var g0 in geoms)
            {
                var g = onWrist is { } w ? Moved(g0, w.Move) : g0;
                uint[]? pal = null;
                if (g.BonePalette is { } src)
                {
                    pal = new uint[src.Length];
                    for (int i = 0; i < src.Length; i++)
                    {
                        int ui = masterKey.TryGetValue(src[i], out var mi) ? mi : ownMap.TryGetValue(src[i], out var oi) ? oi : -1;
                        pal[i] = onWrist is { } at ? BoneKey(skel.Bones[at.Bone]) : ui >= 0 ? BoneKey(skel.Bones[ui]) : 0u;
                    }
                    unresolved += CountUnresolved(g, pal);
                }
                var idx = g.Indices;
                if (!masks.IsEmpty)
                {
                    if (g.Regions is null) noRegions++;
                    idx = PedHides.Cull(g.Indices, g.Regions, crossTable, selfTable, out int dropped);
                    hidden += dropped;
                }
                if (!over.IsEmpty)
                {
                    idx = PedCover.Cull(g.Positions, g.Normals, idx, over, out int dropped);
                    underShape += dropped;
                }
                merged.Geometries.Add(Copy(g, $"{d.Name}/geom{gi:00}", shaderMap[g.ShaderIndex], pal, idx));
                verts += g.Positions.Length;
                tris += idx.Length / 3;
                gi++;
            }
            if (c.DrawnAs is not null) notes.Add($"drawn as its covered twin {c.DrawnAs} (other worn parts hide its layer)");
            if (!masks.IsEmpty)
                notes.Add($"covered by worn parts: {hidden} triangle(s) hidden ({masks.Cross.Count} cross-layer mask(s) on layer {c.Part.Layer}, {masks.Self.Count} self mask(s))"
                    + (noRegions > 0 ? $"; {noRegions} geometr{(noRegions == 1 ? "y has" : "ies have")} no region stream" : ""));
            if (underShape > 0) notes.Add($"no layer data: {underShape} triangle(s) under the garments over it are not drawn (by shape)");
            if (c.Part.Skins.Count > 0) notes.Add($"{c.Part.Skins.Count} skin texture set(s) listed (the first painted one is the colour)");
            if (c.Part.Tint is { } pt) notes.Add($"wardrobe tint {pt.Spec}{(pt.PaletteName is null ? "" : $" ({pt.PaletteName})")}{(pt.OfAnotherOutfit ? ", of another outfit: this one names none" : "")}");
            res.Parts.Add(new PedAssemblyPartReport(d.Name, c.Part.Slot, c.Evidence, c.EvidenceText, geoms.Count, verts, tris,
                own?.Count ?? 0, added, unresolved, c.TintRow, tintRows, notes) { HiddenTriangles = hidden + underShape });
            if (unresolved > 0) res.Warnings.Add($"{d.Name}: {unresolved} vertex influence(s) name a bone that is in no skeleton (dropped; weight given to the largest kept influence)");
            partIndex++;
        }
        if (skel.Bones.Count > 0) merged.Skeleton = skel;
        return res;
    }

    /// <summary>Add a part's own bones to the union; returns joaat(own name) -&gt; union index.</summary>
    static Dictionary<uint, int> AttachOwnBones(Gta6DecodedSkeleton skel, Dictionary<uint, int> masterKey, Dictionary<string, int> byName,
        IReadOnlyList<PedOwnBone>? own, int partIndex, string partName, PedAssemblyResult res, List<string> notes, out int added)
    {
        added = 0;
        var map = new Dictionary<uint, int>();
        if (own is null || own.Count == 0) return map;
        int n = own.Count;
        int Root(int k) { for (int guard = 0; own[k].ParentIndex >= 0 && guard < n; guard++) k = own[k].ParentIndex; return k; }
        var union = new int[n];
        Array.Fill(union, -1);
        int unattached = 0, reused = 0, renamed = 0;
        for (int pass = 0, left = n; left > 0 && pass <= n; pass++)
        {
            int before = left;
            for (int k = 0; k < n; k++)
            {
                if (union[k] >= 0) continue;
                var b = own[k];
                if (b.ParentIndex >= 0 && union[b.ParentIndex] < 0) continue; // parents first
                left--;
                var root = own[Root(k)];
                int shared = root.ParentHash != 0 && masterKey.TryGetValue(root.ParentHash, out var si) ? si : -1;
                Matrix4x4 bindInv = b.StoredBindInv;
                int parent = b.ParentIndex >= 0 ? union[b.ParentIndex] : shared;
                if (shared >= 0)
                {
                    // bind (bone -> model) = local * parentBind, row vectors
                    if (Matrix4x4.Invert(b.StoredBindInv, out var local) && Matrix4x4.Invert(skel.Bones[shared].BindPoseInv, out var parentBind)
                        && Matrix4x4.Invert(local * parentBind, out var inv))
                        bindInv = inv;
                }
                else if (b.ParentIndex < 0) unattached++;
                string name = b.Name;
                if (byName.TryGetValue(name, out var have))
                {
                    var e = skel.Bones[have];
                    string? pn = parent >= 0 ? skel.Bones[parent].Name : null, en = e.ParentIndex >= 0 ? skel.Bones[e.ParentIndex].Name : null;
                    if (pn == en && Near(e.BindPoseInv, bindInv, 1e-4f)) { union[k] = have; map.TryAdd(NameHash.Joaat(b.Name), have); reused++; continue; }
                    name = $"{b.Name}.{partIndex}";
                    renamed++;
                }
                int ni = skel.Bones.Count;
                // the pose is built from the local transform, so the bone needs its place under the parent, not only its bind
                var place = Matrix4x4.Invert(bindInv, out var bind) ? (parent >= 0 ? bind * skel.Bones[parent].BindPoseInv : bind) : Matrix4x4.Identity;
                if (!Matrix4x4.Decompose(place, out var scale, out var rotation, out var position)) (scale, rotation, position) = (Vector3.One, Quaternion.Identity, place.Translation);
                skel.Bones.Add(new Gta6DecodedBone
                {
                    Index = ni, Name = name, Hash32 = NameHash.Joaat(name), ParentIndex = parent, BindPoseInv = bindInv,
                    Position = position, Rotation = rotation, Scale = scale,
                });
                skel.HashToIndex.TryAdd(NameHash.Joaat(name), ni);
                byName.TryAdd(name, ni);
                union[k] = ni;
                map.TryAdd(NameHash.Joaat(b.Name), ni);
                added++;
                res.AddedBones.Add($"{name} < {(parent >= 0 ? skel.Bones[parent].Name : "(root)")} [{partName}]");
            }
            if (left == before) break;
        }
        if (union.Any(u => u < 0)) res.Warnings.Add($"{partName}: {union.Count(u => u < 0)} own bone(s) in a parent cycle were skipped");
        notes.Add($"own bones: {n} ({added} added, {reused} shared with another part{(renamed > 0 ? $", {renamed} renamed name.{partIndex}" : "")}{(unattached > 0 ? $", {unattached} unattached root(s) kept at stored bind" : "")})");
        return map;
    }

    static Gta6DecodedBone Clone(Gta6DecodedBone b, int index, string name, int parent, Matrix4x4 bindInv) => new()
    {
        Index = index, Name = name, Hash32 = b.Hash32, Tag16 = b.Tag16, ParentIndex = parent,
        Rotation = b.Rotation, Position = b.Position, Scale = b.Scale, BindPoseInv = bindInv,
    };

    static bool Near(Matrix4x4 a, Matrix4x4 b, float eps)
    {
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 4; c++)
                if (MathF.Abs(a[r, c] - b[r, c]) > eps) return false;
        return true;
    }

    static int CountUnresolved(Gta6DecodedGeometry g, uint[] pal)
    {
        int n = 0;
        void Scan(ushort[]? j, byte[]? w)
        {
            if (j is null || w is null) return;
            for (int i = 0; i < j.Length && i < w.Length; i++)
                if (w[i] != 0 && (j[i] >= pal.Length || pal[j[i]] == 0)) n++;
        }
        Scan(g.Joints0, g.Weights0);
        Scan(g.Joints1, g.Weights1);
        return n;
    }

    static Gta6EmbeddedTexture WithRowFirst(Gta6EmbeddedTexture t, int row)
    {
        var rgba = (byte[])t.Rgba.Clone();
        int stride = t.Width * 4;
        if ((row + 1) * stride <= rgba.Length) Array.Copy(t.Rgba, row * stride, rgba, 0, stride);
        return t with { Rgba = rgba };
    }

    /// <summary>
    /// A watch is stored round its own <c>Watch_Root</c>, which the body skeleton keeps on the ground, and names the place on each wrist it is
    /// worn at (<c>Watch_L_Wrist</c>, <c>Watch_R_Wrist</c>). Returns the left one and the way there; which wrist an outfit uses is not known.
    /// </summary>
    static (int Bone, Matrix4x4 Move)? OnWrist(Gta6DecodedSkeleton skel, IReadOnlyList<PedOwnBone>? own, List<string> notes)
    {
        const string end = "_L_Wrist";
        if (own?.FirstOrDefault(b => b.Name.EndsWith(end, StringComparison.Ordinal))?.Name is not { } name) return null;
        int root = skel.Bones.FindIndex(b => b.Name == name[..^end.Length] + "_Root"), wrist = skel.Bones.FindIndex(b => b.Name == name);
        if (root < 0 || wrist < 0 || !Matrix4x4.Invert(skel.Bones[wrist].BindPoseInv, out var bind)) return null;
        notes.Add("worn on the left wrist");
        return (wrist, skel.Bones[root].BindPoseInv * bind);
    }

    static Gta6DecodedGeometry Moved(Gta6DecodedGeometry g, Matrix4x4 m)
    {
        return Copy(g, g.Name, g.ShaderIndex, g.BonePalette, g.Indices, g.Positions.Select(p => Vector3.Transform(p, m)).ToArray(),
            g.Normals.Select(n => Vector3.TransformNormal(n, m)).ToArray(),
            g.Tangents?.Select(t => new Vector4(Vector3.TransformNormal(new Vector3(t.X, t.Y, t.Z), m), t.W)).ToArray());
    }

    static Gta6DecodedGeometry Copy(Gta6DecodedGeometry g, string name, int shader, uint[]? palette, ushort[] indices,
        Vector3[]? positions = null, Vector3[]? normals = null, Vector4[]? tangents = null) => new()
    {
        Name = name, LodIndex = 0, NativeModelIndex = g.NativeModelIndex, NativeModelMask = g.NativeModelMask,
        NativeModelGeometryCount = g.NativeModelGeometryCount, GeomIndex = g.GeomIndex, ShaderIndex = shader,
        RenderBucket = g.RenderBucket, MinorAxis = g.MinorAxis, Positions = positions ?? g.Positions, Normals = normals ?? g.Normals, Tangents = tangents ?? g.Tangents,
        NormalsFromGame = g.NormalsFromGame, Uv0 = g.Uv0, Colors0 = g.Colors0, Colors1 = g.Colors1, Uv1 = g.Uv1, Indices = indices, Regions = g.Regions,
        HasSkinning = g.HasSkinning, BonePalette = palette, Joints0 = g.Joints0, Weights0 = g.Weights0, Joints1 = g.Joints1,
        Weights1 = g.Weights1, CurtainBindings = g.CurtainBindings,
    };
}
