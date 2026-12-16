#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Physics;

/// <summary>
/// Feature 08 (fisica): leitor de fisica de fragmentos (fragphys) e de pano / soft body (cloth) do SixNG. Nao ha consumidor no
/// motor do Vanta (nao existe fisica la); o registro so guarda o gerenciador.
/// </summary>
public sealed class PhysicsIntegration : IGta6Integration
{
    public string Name => "Physics";
    public Rpf9FileManager? Manager { get; private set; }

    public void Register(Rpf9FileManager manager) => Manager = manager;

    /// <summary>Fragmento (.yft) do recurso em <paramref name="offset"/> do archive (offset do recurso = entrada do TOC + 0x10).</summary>
    public static FragPhysics? LoadFragment(string archivePath, long offset, out string? why)
    {
        var res = PedResource.Load(archivePath, offset);
        return FragPhysicsDecoder.TryDecode(res, out why);
    }

    /// <summary>Pano / soft body do recurso em <paramref name="offset"/>; so a pagina de sistema e lida.</summary>
    public static ClothData? LoadCloth(string archivePath, long offset, out string? error)
    {
        var res = PedResource.Load(archivePath, offset, sysOnly: true);
        return ClothDecoder.Parse(res, out error);
    }

    /// <summary>Nome do grupo = osso cujo joaat e o hash do grupo (so se bater, como no SixNG).</summary>
    public static string? GroupName(Group g, IReadOnlyList<string> bones)
    {
        if (g.Bone >= bones.Count) return null;
        return $"{NameHash.Joaat(bones[g.Bone]):x8}" == g.NameHash ? bones[g.Bone] : null;
    }
}

