#nullable enable
using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.Ai;

// Port de SixNG (GPL-3.0): crates/sixng-core/src/navmesh.rs (is_navmesh, list, decode, flag_counts). Ver Integration\Ai\NOTICE.md.
// Nao portado: a saida GLB (NavMesh::glb); o Vanta nao tem consumidor de malha de navegacao.
// shortcut: so a geometria (vertices/poligonos/flags); as arestas (+0x88, 12 bytes) e a arvore de setores nao sao
// decodificadas, nem no SixNG. Subir quando um pathfinder precisar de adjacencia entre poligonos.

/// <summary>Um tile de navmesh de 128 x 128 m (equivalente ao .ynv do GTA V), em coordenadas do mundo RAGE (Z para cima, metros).</summary>
public sealed class NavMeshTile
{
    /// <summary>Bit de flag de poligono que marca superficie de rua (verificado visualmente pelo SixNG).</summary>
    public const uint Road = 0x2000;

    public const uint Version = 0x0001_0015;

    /// <summary>Caixa do tile: minimo e maximo (arvore de setores em +0xA0).</summary>
    public Vector3 Min, Max;
    public uint AreaId;
    public Vector3[] Vertices = Array.Empty<Vector3>();
    /// <summary>(flags, indices de vertice) por poligono. Poligonos invalidos (menos de 3 indices ou indice fora) sao descartados, como no SixNG.</summary>
    public List<(uint Flags, int[] Indices)> Polys = new();

    public int RoadPolygons
    {
        get { int n = 0; foreach (var p in Polys) if ((p.Flags & Road) != 0) n++; return n; }
    }

    /// <summary>Contagem de poligonos por valor de flags (chave hex de 8 digitos, ordenada), como <c>flag_counts</c>.</summary>
    public SortedDictionary<string, int> FlagCounts()
    {
        var m = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var (fl, _) in Polys)
        {
            var k = fl.ToString("x8");
            m[k] = m.TryGetValue(k, out var c) ? c + 1 : 1;
        }
        return m;
    }

    public static bool IsNavMesh(PedResource r) =>
        r.Sys.Length > 0x100 && r.U32(0x14) == Version && r.SysOff(r.U64(0x70)) is not null && r.SysOff(r.U64(0x98)) is not null;

    /// <summary>Carrega o tile em <paramref name="offset"/> (offset do recurso = offset do TOC + 0x10) e decodifica; null se nao for navmesh.</summary>
    public static NavMeshTile? Load(string archivePath, long offset)
    {
        try { return Decode(PedResource.Load(archivePath, offset, sysOnly: true)); }
        catch (System.IO.InvalidDataException) { return null; }
    }

    /// <summary>Itens de uma lista paginada (paginas de 16 KiB) como fatias de <paramref name="size"/> bytes.</summary>
    static List<(int Off, int Size)>? List(PedResource r, int at, int size)
    {
        if (r.SysOff(r.U64(at)) is not int l) return null;
        int n = (int)r.U32(l + 8);
        if (r.SysOff(r.U64(l + 0x10)) is not int parts) return null;
        int np = (int)r.U32(l + 0x20);
        var items = new List<(int Off, int Size)>(n);
        for (int i = 0; i < Math.Min(np, 100_000); i++)
        {
            if (r.SysOff(r.U64(parts + 16 * i)) is not int p) return null;
            int c = (int)r.U32(parts + 16 * i + 8);
            if ((long)p + (long)c * size > r.Sys.Length) return null;
            for (int k = 0; k < c; k++) items.Add((p + k * size, size));
        }
        return items.Count == n ? items : null;
    }

    public static NavMeshTile? Decode(PedResource r)
    {
        if (!IsNavMesh(r)) return null;
        if (r.SysOff(r.U64(0xA0)) is not int st) return null;
        var mn = new Vector3(r.F32(st), r.F32(st + 4), r.F32(st + 8));
        var mx = new Vector3(r.F32(st + 16), r.F32(st + 20), r.F32(st + 24));
        var size = new Vector3(r.F32(0x60), r.F32(0x64), r.F32(0x68));
        var vl = List(r, 0x70, 6);
        var il = List(r, 0x80, 2);
        var pl = List(r, 0x98, 44);
        if (vl is null || il is null || pl is null) return null;

        var verts = new Vector3[vl.Count];
        for (int i = 0; i < verts.Length; i++)
        {
            float U(int k) => r.U16(vl[i].Off + 2 * k) / 65535f;
            verts[i] = new Vector3(mn.X + U(0) * size.X, mn.Y + U(1) * size.Y, mn.Z + U(2) * size.Z);
        }
        var idx = new int[il.Count];
        for (int i = 0; i < idx.Length; i++) idx[i] = r.U16(il[i].Off);

        var polys = new List<(uint, int[])>(pl.Count);
        foreach (var (o, _) in pl)
        {
            int w = (int)r.U32(o + 4);
            int first = w >> 4, cnt = w & 15;
            if (cnt < 3 || first + cnt > idx.Length) continue;
            var ids = idx[first..(first + cnt)];
            if (Array.Exists(ids, v => v >= verts.Length)) continue;
            polys.Add((r.U32(o + 24), ids));
        }
        return new NavMeshTile { Min = mn, Max = mx, AreaId = r.U32(0xC8), Vertices = verts, Polys = polys };
    }
}
