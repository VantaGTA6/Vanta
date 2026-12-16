#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.Physics;

// Port de SixNG (GPL-3.0): crates/sixng-core/src/fragphys.rs (fragment_physics: Archetype, BoundInfo, Group, Child,
// JointLimit, FragPhysics, bound_info, archetype, joint_limits, try_decode, drawable_bound). Ver NOTICE.md.
// Layout do SixNG (campos marcados "?" la tambem nao tem nome aqui): raiz do fragmento com +0x10 arquétipo, +0x18 drawable
// principal (+0x90 limites de junta), +0x20 grupos (0x70 bytes), +0x28 filhos (0x50 bytes), contagens u16 em +0x34 / +0x36.

public sealed class Archetype
{
    public uint Kind;
    public string? Name;
    public float Mass;
    public float[] Inertia = new float[3];
    public float GravityFactor, MaxSpeed, MaxAngSpeed, BuoyancyFactor;
    /// <summary>linear C, V, V2, angular C, V, V2 (x, y, z).</summary>
    public float[][] Damping = Array.Empty<float[]>();
    public ulong TypeFlags, IncludeFlags;
}

public sealed class BoundInfo
{
    /// <summary>+0x10: 1 capsula, 3 caixa, 4 geometria, 5 BVH, 6 composto, 8 disco; 2, 9 e 13 sem nome.</summary>
    public byte Kind;
    public float Radius, Margin, Volume;
    /// <summary>[min, max]</summary>
    public float[][] BBox = Array.Empty<float[]>();
    public float[] Centroid = new float[3], Cg = new float[3];
}

public sealed class Group
{
    public int Index;
    public string NameHash = "";
    public ushort Bone;
    public ushort? Parent, FirstChildGroup;
    public ushort ChildGroupCount, FirstChild, ChildEnd;
    public float Strength, ForceTransmissionUp, ForceTransmissionDown, JointStiffness, MinDamageForce, DamageHealth, Mass;
    public float[] TuningRaw = Array.Empty<float>();
    public uint[] Flags = new uint[2];
    public ushort Unknown0A;
}

public sealed class Child
{
    public int Index;
    public ushort? Number;
    public bool InUse;
    public ushort Group;
    public float Mass;
    public float[] Inertia = new float[3], Rotation = new float[4], Offset = new float[3];
    public ulong TypeFlags, IncludeFlags;
    public BoundInfo? Bound;
    public float[]? Position;
}

/// <summary>Limite de junta de um osso (drawable +0x90): rotacao em radianos, translacao em metros, por eixo do osso.</summary>
public sealed class JointLimit
{
    public uint BoneHash;
    public float[] Min = new float[3], Max = new float[3];
}

public sealed class FragPhysics
{
    public Archetype Archetype = new();
    public float[] CentreOfGravity = new float[3];
    public float[] BoundingSphere = new float[4];
    public List<Group> Groups = new();
    public List<Child> Children = new();
    /// <summary>Floats da raiz +0xB8..+0xD8 (bits de [0] sao ROOT_FLAGS).</summary>
    public float[] RootTail = Array.Empty<float>();
    public List<JointLimit> RotationLimits = new(), TranslationLimits = new();
}

public static class FragPhysicsDecoder
{
    public const int GroupSize = 0x70;
    public const int ChildSize = 0x50;
    public const int JointLimitSize = 0x30;

    static float[] V3(PedResource r, int o) => new[] { r.F32(o), r.F32(o + 4), r.F32(o + 8) };
    static bool Finite(IEnumerable<float> v) => v.All(float.IsFinite);
    static ushort? Opt(ushort v) => v != 0xFFFF ? v : null;

    /// <summary>Meia precisao como no SixNG (<c>texture::f16</c>): infinito mantido, NaN vira 0.</summary>
    public static float F16(ushort h)
    {
        float s = (h & 0x8000) != 0 ? -1f : 1f;
        int e = (h >> 10) & 0x1F;
        float m = h & 0x3FF;
        return s * e switch
        {
            0 => m / 1024f * MathF.Pow(2f, -14),
            31 when m == 0f => float.PositiveInfinity,
            31 => 0f,
            _ => (1f + m / 1024f) * MathF.Pow(2f, e - 15),
        };
    }

    public static BoundInfo? BoundInfoAt(PedResource r, int o)
    {
        if (o + 0x70 > r.Sys.Length) return null;
        var mx = V3(r, o + 0x20);
        var mn = V3(r, o + 0x30);
        var b = new BoundInfo
        {
            Kind = r.Sys[o + 0x10], Radius = r.F32(o + 0x14), Margin = r.F32(o + 0x2C),
            BBox = new[] { mn, mx }, Centroid = V3(r, o + 0x40), Cg = V3(r, o + 0x50), Volume = r.F32(o + 0x6C),
        };
        return Finite(mx) && Finite(mn) && Enumerable.Range(0, 3).All(k => mn[k] <= mx[k] + 1e-4f) ? b : null;
    }

    public static Archetype? ArchetypeAt(PedResource r, int o)
    {
        if (o < 0 || o + 0xD0 > r.Sys.Length) return null;
        float mass = r.F32(o + 0x4C), inv = r.F32(o + 0x5C);
        // massa e o inverso ficam juntos
        if (!(mass > 0f && float.IsFinite(mass) && MathF.Abs(mass * inv - 1f) < 1e-3f)) return null;
        var damping = new float[6][];
        for (int k = 0; k < 6; k++) damping[k] = V3(r, o + 0x70 + 16 * k);
        int? n = r.SysOff(r.U64(o + 0x18));
        return new Archetype
        {
            Kind = r.U32(o + 0x10),
            Name = n is int p ? CStr(r, p) : null,
            Mass = mass, Inertia = V3(r, o + 0x40),
            GravityFactor = r.F32(o + 0x60), MaxSpeed = r.F32(o + 0x64), MaxAngSpeed = r.F32(o + 0x68), BuoyancyFactor = r.F32(o + 0x6C),
            Damping = damping, TypeFlags = r.U64(o + 0x28), IncludeFlags = r.U64(o + 0x30),
        };
    }

    /// <summary>Texto ASCII imprimivel terminado em zero (1..256), como <c>Resource::cstr</c>.</summary>
    public static string? CStr(PedResource r, int o)
    {
        if (o < 0 || o >= r.Sys.Length) return null;
        int end = Array.IndexOf(r.Sys, (byte)0, o);
        if (end < 0) return null;
        int len = end - o;
        if (len == 0 || len > 256) return null;
        for (int i = o; i < end; i++) if (r.Sys[i] < 0x20 || r.Sys[i] >= 0x7f) return null;
        return System.Text.Encoding.ASCII.GetString(r.Sys, o, len);
    }

    /// <summary>Limites de rotacao e translacao atras do drawable em <paramref name="d"/>; vazios se nao conferem.</summary>
    public static (List<JointLimit> Rot, List<JointLimit> Trans) JointLimits(PedResource r, int d)
    {
        int n = r.Sys.Length;
        if (r.SysOff(r.U64(d + 0x90)) is not int j || j + 0x48 > n) return (new(), new());
        List<JointLimit> Read(int co, int po)
        {
            int count = r.U16(j + co);
            if (r.SysOff(r.U64(j + po)) is not int t) return new();
            if (count > 1024 || t + JointLimitSize * count > n) return new();
            var v = Enumerable.Range(0, count).Select(i =>
            {
                int o = t + JointLimitSize * i;
                return new JointLimit { BoneHash = r.U32(o + 0x20), Min = V3(r, o), Max = V3(r, o + 0x10) };
            }).ToList();
            return v.All(l => Finite(l.Min) && Finite(l.Max)) ? v : new();
        }
        return (Read(0x28, 0x30), Read(0x38, 0x40));
    }

    public static FragPhysics? Decode(PedResource r) => TryDecode(r, out _);

    /// <summary>Decodifica a fisica de um fragmento (raiz no offset 0 da pagina de sistema); <paramref name="why"/> diz qual checagem falhou.</summary>
    public static FragPhysics? TryDecode(PedResource r, out string? why)
    {
        why = null;
        int n = r.Sys.Length;
        if (n < 0x100) { why = "short"; return null; }
        int ngroups = r.U16(0x34), nchildren = r.U16(0x36);
        if (ngroups < 1 || ngroups > 255 || nchildren < 1 || nchildren > 1024) { why = "counts"; return null; }
        if (r.SysOff(r.U64(0x10)) is not int archO) { why = "archetype ptr"; return null; }
        var archetype = ArchetypeAt(r, archO);
        if (archetype == null) { why = "archetype"; return null; }
        if (r.SysOff(r.U64(0x20)) is not int gp) { why = "groups ptr"; return null; }
        if (r.SysOff(r.U64(0x28)) is not int cp) { why = "children ptr"; return null; }
        if (gp < 8 || (long)r.U64(gp - 8) != ngroups || gp + GroupSize * ngroups > n || cp + ChildSize * nchildren > n) { why = "arrays"; return null; }

        // bound composto do arquetipo: filhos e transformacoes
        int? comp = r.SysOff(r.U64(archO + 0x20)) is int cb && cb + 0xA0 <= n && r.Sys[cb + 0x10] == 6 ? cb : null;
        int? xforms = null;
        if (comp is int b)
        {
            int count = r.U16(b + 0x98);
            if (r.SysOff(r.U64(b + 0x78)) is int t && count == nchildren && t + 64 * count <= n) xforms = t;
        }
        var children = new List<Child>(nchildren);
        for (int i = 0; i < nchildren; i++)
        {
            int o = cp + ChildSize * i;
            float mass = r.F32(o + 0x2C);
            var rotation = new[] { r.F32(o), r.F32(o + 4), r.F32(o + 8), r.F32(o + 12) };
            var number = Opt(r.U16(o + 0x4A));
            if (!float.IsFinite(mass) || mass < 0f || !Finite(rotation) || (number.HasValue && number.Value > i)) { why = "child"; return null; }
            children.Add(new Child
            {
                Index = i, Number = number, InUse = number.HasValue, Group = r.U16(o + 0x48), Mass = mass,
                Inertia = V3(r, o + 0x20), Rotation = rotation, Offset = V3(r, o + 0x10),
                TypeFlags = r.U64(o + 0x38), IncludeFlags = r.U64(o + 0x40),
                Bound = r.SysOff(r.U64(o + 0x30)) is int bo ? BoundInfoAt(r, bo) : null,
                Position = xforms is int xt ? V3(r, xt + 64 * i + 48) : null,
            });
        }
        var groups = new List<Group>(ngroups);
        for (int g = 0; g < ngroups; g++)
        {
            int o = gp + GroupSize * g;
            ushort U(int k) => r.U16(o + 0x10 + 2 * k);
            var t = Enumerable.Range(0, 36).Select(k => F16(r.U16(o + 0x28 + 2 * k))).ToArray();
            ushort firstChild = U(5), childEnd = U(6);
            if (firstChild > childEnd || childEnd > nchildren) { why = "group range"; return null; }
            float mass = 0f;
            for (int k = firstChild; k < childEnd; k++) if (children[k].InUse) mass += children[k].Mass;
            groups.Add(new Group
            {
                Index = g, NameHash = $"{r.U32(o + 8):x8}", Flags = new[] { r.U32(o), r.U32(o + 4) },
                Bone = U(0), Unknown0A = U(1), FirstChildGroup = Opt(U(2)), Parent = Opt(U(3)), ChildGroupCount = U(4),
                FirstChild = firstChild, ChildEnd = childEnd,
                Strength = t[0], ForceTransmissionUp = t[1], ForceTransmissionDown = t[2], JointStiffness = t[7],
                MinDamageForce = t[4], DamageHealth = t[5], Mass = mass, TuningRaw = t,
            });
        }
        if (groups.Any(g => g.Parent is ushort p && p >= ngroups) || children.Any(c => c.Group >= ngroups)) { why = "links"; return null; }

        var rot = new List<JointLimit>();
        var trans = new List<JointLimit>();
        if (r.SysOff(r.U64(0x18)) is int d && d + 0x98 <= n) (rot, trans) = JointLimits(r, d);
        return new FragPhysics
        {
            Archetype = archetype, CentreOfGravity = V3(r, 0x60),
            BoundingSphere = new[] { r.F32(0x80), r.F32(0x84), r.F32(0x88), r.F32(0x8C) },
            Groups = groups, Children = children,
            RootTail = Enumerable.Range(0, 9).Select(k => r.F32(0xB8 + 4 * k)).ToArray(),
            RotationLimits = rot, TranslationLimits = trans,
        };
    }

    /// <summary>Resumo da colisao embutida de um drawable (composto em raiz+0xC8): tipos, caixas, volumes e posicoes dos filhos.</summary>
    public static DrawableBound? DrawableBoundOf(PedResource r)
    {
        int n = r.Sys.Length;
        if (r.SysOff(r.U64(0xC8)) is not int b || b + 0xA0 > n || r.Sys[b + 0x10] != 6) return null;
        var root = BoundInfoAt(r, b);
        if (root == null) return null;
        int count = r.U16(b + 0x98);
        if (r.SysOff(r.U64(b + 0x70)) is not int kids) return null;
        int? xf = r.SysOff(r.U64(b + 0x78));
        int? fl = r.SysOff(r.U64(b + 0x88)) is int f && f + 16 * count <= n ? f : null;
        if (count == 0 || count > 4096 || kids + 8 * count > n) return null;
        var list = new List<DrawableBoundChild>(count);
        for (int i = 0; i < count; i++)
        {
            var c = r.SysOff(r.U64(kids + 8 * i)) is int o ? BoundInfoAt(r, o) : null;
            float[]? pos = xf is int t && t + 64 * (i + 1) <= n ? V3(r, t + 64 * i + 48) : null;
            ulong? type = fl is int f2 ? r.U64(f2 + 16 * i) : null, inc = fl is int f3 ? r.U64(f3 + 16 * i + 8) : null;
            list.Add(new DrawableBoundChild(c, pos, type, inc));
        }
        return new DrawableBound(root, list);
    }
}

public sealed record DrawableBoundChild(BoundInfo? Bound, float[]? Position, ulong? TypeFlags, ulong? IncludeFlags);
public sealed record DrawableBound(BoundInfo Composite, List<DrawableBoundChild> Children);
