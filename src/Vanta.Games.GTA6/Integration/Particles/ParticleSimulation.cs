#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Particles;

/// <summary>How a particle's sprite is blended.</summary>
public enum ParticleBlend { Alpha, Additive }

/// <summary>One live particle, in effect space (Z-up, metres).</summary>
public struct SimParticle
{
    public Vector3 Position, Velocity;
    public float Age, Life;
    /// <summary>Per-particle random picks between the min and max bounds of size, colour, acceleration ...</summary>
    public float SizeRand, ColourRand, AccelRand, DampRand, AngleRand, FrameOffset;
    public float Angle, AngleRate;
    public float Zoom;
    public int Emitter;
    public float LifeRatio => Life > 0 ? Math.Clamp(Age / Life, 0, 1) : 1;
}

/// <summary>What the renderer draws for one particle.</summary>
public readonly record struct ParticleSprite(Vector3 Position, float Width, float Height, float Angle, Vector4 Colour,
    int Emitter, int Frame, ParticleBlend Blend, bool IsModel);

/// <summary>
/// CPU playback of one effect: its emitters spawn particles from their creation domain with an initial velocity taken
/// from the target domain, and the particle rule's behaviours (acceleration, dampening, size, colour, rotation, flipbook,
/// collision with the ground) drive them over their life. Effect timing comes from the effect rule (duration, loop count,
/// playback rate) and each event's start/end ratio. It is an approximation of the game's update, meant for previewing:
/// curves and ranges are the game's, the integration and some semantics (velocity from the target domain, scalars in
/// percent) are inferred. Deterministic for a given seed.
/// </summary>
public sealed class ParticleSimulation
{
    public const int MaxParticles = 6000;
    const float Step = 1f / 60f;

    public sealed class EmitterInstance
    {
        public ParticleEvent Event = null!;
        public ParticleEmitterRule? Emitter;
        public ParticleRule? Particle;
        public float SpawnCarry;
        public float RateRand, LifeRand, SpeedRand, SizeScaleRand;
        public bool BurstDone;
        public float Playback = 1, Zoom = 1;
        public ParticleBlend Blend;
        public bool IsModel;
        public int Frames;
        public string Label => $"{Event.EmitterRule} → {Event.ParticleRule}";
    }

    readonly ParticleDictionary _dict;
    readonly int _seed;
    readonly List<SimParticle> _particles = new();
    float _loopTime, _carry;
    int _loopIndex;
    bool _spawning = true;

    public ParticleEffectRule Effect { get; }
    public IReadOnlyList<EmitterInstance> Emitters { get; }
    public IReadOnlyList<SimParticle> Particles => _particles;
    /// <summary>Seconds of one loop of the effect.</summary>
    public float LoopDuration { get; private set; }
    /// <summary>Seconds since the effect started (all loops).</summary>
    public float Time { get; private set; }
    /// <summary>Keep the effect going: loop forever, and restart one-shot effects once their particles are gone.</summary>
    public bool Loop { get; set; } = true;
    /// <summary>Playback speed multiplier (on top of the effect's own playback rate).</summary>
    public float Speed { get; set; } = 1;
    public float EffectPlaybackRate { get; private set; } = 1;
    /// <summary>The effect stopped spawning and every particle died.</summary>
    public bool Finished => !_spawning && _particles.Count == 0;
    /// <summary>Particles not spawned because <see cref="MaxParticles"/> was reached.</summary>
    public int Dropped { get; private set; }
    /// <summary>Blend override for every emitter (null = guessed per particle rule).</summary>
    public ParticleBlend? BlendOverride { get; set; }

    public ParticleSimulation(ParticleDictionary dict, string effect, int seed = 1)
    {
        _dict = dict;
        _seed = seed;
        Effect = dict.Effect(effect) ?? throw new ArgumentException($"No effect named {effect} in {dict.Name}.");
        Emitters = Effect.Events.Select(e =>
        {
            var particle = dict.Particle(e.ParticleRule);
            return new EmitterInstance
            {
                Event = e, Emitter = dict.Emitter(e.EmitterRule), Particle = particle,
                Blend = GuessBlend(particle), IsModel = particle?.DrawType == "ptxd_Model",
                Frames = Math.Max(1, particle?.FlipbookFrames ?? 1),
            };
        }).ToList();
        Restart();
    }

    /// <summary>Back to time 0 with the same seed (same particles as the first run).</summary>
    public void Restart()
    {
        _particles.Clear();
        Time = 0;
        _carry = 0;
        _loopIndex = 0;
        _spawning = true;
        Dropped = 0;
        ReseedRandom();
        StartLoop();
    }

    Random _r = new(1);
    void ReseedRandom() => _r = new Random(_seed);

    float Rand() => (float)_r.NextDouble();
    float Range(float a, float b, float t) => a + (b - a) * t;

    void StartLoop()
    {
        _loopTime = 0;
        LoopDuration = Math.Max(0.05f, Range(Effect.DurationMin, Effect.DurationMax, Rand()));
        if (!float.IsFinite(LoopDuration)) LoopDuration = 1;
        EffectPlaybackRate = Math.Clamp(Range(Effect.PlaybackRateMin, Effect.PlaybackRateMax, Rand()), 0.05f, 20f);
        if (!float.IsFinite(EffectPlaybackRate)) EffectPlaybackRate = 1;
        foreach (var e in Emitters)
        {
            e.SpawnCarry = 0;
            e.BurstDone = false;
            e.RateRand = Rand(); e.LifeRand = Rand(); e.SpeedRand = Rand(); e.SizeScaleRand = Rand();
            e.Playback = Math.Clamp(Range(e.Event.PlaybackMin, e.Event.PlaybackMax, Rand()), 0.05f, 20f);
            if (!float.IsFinite(e.Playback)) e.Playback = 1;
            e.Zoom = Range(e.Event.ZoomMin, e.Event.ZoomMax, Rand());
            if (!float.IsFinite(e.Zoom) || e.Zoom <= 0) e.Zoom = 1;
        }
    }

    /// <summary>Advance by <paramref name="seconds"/> of viewer time (scaled by <see cref="Speed"/> and the effect's playback rate).</summary>
    public void Advance(float seconds)
    {
        if (!float.IsFinite(seconds) || seconds <= 0) return;
        // Fixed steps with the remainder carried over: the same total time gives the same particles whatever the frame times.
        _carry += Math.Min(seconds * Math.Max(0, Speed) * EffectPlaybackRate, 30f);
        while (_carry >= Step - 1e-6f)
        {
            StepOnce(Step);
            _carry -= Step;
        }
    }

    /// <summary>Restart and run to <paramref name="time"/> seconds of effect time.</summary>
    public void Seek(float time)
    {
        float speed = Speed;
        Restart();
        Speed = 1;
        float rate = EffectPlaybackRate;
        Advance(Math.Max(0, time) / Math.Max(0.05f, rate));
        Speed = speed;
    }

    void StepOnce(float dt)
    {
        Time += dt;
        if (_spawning)
        {
            float before = _loopTime;
            _loopTime += dt;
            foreach (var (e, i) in Emitters.Select((e, i) => (e, i))) Spawn(e, i, before, _loopTime, dt);
            if (_loopTime >= LoopDuration)
            {
                _loopIndex++;
                bool more = Loop ? true : Effect.NumLoops < 0 ? false : _loopIndex <= Effect.NumLoops;
                if (more) StartLoop(); else _spawning = false;
            }
        }
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            if (!Update(ref p, dt)) { _particles.RemoveAt(i); continue; }
            _particles[i] = p;
        }
        if (Loop && !_spawning && _particles.Count == 0)
        {
            _loopIndex = 0;
            _spawning = true;
            StartLoop();
        }
    }

    void Spawn(EmitterInstance e, int index, float t0, float t1, float dt)
    {
        var em = e.Emitter;
        if (em == null || e.Particle == null) return;
        float start = Math.Clamp(e.Event.StartRatio, 0, 1) * LoopDuration, end = Math.Clamp(e.Event.EndRatio, 0, 1) * LoopDuration;
        if (end < start) (start, end) = (end, start);
        float ratio = Math.Clamp(t1 / LoopDuration, 0, 1);
        var rateKey = em.Prop(0)?.Evaluate(ratio, new Vector4(1, 1, 0, 0)) ?? new Vector4(1, 1, 0, 0);
        float rate = Math.Max(0, Range(rateKey.X, rateKey.Y, e.RateRand));
        int count;
        // A window shorter than two frames is a one-shot burst: the rate value is the particle count.
        if (end - start <= 2 * Step)
        {
            if (e.BurstDone || t1 < start) return;
            e.BurstDone = true;
            count = Math.Max(1, (int)MathF.Round(rate));
        }
        else
        {
            float a = Math.Max(t0, start), b = Math.Min(t1, end);
            if (b <= a) return;
            e.SpawnCarry += rate * (b - a) * e.Playback;
            count = (int)e.SpawnCarry;
            e.SpawnCarry -= count;
        }
        for (int k = 0; k < count; k++)
        {
            if (_particles.Count >= MaxParticles) { Dropped += count - k; return; }
            _particles.Add(NewParticle(e, index, ratio));
        }
    }

    SimParticle NewParticle(EmitterInstance e, int index, float ratio)
    {
        var em = e.Emitter!;
        var life = em.Prop(2)?.Evaluate(ratio, new Vector4(1, 1, 0, 0)) ?? new Vector4(1, 1, 0, 0);
        float lifeSec = Math.Max(0.02f, Range(life.X, life.Y, Rand()));
        var pos = em.Creation is { } c ? Sample(c, ratio) : Vector3.Zero;
        var vel = em.Target is { } t ? Sample(t, ratio) : Vector3.Zero;
        var speed = em.Prop(4)?.Evaluate(ratio, new Vector4(1, 1, 0, 0)) ?? new Vector4(1, 1, 0, 0);
        vel *= Range(speed.X, speed.Y, e.SpeedRand);
        var rot = e.Particle!.Behaviour("ptxu_Rotation");
        float angle = 0, angleRate = 0;
        if (rot != null)
        {
            float ar = Rand();
            var init0 = rot.Prop("initialAngleMin")?.Evaluate(ratio) ?? default;
            var init1 = rot.Prop("initialAngleMax")?.Evaluate(ratio) ?? init0;
            angle = Range(init0.X, init1.X, ar) * MathF.PI / 180f;
            if (init0 == default && init1 == default) angle = Rand() * MathF.Tau;
            var rate0 = rot.Prop("angleMin")?.Evaluate(0) ?? default;
            var rate1 = rot.Prop("angleMax")?.Evaluate(0) ?? rate0;
            angleRate = Range(rate0.X, rate1.X, Rand()) * MathF.PI / 180f;
        }
        var zoomKey = Effect.Properties.Count > 2 ? Effect.Properties[2].Evaluate(ratio, new Vector4(100)) : new Vector4(100);
        float zoom = Math.Max(0.01f, Range(zoomKey.X, zoomKey.Y, Rand()) / 100f) * e.Zoom;
        var sizeScale = em.Prop(5)?.Evaluate(ratio, new Vector4(100)) ?? new Vector4(100);
        zoom *= Math.Max(0.01f, Range(sizeScale.X, sizeScale.Y, e.SizeScaleRand) / 100f);
        if (!float.IsFinite(zoom)) zoom = 1;
        return new SimParticle
        {
            Position = Finite(pos), Velocity = Finite(vel), Age = 0, Life = lifeSec, Emitter = index,
            SizeRand = Rand(), ColourRand = Rand(), AccelRand = Rand(), DampRand = Rand(), AngleRand = Rand(),
            FrameOffset = Rand(), Angle = angle, AngleRate = angleRate, Zoom = zoom,
        };
    }

    static Vector3 Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) ? v : Vector3.Zero;

    /// <summary>A random point of a domain at effect ratio <paramref name="ratio"/>: its shape between the inner and the
    /// outer size, rotated (degrees, XYZ) and moved to its position. Cylinders stand along their local Y axis.</summary>
    public Vector3 Sample(ParticleDomain d, float ratio)
    {
        var pos = d.Position?.Evaluate(ratio) ?? default;
        var rotDeg = d.Rotation?.Evaluate(ratio) ?? default;
        var outer = d.SizeOuter?.Evaluate(ratio) ?? default;
        var inner = d.SizeInner?.Evaluate(ratio) ?? default;
        Vector3 o = Abs(new Vector3(outer.X, outer.Y, outer.Z)), n = Abs(new Vector3(inner.X, inner.Y, inner.Z));
        Vector3 local;
        switch (d.Shape)
        {
            case ParticleDomainShape.Sphere:
            {
                var dir = RandomUnit();
                float q = Ratio(n.X, o.X);
                float f = MathF.Cbrt(Range(q * q * q, 1, Rand()));
                local = dir * o * f;
                break;
            }
            case ParticleDomainShape.Cylinder:
            {
                float a = Rand() * MathF.Tau;
                float rin = Ratio(n.X, o.X);
                float rr = MathF.Sqrt(Range(rin * rin, 1, Rand()));
                local = new Vector3(MathF.Cos(a) * o.X * rr, (Rand() - 0.5f) * o.Y, MathF.Sin(a) * o.Z * rr);
                break;
            }
            case ParticleDomainShape.Box:
            {
                local = new Vector3((Rand() - 0.5f) * o.X, (Rand() - 0.5f) * o.Y, (Rand() - 0.5f) * o.Z);
                if (n != Vector3.Zero)
                    for (int i = 0; i < 6 && MathF.Abs(local.X) * 2 < n.X && MathF.Abs(local.Y) * 2 < n.Y && MathF.Abs(local.Z) * 2 < n.Z; i++)
                        local = new Vector3((Rand() - 0.5f) * o.X, (Rand() - 0.5f) * o.Y, (Rand() - 0.5f) * o.Z);
                break;
            }
            default:
                local = Vector3.Zero;
                break;
        }
        if (rotDeg.X != 0 || rotDeg.Y != 0 || rotDeg.Z != 0)
        {
            const float D = MathF.PI / 180f;
            var m = Matrix4x4.CreateRotationX(rotDeg.X * D) * Matrix4x4.CreateRotationY(rotDeg.Y * D) * Matrix4x4.CreateRotationZ(rotDeg.Z * D);
            local = Vector3.TransformNormal(local, m);
        }
        return new Vector3(pos.X, pos.Y, pos.Z) + local;
    }

    static float Ratio(float inner, float outer) => outer > 1e-6f ? Math.Clamp(inner / outer, 0, 1) : 0;
    static Vector3 Abs(Vector3 v) => new(MathF.Abs(v.X), MathF.Abs(v.Y), MathF.Abs(v.Z));

    Vector3 RandomUnit()
    {
        float z = Rand() * 2 - 1, a = Rand() * MathF.Tau, r = MathF.Sqrt(MathF.Max(0, 1 - z * z));
        return new Vector3(r * MathF.Cos(a), r * MathF.Sin(a), z);
    }

    bool Update(ref SimParticle p, float dt)
    {
        var e = Emitters[p.Emitter];
        var rule = e.Particle!;
        p.Age += dt * e.Playback;
        if (p.Age >= p.Life) return false;
        float t = p.LifeRatio;
        var em = e.Emitter!;
        if (rule.Behaviour("ptxu_Acceleration") is { } acc)
        {
            var a0 = acc.Prop("xyzMin")?.Evaluate(t) ?? default;
            var a1 = acc.Prop("xyzMax")?.Evaluate(t) ?? a0;
            var a = Vector4.Lerp(a0, a1, p.AccelRand);
            var scale = em.Prop(6)?.Evaluate(t, new Vector4(100)) ?? new Vector4(100);
            p.Velocity += new Vector3(a.X, a.Y, a.Z) * (Range(scale.X, scale.Y, p.AccelRand) / 100f) * dt;
        }
        if (rule.Behaviour("ptxu_Dampening") is { } damp)
        {
            var d0 = damp.Prop("xyzMin")?.Evaluate(t) ?? default;
            var d1 = damp.Prop("xyzMax")?.Evaluate(t) ?? d0;
            var d = Vector4.Lerp(d0, d1, p.DampRand);
            var scale = em.Prop(7)?.Evaluate(t, new Vector4(100)) ?? new Vector4(100);
            float s = Range(scale.X, scale.Y, p.DampRand) / 100f;
            p.Velocity *= new Vector3(Damp(d.X * s, dt), Damp(d.Y * s, dt), Damp(d.Z * s, dt));
        }
        if (rule.Behaviour("ptxu_Noise") is { } noise)
        {
            var vn = noise.Prop("velNoiseMax")?.Evaluate(t) ?? noise.Prop("velNoiseMin")?.Evaluate(t) ?? default;
            if (vn != default)
                p.Velocity += new Vector3((Rand() - 0.5f) * vn.X, (Rand() - 0.5f) * vn.Y, (Rand() - 0.5f) * vn.Z) * 2 * dt;
        }
        p.Position += p.Velocity * dt;
        p.Angle += p.AngleRate * dt;
        if (rule.Behaviour("ptxu_Collision") is { } col && p.Position.Z < 0)
        {
            var b = col.Properties.Count > 0 ? col.Properties[0].Evaluate(t, new Vector4(0.3f)) : new Vector4(0.3f);
            float bounce = Math.Clamp(Range(b.X, b.Y, p.DampRand), 0, 1);
            p.Position.Z = 0;
            p.Velocity = new Vector3(p.Velocity.X * 0.8f, p.Velocity.Y * 0.8f, -p.Velocity.Z * bounce);
        }
        return float.IsFinite(p.Position.X) && float.IsFinite(p.Position.Y) && float.IsFinite(p.Position.Z);
    }

    static float Damp(float k, float dt) => Math.Clamp(1 - k * dt, 0, 1);

    /// <summary>Draw list of the live particles: size, colour, rotation and flipbook frame at their current age.</summary>
    public List<ParticleSprite> Sprites()
    {
        var list = new List<ParticleSprite>(_particles.Count);
        foreach (var p in _particles)
        {
            var e = Emitters[p.Emitter];
            var rule = e.Particle!;
            float t = p.LifeRatio;
            Vector2 size = new(0.25f, 0.25f);
            if (rule.Behaviour("ptxu_Size") is { } sz)
            {
                var s0 = sz.Prop("whdMin")?.Evaluate(t, new Vector4(0.25f)) ?? new Vector4(0.25f);
                var s1 = sz.Prop("whdMax")?.Evaluate(t, s0) ?? s0;
                var s = Vector4.Lerp(s0, s1, p.SizeRand);
                size = new Vector2(s.X, s.Y > 0 ? s.Y : s.X);
            }
            size *= p.Zoom;
            var colour = Vector4.One;
            float emissive = 1;
            if (rule.Behaviour("ptxu_Colour") is { } col)
            {
                var c0 = col.Properties.FirstOrDefault(x => x.Hash == ParticlePropertyNames.ColourRgbaMin);
                var c1 = col.Properties.FirstOrDefault(x => x.Hash == ParticlePropertyNames.ColourRgbaMax);
                var a = c0?.Evaluate(t, Vector4.One) ?? Vector4.One;
                var b = c1 != null && c1.HasKeys ? c1.Evaluate(t, a) : a;
                colour = Vector4.Clamp(Vector4.Lerp(a, b, p.ColourRand), Vector4.Zero, new Vector4(64, 64, 64, 1));
                var em = col.Prop("emissiveIntensity")?.Evaluate(t, Vector4.One) ?? Vector4.One;
                emissive = Math.Clamp(Range(em.X, em.Y, p.ColourRand), 0, 16);
            }
            colour = new Vector4(colour.X * emissive, colour.Y * emissive, colour.Z * emissive, colour.W);
            int frame = Frame(e, rule, p, t);
            list.Add(new ParticleSprite(p.Position, size.X, size.Y, p.Angle, colour, p.Emitter, frame,
                BlendOverride ?? e.Blend, e.IsModel));
        }
        return list;
    }

    static int Frame(EmitterInstance e, ParticleRule rule, in SimParticle p, float t)
    {
        int frames = e.Frames;
        if (frames <= 1) return 0;
        var rateProp = rule.Behaviour("ptxu_AnimateTexture")?.Prop("animRate");
        var r = rateProp?.Evaluate(t) ?? default;
        float fps = (r.X + r.Y) * 0.5f;
        // The animation rate is in frames per second; without one the sheet plays once over the particle's life.
        int f = fps > 0.01f ? (int)(p.Age * fps + p.FrameOffset * frames) : (int)(t * frames);
        return ((f % frames) + frames) % frames;
    }

    /// <summary>Additive for flames, sparks, glows and lights (emissive above 1 or a light behaviour); alpha for smoke, dust, liquids and the rest.</summary>
    public static ParticleBlend GuessBlend(ParticleRule? rule)
    {
        if (rule == null) return ParticleBlend.Alpha;
        if (rule.Behaviour("ptxu_Light") != null) return ParticleBlend.Additive;
        string n = rule.Name.ToLowerInvariant();
        // Smoke and other matter cover what is behind them, even when lit by a fire (emissive above 1).
        foreach (var w in new[] { "smoke", "dust", "mist", "steam", "debris", "blood", "water", "splash", "foam", "mud", "dirt", "fog", "cloud", "soot" })
            if (n.Contains(w)) return ParticleBlend.Alpha;
        var em = rule.Behaviour("ptxu_Colour")?.Prop("emissiveIntensity");
        if (em is { HasKeys: true } && em.Keys.Max(k => MathF.Max(k.Value.X, k.Value.Y)) > 1.01f) return ParticleBlend.Additive;
        foreach (var w in new[] { "spark", "glow", "flame", "fire", "ember", "flash", "light", "flare", "muzzle", "neon", "electric" })
            if (n.Contains(w)) return ParticleBlend.Additive;
        return ParticleBlend.Alpha;
    }

    /// <summary>
    /// Bounds of the particles over the first <paramref name="seconds"/> of a separate run (for camera framing).
    /// The 5th to 95th percentile of the positions per axis, widened by the largest sprite: a few far-flying pieces of
    /// debris do not push the camera away.
    /// </summary>
    public static (Vector3 Min, Vector3 Max) Extent(ParticleDictionary dict, string effect, float seconds = 3, int seed = 1)
    {
        var sim = new ParticleSimulation(dict, effect, seed) { Loop = false };
        var xs = new List<float>(); var ys = new List<float>(); var zs = new List<float>(); var rs = new List<float>();
        for (float t = 0; t < seconds && xs.Count < 200_000; t += 0.1f)
        {
            sim.Advance(0.1f);
            foreach (var s in sim.Sprites())
            {
                xs.Add(s.Position.X); ys.Add(s.Position.Y); zs.Add(s.Position.Z);
                rs.Add(MathF.Max(s.Width, s.Height) * 0.5f);
            }
            if (sim.Finished) break;
        }
        if (xs.Count == 0) return (new Vector3(-1), new Vector3(1));
        static (float Lo, float Hi) Range(List<float> v)
        {
            v.Sort();
            return (v[(int)((v.Count - 1) * 0.05f)], v[(int)((v.Count - 1) * 0.95f)]);
        }
        var (x0, x1) = Range(xs); var (y0, y1) = Range(ys); var (z0, z1) = Range(zs);
        // Big sprites (fireballs) are few but must fit; debris that falls through the ground does not count.
        float r = rs.Max();
        if (z1 > 0) z0 = MathF.Max(z0, -0.5f);
        return (new Vector3(x0, y0, z0) - new Vector3(r), new Vector3(x1, y1, z1) + new Vector3(r));
    }
}
