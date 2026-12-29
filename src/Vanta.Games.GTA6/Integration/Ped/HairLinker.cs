using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Ped;

/// <summary>
/// Which strand grooms belong to a hair asset, worked out from what packs.rpf shows in the open: the piece table (asset GUID
/// to the name ids of its pieces), the names of the placeholder drawables (their name id is the GUID), and the order of the
/// archive, which stores the grooms by name. Most piece ids are the placeholder's name and a known word, so the sorted
/// names are laid over the grooms in archive order; the usual place and size of each kind of piece, learned from the grooms
/// themselves, settle the rest. The result is a deduction, not a stored link: <see cref="HairLinks.Exact"/> stays false.
/// </summary>
public static class HairLinker
{
    public const string FileName = "hair_links_inferred_2.json", OldFileName = "hair_links_inferred.json"; // the first one had no animals
    const uint TableGroups = 0x100;
    const int Features = 7, Rounds = 3;

    /// <summary>Words that follow the placeholder's name in the name of a piece.</summary>
    static readonly string[] PieceWords = (
        "accessory accs arms baby babyhair babyhair_back babyhair_front babyhairback back back_base back_crown back_filler backbase backlegflyaways bangs base " +
        "base_babyhair base_back base_bottom base_braids base_clumps base_filler base_fillerfront base_flyaways base_fringe base_front base_full base_hairline " +
        "base_nape base_pony base_ponytail base_top baseback basebottom basecap baseclumps basefill basefiller baseflyaways basefront basehair baselower " +
        "basetop beard beard_hairline beardbase beardline beardstache belly bellyflyaway bellyflyaways body body_front body_lower body_rear bodyback " +
        "bodybacklower bodyclump bodyclumps bodyfiller bodyflyaways bodyfront bodyfrontlower bodyfuzz bodymiddle bodypom bodyupper bot bottom bottom_base " +
        "bottom_braids bottom_clumps bottom_filler bottom_hairline bottom_transition bottombase braid braid_base braid_filler braidbase braidbun braidbunloose " +
        "braidleft braidloose braidright braidroots braids braids_bottom braids_filler braids_fringe braids_loose braids_tie braids_top braidsback braidsbase " +
        "braidsbaseshort braidsbody braidsbun braidsfront braidshort braidsides braidsloose braidsshort braidtip brow brows btm bun bun_braid bun_clumps " +
        "bun_flyaways bun_loose bunbase buncurls bunfiller bunloose buntips buzz buzz_base buzz_cap buzz_filler buzzfiller cap cap_front chest chestpom chin " +
        "chop clump clumps clumps_right crown curls curls_base curly curly_base detail ear ear_flyaways earflyaway earflyaways ears earsflyaway earsflyaways " +
        "earspom eyeflyaways eyelashes faceflyaways fade fade_filler fade_top fadelower fadetop feet feetflyaways fill filler filler_back filler_braids " +
        "filler_cap filler_front filler_pony fillerfront flyaway flyawaybody flyaways flyaways_top flyawaytail fringe fringe_braids fringe_filler " +
        "fringe_hairline fringefiller front front_clumps front_filler full full_beard fullbody fuzz hairline hairtie hands head head_clump head_ears " +
        "head_flyaways head_long head_neck head_short head_top head_whiskers headclump headclumps headfiller headflyaway headflyaways headflyawayshairline " +
        "headlong headneck headpom headshort heart hooves left leg leg_back leg_front legback legflyaways legfront legs legs_back legs_front legsback " +
        "legsbacklower legsflyaways legsfront legsfrontlower legshort legsmoss line long loose loosefront loosetop lower lowerbodyflyaways lowerflyaways main " +
        "mainleft mane mid middle moss moustache mustache mustache_base nape nape_filler neck neck_head neckfiller neckflyaways necklower paws peach pony " +
        "pony_base pony_flyaways pony_tie ponybase ponytail ponytail_base ponytail_braids ponytail_clumps ponytail_filler ponytail_flyaways ponytail_tie " +
        "ponytailbase ponytailfront ponytailtie ponytie rear rearlegflyaways rearpom right roots shoe short short_base shoulder side sideburn sideburns " +
        "sidecurls sidehair sides strands strip tail tailflyaway tailflyaways tailheart tailpom tie top top_back top_base top_braids top_clumps top_filler " +
        "top_flyaways top_front top_full topbase topclumps topfill topfiller topflyaways tophair transition tube upper whisker whiskers ").Split(' ', StringSplitOptions.RemoveEmptyEntries);
    static readonly string[] WordNumbers = { "", "1", "2", "3", "4", "_2", "_02" };

    /// <summary>A groom of the archive: the header fields the linker looks at.</summary>
    public sealed record GroomHead(long Off, int Strands, Vector3 Lo, Vector3 Hi, uint[] Bones);

    /// <summary>A piece: its densest groom, with the strands of its last LOD while the list is built.</summary>
    public sealed class Piece
    {
        public required GroomHead First;
        public int Lods = 1, LastStrands;
    }

    /// <summary>One asset name in the archive's order and the ids of the pieces named after it.</summary>
    public sealed class Slot
    {
        public required string Name;
        /// <summary>Pieces whose name is known, in name order, with the word after the asset's name.</summary>
        public List<(ulong Id, string Word)> Named = new();
        /// <summary>Pieces of unknown word, and how many of them other assets list too (those may be named after one of these).</summary>
        public List<ulong> Unnamed = new();
        public int Shared;
        public string Part = "", Kind = "";
    }

    // ---- reading ---------------------------------------------------------------------------------

    /// <summary>The LODs of a piece follow each other: same bones, same root box, fewer strands, four at most.</summary>
    public static List<Piece> Pieces(IEnumerable<GroomHead> grooms)
    {
        var r = new List<Piece>();
        foreach (var g in grooms.OrderBy(g => g.Off))
        {
            Piece? of = null;
            for (int back = 1; back <= 4 && back <= r.Count && of is null; back++)
            {
                var p = r[^back];
                if (p.Lods < 4 && g.Strands < p.LastStrands && Close(p.First.Lo, g.Lo) && Close(p.First.Hi, g.Hi) && p.First.Bones.AsSpan().SequenceEqual(g.Bones)) of = p;
            }
            if (of is null) r.Add(new Piece { First = g, LastStrands = g.Strands });
            else { of.Lods++; of.LastStrands = g.Strands; }
        }
        return r;
    }

    static bool Close(Vector3 a, Vector3 b)
    {
        var d = Vector3.Abs(a - b);
        return MathF.Max(d.X, MathF.Max(d.Y, d.Z)) < 5e-5f;
    }

    static GroomHead? ReadHead(PackEntries pe, IndexEntry e, byte[] h)
    {
        int n = BitConverter.ToInt32(h, 0x98);
        ulong p = BitConverter.ToUInt64(h, 0xA0);
        if (n < 0 || n > 4096 || p >> 28 != 5) return null;
        int at = (int)(p & 0x0FFFFFFF);
        var s = pe.Head(e, at + 4 * n);
        var bones = new uint[s.Length >= at + 4 * n ? n : 0];
        for (int i = 0; i < bones.Length; i++) bones[i] = BitConverter.ToUInt32(s, at + 4 * i);
        Vector3 V(int o) => new(BitConverter.ToSingle(h, o), BitConverter.ToSingle(h, o + 4), BitConverter.ToSingle(h, o + 8));
        return new GroomHead(e.Off, BitConverter.ToUInt16(h, 0xDE), V(0x30), V(0x40), bones);
    }

    /// <summary>The piece table: 0x100 groups of 16 control bytes and 16 slots (GUID, 16 zero bytes, pointer to a byte count and the ids).</summary>
    public static Dictionary<ulong, ulong[]> ParseTable(byte[] b)
    {
        var r = new Dictionary<ulong, ulong[]>();
        for (int g = 0; g < TableGroups; g++)
            for (int s = 0; s < 16; s++)
            {
                int o = 0x60 + g * 528 + 16 + s * 32;
                if (o + 32 > b.Length) return r;
                ulong guid = BitConverter.ToUInt64(b, o), p = BitConverter.ToUInt64(b, o + 24);
                if (guid == 0 || BitConverter.ToUInt64(b, o + 8) != 0 || BitConverter.ToUInt64(b, o + 16) != 0 || p >> 28 != 5) continue;
                int q = (int)(p & 0x0FFFFFFF);
                if (q + 4 > b.Length) continue;
                uint len = BitConverter.ToUInt32(b, q);
                if (len == 0 || len % 8 != 0 || len > 2048 || q + 4 + len > b.Length) continue;
                var ids = new ulong[len / 8];
                for (int i = 0; i < ids.Length; i++) ids[i] = BitConverter.ToUInt64(b, q + 4 + 8 * i);
                r[guid] = ids;
            }
        return r;
    }

    // ---- names -----------------------------------------------------------------------------------

    static string Base(string n) => n.EndsWith("_full", StringComparison.Ordinal) ? n[..^5] : n;
    static string FitOf(string s) => s.Split('_').Skip(1).FirstOrDefault(PedLook.IsFit) ?? "";

    /// <summary>hair, beard, brows, lashes or a kind of body hair by the word before the fit; animal; other for strands on clothing.</summary>
    public static string PartOf(string name)
    {
        if (name.StartsWith("cr", StringComparison.Ordinal)) return "animal";
        string fit = FitOf(name);
        string word = fit == "" ? name : name[..name.IndexOf("_" + fit, StringComparison.Ordinal)].Split('_')[^1];
        foreach (var k in new[] { "armpithair", "bodyhair", "chesthair", "leghair", "genitalhair", "lashes", "brows", "beard", "hair" }) if (word.StartsWith(k, StringComparison.Ordinal) && word is not ("hairtie" or "hairties")) return k;
        foreach (var k in new[] { "chin", "chops", "mustache", "stubble" }) if (word.StartsWith(k, StringComparison.Ordinal)) return "beard";
        return word.StartsWith("wigs", StringComparison.Ordinal) ? "hair" : "other";
    }

    /// <summary>The asset names in archive order with their pieces; <paramref name="assets"/> maps the GUIDs of the table to placeholder names.</summary>
    public static List<Slot> Slots(IReadOnlyDictionary<ulong, ulong[]> table, IReadOnlyDictionary<ulong, string> assets)
    {
        var users = new Dictionary<ulong, SortedSet<string>>();
        foreach (var (g, n) in assets)
            foreach (var id in table[g])
            {
                if (!users.TryGetValue(id, out var u)) users[id] = u = new(StringComparer.Ordinal);
                u.Add(Base(n));
            }
        var slots = assets.Values.Select(Base).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToDictionary(n => n, n => new Slot
        {
            Name = n, Part = PartOf(n),
            Kind = n.StartsWith("cr", StringComparison.Ordinal) ? n.Split("_fur")[0].Split("_body")[0] : FitOf(n),
        });
        var named = new System.Collections.Concurrent.ConcurrentDictionary<ulong, (string Slot, string Word)>();
        Parallel.ForEach(slots.Keys, b =>
        {
            foreach (var w in PieceWords)
                foreach (var k in WordNumbers)
                    if (NameHash.AssetId($"{b}_{w}{k}") is var id && users.ContainsKey(id)) named.TryAdd(id, (b, w + k));
        });
        foreach (var (id, (b, w)) in named) slots[b].Named.Add((id, w));
        foreach (var (id, u) in users.OrderBy(x => x.Key))
        {
            if (named.ContainsKey(id)) continue;
            var s = slots[u.Min!];
            s.Unnamed.Add(id);
            if (u.Count > 1) s.Shared++;
        }
        foreach (var s in slots.Values) s.Named.Sort((a, b) => string.CompareOrdinal(a.Word, b.Word));
        return slots.Values.OrderBy(s => s.Name, StringComparer.Ordinal).ToList();
    }

    // ---- laying the names over the pieces --------------------------------------------------------

    readonly record struct Shape(float[] Mid, float[] Spread);
    readonly record struct Key(string Part, string? Kind, string? Word);

    static string Plain(string word) => word.TrimEnd('0', '1', '2', '3', '4').TrimEnd('_');

    static float Median(List<float> v) { v.Sort(); return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2; }

    static Shape ShapeOf(List<int> at, float[][] f)
    {
        var mid = new float[Features];
        var spread = new float[Features];
        for (int k = 0; k < Features; k++)
        {
            float m = mid[k] = Median(at.Select(p => f[k][p]).ToList());
            spread[k] = MathF.Max(MathF.Max(1.4826f * Median(at.Select(p => MathF.Abs(f[k][p] - m)).ToList()), 0.006f), 0.03f / MathF.Sqrt(at.Count));
        }
        return new Shape(mid, spread);
    }

    /// <summary>The usual shape of each kind of piece under an assignment (slot, word or null, piece).</summary>
    static Dictionary<Key, Shape> Learn(IEnumerable<(Slot Slot, string? Word, int Piece)> placed, float[][] f)
    {
        var d = new Dictionary<Key, List<int>>();
        foreach (var (s, w, p) in placed)
            foreach (var k in new[] { new Key(s.Part, s.Kind, w), new Key(s.Part, s.Kind, null), new Key(s.Part, null, w), new Key(s.Part, null, null) }.Distinct())
            {
                if (!d.TryGetValue(k, out var l)) d[k] = l = new();
                l.Add(p);
            }
        return d.Where(x => x.Value.Count >= (x.Key.Kind is null && x.Key.Word is null ? 1 : 3)).ToDictionary(x => x.Key, x => ShapeOf(x.Value, f));
    }

    /// <summary>How much better each piece fits a shape than a piece at random (log ratio, bounded).</summary>
    static float[] Fit(Shape s, Shape any, float[][] f)
    {
        int n = f[0].Length;
        var r = new float[n];
        for (int k = 0; k < Features; k++)
        {
            float c = MathF.Log(any.Spread[k] / s.Spread[k]);
            for (int p = 0; p < n; p++)
            {
                float a = (f[k][p] - s.Mid[k]) / s.Spread[k], b = (f[k][p] - any.Mid[k]) / any.Spread[k];
                r[p] += c - 0.5f * MathF.Min(a * a, 12f) + 0.5f * MathF.Min(b * b, 12f);
            }
        }
        for (int p = 0; p < n; p++) r[p] = Math.Clamp(0.45f * r[p], -9f, 5f);
        return r;
    }

    const byte FromNamed = 1, NoNamed = 2, FromUnnamed = 3, NoUnnamed = 4, Skipped = 8;
    const float SkipPiece = -2.5f, Missing = -7f, MissingShared = -1f, MissingOnClothes = -0.4f;

    /// <summary>
    /// The best way to lay the slots (name order) over the pieces (archive order). A piece may belong to no slot, and a listed
    /// piece may be missing; on clothing most are, because their ids name files that are not grooms.
    /// </summary>
    static List<(Slot Slot, ulong Id, string? Word, int Piece)> Lay(IReadOnlyList<Slot> slots, int n, Func<Slot, string?, float[]> fit)
    {
        var from = Enumerable.Repeat(float.NegativeInfinity, n + 1).ToArray();
        from[0] = 0;
        var trace = new byte[slots.Count][][];
        for (int si = 0; si < slots.Count; si++)
        {
            var s = slots[si];
            int a = s.Named.Count, b = s.Unnamed.Count;
            bool clothes = s.Part == "other";
            var cells = new float[(a + 1) * (b + 1)][];
            var tr = trace[si] = new byte[cells.Length][];
            var loose = b > 0 ? fit(s, null) : Array.Empty<float>();
            for (int x = 0; x <= a; x++)
            {
                var own = x > 0 ? fit(s, Plain(s.Named[x - 1].Word)) : Array.Empty<float>();
                for (int y = 0; y <= b; y++)
                {
                    var v = x + y == 0 ? (float[])from.Clone() : Enumerable.Repeat(float.NegativeInfinity, n + 1).ToArray();
                    var m = new byte[n + 1];
                    void Step(float[] q, float[] gain, float missing, byte take, byte leave)
                    {
                        for (int p = 0; p <= n; p++)
                        {
                            if (p > 0 && q[p - 1] + gain[p - 1] is var t && t > v[p]) { v[p] = t; m[p] = take; }
                            if (q[p] + missing > v[p]) { v[p] = q[p] + missing; m[p] = leave; }
                        }
                    }
                    if (x > 0) Step(cells[(x - 1) * (b + 1) + y], own, clothes ? MissingOnClothes : Missing, FromNamed, NoNamed);
                    if (y > 0) Step(cells[x * (b + 1) + y - 1], loose, clothes ? MissingOnClothes : y <= s.Shared ? MissingShared : Missing, FromUnnamed, NoUnnamed);
                    for (int p = 1; p <= n; p++)
                        if (v[p - 1] + SkipPiece > v[p]) { v[p] = v[p - 1] + SkipPiece; m[p] |= Skipped; }
                    cells[x * (b + 1) + y] = v;
                    tr[x * (b + 1) + y] = m;
                }
            }
            from = cells[^1];
        }
        var r = new List<(Slot, ulong, string?, int)>();
        int at = n;
        for (int si = slots.Count - 1; si >= 0; si--)
        {
            var s = slots[si];
            int x = s.Named.Count, y = s.Unnamed.Count, w = y + 1;
            while (true)
            {
                byte m = trace[si][x * w + y][at];
                if ((m & Skipped) != 0) { at--; continue; }
                if (m == 0) break;
                if (m == FromNamed) { r.Add((s, s.Named[x - 1].Id, Plain(s.Named[x - 1].Word), at - 1)); at--; }
                if (m == FromUnnamed) { r.Add((s, s.Unnamed[y - 1], null, at - 1)); at--; }
                if (m is FromNamed or NoNamed) x--; else y--;
            }
        }
        r.Reverse();
        return r;
    }

    /// <summary>Piece id to piece index.</summary>
    public static Dictionary<ulong, int> Place(IReadOnlyList<Slot> slots, IReadOnlyList<Piece> pieces)
    {
        int n = pieces.Count;
        var f = new float[Features][];
        for (int k = 0; k < Features; k++)
            f[k] = pieces.Select(p => k switch
            {
                0 => p.First.Lo.X, 1 => p.First.Lo.Y, 2 => p.First.Lo.Z, 3 => p.First.Hi.X, 4 => p.First.Hi.Y, 5 => p.First.Hi.Z,
                _ => MathF.Log(p.First.Strands + 1) * 0.05f,
            }).ToArray();
        var any = new Shape(f.Select(v => Median(v.ToList())).ToArray(),
            f.Select(v => { float m = v.Average(); return MathF.Max(MathF.Sqrt(v.Average(q => (q - m) * (q - m))), 0.02f); }).ToArray());

        var flat = new float[n];
        // the first round knows only what tells the parts apart: where the head ends, and that beards sit low in front
        var placed = Lay(slots, n, (s, _) => FirstGuess(s, pieces));
        for (int round = 0; round < Rounds; round++)
        {
            var shapes = Learn(placed.Select(p => (p.Slot, p.Word, p.Piece)), f);
            var fits = new Dictionary<Key, float[]>();
            placed = Lay(slots, n, (s, w) =>
            {
                foreach (var k in new[] { new Key(s.Part, s.Kind, w), new Key(s.Part, null, w), new Key(s.Part, s.Kind, null), new Key(s.Part, null, null) })
                    if (fits.TryGetValue(k, out var have)) return have;
                    else if (shapes.TryGetValue(k, out var sh)) return fits[k] = Fit(sh, any, f);
                return flat;
            });
        }
        return placed.ToDictionary(p => p.Id, p => p.Piece);
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IReadOnlyList<Piece>, Dictionary<(string, char), float[]>> Guesses = new();

    static float[] FirstGuess(Slot s, IReadOnlyList<Piece> pieces)
    {
        var cache = Guesses.GetOrCreateValue(pieces);
        char sex = s.Part is "animal" or "other" || s.Kind == "" ? '?' : s.Kind[0];
        if (cache.TryGetValue((s.Part, sex), out var v)) return v;
        return cache[(s.Part, sex)] = pieces.Select(p =>
        {
            var (lo, hi) = (p.First.Lo, p.First.Hi);
            float y = (lo.Y + hi.Y) / 2, wide = hi.X - lo.X;
            bool head = lo.Z > 0.4f && hi.Z < 0.9f && wide < 0.3f;
            if (s.Part == "other") return head ? -2.5f : 0.2f;
            if (s.Part == "animal") return head && wide < 0.2f ? -0.5f : 0.3f;
            if (s.Part is "armpithair" or "bodyhair" or "chesthair" or "leghair" or "genitalhair") return head ? -4f : 0.5f;
            if (!head) return -4f;
            if (s.Part == "beard") return hi.Z < 0.78f && y < -0.03f && lo.Z < 0.66f ? 0.5f : -2f;
            if (s.Part == "hair") return sex == 'm' ? hi.Z >= 0.745f ? 0.5f : y < -0.05f ? -2f : -0.3f : sex == 'f' ? hi.Z > 0.745f ? -2.5f : hi.Z >= 0.66f ? 0.5f : -0.3f : 0f;
            if (!(y < -0.05f && wide < 0.2f && hi.Z - lo.Z < 0.08f)) return -2.5f;
            return sex == 'f' ? hi.Z < 0.67f ? 0.6f : -2.5f : sex == 'm' ? hi.Z is > 0.68f and < 0.78f ? 0.6f : -2.5f : 0f;
        }).ToArray();
    }

    // ---- building --------------------------------------------------------------------------------

    /// <summary>The links beside <paramref name="packsJson"/>, worked out first when they are missing or older than that index.</summary>
    public static HairLinks? Open(string gameDir, string packsJson)
    {
        string folder = Path.GetDirectoryName(packsJson)!, path = Path.Combine(folder, FileName);
        if (File.Exists(path) && File.GetLastWriteTimeUtc(path) >= File.GetLastWriteTimeUtc(packsJson))
            try { return HairLinks.Load(path); } catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException) { }
        var links = Build(new IndexContext { GameDir = gameDir, Folder = folder }, ArchiveIndex.Load(packsJson));
        if (links is null) return null;
        try { Save(links, path); File.Delete(Path.Combine(folder, OldFileName)); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return links;
    }

    /// <summary>The links of one packs.rpf, or null when it has no piece table or no grooms.</summary>
    public static HairLinks? Build(IndexContext ctx, ArchiveIndex ix)
    {
        using var pe = new PackEntries(ctx.ArchivePath(PedTables.Packs));
        var grooms = new System.Collections.Concurrent.ConcurrentBag<GroomHead>();
        var table = new Dictionary<ulong, ulong[]>();
        Parallel.ForEach(ix.Entries.Where(e => e.Kind == EntryKind.RageObj && string.IsNullOrEmpty(e.Name) && e.Streams.Count > 0),
            new ParallelOptions { CancellationToken = ctx.Cancel, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, e =>
            {
                var h = pe.Head(e, 0x100);
                if (h.Length >= 0x100 && Groom.IsGroom(h)) { if (ReadHead(pe, e, h) is { } g) grooms.Add(g); }
                else if (e.USize >= 0x8000 && h.Length >= 0x70 && BitConverter.ToUInt32(h, 0x10) == TableGroups && BitConverter.ToUInt64(h, 0x18) == 0x50000060)
                {
                    var t = ParseTable(pe.Read(e));
                    lock (table) foreach (var (k, v) in t) table[k] = v;
                }
            });
        if (table.Count == 0 || grooms.IsEmpty) return null;
        var assets = new Dictionary<ulong, string>();
        foreach (var e in ix.Entries)
            if (e.Name is { Length: > 0 } && e.Name.ToLowerInvariant() is var n && NameHash.AssetId(n) is var id && table.ContainsKey(id)) assets[id] = n;
        var pieces = Pieces(grooms);
        var at = Place(Slots(table, assets), pieces);
        var links = new HairLinks();
        var animals = assets.Where(a => PartOf(Base(a.Value)) == "animal").SelectMany(a => table[a.Key]).Where(at.ContainsKey).Select(i => at[i]).ToList();
        if (animals.Count > 0)
        {
            int first = Math.Max(0, animals.Min() - HairLinks.Astray), last = Math.Min(pieces.Count - 1, animals.Max() + HairLinks.Astray);
            links.Animals.AddRange(pieces.Skip(first).Take(last - first + 1).Select(p => p.First.Off));
        }
        foreach (var (guid, name) in assets)
        {
            string part = PartOf(Base(name));
            var found = table[guid].Where(at.ContainsKey).Select(i => pieces[at[i]].First.Off).Distinct().ToList();
            // the share of the listed pieces that was found; strands on clothing are not told apart well enough to be shown
            double sure = part == "other" ? 0.1 : (double)found.Count / table[guid].Length;
            links.ByGuid[guid.ToString("x16")] = new() { new HairLinks.Link(name, FitOf(name), part.EndsWith("hair", StringComparison.Ordinal) && part != "hair" ? "body" : part, sure, found, new()) };
        }
        return links;
    }

    static void Save(HairLinks links, string path) => PedTables.WriteAtomic(path, fs =>
    {
        using var w = new Utf8JsonWriter(fs);
        w.WriteStartObject();
        w.WriteBoolean("exact", false);
        w.WriteStartArray("animals");
        foreach (var o in links.Animals) w.WriteNumberValue(o);
        w.WriteEndArray();
        w.WriteStartObject("links");
        foreach (var (g, l) in links.ByGuid.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            w.WriteStartArray(g);
            foreach (var x in l)
            {
                w.WriteStartObject();
                w.WriteString("placeholder", x.Placeholder);
                w.WriteString("fit", x.Fit);
                w.WriteString("part", x.Part);
                w.WriteNumber("confidence", x.Confidence);
                w.WriteStartArray("grooms");
                foreach (var o in x.Grooms) w.WriteNumberValue(o);
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteEndObject();
    });
}
