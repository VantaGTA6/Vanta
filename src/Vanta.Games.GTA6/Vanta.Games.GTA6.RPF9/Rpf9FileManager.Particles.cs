#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Particles;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>Particle dictionaries for the Explorer's particle viewer.</summary>
public partial class Rpf9FileManager : IParticleProvider
{
    readonly ConcurrentDictionary<ulong, ParticleImage?> _particleImages = new();

    public string? ParticlesUnavailableReason =>
        AllArchives == null || AllArchives.Count == 0 ? "game archives are still loading; try again when the Explorer has finished"
        : !AllArchives.OfType<Rpf9File>().Any(ParticleCatalog.IsDefaultArchive) ? "data.rpf is not loaded (set the game folder)"
        : null;

    public IReadOnlyList<ParticleDictionaryItem> ListParticleDictionaries(bool includePacks, Action<string>? progress, CancellationToken cancel)
    {
        var list = new List<ParticleDictionaryItem>();
        foreach (var a in AllArchives.OfType<Rpf9File>().Where(a => !a.IsRds5Container))
        {
            if (!ParticleCatalog.IsDefaultArchive(a) && !(includePacks && ParticleCatalog.IsPackArchive(a))) continue;
            foreach (var e in ParticleCatalog.Scan(a, progress, cancel))
                list.Add(new ParticleDictionaryItem(e.Id, e.Name, e.Archive, e.Effects));
        }
        return list.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public ParticleSession OpenParticleDictionary(ParticleDictionaryItem item)
    {
        int at = item.Id.LastIndexOf('@');
        var archive = AllArchives.OfType<Rpf9File>().FirstOrDefault(a => string.Equals(a.Path, item.Archive, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Archive {item.Archive} is not loaded.");
        long offset = Convert.ToInt64(item.Id[(at + 1)..], 16);
        return new Gta6ParticleSession(ParticleCatalog.Load(archive, offset), LoadParticleImage);
    }

    /// <summary>A particle texture (texture database hash) as RGBA, cached; null when it is not in the loaded stores.</summary>
    ParticleImage? LoadParticleImage(ulong hash) => _particleImages.GetOrAdd(hash, h =>
    {
        try
        {
            var tex = TryLoadTextureByHash(h);
            if (tex == null) return null;
            var rgba = Export.Gta6Png.ToRgba(tex, out int w, out int hh);
            return Vanta.Games.GTA6.Integration.Particles.ParticleImage.FromRgba(rgba, w, hh);
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IOException or NotSupportedException)
        {
            return null;
        }
    });
}

/// <summary>An open GTA VI particle dictionary.</summary>
public sealed class Gta6ParticleSession : ParticleSession
{
    readonly Func<ulong, ParticleImage?> _images;
    public ParticleDictionary Dictionary { get; }

    public Gta6ParticleSession(ParticleDictionary dictionary, Func<ulong, ParticleImage?> images)
    {
        Dictionary = dictionary;
        _images = images;
    }

    public override string Name => Dictionary.Name;
    public override IReadOnlyList<string> Effects => Dictionary.Effects.Select(e => e.Name).ToList();
    public override IReadOnlyList<string> Issues => Dictionary.Issues;
    public override string ToJson(string? effect) => ParticleExport.ToJsonText(Dictionary, effect);
    public override string ToXml(string? effect) => ParticleExport.ToXmlText(Dictionary, effect);
    public override ParticlePlayer CreatePlayer(string effect, int seed) => new Gta6ParticlePlayer(Dictionary, effect, seed, _images);
}

/// <summary>Plays one effect with <see cref="ParticleSimulation"/> and draws it with <see cref="ParticleRenderer"/>.</summary>
public sealed class Gta6ParticlePlayer : ParticlePlayer
{
    readonly ParticleDictionary _dict;
    readonly ParticleImage?[] _emitterImages;
    readonly string[] _summary;
    public ParticleSimulation Simulation { get; }

    public Gta6ParticlePlayer(ParticleDictionary dict, string effect, int seed, Func<ulong, ParticleImage?>? images)
    {
        _dict = dict;
        Simulation = new ParticleSimulation(dict, effect, seed);
        var emitters = Simulation.Emitters;
        _emitterImages = new ParticleImage?[emitters.Count];
        _summary = new string[emitters.Count];
        for (int i = 0; i < emitters.Count; i++)
        {
            var e = emitters[i];
            var (tex, img) = PickTexture(e.Particle, e.Frames, images);
            if (img != null && e.Frames > 1 && img.Columns * img.Rows < e.Frames)
            {
                // A sheet may be shared by rules with other frame counts: guess on a copy.
                var (c, r) = ParticleRenderer.GuessGrid(img, e.Frames);
                img = new ParticleImage { Width = img.Width, Height = img.Height, Rgba = img.Rgba, LuminanceAlpha = img.LuminanceAlpha, NormalMap = img.NormalMap, Columns = c, Rows = r };
            }
            _emitterImages[i] = img;
            string texText = tex is { } tt ? $"slot {tt.Slot} 0x{tt.Hash:X16}{(img == null ? " (not found)" : $" {img.Width}x{img.Height}")}" : "no texture";
            _summary[i] = $"{e.Event.EmitterRule} → {e.Event.ParticleRule}: {e.Particle?.DrawType ?? "missing rule"}, {texText}" +
                (e.Frames > 1 ? $", {e.Frames} frames{(img != null ? $" ({img.Columns}x{img.Rows})" : "")}" : "") + $", {e.Blend.ToString().ToLowerInvariant()}" +
                (e.Event.EndRatio - e.Event.StartRatio < 0.05f ? ", burst" : "");
        }
    }

    /// <summary>
    /// The sprite's sheet: slot 0 when it loads and is drawable, else the largest drawable texture of the rule
    /// (flipbooks are the big ones; normal maps and ramps are left out).
    /// </summary>
    static (ParticleTextureRef? Ref, ParticleImage? Image) PickTexture(ParticleRule? rule, int frames, Func<ulong, ParticleImage?>? images)
    {
        if (rule == null || rule.Textures.Count == 0) return (null, null);
        if (images == null) return (rule.Textures[0], null);
        var loaded = rule.Textures.Where(t => t.Hash != 0).Select(t => (Ref: t, Image: images(t.Hash)))
            .Where(x => x.Image is { Drawable: true }).ToList();
        if (loaded.Count == 0) return (rule.Textures[0], null);
        var pick = loaded.FirstOrDefault(x => x.Ref.Slot == 0);
        if (pick.Image == null || (frames > 1 && loaded.Count > 1))
            pick = loaded.OrderByDescending(x => (long)x.Image!.Width * x.Image.Height).ThenBy(x => x.Ref.Slot).First();
        return (pick.Ref, pick.Image);
    }

    public override string Effect => Simulation.Effect.Name;
    public override bool Loop { get => Simulation.Loop; set => Simulation.Loop = value; }
    public override float Speed { get => Simulation.Speed; set => Simulation.Speed = value; }
    public override float Time => Simulation.Time;
    public override float LoopDuration => Simulation.LoopDuration;
    public override int LiveParticles => Simulation.Particles.Count;
    public override bool Finished => Simulation.Finished;
    public override IReadOnlyList<string> EmitterSummary => _summary;

    public override string? BlendOverride
    {
        get => Simulation.BlendOverride?.ToString().ToLowerInvariant();
        set => Simulation.BlendOverride = value?.ToLowerInvariant() switch
        {
            "alpha" => ParticleBlend.Alpha,
            "additive" => ParticleBlend.Additive,
            _ => null,
        };
    }

    public override void Restart() => Simulation.Restart();
    public override void Advance(float seconds) => Simulation.Advance(seconds);
    public override void Seek(float seconds) => Simulation.Seek(seconds);

    ParticleImage? Image(int emitter) => emitter >= 0 && emitter < _emitterImages.Length ? _emitterImages[emitter] : null;

    static ParticleCamera Camera(ParticleViewOptions v) => new()
    {
        Target = v.Target, Yaw = v.Yaw, Pitch = v.Pitch, Distance = v.Distance, Grid = v.Grid, Transparent = v.Transparent, Background = v.Background,
    };

    public override void Frame(ParticleViewOptions view)
    {
        var (min, max) = ParticleSimulation.Extent(_dict, Simulation.Effect.Name);
        var cam = Camera(view);
        cam.Frame(min, max);
        view.Target = cam.Target;
        view.Distance = cam.Distance;
    }

    public override void Render(ParticleViewOptions view, int width, int height, int[] pixels) =>
        ParticleRenderer.RenderBgra(Simulation.Sprites(), Image, Camera(view), width, height, pixels);

    public override string ExportFrames(ParticleViewOptions view, string folder, int width, int height, float fps, int frames, bool sequence, bool sheet)
    {
        var written = ParticleExport.ExportFrames(Simulation, Image, Camera(view), folder, Simulation.Effect.Name, width, height, fps, frames, sequence, sheet);
        return $"{written.Count} file(s) in {folder}" + Environment.NewLine + string.Join(Environment.NewLine, written.Select(Path.GetFileName).Take(6)) +
            (written.Count > 6 ? Environment.NewLine + "..." : "");
    }
}
