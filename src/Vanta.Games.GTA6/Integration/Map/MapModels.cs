using System.Collections.Generic;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>Onde as coordenadas estao: RAGE Z-up, destro, metros. Interior = espaco local do interior.</summary>
public enum MapSpace { World, Interior, Group, WorldInterior, Unknown }

/// <summary>Info de LOD que o SixNG funde em cada entidade (campo "lod").</summary>
public sealed class EntityLod
{
    public string Level;               // HD, LOD, SLOD1.., ORPHAN_HD ...
    public float LodDist;              // -1 = usar o do arquetipo
    public float EffectiveLodDist;
    public float ArchetypeLodDist;
    public float ChildLodDist;
    public float HdTextureDist;
    public int NumChildren;
    public int? ParentIndex;
    public int? ParentInstance;
    public string ParentLink;          // parent_file, batch_position, ...
    public int Priority;
    public LodParent Parent;           // pai resolvido pelo SixNG (campo lod.parent), ou null
}

/// <summary>Uma entidade posicionada (CEntityDef). Posicao/rotacao como o SixNG as exporta.</summary>
public sealed class MapEntity
{
    public uint Archetype;             // joaat do nome do arquetipo
    public string Name;                // nome resolvido (pode ser null)
    public string ModelId;             // "levels.rpf@hex" do drawable, quando indexado
    public Vector3 Position;           // RAGE Z-up
    public Quaternion Rotation;        // como armazenado (inverso do mundo)
    public Quaternion RotationWorld;
    public float ScaleXY = 1, ScaleZ = 1;
    public uint Flags;
    public uint TintPaletteRow;
    public string Guid;
    public bool Render = true;
    public string RenderReason;
    public EntityLod Lod;
    public string InteriorHash, RoomHash, EntitySetHash;   // so em arquivos de interior
}

/// <summary>Um arquivo de mapa decodificado (placements/&lt;archive&gt;/&lt;offset&gt;.json).</summary>
public sealed class MapFile
{
    public string Id;                  // "levels.rpf@20b19c010"
    public MapSpace Space;
    public uint NameHash, ParentHash;
    public List<MapEntity> Entities = new();
}

/// <summary>Uma linha de index.jsonl: um arquivo de mapa e sua caixa.</summary>
public sealed class MapFileInfo
{
    public string Id, File, ParentId;
    public uint NameHash, ParentHash;
    public int Entities, Resolved;
    public MapSpace Space;
    public Vector3 BoundsMin, BoundsMax;

    public bool Intersects(float minX, float minY, float maxX, float maxY) =>
        BoundsMax.X >= minX && BoundsMin.X <= maxX && BoundsMax.Y >= minY && BoundsMin.Y <= maxY;
}

public sealed class PropInstance
{
    public Vector3 Position;
    public Quaternion Rotation;
    public Vector3 Scale;
    public byte[] Tint;                // RGBA
}

public sealed class GrassInstance
{
    public Vector3 Position, Normal;
    public byte[] Colour;
    public byte Scale, Ao;   // Scale/Ao como u8 do jogo (0..255)
    public (byte Extra, ushort Variant)? SourceData;
}

/// <summary>Um batch instanciado (props ou grama) de batches.jsonl.</summary>
public sealed class MapBatch
{
    internal string SourceDirectory;
    public string Kind;                // "prop" ou "grass"
    public string Map;                 // arquivo de mapa dono
    public uint Archetype;
    public string Name, ModelId;
    public Vector3 BoundsMin, BoundsMax;
    public float LodDistance;
    public Vector3 ScaleRange;         // so grama
    internal bool HasGrassAux;
    public long First;                 // indice da 1a instancia em batch_props.bin / batch_grass.bin
    public int Count;                  // numero de instancias
}

/// <summary>LOD do arquetipo (archetype_lod.jsonl).</summary>
public sealed class ArchetypeLod
{
    public uint Archetype;
    public string Name, ModelId;
    public float LodDist, HdTextureDist, BsRadius;
    public Vector3 BsCentre;
    public uint Flags;
}

/// <summary>Pai de LOD de uma entidade (lod_parents.jsonl): o filho e o indice dele no arquivo de mapa.</summary>
public sealed class LodParent
{
    public string ChildMap;            // arquivo de mapa do filho (campo "map" da linha)
    public int ChildIndex;             // indice do filho em entities[] ("index")
    public string Kind;                // "batch" ou "entity"
    public string ParentMap;           // arquivo de mapa do pai (campo "map" do item)
    public int ParentIndex = -1;       // kind=entity: indice da entidade pai ("parent_index")
    public int Batch = -1;             // kind=batch: indice do batch no arquivo pai
    public int Instance = -1;          // kind=batch: instancia dentro do batch
    public string Name, ModelId;
    public string Confidence, Method;
    public float Distance;
}

/// <summary>Uma instancia de interior (MLO) posicionada no mundo (interiors.jsonl).</summary>
public sealed class InteriorInstance
{
    public uint Archetype;
    public string Name;
    public string InteriorFile;        // arquivo de arquetipos do interior
    public string Map;                 // arquivo de mapa que o instancia
    public int Instance;
    public Vector3 Position;           // mundo, RAGE Z-up
    public Quaternion RotationWorld;
    public Vector3 BoundsMin, BoundsMax;
    public int EntityCount;            // entidades listadas na linha
    public int[] EntityIndices;        // indices base em entities[] do interior_file
    public int[] EntitySetIndices = System.Array.Empty<int>(); // membros dos grupos opcionais
    public string[] AuthoredEntitySets; // null para dumps sem os grupos padrão da instância
}

/// <summary>Uma celula do sectorgrid: x/y inteiros, cell = floor(mundo / cellM).</summary>
public readonly record struct SectorCell(int X, int Y, uint Group, int Index);
