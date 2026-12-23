#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Vanta.Games.GTA6.Export;

namespace Vanta.Games.GTA6.Integration.Particles;

/// <summary>
/// Definition export (JSON / XML) of a whole dictionary or of one effect with the emitter and particle rules it fires,
/// and frame export (PNG sequence and a flipbook sheet) of a playing effect.
/// </summary>
public static class ParticleExport
{
    /// <summary>JSON tree of the dictionary, or of <paramref name="effect"/> and only the rules it uses.</summary>
    public static JsonObject ToJson(ParticleDictionary d, string? effect = null)
    {
        IEnumerable<ParticleEffectRule> effects = d.Effects;
        IEnumerable<ParticleEmitterRule> emitters = d.Emitters;
        IEnumerable<ParticleRule> particles = d.Particles;
        if (effect != null)
        {
            var e = d.Effect(effect) ?? throw new ArgumentException($"No effect named {effect} in {d.Name}.");
            effects = new[] { e };
            var em = e.Events.Select(x => x.EmitterRule).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var pr = e.Events.Select(x => x.ParticleRule).ToHashSet(StringComparer.OrdinalIgnoreCase);
            emitters = d.Emitters.Where(x => em.Contains(x.Name));
            particles = d.Particles.Where(x => pr.Contains(x.Name));
        }
        var root = new JsonObject
        {
            ["dictionary"] = d.Name,
            ["effects"] = new JsonArray(effects.Select(Effect).ToArray<JsonNode?>()),
            ["emitters"] = new JsonArray(emitters.Select(Emitter).ToArray<JsonNode?>()),
            ["particles"] = new JsonArray(particles.Select(Particle).ToArray<JsonNode?>()),
        };
        if (effect == null)
        {
            root["models"] = new JsonArray(d.ModelHashes.Select(h => (JsonNode?)Hex(h)).ToArray());
            root["samplerModels"] = new JsonArray(d.SamplerModelHashes.Select(h => (JsonNode?)Hex(h)).ToArray());
        }
        if (d.Issues.Count > 0) root["issues"] = new JsonArray(d.Issues.Select(i => (JsonNode?)i).ToArray());
        return root;
    }

    public static string ToJsonText(ParticleDictionary d, string? effect = null) =>
        ToJson(d, effect).ToJsonString(new JsonSerializerOptions { WriteIndented = true });

    /// <summary>The same tree as XML: objects become elements, arrays repeat an element named after the singular.</summary>
    public static string ToXmlText(ParticleDictionary d, string? effect = null)
    {
        var doc = new XDocument(new XDeclaration("1.0", "utf-8", null), ToXml("ParticleDictionary", ToJson(d, effect)));
        using var sw = new Utf8Writer();
        doc.Save(sw);
        return sw.ToString();
    }

    sealed class Utf8Writer : StringWriter
    {
        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;
    }

    static XElement ToXml(string name, JsonNode? node)
    {
        var el = new XElement(name);
        switch (node)
        {
            case JsonObject o:
                foreach (var (k, v) in o)
                {
                    if (v is JsonArray a)
                    {
                        var list = new XElement(k);
                        string item = Singular(k);
                        foreach (var x in a) list.Add(ToXml(item, x));
                        el.Add(list);
                    }
                    else if (v is JsonObject) el.Add(ToXml(k, v));
                    else el.Add(new XAttribute(k, v?.ToString() ?? ""));
                }
                break;
            case JsonArray arr:
                foreach (var x in arr) el.Add(ToXml("Item", x));
                break;
            case null: break;
            default: el.Value = node.ToString(); break;
        }
        return el;
    }

    static string Singular(string plural) => plural switch
    {
        "effects" => "effect", "emitters" => "emitter", "particles" => "particle", "events" => "event",
        "properties" => "property", "keys" => "key", "domains" => "domain", "behaviours" => "behaviour",
        "textures" => "texture", "models" => "model", "samplerModels" => "model", "evolutions" => "evolution",
        "spawnedEffects" => "effect", "issues" => "issue", "value" => "v",
        _ => "item",
    };

    static JsonNode Hex(uint h) => JsonValue.Create($"0x{h:X8}")!;
    static JsonNode Hex(ulong h) => JsonValue.Create($"0x{h:X16}")!;

    static JsonNode? Num(float v) => float.IsFinite(v)
        ? JsonValue.Create(Math.Round((double)v, 5))
        : JsonValue.Create(v.ToString(CultureInfo.InvariantCulture));

    static JsonObject Effect(ParticleEffectRule e) => new()
    {
        ["name"] = e.Name, ["numLoops"] = e.NumLoops,
        ["durationMin"] = Num(e.DurationMin), ["durationMax"] = Num(e.DurationMax),
        ["playbackRateMin"] = Num(e.PlaybackRateMin), ["playbackRateMax"] = Num(e.PlaybackRateMax),
        ["events"] = new JsonArray(e.Events.Select(x => (JsonNode?)new JsonObject
        {
            ["emitter"] = x.EmitterRule, ["particle"] = x.ParticleRule,
            ["startRatio"] = Num(x.StartRatio), ["endRatio"] = Num(x.EndRatio),
            ["playbackMin"] = Num(x.PlaybackMin), ["playbackMax"] = Num(x.PlaybackMax),
            ["zoomMin"] = Num(x.ZoomMin), ["zoomMax"] = Num(x.ZoomMax),
            ["tintMin"] = Hex(x.TintMin), ["tintMax"] = Hex(x.TintMax),
        }).ToArray()),
        ["evolutions"] = new JsonArray(e.Evolutions.Select(x => (JsonNode?)x).ToArray()),
        ["properties"] = Props(e.Properties),
    };

    static JsonObject Emitter(ParticleEmitterRule e) => new()
    {
        ["name"] = e.Name,
        ["domains"] = new JsonArray(e.Domains.Select(d =>
        {
            var o = new JsonObject { ["kind"] = d.Kind, ["shape"] = d.ShapeName };
            if (d.SamplerModel != null) o["samplerModel"] = d.SamplerModel;
            o["properties"] = Props(d.Properties);
            return (JsonNode?)o;
        }).ToArray()),
        ["properties"] = Props(e.Properties),
    };

    static JsonObject Particle(ParticleRule p)
    {
        var o = new JsonObject
        {
            ["name"] = p.Name, ["draw"] = p.DrawType,
            ["behaviours"] = new JsonArray(p.Behaviours.Select(b =>
            {
                var bo = new JsonObject { ["type"] = b.Type };
                if (b.Modifier != null) bo["modifier"] = b.Modifier;
                if (b.Frames is int f) bo["frames"] = f;
                bo["properties"] = Props(b.Properties);
                return (JsonNode?)bo;
            }).ToArray()),
            ["textures"] = new JsonArray(p.Textures.Select(t => (JsonNode?)new JsonObject { ["slot"] = t.Slot, ["hash"] = Hex(t.Hash) }).ToArray()),
            ["models"] = new JsonArray(p.Models.Select(m => (JsonNode?)new JsonObject { ["name"] = m.Name, ["hash"] = Hex(m.Hash) }).ToArray()),
            ["spawnedEffects"] = new JsonArray(p.SpawnedEffects.Select(s => (JsonNode?)s).ToArray()),
        };
        return o;
    }

    /// <summary>Only properties with keys (the others keep the game's defaults).</summary>
    static JsonArray Props(IEnumerable<ParticleProperty> props) => new(props.Where(p => p.HasKeys).Select(p => (JsonNode?)new JsonObject
    {
        ["name"] = p.Name, ["hash"] = Hex(p.Hash),
        ["keys"] = new JsonArray(p.Keys.Select(k => (JsonNode?)new JsonObject
        {
            ["time"] = Num(k.Time), ["x"] = Num(k.Value.X), ["y"] = Num(k.Value.Y), ["z"] = Num(k.Value.Z), ["w"] = Num(k.Value.W),
        }).ToArray()),
    }).ToArray());

    /// <summary>
    /// Render <paramref name="frames"/> frames of an effect at <paramref name="fps"/> from its start: one PNG per frame
    /// (&lt;name&gt;_0000.png ...) and, when <paramref name="sheet"/> is set, one flipbook sheet (&lt;name&gt;_flipbook.png,
    /// frames left to right then top to bottom, cell size <paramref name="cell"/>). Returns the written paths.
    /// </summary>
    public static List<string> ExportFrames(ParticleSimulation sim, Func<int, ParticleImage?> images, ParticleCamera cam, string folder,
        string name, int width, int height, float fps, int frames, bool sequence = true, bool sheet = true, int cell = 256)
    {
        if (frames < 1 || frames > 2048) throw new ArgumentOutOfRangeException(nameof(frames));
        if (fps <= 0 || !float.IsFinite(fps)) throw new ArgumentOutOfRangeException(nameof(fps));
        Directory.CreateDirectory(folder);
        string safe = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var written = new List<string>();
        float speed = sim.Speed;
        bool loop = sim.Loop;
        sim.Restart();
        sim.Speed = 1;
        int cols = (int)Math.Ceiling(Math.Sqrt(frames)), rows = (frames + cols - 1) / cols;
        byte[]? atlas = sheet ? new byte[cols * cell * rows * cell * 4] : null;
        try
        {
            for (int i = 0; i < frames; i++)
            {
                if (i > 0) sim.Advance(1f / fps);
                var sprites = sim.Sprites();
                if (sequence)
                {
                    var rgba = ParticleRenderer.RenderRgba(sprites, images, cam, width, height);
                    string path = Path.Combine(folder, $"{safe}_{i:D4}.png");
                    File.WriteAllBytes(path, Gta6Png.Encode(rgba, width, height));
                    written.Add(path);
                }
                if (atlas != null)
                {
                    var small = ParticleRenderer.RenderRgba(sprites, images, cam, cell, cell);
                    int ox = i % cols * cell, oy = i / cols * cell, stride = cols * cell * 4;
                    for (int y = 0; y < cell; y++)
                        Buffer.BlockCopy(small, y * cell * 4, atlas, (oy + y) * stride + ox * 4, cell * 4);
                }
            }
            if (atlas != null)
            {
                string path = Path.Combine(folder, $"{safe}_flipbook.png");
                File.WriteAllBytes(path, Gta6Png.Encode(atlas, cols * cell, rows * cell));
                written.Add(path);
                File.WriteAllText(Path.Combine(folder, $"{safe}_flipbook.json"), new JsonObject
                {
                    ["effect"] = name, ["frames"] = frames, ["fps"] = fps, ["columns"] = cols, ["rows"] = rows, ["cell"] = cell,
                }.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            }
        }
        finally
        {
            sim.Speed = speed;
            sim.Loop = loop;
            sim.Restart();
        }
        return written;
    }
}
