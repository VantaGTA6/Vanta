#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace Vanta.Games.GTA6.Integration.Particles;

/// <summary>One key of a keyframed property: normalised time (0..1 over the life it is keyed on) and a vec4 value.</summary>
public readonly record struct ParticleKey(float Time, Vector4 Value);

/// <summary>
/// A keyframed property (0x40 bytes): +0x08 array {keys*, u16 count, u16 capacity}, +0x28 the joaat of
/// "&lt;class&gt;:m_&lt;member&gt;KFP" (lower-cased), stored twice. A key is 0x20 bytes: time, 1/(next-time),
/// padding, then the vec4 value at +0x10. Min/max pairs are kept as x/y of one value or as two properties.
/// No keys means the game's default.
/// </summary>
public sealed class ParticleProperty
{
    public uint Hash { get; init; }
    public IReadOnlyList<ParticleKey> Keys { get; init; } = Array.Empty<ParticleKey>();
    public string Name => ParticlePropertyNames.Name(Hash);
    public bool HasKeys => Keys.Count > 0;

    /// <summary>Linear interpolation between the keys at <paramref name="t"/> (clamped to the first/last key).</summary>
    public Vector4 Evaluate(float t, Vector4 fallback = default)
    {
        var k = Keys;
        if (k.Count == 0) return fallback;
        if (k.Count == 1 || t <= k[0].Time) return k[0].Value;
        for (int i = 1; i < k.Count; i++)
        {
            if (t > k[i].Time) continue;
            float span = k[i].Time - k[i - 1].Time;
            float f = span > 1e-6f ? (t - k[i - 1].Time) / span : 1f;
            return Vector4.Lerp(k[i - 1].Value, k[i].Value, f);
        }
        return k[^1].Value;
    }
}

/// <summary>An emitter an effect fires: which emitter rule spawns which particle rule, and when.</summary>
public sealed class ParticleEvent
{
    public string EmitterRule { get; init; } = "";
    public string ParticleRule { get; init; } = "";
    /// <summary>Part of the effect's duration (0..1) in which the emitter spawns (+0x10 / +0x14).</summary>
    public float StartRatio { get; init; }
    public float EndRatio { get; init; } = 1;
    /// <summary>Per-emitter playback-rate and zoom ranges (+0x68..+0x74).</summary>
    public float PlaybackMin { get; init; } = 1;
    public float PlaybackMax { get; init; } = 1;
    public float ZoomMin { get; init; } = 1;
    public float ZoomMax { get; init; } = 1;
    /// <summary>Colour tint range as stored (+0x78 / +0x7C).</summary>
    public uint TintMin { get; init; } = 0xFFFFFFFF;
    public uint TintMax { get; init; } = 0xFFFFFFFF;
}

/// <summary>An effect: what scripts and the world play by name.</summary>
public sealed class ParticleEffectRule
{
    public string Name { get; init; } = "";
    /// <summary>-1 = loops until stopped, 0 = plays once, n = n extra loops (+0x50).</summary>
    public int NumLoops { get; init; }
    /// <summary>Duration of one loop in seconds (+0x78 / +0x7C).</summary>
    public float DurationMin { get; init; } = 1;
    public float DurationMax { get; init; } = 1;
    public float PlaybackRateMin { get; init; } = 1;
    public float PlaybackRateMax { get; init; } = 1;
    public IReadOnlyList<ParticleEvent> Events { get; init; } = Array.Empty<ParticleEvent>();
    public IReadOnlyList<string> Evolutions { get; init; } = Array.Empty<string>();
    /// <summary>Colour tint min/max, zoom scalar, data sphere, data capsule.</summary>
    public IReadOnlyList<ParticleProperty> Properties { get; init; } = Array.Empty<ParticleProperty>();
}

public enum ParticleDomainShape { Box = 0, Sphere = 1, Cylinder = 2, Attractor = 3, ModelSampler = 4 }

/// <summary>Region an emitter spawns in (creation), aims at (target: the initial velocity) or pulls to (attractor).</summary>
public sealed class ParticleDomain
{
    public string Kind { get; init; } = "creation";
    public int ShapeId { get; init; }
    public ParticleDomainShape Shape => (ParticleDomainShape)Math.Clamp(ShapeId, 0, 4);
    public string ShapeName => ShapeId is >= 0 and <= 4 ? ((ParticleDomainShape)ShapeId).ToString() : $"shape {ShapeId}";
    public string? SamplerModel { get; init; }
    /// <summary>Position, rotation (degrees), outer size, inner size, then two more.</summary>
    public IReadOnlyList<ParticleProperty> Properties { get; init; } = Array.Empty<ParticleProperty>();
    public ParticleProperty? Position => Properties.Count > 0 ? Properties[0] : null;
    public ParticleProperty? Rotation => Properties.Count > 1 ? Properties[1] : null;
    public ParticleProperty? SizeOuter => Properties.Count > 2 ? Properties[2] : null;
    public ParticleProperty? SizeInner => Properties.Count > 3 ? Properties[3] : null;
}

/// <summary>An emitter rule: how many particles, where, how fast and for how long they live.</summary>
public sealed class ParticleEmitterRule
{
    public string Name { get; init; } = "";
    public IReadOnlyList<ParticleDomain> Domains { get; init; } = Array.Empty<ParticleDomain>();
    /// <summary>spawnRateOverTime, spawnRateOverDist, particleLife, playbackRateScalar, speedScalar, sizeScalar, accnScalar,
    /// dampeningScalar, matrixWeightScalar, inheritVelocity.</summary>
    public IReadOnlyList<ParticleProperty> Properties { get; init; } = Array.Empty<ParticleProperty>();
    public ParticleDomain? Creation => Domains.FirstOrDefault(d => d.Kind == "creation");
    public ParticleDomain? Target => Domains.FirstOrDefault(d => d.Kind == "target");
    public ParticleDomain? Attractor => Domains.FirstOrDefault(d => d.Kind == "attractor");
    public ParticleProperty? Prop(int i) => i < Properties.Count ? Properties[i] : null;
}

/// <summary>An update (ptxu_) or draw (ptxd_) behaviour of a particle rule.</summary>
public sealed class ParticleBehaviour
{
    public string Type { get; init; } = "";
    public string? Modifier { get; init; }
    public IReadOnlyList<ParticleProperty> Properties { get; init; } = Array.Empty<ParticleProperty>();
    /// <summary>Flipbook: last frame id + 1 (ptxu_AnimateTexture only, u32 after its property).</summary>
    public int? Frames { get; init; }
    public ParticleProperty? Prop(string member) =>
        Properties.FirstOrDefault(p => p.HasKeys && p.Name.EndsWith(":m_" + member + "KFP", StringComparison.OrdinalIgnoreCase))
        ?? Properties.FirstOrDefault(p => p.Name.EndsWith(":m_" + member + "KFP", StringComparison.OrdinalIgnoreCase));
}

/// <summary>A texture slot of a particle rule: 64-bit texture-database hash (the vfx store holds them).</summary>
public readonly record struct ParticleTextureRef(int Slot, ulong Hash);

/// <summary>A model a particle rule draws (ptxd_Model): its name and joaat.</summary>
public readonly record struct ParticleModelRef(string Name, uint Hash);

/// <summary>A particle rule: how a single particle behaves and draws.</summary>
public sealed class ParticleRule
{
    public string Name { get; init; } = "";
    public IReadOnlyList<ParticleBehaviour> Behaviours { get; init; } = Array.Empty<ParticleBehaviour>();
    public IReadOnlyList<ParticleTextureRef> Textures { get; init; } = Array.Empty<ParticleTextureRef>();
    public IReadOnlyList<ParticleModelRef> Models { get; init; } = Array.Empty<ParticleModelRef>();
    /// <summary>Effects spawned by this particle (on birth, on death, on collision), empty names dropped.</summary>
    public IReadOnlyList<string> SpawnedEffects { get; init; } = Array.Empty<string>();
    public ParticleBehaviour? Behaviour(string type) => Behaviours.FirstOrDefault(b => b.Type == type);
    public int? FlipbookFrames => Behaviour("ptxu_AnimateTexture")?.Frames;
    public string DrawType => Behaviours.FirstOrDefault(b => b.Type.StartsWith("ptxd_", StringComparison.Ordinal))?.Type ?? "ptxd_Sprite";
}

/// <summary>
/// A GTA VI particle effect dictionary (ptxFxList). Root: +0x10 name, +0x28 / +0x30 / +0x38 dictionaries of effect,
/// emitter and particle rules, +0x40 / +0x58 hash maps of the models the particle rules draw and the models sampler
/// domains spawn on. A rule dictionary keeps an array of name hashes at +0x20 (u16 count at +0x28) and the rule
/// pointers at +0x30 (u16 count at +0x38). Effect and emitter rules keep their name at +0x20, particle rules at +0x178.
/// The textures are not embedded: particle rules name them by 64-bit texture-database hash (data/ttdb/vfx).
/// </summary>
public sealed class ParticleDictionary
{
    public string Name { get; init; } = "";
    public IReadOnlyList<ParticleEffectRule> Effects { get; init; } = Array.Empty<ParticleEffectRule>();
    public IReadOnlyList<ParticleEmitterRule> Emitters { get; init; } = Array.Empty<ParticleEmitterRule>();
    public IReadOnlyList<ParticleRule> Particles { get; init; } = Array.Empty<ParticleRule>();
    public IReadOnlyList<uint> ModelHashes { get; init; } = Array.Empty<uint>();
    public IReadOnlyList<uint> SamplerModelHashes { get; init; } = Array.Empty<uint>();
    public IReadOnlyList<string> Issues { get; init; } = Array.Empty<string>();

    public IEnumerable<ulong> TextureHashes => Particles.SelectMany(p => p.Textures).Select(t => t.Hash).Distinct();

    public ParticleEffectRule? Effect(string name) => Effects.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
    public ParticleEmitterRule? Emitter(string name) => Emitters.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
    public ParticleRule? Particle(string name) => Particles.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));

    // Sizes checked over every dictionary of data.rpf.
    const int PropSize = 0x40, KeySize = 0x20, TextureSlots = 13, ModelRefSize = 0x20, EvolutionSize = 0x18;

    /// <summary>Cheap test on a system page: a name and three rule dictionaries whose hash and pointer counts agree.</summary>
    public static bool LooksLike(byte[] sys)
    {
        if (sys == null || sys.Length < 0x70) return false;
        var r = new Sys(sys);
        if (r.Ptr(0x10) is not long name || r.String(name) is not { Length: >= 2 }) return false;
        int found = 0;
        foreach (int at in new[] { 0x28, 0x30, 0x38 })
        {
            if (r.Ptr(at) is not long d) continue;
            if (d + 0x40 > sys.Length) return false;
            int hashes = r.U16(d + 0x28), rules = r.U16(d + 0x38);
            if (hashes != rules || rules > 4096) return false;
            if (rules > 0 && r.Ptr(d + 0x30) is null) return false;
            found++;
        }
        return found > 0;
    }

    /// <summary>Decode a dictionary from its system page (pointers 0x5xxxxxxx). Broken rules go to <see cref="Issues"/>.</summary>
    public static ParticleDictionary Load(byte[] sys)
    {
        if (sys == null || sys.Length < 0x70) throw new InvalidDataException("Too small for a particle dictionary.");
        var r = new Sys(sys);
        var issues = new List<string>();
        string name = r.Ptr(0x10) is long n ? r.String(n) ?? "" : "";
        var effects = ReadRules(r, 0x28, "effect", issues, ReadEffect);
        var emitters = ReadRules(r, 0x30, "emitter", issues, ReadEmitter);
        var particles = ReadRules(r, 0x38, "particle", issues, ReadParticle);
        return new ParticleDictionary
        {
            Name = name, Effects = effects, Emitters = emitters, Particles = particles,
            ModelHashes = ReadHashMap(r, 0x40, "models", issues), SamplerModelHashes = ReadHashMap(r, 0x58, "sampler models", issues),
            Issues = issues,
        };
    }

    static List<T> ReadRules<T>(Sys r, int rootField, string kind, List<string> issues, Func<Sys, long, T> read)
    {
        var list = new List<T>();
        if (r.Ptr(rootField) is not long d) return list;
        int count = r.U16(d + 0x38);
        if (count != r.U16(d + 0x28)) { issues.Add($"{kind} rules: hash and rule counts differ"); return list; }
        if (count == 0) return list;
        if (r.Ptr(d + 0x30) is not long items) { issues.Add($"{kind} rules: no rule array"); return list; }
        for (int i = 0; i < Math.Min(count, 4096); i++)
        {
            try
            {
                if (r.Ptr(items + 8L * i) is not long rule) throw new InvalidDataException("null rule pointer");
                list.Add(read(r, rule));
            }
            catch (Exception ex) when (ex is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException)
            {
                issues.Add($"{kind} rule {i + 1}: {ex.Message}");
            }
        }
        return list;
    }

    // Effect rule: +0x18 f32 version (4.2), +0x20 name, +0x38 array of event emitters, +0x48 evolution list,
    // +0x50 i32 loop count, +0x78/+0x7C duration min/max, +0x80/+0x84 playback rate min/max, +0xC0 five properties.
    // Event emitter: +0x10/+0x14 start/end ratio, +0x40/+0x48 emitter/particle rule names, +0x68.. playback/zoom
    // min/max, +0x78/+0x7C colour tint min/max.
    static ParticleEffectRule ReadEffect(Sys r, long o)
    {
        string name = r.RequiredString(o + 0x20);
        var events = new List<ParticleEvent>();
        foreach (long e in r.PointerArray(o + 0x38))
            events.Add(new ParticleEvent
            {
                EmitterRule = r.OptionalString(e + 0x40), ParticleRule = r.OptionalString(e + 0x48),
                StartRatio = r.F32(e + 0x10), EndRatio = r.F32(e + 0x14),
                PlaybackMin = r.F32(e + 0x68), PlaybackMax = r.F32(e + 0x6C), ZoomMin = r.F32(e + 0x70), ZoomMax = r.F32(e + 0x74),
                TintMin = r.U32(e + 0x78), TintMax = r.U32(e + 0x7C),
            });
        var evolutions = new List<string>();
        if (r.Ptr(o + 0x48) is long list)
        {
            var (items, count) = r.StructArray(list);
            for (int i = 0; i < count; i++) evolutions.Add(r.OptionalString(items + i * EvolutionSize));
        }
        return new ParticleEffectRule
        {
            Name = name, NumLoops = r.I32(o + 0x50), DurationMin = r.F32(o + 0x78), DurationMax = r.F32(o + 0x7C),
            PlaybackRateMin = r.F32(o + 0x80), PlaybackRateMax = r.F32(o + 0x84),
            Events = events, Evolutions = evolutions, Properties = ReadProps(r, o + 0xC0, 5),
        };
    }

    static readonly string[] DomainKinds = { "creation", "target", "attractor" };

    // Emitter rule: +0x20 name, +0x30 / +0x38 / +0x40 creation, target and attractor domains, +0x48 ten properties.
    // Domain: +0x08 six properties, +0x188 kind, +0x18C shape, a model sampler (shape 4) names its model at +0x1B0.
    static ParticleEmitterRule ReadEmitter(Sys r, long o)
    {
        string name = r.RequiredString(o + 0x20);
        var domains = new List<ParticleDomain>();
        foreach (int field in new[] { 0x30, 0x38, 0x40 })
        {
            if (r.Ptr(o + field) is not long d) continue;
            uint kind = r.U32(d + 0x188);
            int shape = (int)r.U32(d + 0x18C);
            string? model = shape == 4 ? r.OptionalString(d + 0x1B0) : null;
            domains.Add(new ParticleDomain
            {
                Kind = kind < DomainKinds.Length ? DomainKinds[kind] : $"kind {kind}", ShapeId = shape,
                SamplerModel = string.IsNullOrEmpty(model) ? null : model, Properties = ReadProps(r, d + 8, 6),
            });
        }
        return new ParticleEmitterRule { Name = name, Domains = domains, Properties = ReadProps(r, o + 0x48, 10) };
    }

    /// <summary>Behaviour types by the bit the particle rule's mask (+0x180) uses: name, property offsets, names a modifier at +0x08.</summary>
    internal static readonly (string Type, int[] Props, bool Modifier)[] BehaviourTypes =
    {
        ("ptxu_CameraEvolution", new[] { 0x08 }, false),
        ("ptxu_Age", Array.Empty<int>(), false),
        ("ptxu_Acceleration", new[] { 0x08, 0x48 }, false),
        ("ptxu_Attractor", new[] { 0x08 }, false),
        ("ptxu_Velocity", new[] { 0x08 }, false),
        ("ptxu_Rotation", new[] { 0x08, 0x48, 0x88, 0xC8 }, false),
        ("ptxu_Noise", new[] { 0x08, 0x48, 0x88, 0xC8 }, false),
        ("ptxu_Size", new[] { 0x08, 0x48, 0x88, 0xC8 }, false),
        ("ptxu_Dampening", new[] { 0x08, 0x48 }, false),
        ("ptxu_MatrixWeight", new[] { 0x08 }, false),
        ("ptxu_River", Array.Empty<int>(), false),
        ("ptxu_Wind", new[] { 0x08 }, false),
        ("ptxu_ZCull", new[] { 0x08, 0x48 }, false),
        ("ptxu_ModifierCull", Array.Empty<int>(), true),
        ("ptxu_ModifierForce", Array.Empty<int>(), true),
        ("ptxu_ModifierRestrict", Array.Empty<int>(), true),
        ("ptxu_Collision", new[] { 0x28, 0x68 }, false),
        ("ptxu_AnimateTexture", new[] { 0x08 }, false),
        ("ptxu_UvDistortion", new[] { 0x08, 0x48 }, false),
        ("ptxu_Colour", Run(6), false),
        ("ptxu_ModifierTint", Array.Empty<int>(), true),
        ("ptxu_Decal", new[] { 0x08 }, false),
        ("ptxu_Liquid", Array.Empty<int>(), false),
        ("ptxu_Light", Run(9), false),
        ("ptxu_FogVolume", Run(7), false),
        ("ptxu_CloudVolume", Run(11), false),
        ("ptxu_GameObject", Array.Empty<int>(), false),
        ("ptxd_Sprite", Array.Empty<int>(), false),
        ("ptxd_Trail", new[] { 0x08 }, false),
        ("ptxd_Model", Array.Empty<int>(), false),
    };

    static int[] Run(int n) => Enumerable.Range(0, n).Select(i => 0x08 + i * PropSize).ToArray();

    // Particle rule: +0x70 / +0xE0 / +0x150 effects spawned, +0x178 name, +0x180 behaviour-type mask, +0x188 behaviours
    // (one per mask bit, in bit order), +0x2F0 thirteen 64-bit texture hashes, +0x3B0 array of model references
    // {char* "model/model"; u64; u32 joaat}.
    static ParticleRule ReadParticle(Sys r, long o)
    {
        string name = r.RequiredString(o + 0x178);
        uint mask = r.U32(o + 0x180);
        var items = r.PointerArray(o + 0x188);
        var types = Enumerable.Range(0, 32).Where(t => (mask >> t & 1) != 0).ToArray();
        if (types.Length != items.Count) throw new InvalidDataException($"{name}: behaviour list does not match its mask");
        var behaviours = new List<ParticleBehaviour>();
        for (int i = 0; i < items.Count; i++)
        {
            if (types[i] >= BehaviourTypes.Length) throw new InvalidDataException($"{name}: unknown behaviour type {types[i]}");
            var (type, props, modifier) = BehaviourTypes[types[i]];
            long b = items[i];
            int? frames = null;
            if (type == "ptxu_AnimateTexture")
            {
                uint last = r.U32(b + 0x4C);
                if (last < 4096) frames = (int)last + 1;
            }
            behaviours.Add(new ParticleBehaviour
            {
                Type = type, Modifier = modifier ? NullIfEmpty(r.OptionalString(b + 8)) : null,
                Properties = ReadBehaviourProps(r, name, type, b, props), Frames = frames,
            });
        }
        var textures = new List<ParticleTextureRef>();
        for (int i = 0; i < TextureSlots; i++)
        {
            ulong h = r.U64(o + 0x2F0 + 8 * i);
            if (h != 0) textures.Add(new ParticleTextureRef(i, h));
        }
        var models = new List<ParticleModelRef>();
        var (refs, count) = r.StructArray(o + 0x3B0);
        for (int i = 0; i < count; i++)
        {
            long m = refs + i * ModelRefSize;
            string model = r.OptionalString(m);
            models.Add(new ParticleModelRef(model[(model.LastIndexOf('/') + 1)..], r.U32(m + 0x10)));
        }
        var spawned = new[] { 0x70, 0xE0, 0x150 }.Select(f => r.OptionalString(o + f)).Where(s => s.Length > 0).ToList();
        return new ParticleRule { Name = name, Behaviours = behaviours, Textures = textures, Models = models, SpawnedEffects = spawned };
    }

    // Some ptxu_Noise blocks hold plain values (e.g. 0.2, 0.2, 0.2, 1000) after their first keyframe property:
    // that variant keeps the properties that read and drops the rest. Any other unreadable property is an error.
    static List<ParticleProperty> ReadBehaviourProps(Sys r, string rule, string type, long b, int[] props)
    {
        var list = new List<ParticleProperty>(props.Length);
        foreach (int p in props)
        {
            try { list.Add(ReadProp(r, b + p)); }
            catch (InvalidDataException) when (type == "ptxu_Noise" && list.Count > 0) { break; }
            catch (InvalidDataException ex) { throw new InvalidDataException($"{rule}: {type} property +0x{p:X}: {ex.Message}"); }
        }
        return list;
    }

    static string? NullIfEmpty(string s) => s.Length == 0 ? null : s;

    static List<ParticleProperty> ReadProps(Sys r, long at, int count) =>
        Enumerable.Range(0, count).Select(i => ReadProp(r, at + i * PropSize)).ToList();

    static ParticleProperty ReadProp(Sys r, long at)
    {
        var (items, count) = r.StructArray(at + 8);
        var keys = new ParticleKey[Math.Min(count, 256)];
        for (int i = 0; i < keys.Length; i++)
        {
            long k = items + i * KeySize;
            keys[i] = new ParticleKey(r.F32(k), new Vector4(r.F32(k + 0x10), r.F32(k + 0x14), r.F32(k + 0x18), r.F32(k + 0x1C)));
        }
        return new ParticleProperty { Hash = r.U32(at + 0x28), Keys = keys };
    }

    /// <summary>Hash map {Entry** slots; u32 slot count; u32; u32 used}; an entry is {u32 key; ...; +0x10 next}.</summary>
    static List<uint> ReadHashMap(Sys r, int at, string what, List<string> issues)
    {
        var keys = new List<uint>();
        if (r.Ptr(at) is not long slots) return keys;
        uint slotCount = r.U32(at + 8), used = r.U32(at + 0x10);
        if (slotCount > 1 << 16 || used > 1 << 16) { issues.Add($"{what}: map of {slotCount} slots / {used} entries"); return keys; }
        for (int i = 0; i < slotCount; i++)
            for (long? e = r.Ptr(slots + 8L * i); e is long entry; e = r.Ptr(entry + 0x10))
            {
                if (keys.Count >= used) { issues.Add($"{what}: map holds more entries than it counts"); return keys; }
                keys.Add(r.U32(entry));
            }
        keys.Sort();
        return keys;
    }

    /// <summary>Bounds-checked view of a system page.</summary>
    internal readonly struct Sys
    {
        readonly byte[] _b;
        public Sys(byte[] b) => _b = b;
        public int Length => _b.Length;
        void Check(long o, int n)
        {
            if (o < 0 || o + n > _b.Length) throw new InvalidDataException($"read at 0x{o:X} outside the page");
        }
        public ushort U16(long o) { Check(o, 2); return BinaryPrimitives.ReadUInt16LittleEndian(_b.AsSpan((int)o)); }
        public uint U32(long o) { Check(o, 4); return BinaryPrimitives.ReadUInt32LittleEndian(_b.AsSpan((int)o)); }
        public int I32(long o) => (int)U32(o);
        public ulong U64(long o) { Check(o, 8); return BinaryPrimitives.ReadUInt64LittleEndian(_b.AsSpan((int)o)); }
        public float F32(long o) => BitConverter.Int32BitsToSingle(I32(o));
        /// <summary>System pointer at <paramref name="o"/> as a page offset, or null (zero, other page, out of range).</summary>
        public long? Ptr(long o)
        {
            ulong v = U64(o);
            if (v >> 28 != 5) return null;
            long off = (long)(v & 0x0FFF_FFFF);
            return off < _b.Length ? off : null;
        }
        public string? String(long at)
        {
            if (at < 0 || at >= _b.Length) return null;
            int end = Array.IndexOf(_b, (byte)0, (int)at, Math.Min(512, _b.Length - (int)at));
            if (end < 0) return null;
            return Encoding.ASCII.GetString(_b, (int)at, end - (int)at);
        }
        public string RequiredString(long field) =>
            Ptr(field) is long p && String(p) is { } s ? s : throw new InvalidDataException($"no name at 0x{field:X}");
        public string OptionalString(long field) => Ptr(field) is long p ? String(p) ?? "" : "";
        /// <summary>{T* items; u16 count; u16 capacity}.</summary>
        public (long Items, int Count) StructArray(long at)
        {
            // A null pointer is an empty array whatever the count fields hold (unused members keep stale values).
            if (U64(at) == 0) return (0, 0);
            int count = U16(at + 8);
            if (count > U16(at + 10)) throw new InvalidDataException($"array at 0x{at:X}: count exceeds capacity");
            if (count == 0) return (0, 0);
            return (Ptr(at) ?? throw new InvalidDataException($"array at 0x{at:X}: bad pointer"), count);
        }
        public List<long> PointerArray(long at)
        {
            var (items, count) = StructArray(at);
            var list = new List<long>(count);
            for (int i = 0; i < count; i++)
                list.Add(Ptr(items + 8L * i) ?? throw new InvalidDataException($"array at 0x{at:X}: null item {i}"));
            return list;
        }
    }
}
