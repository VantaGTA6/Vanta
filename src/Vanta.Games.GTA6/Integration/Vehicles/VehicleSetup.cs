#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Vehicles;

/// <summary>Model names by joaat and by asset id (64-bit), from the model index of levels.rpf plus extra names.</summary>
public sealed class VehicleNames
{
    readonly Dictionary<uint, string> _byHash = new();
    readonly Dictionary<ulong, string> _byAsset = new();

    public VehicleNames(IEnumerable<string> names)
    {
        foreach (var n0 in names) Add(VehicleCatalog.Stem(n0).ToLowerInvariant());
    }

    public void Add(string n)
    {
        _byHash.TryAdd(NameHash.Joaat(n), n);
        _byAsset.TryAdd(NameHash.AssetId(n), n);
    }

    public string? Of(uint h) => _byHash.TryGetValue(h, out var s) ? s : null;
    public string? OfAsset(ulong a) => _byAsset.TryGetValue(a, out var s) ? s : null;
    public string Label(uint h) => Of(h) ?? h.ToString("x8");
}

/// <summary>One model a configuration fits: the bone it hangs on (null = the vehicle's space) and the stock bones it hides.</summary>
public sealed record FittedModel(string Model, string? Bone, string[] Hides, string Slot, bool Body);

/// <summary>What a configuration puts on the vehicle.</summary>
public sealed class VehicleFit
{
    public string? Rim { get; set; }
    public string? Tyre { get; set; }
    public List<FittedModel> Models { get; } = new();
    public string? BrakeDiscFront { get; set; }
    public string? BrakeDiscRear { get; set; }
    public string? CaliperFront { get; set; }
    public string? CaliperRear { get; set; }
    /// <summary>Wheel offsets per axle (0 front, 1 rear): moved out by <see cref="Out"/>, widened by <see cref="Wide"/> (metres).</summary>
    public float[] Out { get; } = new float[2];
    public float[] Wide { get; } = new float[2];
    /// <summary>Rim radius / tyre radius of the fitted rim (0 = the models' own).</summary>
    public float RimRatio { get; set; }
    public List<uint> LightPatterns { get; } = new();
    public List<uint> LampSets { get; } = new();
    public List<uint> StickerEntries { get; } = new();
    public HashSet<uint> Keys { get; } = new();
    public List<string> Notes { get; } = new();
}

/// <summary>A configuration of the vehicle as the panel lists it.</summary>
public sealed record VehicleConfigInfo(int Index, string Label, VehConfig Config);

/// <summary>
/// A vehicle's game data: its configurations (the fixed part lists spawned vehicles use), what each fits and where,
/// its paint lists and the base look of its part ids. Built from <see cref="VehicleMetaTables"/>.
/// </summary>
public sealed class VehicleSetup
{
    // slot hashes
    public const uint SlotChassis = 0xd418625e, SlotBody = 0x1c9dd6fe, SlotRims = 0x5fbd8e4d, SlotWheelFit = 0x39d5e253;
    const uint BrakeFront = 0x814a6407, BrakeRear = 0xee557cc2, CaliperFrontSlot = 0x98b9b49a, CaliperRearSlot = 0xc98dbea6,
        RimLights = 0x439fddac, RimLightsRear = 0x2ba6699f;

    public VehicleMetaTables Tables { get; }
    public VehicleNames Names { get; }
    public string Model { get; }
    public uint Owner { get; }
    public HashSet<uint> Owners { get; } = new();
    public int OwnRes { get; } = -1;
    public List<VehicleConfigInfo> Configs { get; } = new();
    public List<VehVariation> Variations { get; } = new();

    public VehicleSetup(VehicleMetaTables tables, VehicleNames names, string model)
    {
        Tables = tables; Names = names; Model = model.ToLowerInvariant();
        Owner = NameHash.Joaat(Model);
        Owners.Add(Owner);
        if (tables.ModelInfos.TryGetValue(Owner, out var mi))
        {
            if (mi.HandlingId != 0) Owners.Add(mi.HandlingId);
            if (tables.ModelInfos.Values.Count(x => x.Res == mi.Res) == 1) OwnRes = mi.Res;
        }
        foreach (var x in tables.ModelInfos.Values.Where(x => x.HandlingId == Owner)) Owners.Add(x.GameName);
        var seen = new HashSet<string>();
        foreach (var c in tables.Configs.Where(c => Owners.Contains(c.Owner)).OrderBy(c => c.Res == OwnRes ? 0 : 1))
        {
            if (!seen.Add(string.Join(",", c.Parts))) continue;
            Configs.Add(new VehicleConfigInfo(Configs.Count, $"{Configs.Count}: {Names.Of(c.Name) ?? c.Name.ToString("x8")}", c));
        }
        Variations.AddRange(tables.Variations.Where(v => Owners.Contains(v.Owner)));
    }

    public bool HasData => Configs.Count > 0;

    /// <summary>The configuration body colour as RGB bytes (stored ARGB, red in byte 2).</summary>
    public static (byte R, byte G, byte B) ConfigColour(uint argb) => ((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

    /// <summary>The paint list of the vehicle's variation sets, most frequent first (stored ARGB).</summary>
    public List<uint> PaintList()
    {
        var counts = new Dictionary<uint, int>();
        foreach (var v in Variations) foreach (var p in v.Paints) counts[p & 0xffffff] = counts.GetValueOrDefault(p & 0xffffff) + 1;
        foreach (var c in Configs) counts[c.Config.Colour & 0xffffff] = counts.GetValueOrDefault(c.Config.Colour & 0xffffff) + 1;
        return counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Select(kv => kv.Key | 0xff000000u).ToList();
    }

    public VehMod? ModOf(uint part)
    {
        if (!Tables.Mods.TryGetValue(part, out var l) || l.Count == 0) return null;
        return l.FirstOrDefault(m => m.Res == OwnRes) ?? l[0];
    }

    string? ElementModel(VehElement e) =>
        e.ModelAsset != 0 ? Names.OfAsset(e.ModelAsset) ?? Names.Of((uint)e.ModelAsset) : e.ModelJoaat != 0 ? Names.Of(e.ModelJoaat) : null;

    static bool IsBrakeModel(string m) => m.StartsWith("brakedisc_", StringComparison.Ordinal) || m.StartsWith("drumbrake_", StringComparison.Ordinal)
        || m.StartsWith("caliper_", StringComparison.Ordinal);

    /// <summary>
    /// What a configuration fits: rim and tyre (first part names <c>rim_*</c> / <c>tyre_*</c>), every part's element
    /// models on their bones (switch-controlled elements chosen by the keys the fitted parts set), brakes, wheel fits and
    /// lights. <paramref name="boneName"/> turns a bone hash into a skeleton bone name (null when the skeleton lacks it).
    /// </summary>
    public VehicleFit Fit(VehConfig config, Func<uint, string?> boneName)
    {
        var fit = new VehicleFit();
        var parts = config.Parts;
        foreach (var p in parts)
        {
            var n = Names.Of(p);
            if (n == null) continue;
            if (fit.Rim == null && n.StartsWith("rim_", StringComparison.Ordinal)) fit.Rim = n;
            else if (fit.Tyre == null && n.StartsWith("tyre_", StringComparison.Ordinal)) fit.Tyre = n;
        }
        // keys set by fitted parts (key modifiers in their modifier lists)
        foreach (var p in parts)
            if (ModOf(p) is { } m)
                foreach (var x in m.Modifiers)
                    if (Tables.KeyMods.TryGetValue(x, out var k)) fit.Keys.Add(k);

        // elements chosen by switches
        var controlled = new HashSet<uint>();
        foreach (var s in Tables.Switches.Values)
        {
            controlled.Add(s.Default);
            foreach (var o in s.Options) controlled.Add(o.Element);
        }
        controlled.Remove(0);
        var chosen = new List<uint>();
        var fittedElements = new HashSet<uint>(parts.Select(ModOf).Where(m => m != null).SelectMany(m => m!.Elements));
        foreach (var s in Tables.Switches.Values)
        {
            bool relevant = fittedElements.Contains(s.Default) || s.Options.Any(o => fittedElements.Contains(o.Element));
            if (!relevant) continue;
            var pick = s.Options.Where(o => fit.Keys.Contains(o.Key) && (o.Also == 0 || fit.Keys.Contains(o.Also)))
                .OrderByDescending(o => o.Also != 0).Select(o => o.Element).FirstOrDefault();
            if (pick == 0) pick = s.Default;
            if (pick != 0) chosen.Add(pick);
        }

        var added = new HashSet<(string, string?)>();
        void Add(VehElement e, uint slot)
        {
            var model = ElementModel(e);
            if (model == null) { fit.Notes.Add($"element {e.Name:x8}: model {(e.ModelAsset != 0 ? e.ModelAsset.ToString("x16") : e.ModelJoaat.ToString("x8"))} not in the model index"); return; }
            if (model == Model || model.StartsWith("rim_", StringComparison.Ordinal) || model.StartsWith("tyre_", StringComparison.Ordinal)) return;
            if (IsBrakeModel(model))
            {
                bool rear = slot is BrakeRear or CaliperRearSlot;
                if (model.StartsWith("caliper_", StringComparison.Ordinal)) { if (rear) fit.CaliperRear ??= model; else fit.CaliperFront ??= model; }
                else if (rear) fit.BrakeDiscRear ??= model; else fit.BrakeDiscFront ??= model;
                return;
            }
            string? bone = e.Bone == 0 || e.Bone == SlotChassis && boneName(e.Bone) == null ? null : boneName(e.Bone);
            if (e.Bone != 0 && bone == null && e.Bone != SlotChassis)
            { fit.Notes.Add($"{model}: bone {e.Bone:x8} is not in the skeleton"); return; }
            if (!added.Add((model, bone))) return;
            var hides = e.Hides.Select(boneName).Where(b => b != null).Select(b => b!).ToArray();
            fit.Models.Add(new FittedModel(model, bone, hides, Names.Of(slot) ?? slot.ToString("x8"), slot == SlotBody));
        }

        foreach (var p in parts)
        {
            if (ModOf(p) is not { } m) continue;
            if (m.Slot is RimLights or RimLightsRear) continue;
            foreach (var en in m.Elements)
                if (!controlled.Contains(en) && Tables.Elements.TryGetValue(en, out var e)) Add(e, m.Slot);
            foreach (var x in m.Modifiers)
            {
                if (Tables.WheelFits.TryGetValue(x, out var wf))
                {
                    if (m.Slot == SlotRims || m.Slot == SlotWheelFit)
                    { if (!wf.Relative && wf.RimRatio is > 0.2f and < 1f && fit.RimRatio == 0) fit.RimRatio = wf.RimRatio; }
                    if (wf.Width != 0 || wf.Offset != 0 || wf.Spacing != 0)
                        for (int axle = 0; axle < 2; axle++)
                            if (wf.Axles == 3 || wf.Axles == 0 && axle == 0 || wf.Axles == 2 && axle == 1)
                            { fit.Out[axle] += wf.Offset + wf.Spacing; fit.Wide[axle] += wf.Width; }
                }
                if (Tables.LightLinks.TryGetValue(x, out var link))
                {
                    foreach (var pt in link.Patterns) if (!fit.LightPatterns.Contains(pt)) fit.LightPatterns.Add(pt);
                    foreach (var ls in link.LampSets) if (!fit.LampSets.Contains(ls)) fit.LampSets.Add(ls);
                }
                if (Tables.StickerEntries.ContainsKey(x)) fit.StickerEntries.Add(x);
            }
        }
        foreach (var en in chosen)
            if (Tables.Elements.TryGetValue(en, out var e)) Add(e, 0);
        fit.Models.Sort((a, b) => b.Body.CompareTo(a.Body));
        fit.BrakeDiscRear ??= fit.BrakeDiscFront;
        if (fit.BrakeDiscRear?.StartsWith("drumbrake_", StringComparison.Ordinal) == true) fit.CaliperRear = null;
        return fit;
    }

    // ---- paint ------------------------------------------------------------------------------------------------------

    /// <summary>Colour record of the body paint: parts using it take the configuration's (or the user's) body colour.</summary>
    public const uint PrimaryPaint = 0x26400a11;
    /// <summary>Channel the body panels are bound to; nothing assigns it a colour: it is the body paint.</summary>
    public const uint PaintChannel = 0x7ed76b9f;
    const uint TyreColourChannel = 0x976fe07e;

    /// <summary>The look of one part id: colour record (and its own colour, palette page and row), surface finish, coat.</summary>
    public sealed class PartLook
    {
        public uint Colour; public uint Rgb; public int Page = -1, Row = -1;
        public float RoughLow = .5f, RoughHigh = .5f, MetalLow, MetalHigh;
        public uint Coat;
        public bool IsPrimary => Colour == PrimaryPaint;
        public PartLook Clone() => (PartLook)MemberwiseClone();
    }

    /// <summary>The vehicle's part set: the one named by its own asset id, else one its variation sets name.</summary>
    public VehPartSet? PartSet()
    {
        if (Tables.PartSets.TryGetValue(NameHash.AssetId(Model).ToString("x16"), out var s)) return s;
        foreach (var v in Variations)
            if (v.PartSet != 0 && Tables.PartSets.TryGetValue(v.PartSet.ToString("x16"), out s)) return s;
        return null;
    }

    PartLook LookFor(uint colour, uint surface, uint coat)
    {
        var p = new PartLook { Colour = colour, Coat = coat };
        if (Tables.Colours.TryGetValue(colour, out var c)) { p.Rgb = c.Rgb & 0xffffff; p.Page = c.Page; p.Row = c.Row; }
        ApplySurface(p, surface);
        return p;
    }

    void ApplySurface(PartLook p, uint surface)
    {
        if (Tables.Surfaces.TryGetValue(surface, out var s) && Tables.Roughs.TryGetValue(s.Rough, out var r))
        { p.RoughLow = r.RoughLow; p.RoughHigh = r.RoughHigh; p.MetalLow = r.MetalLow; p.MetalHigh = r.MetalHigh; }
    }

    /// <summary>The modifiers a configuration's parts bring (option lists follow their first choice, part references their part).</summary>
    List<uint> ConfigMods(IEnumerable<uint> parts)
    {
        var outp = new List<uint>();
        void Collect(uint part, int depth)
        {
            if (ModOf(part) is not { } m) return;
            foreach (var x in m.Modifiers)
            {
                outp.Add(x);
                if (depth < 3 && Tables.OptionLists.TryGetValue(x, out var opts) && opts.Length > 0) Collect(opts[0], depth + 1);
                if (depth < 3 && Tables.PartRefs.TryGetValue(x, out var r)) Collect(r, depth + 1);
            }
        }
        foreach (var p in parts) Collect(p, 0);
        return outp;
    }

    /// <summary>
    /// The 256 part looks of a configuration: the part set's own records, then the configuration's colour bindings
    /// (groups of part ids bound to channels, channels assigned colour, surface and coat records; body panels bound to the
    /// paint channel take the body paint). Null without a part set.
    /// </summary>
    public PartLook[]? Looks(VehConfig? config)
    {
        if (PartSet() is not { } set) return null;
        var looks = new PartLook[256];
        for (int i = 0; i < 256; i++) looks[i] = LookFor(set.Colours[i], set.Surfaces[i], set.Coats[i]);
        if (config == null) return looks;
        var mods = ConfigMods(config.Parts);
        var local = new Dictionary<uint, byte[]>();
        var chan = new Dictionary<uint, (uint Colour, uint Surface)>();
        var coats = new Dictionary<uint, uint>();
        foreach (var x in mods)
        {
            if (Tables.GroupDefs.TryGetValue(x, out var gd)) local[gd.Group] = gd.Ids;
            if (Tables.Assigns.TryGetValue(x, out var a)) { chan[a.Channel] = (a.Colour, a.Surface); if (a.Coat != 0) coats[a.Channel] = a.Coat; }
        }
        foreach (var x in mods) if (Tables.PaintTypes.TryGetValue(x, out var pt) && pt.Coat != 0) coats[pt.Channel] = pt.Coat;
        var binds = mods.Where(Tables.Binds.ContainsKey).Select(x => Tables.Binds[x]).OrderBy(b => b.Priority).ToList();
        foreach (var b in binds)
        {
            if (b.Channel == TyreColourChannel) continue;
            if (!local.TryGetValue(b.Group, out var ids) && !Tables.Groups.TryGetValue(b.Group, out ids)) continue;
            var (c, s) = b.Channel == PaintChannel ? (PrimaryPaint, 0u) : chan.GetValueOrDefault(b.Channel);
            foreach (byte i in ids)
            {
                var p = looks[i];
                if (b.Colour && c != 0 && (c == PrimaryPaint || Tables.Colours.ContainsKey(c)))
                {
                    p.Colour = c;
                    if (Tables.Colours.TryGetValue(c, out var cr)) { p.Rgb = cr.Rgb & 0xffffff; p.Page = cr.Page; p.Row = cr.Row; }
                }
                if (b.Surface && s != 0) ApplySurface(p, s);
                if (b.Coat && coats.TryGetValue(b.Channel, out var co) && Tables.Coats.ContainsKey(co)) p.Coat = co;
            }
        }
        return looks;
    }

    /// <summary>Light patterns of a fit with the lamp bones they drive.</summary>
    public IEnumerable<VehPattern> Patterns(VehicleFit fit) =>
        fit.LightPatterns.Where(Tables.Patterns.ContainsKey).Select(p => Tables.Patterns[p]);
}
