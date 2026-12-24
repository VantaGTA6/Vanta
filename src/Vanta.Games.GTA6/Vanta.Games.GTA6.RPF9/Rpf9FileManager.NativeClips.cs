using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Anim;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>
/// Native clip dictionaries (.ycd9 entries, named from the clip dictionary table of the archive index) for the Explorer's Animation Viewer.
/// The target model is always the one the user has open; no clip-to-model lookup.
/// </summary>
public partial class Rpf9FileManager : INativeClipProvider
{
    readonly object clipCacheLock = new();
    readonly LinkedList<(string Key, ClipDictionary Dict)> clipCache = new();
    const int ClipCacheSize = 8;

    public bool IsClipDictionary(GameArchiveFileInfo file) =>
        file is Rpf9FileEntry { Archive: Rpf9File } e && (e.Name ?? "").EndsWith(".ycd9", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<GameArchiveFileInfo> ListClipDictionaries()
    {
        var listed = (AllArchives ?? new List<GameArchive>()).Where(a => a?.AllEntries != null)
            .SelectMany(a => a.AllEntries).OfType<Rpf9FileEntry>().Where(IsClipDictionary).ToList();
        var seen = new HashSet<(Rpf9File, ulong)>(listed.Select(e => ((Rpf9File)e.Archive, e.Offset)));
        listed.AddRange(MapClipEntries().Where(e => seen.Add(((Rpf9File)e.Archive, e.Offset))));
        return listed.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).Cast<GameArchiveFileInfo>().ToList();
    }

    readonly object mapClipLock = new();
    MapClipCatalog mapClips;
    List<Rpf9FileEntry> mapClipEntries;
    Dictionary<MapClipDictionary, Rpf9FileEntry> mapClipEntryByDict;

    /// <summary>
    /// Clip dictionaries among the map resources (outside anim.rpf: levels.rpf props, doors, roofs), from the clip
    /// dictionary table of each archive's index, or from an imported table of contents when there is none. Built on
    /// first use; empty without either.
    /// </summary>
    public MapClipCatalog MapClips
    {
        get
        {
            lock (mapClipLock)
            {
                if (mapClips != null) return mapClips;
                var dicts = new List<MapClipDictionary>();
                var entries = new List<Rpf9FileEntry>();
                var byDict = new Dictionary<MapClipDictionary, Rpf9FileEntry>(ReferenceEqualityComparer.Instance);
                var toc = Vanta.Games.GTA6.Integration.Integrations.Toc;
                string cacheDir = MapClipCatalog.DefaultCacheDirectory();
                foreach (var rpf in (AllArchives ?? new List<GameArchive>()).OfType<Rpf9File>())
                {
                    if (rpf.IsRds5Container || rpf.Name.Equals("anim.rpf", StringComparison.OrdinalIgnoreCase)) continue;
                    string gameDir = Vanta.Games.GTA6.Integration.Integrations.GameDir;
                    string id = !string.IsNullOrEmpty(gameDir) && !string.IsNullOrEmpty(rpf.FilePath)
                        && rpf.FilePath.StartsWith(gameDir, StringComparison.OrdinalIgnoreCase)
                        ? Vanta.Games.GTA6.Integration.Index.IndexStore.ArchiveId(gameDir, rpf.FilePath) : rpf.Name;
                    List<MapClipDictionary> found;
                    if (ClipDictionaryIndex.Find(id) is { } indexed) found = MapClipCatalog.FromIndex(rpf.Name, indexed);
                    else if (toc?.Get(rpf.Name) is { } archiveToc) found = MapClipCatalog.LoadArchive(rpf.FilePath, archiveToc, cacheDir);
                    else continue;
                    foreach (var d in found)
                    {
                        var fe = new Rpf9FileEntry
                        {
                            Archive = rpf,
                            Name = d.Name + ".ycd9",
                            Path = rpf.Path + "\\" + d.Name + ".ycd9",
                            Offset = (ulong)(d.Offset - 0x10),
                            Size = d.StoredSize,
                            IsResource = true,
                        };
                        dicts.Add(d);
                        entries.Add(fe);
                        byDict[d] = fe;
                    }
                }
                mapClipEntries = entries;
                mapClipEntryByDict = byDict;
                return mapClips = new MapClipCatalog(dicts);
            }
        }
    }

    List<Rpf9FileEntry> MapClipEntries() { _ = MapClips; return mapClipEntries; }

    /// <summary>Map clips named after <paramref name="modelName"/> (a placed prop's own animation).</summary>
    public IReadOnlyList<NativeModelClip> FindModelClips(string modelName)
    {
        var catalog = MapClips;
        return catalog.FindModelClips(modelName)
            .Select(h => new NativeModelClip(mapClipEntryByDict[h.Dictionary], h.ClipIndex, h.ClipName, h.Dictionary.Name)).ToList();
    }

    /// <summary>Decoded dictionary of a .ycd9 entry (resource offset = entry offset + 0x10; size = bytes the resource spans).</summary>
    public ClipDictionary LoadClipDictionary(GameArchiveFileInfo file)
    {
        if (!IsClipDictionary(file)) throw new ArgumentException("Not a clip dictionary entry.");
        var e = (Rpf9FileEntry)file;
        var rpf = (Rpf9File)e.Archive;
        long offset = (long)e.Offset + 0x10;
        string key = $"{rpf.FilePath}@{offset:x}";
        lock (clipCacheLock)
        {
            var hit = clipCache.FirstOrDefault(x => x.Key == key);
            if (hit.Dict != null) return hit.Dict;
        }
        var d = ClipDictionaryLoader.Load(rpf.FilePath, offset, e.Size > 0 ? e.Size : 0);
        lock (clipCacheLock)
        {
            clipCache.AddFirst((key, d));
            while (clipCache.Count > ClipCacheSize) clipCache.RemoveLast();
        }
        return d;
    }

    public NativeClipDictionaryInfo ReadClipDictionary(GameArchiveFileInfo file) =>
        NativeClipPlayback.Describe(LoadClipDictionary(file), $"{file.Archive?.Name}@0x{(long)((Rpf9FileEntry)file).Offset + 0x10:x}");

    public ClipTargetMatch MatchClip(GameArchiveFileInfo dictionary, int clipIndex, Piece target)
    {
        var d = LoadClipDictionary(dictionary);
        return NativeClipPlayback.Match(d, NativeClipPlayback.ClipAt(d, clipIndex), NativeClipPlayback.SkeletonFromPiece(target));
    }

    /// <summary>
    /// The drawable of an opened pack, decoded again from its archive entry (dictionary member by piece name).
    /// Null for packs that do not come from an RPF9 entry (local previews).
    /// </summary>
    public Gta6DecodedDrawable DecodePreviewTarget(PiecePack pack, Piece piece)
    {
        if (pack?.FileInfo is not Rpf9FileEntry rfe || rfe.Archive is not Rpf9File rpf || rpf.IsRds5Container || piece == null)
            return null;
        var (d1, d2) = rpf.LoadResourceSegments((long)rfe.Offset);
        if (d1.Length == 0 && d2.Length == 0) return null;
        Gta6DecodedDrawable decoded;
        if (pack.NamedDrawableDictionary)
        {
            var members = Gta6DrawableDecoder.FindDictionaryMembers(d1);
            if (!members.ContainsKey(piece.Name)) return null;
            decoded = Gta6DrawableDecoder.DecodeDrawable(d1, d2, piece.Name, piece.Name, members);
        }
        else decoded = Gta6DrawableDecoder.DecodeDrawable(d1, d2, piece.Name);
        return decoded?.Geometries.Count > 0 ? decoded : null;
    }

    public NativeClipPreview CreateNativePreview(GameArchiveFileInfo dictionary, int clipIndex, PiecePack targetPack, Piece target)
    {
        var d = LoadClipDictionary(dictionary);
        return CreateNativePreview(d, NativeClipPlayback.ClipAt(d, clipIndex), targetPack, target);
    }

    /// <summary>Preview of a decoded clip (a dictionary entry, or a cutscene with its sections joined) on an explicit target.</summary>
    public NativeClipPreview CreateNativePreview(ClipDictionary d, Clip clip, PiecePack targetPack, Piece target)
    {
        var report = new StringBuilder();
        var decoded = DecodePreviewTarget(targetPack, target);
        if (decoded?.Skeleton != null)
        {
            Func<ulong, Texture> tex = TexturesByHash.Count > 0 ? TryLoadTextureByHash : null;
            var piece = Gta6DrawableDecoder.BuildPiece(decoded, tex, TexturesByHash)
                ?? throw new InvalidDataException("The model could not be rebuilt for playback.");
            var skin = NativeSkinPreview.Apply(decoded, piece);
            var pack = new PiecePack(targetPack.FileInfo) { Piece = piece, Pieces = new() { [new JenkHash(piece.Name)] = piece } };
            piece.SetFilePack(pack);
            var info = NativeClipPlayback.CreatePreview(d, clip, piece, decoded.Skeleton);
            var m = NativeClipPlayback.Match(d, clip, decoded.Skeleton);
            report.AppendLine($"{m.MatchedBones}/{m.ClipBones} animated bones on {decoded.Skeleton.Bones.Count} skeleton bones ({m.Note}).");
            report.AppendLine($"{skin.SkinnedMeshes} skinned and {skin.RigidMeshes} rigid meshes follow the bones; {skin.StaticMeshes} meshes stay static.");
            foreach (var n in skin.Notes.Take(8)) report.AppendLine(n);
            return new NativeClipPreview(info, pack, report.ToString());
        }
        if (decoded != null && decoded.Skeleton == null)
            throw new InvalidDataException("This model has no skeleton of its own (ped parts use a separate body skeleton).");
        // Local or already rigged preview: play on the piece as it is.
        if (targetPack?.Pieces?.Count != 1) throw new ArgumentException("Open a single model to play a clip on.");
        var local = NativeClipPlayback.CreatePreview(d, clip, target);
        var lm = NativeClipPlayback.Match(d, clip, NativeClipPlayback.SkeletonFromPiece(target));
        report.AppendLine($"{lm.MatchedBones}/{lm.ClipBones} animated bones ({lm.Note}).");
        bool moves = NativeClipPlayback.MovesBones(d, clip, NativeClipPlayback.SkeletonFromPiece(target));
        if (!moves) report.AppendLine("No bone moves in this clip: it drives named controls (float tracks), which are not drawn yet.");
        return new NativeClipPreview(local, targetPack, report.ToString()) { MovesBones = moves };
    }

    public string ExportAnimatedGlb(GameArchiveFileInfo dictionary, int clipIndex, PiecePack targetPack, Piece target, string folder)
    {
        var d = LoadClipDictionary(dictionary);
        return ExportAnimatedGlb(d, NativeClipPlayback.ClipAt(d, clipIndex), targetPack, target, folder);
    }

    /// <summary>Target model with a decoded clip as an animated GLB.</summary>
    public string ExportAnimatedGlb(ClipDictionary d, Clip clip, PiecePack targetPack, Piece target, string folder)
    {
        var decoded = DecodePreviewTarget(targetPack, target)
            ?? throw new InvalidDataException("Animated export needs a model opened from the game archives.");
        if (decoded.Skeleton == null) throw new InvalidDataException("This model has no skeleton of its own.");
        var anim = NativeClipPlayback.Sample(d, clip, decoded.Skeleton, 30f, d.Name);
        string Safe(string s) => string.Concat((s ?? "x").Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
        string dir = Path.Combine(folder, Safe(decoded.Name));
        Directory.CreateDirectory(dir);
        string glb = Path.Combine(dir, $"{Safe(decoded.Name)}__{Safe(clip.ShortName)}.glb");
        var stats = Gta6GltfConverter.ExportGlb(decoded, glb, new Gta6GltfConverter.GlbExportOptions
        {
            Skin = true,
            TexturePng = TexturesByHash.Count > 0 ? TryGetTexturePng : null,
            TexturesByHash = TexturesByHash,
            TextureFolder = Safe(decoded.Name) + "_tex",
            Animation = anim,
            SceneExtras = new Dictionary<string, object>
            {
                ["archive"] = targetPack.FileInfo?.Archive?.Name,
                ["clipDictionary"] = d.Name,
                ["clip"] = clip.ShortName,
            },
        });
        var sb = new StringBuilder();
        sb.AppendLine(glb);
        sb.AppendLine($"{stats.Meshes} meshes ({stats.SkinnedMeshes} skinned), {stats.Joints} joints, {stats.AnimationChannels} animation channels, {anim.Times.Length} keys at 30 fps, {clip.Duration:0.###} s");
        foreach (var w in stats.Warnings.Take(12)) sb.AppendLine("warning: " + w);
        return sb.ToString();
    }
}
