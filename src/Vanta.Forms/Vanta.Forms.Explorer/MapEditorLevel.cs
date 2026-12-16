using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Forms.Explorer;

public class MapEditorLevel : Level
{
	private const uint HashEntities = 3433796359u;
	private const uint HashArchetypeName = 2686689324u;
	private const uint HashFlags = 1741842546u;
	private const uint HashGuid = 2591780461u;
	private const uint HashPosition = 18243940u;
	private const uint HashRotation = 2010988560u;
	private const uint HashScaleXY = 2627937847u;
	private const uint HashScaleZ = 284916802u;
	private const uint HashParentIndex = 3633459645u;
	private const uint HashLodDist = 3212107687u;
	private const uint HashChildLodDist = 3398912973u;

	public FileManager FileManager { get; }
	public GameArchiveFileInfo YmapFile { get; }
	public DataBagPack MapDataPack { get; private set; }
	public List<Entity> YbnBoundsEntities { get; } = new List<Entity>();

	private readonly Dictionary<Entity, DataBag2> EntityDefs = new Dictionary<Entity, DataBag2>();
	private readonly List<DataBag2> BackingDefs = new List<DataBag2>();
	private readonly Piece DefaultMarkerPiece;
	private bool ShowBounds = true;

	public MapEditorLevel(FileManager fileManager, GameArchiveFileInfo ymapFile)
		: base(ymapFile?.Name ?? "YMAP Editor")
	{
		FileManager = fileManager ?? throw new ArgumentNullException(nameof(fileManager));
		YmapFile = ymapFile ?? throw new ArgumentNullException(nameof(ymapFile));
		DefaultMarkerPiece = new Piece(Shape.CreateBox(new Vector3(1.5f), 0xFF44AAFFu));
		InitRenderData();
		InitPhysicsSim();
	}

	public void LoadYmap(byte[] rawData = null)
	{
		Clear();
		EntityDefs.Clear();
		BackingDefs.Clear();
		YbnBoundsEntities.Clear();

		byte[] data = rawData ?? FileManager.EnsureFileData(YmapFile, null) ?? YmapFile.Archive?.ExtractFile(YmapFile);
		MapDataPack = FileManager.LoadDataBagPack(YmapFile, data);
		if (MapDataPack?.Bag == null)
		{
			throw new InvalidOperationException($"Failed to decode YMAP '{YmapFile.Name}'.");
		}

		DataBag2[] entities = MapDataPack.Bag.GetBags(HashEntities);
		Vector3 centroid = Vector3.Zero;
		int count = 0;

		if (entities != null)
		{
			foreach (DataBag2 def in entities)
			{
				if (def == null)
				{
					continue;
				}
				BackingDefs.Add(def);

				Entity ent = CreateEntityFromDef(def);
				EntityDefs[ent] = def;
				Add(ent);

				centroid += ent.Position;
				count++;
			}
		}

		DefaultSpawnPoint = count > 0 ? (centroid / count) + new Vector3(0f, -20f, 10f) : Vector3.Zero;
		UpdateBounds();
	}

	public void AttachYbnBounds(GameArchiveFileInfo ybnFile, byte[] rawData = null)
	{
		if (ybnFile == null)
		{
			return;
		}

		PiecePack pack = FileManager.LoadPiecePack(ybnFile, rawData, loadDependencies: false);
		if (pack?.Pieces == null)
		{
			return;
		}

		foreach (KeyValuePair<JenkHash, Piece> kvp in pack.Pieces)
		{
			Piece piece = kvp.Value;
			if (piece == null)
			{
				continue;
			}

			Entity boundEntity = new Entity(piece)
			{
				Name = $"[YBN] {ybnFile.Name}",
				Position = Vector3.Zero,
				Orientation = Quaternion.Identity,
				Scale = Vector3.One,
				RenderInMainView = ShowBounds
			};
			boundEntity.UpdateBounds();
			YbnBoundsEntities.Add(boundEntity);
			Add(boundEntity);
		}
	}

	public void SetBoundsVisible(bool visible)
	{
		ShowBounds = visible;
		foreach (Entity e in YbnBoundsEntities)
		{
			e.RenderInMainView = visible;
		}
	}

	public Entity AddPlacement(string archetypeName, Vector3 position, Quaternion? rotation = null, Vector3? scale = null, Piece piece = null)
	{
		Quaternion rot = rotation ?? Quaternion.Identity;
		Vector3 scl = scale ?? Vector3.One;

		DataBag2 template = BackingDefs.Count > 0 ? BackingDefs[0] : null;
		DataBag2 newDef = new DataBag2(template?.Class, null, 0);
		newDef.SetHash(HashArchetypeName, JenkHash.GenHash(archetypeName));
		newDef.SetFloat3(HashPosition, position);
		newDef.SetFloat4(HashRotation, Quaternion.Inverse(rot).ToVector4());
		newDef.SetFloat(HashScaleXY, scl.X);
		newDef.SetFloat(HashScaleZ, scl.Z);
		newDef.SetInt32(HashParentIndex, -1);
		newDef.SetFloat(HashLodDist, 300f);
		newDef.SetFloat(HashChildLodDist, 0f);
		newDef.SetUInt32(HashFlags, 0u);
		newDef.SetUInt32(HashGuid, (uint)JenkHash.GenHash($"{archetypeName}_{Guid.NewGuid()}"));

		BackingDefs.Add(newDef);

		Entity ent = new Entity(piece ?? ResolveArchetypePiece(JenkHash.GenHash(archetypeName)))
		{
			Name = archetypeName,
			Position = position,
			Orientation = rot,
			OrientationInv = Quaternion.Inverse(rot),
			Scale = scl,
			LodDistMax = 300f
		};
		ent.UpdateBounds();
		EntityDefs[ent] = newDef;
		Add(ent);
		return ent;
	}

	public bool RemovePlacement(Entity ent)
	{
		if (ent == null)
		{
			return false;
		}
		if (EntityDefs.TryGetValue(ent, out DataBag2 def))
		{
			BackingDefs.Remove(def);
			EntityDefs.Remove(ent);
		}
		Remove(ent);
		return true;
	}

	public void SyncEntityTransforms()
	{
		foreach (KeyValuePair<Entity, DataBag2> kvp in EntityDefs)
		{
			Entity ent = kvp.Key;
			DataBag2 def = kvp.Value;
			def.SetFloat3(HashPosition, ent.Position);
			def.SetFloat4(HashRotation, Quaternion.Inverse(ent.Orientation).ToVector4());
			def.SetFloat(HashScaleXY, ent.Scale.X);
			def.SetFloat(HashScaleZ, ent.Scale.Z);
		}
	}

	public byte[] SaveYmapBytes()
	{
		SyncEntityTransforms();
		MapDataPack.Bag.SetArray(HashEntities, BackingDefs.ToArray());
		string xml = MapDataPack.Bag.ToXml();
		return FileManager.ConvertFromXml(xml, YmapFile.Name + ".xml");
	}

	private Entity CreateEntityFromDef(DataBag2 def)
	{
		JenkHash archHash = def.GetHash(HashArchetypeName);
		Vector3 pos = def.GetFloat3(HashPosition);
		Quaternion rot = def.GetFloat4(HashRotation).ToQuaternion();
		float sxy = def.GetFloat(HashScaleXY);
		float sz = def.GetFloat(HashScaleZ);
		if (sxy <= 0f) sxy = 1f;
		if (sz <= 0f) sz = 1f;

		Piece piece = ResolveArchetypePiece(archHash);
		Entity ent = new Entity(piece)
		{
			Name = archHash.ToString(),
			Position = pos,
			Orientation = Quaternion.Inverse(rot),
			OrientationInv = rot,
			Scale = new Vector3(sxy, sxy, sz),
			LodDistMax = def.GetFloat(HashLodDist)
		};
		ent.UpdateBounds();
		return ent;
	}

	private Piece ResolveArchetypePiece(JenkHash archHash)
	{
		string name = archHash.ToString();
		if (!string.IsNullOrEmpty(name))
		{
			foreach (string ext in new[] { ".ydr", ".yft", ".ydd" })
			{
				if (FileManager.EntryDict.TryGetValue(name.ToLowerInvariant() + ext, out GameArchiveEntry entry) && entry is GameArchiveFileInfo fileInfo)
				{
					PiecePack pack = FileManager.LoadPiecePack(fileInfo, null, loadDependencies: true);
					if (pack?.Piece != null)
					{
						return pack.Piece;
					}
				}
			}
		}
		return DefaultMarkerPiece;
	}
}
