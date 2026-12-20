using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.Toc;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>Native ped list, assembly and export for the Explorer's ped panel.</summary>
public partial class Rpf9FileManager : INativePedProvider
{
    NativePedLoader _pedLoader;
    string _pedUnavailable;

    NativePedLoader PedLoader()
    {
        if (_pedLoader != null || _pedUnavailable != null) return _pedLoader;
        string index = PedIntegration.Instance?.IndexDir;
        if (string.IsNullOrEmpty(index) || !Directory.Exists(index))
            index = Environment.GetEnvironmentVariable("SIXNG_INDEX") is { Length: > 0 } e ? e : SixngIndexTree.FindIndexDir(GTA6Game.DumpsFolder);
        var packs = AllArchives.OfType<Rpf9File>().FirstOrDefault(a => string.Equals(Path.GetFileName(a.Path), "packs.rpf", StringComparison.OrdinalIgnoreCase));
        _pedLoader = NativePedLoader.TryCreate(Folder, index, packs, out var why,
            TexturesByHash.Count > 0 ? TryLoadTextureByHash : null, TexturesByHash.Count > 0 ? TryGetTexturePng : null, TexturesByHash);
        if (_pedLoader == null)
        {
            if (packs == null && (AllArchives == null || AllArchives.Count == 0))
            { _pedLastWhy = "game archives are still loading; try again when the Explorer has finished"; return null; } // not cached
            _pedUnavailable = why;
        }
        return _pedLoader;
    }

    string _pedLastWhy;

    public string NativePedsUnavailableReason => PedLoader() == null ? _pedUnavailable ?? _pedLastWhy : null;

    public IReadOnlyList<NativePedListItem> ListNativePeds() =>
        PedLoader()?.Catalog().Select(e => new NativePedListItem(e.Model, e.GroupLabel, e.OutfitCount, e.DrawableCount)).ToList()
        ?? (IReadOnlyList<NativePedListItem>)Array.Empty<NativePedListItem>();

    public NativePedSession OpenNativePed(string model) =>
        new Gta6NativePedSession(PedLoader() ?? throw new InvalidOperationException(_pedUnavailable ?? _pedLastWhy), this, model);
}

/// <summary>A native ped open in the ped panel: one look, the parts of the current outfit and their choices.</summary>
public sealed class Gta6NativePedSession : NativePedSession
{
    readonly NativePedLoader _loader;
    readonly FileManager _manager;
    readonly Look _look;
    int _outfit;
    List<PedComponent> _components = new();
    List<NativePedPartView> _views = new();
    int _lodBuilt = -1;
    bool _strictBuilt;

    public Gta6NativePedSession(NativePedLoader loader, FileManager manager, string model)
    {
        _loader = loader;
        _manager = manager;
        _look = loader.LoadLook(model);
        LoadOutfit(0);
    }

    public override string Model => _look.Model;
    public override IReadOnlyList<string> Outfits => _look.Outfits.Select((o, i) => $"{i + 1}: {o.Label} ({o.Id})").ToList();
    public override int Outfit { get => _outfit; set => LoadOutfit(value); }
    public override IReadOnlyList<NativePedPartView> Parts => _views;

    public override string LookNotes
    {
        get
        {
            var o = _look.Outfits[_outfit];
            var sb = new StringBuilder();
            if (_look.Note != null) sb.AppendLine(_look.Note);
            sb.AppendLine($"body fit {_look.Fit ?? "?"}; outfit scale {o.Scale:0.###} (not applied){(o.BodyShape != null ? $"; body shape preset {o.BodyShape} (not applied)" : "")}");
            foreach (var u in o.Unresolved) sb.AppendLine("unresolved: " + u);
            foreach (var n in o.NotShown) sb.AppendLine("not shown: " + n);
            return sb.ToString();
        }
    }

    void LoadOutfit(int i)
    {
        _outfit = Math.Clamp(i, 0, _look.Outfits.Count - 1);
        _components = _loader.Components(_look.Outfits[_outfit], Lod, Strict);
        _lodBuilt = Lod; _strictBuilt = Strict;
        _views = _components.Select(c => new NativePedPartView
        {
            Slot = c.Part.Slot, Drawable = c.Part.Drawable, Strands = c.Part.Strands, Enabled = c.Enabled,
            Candidates = c.Candidates.Select((x, k) => new NativePedCandidateView(x.ResourceId, $"{k + 1}: {x.ResourceId}")).ToList(),
        }).ToList();
        SyncViews();
    }

    void SyncViews()
    {
        for (int i = 0; i < _components.Count; i++)
        {
            var c = _components[i]; var v = _views[i];
            v.Evidence = c.Evidence.ToString();
            v.EvidenceText = c.EvidenceText;
            v.ChosenCandidate = c.Chosen == null ? -1 : c.Candidates.IndexOf(c.Chosen);
        }
    }

    /// <summary>Apply the panel's edits (enabled, candidate, tint row) and the LOD / strict settings to the components.</summary>
    void ApplyViews()
    {
        bool redoRanks = Lod != _lodBuilt || Strict != _strictBuilt;
        for (int i = 0; i < _components.Count; i++)
        {
            var c = _components[i]; var v = _views[i];
            c.Enabled = v.Enabled;
            c.TintRow = v.TintRow;
            int cur = c.Chosen == null ? -1 : c.Candidates.IndexOf(c.Chosen);
            if (v.ChosenCandidate >= 0 && v.ChosenCandidate < c.Candidates.Count && v.ChosenCandidate != cur)
                c.Choose(c.Candidates[v.ChosenCandidate]);
            else if (redoRanks && !c.UserChose && c.Candidates.Count > 1)
            {
                c.ClearChoice();
                if (!Strict) _loader.RankChoose(c, Lod);
            }
        }
        _lodBuilt = Lod; _strictBuilt = Strict;
    }

    PedAssemblyResult AssembleNow()
    {
        ApplyViews();
        var r = _loader.Assemble(_look.Model, _look.Fit, _components);
        SyncViews();
        foreach (var (p, v) in r.Parts.Select(p => (p, _views.FirstOrDefault(x => x.Drawable == p.Drawable))))
            if (v != null) { v.TintRows = p.TintRows; v.Notes = string.Join("; ", p.Notes); }
        return r;
    }

    public override (PiecePack Pack, string Report) Build()
    {
        var r = AssembleNow();
        var (pack, stats) = NativePedPreview.Build(r, _loader.TextureResolver, _loader.TexturesByHash);
        var report = NativePedLoader.Report(r) +
            $"preview: {stats.Meshes} meshes ({stats.Skinned} skinned, {stats.Static} in bind pose), {stats.DroppedInfluences} dropped influences" + Environment.NewLine +
            string.Join(Environment.NewLine, stats.Warnings.Select(w => "warning: " + w));
        return (pack, report);
    }

    public override string Export(string folder)
    {
        var r = AssembleNow();
        return NativePedLoader.Report(r) + _loader.Export(r, _look, _components, folder);
    }
}
