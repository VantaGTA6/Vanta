using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Rendering;

namespace Vanta.Games.GTA6;

public partial class GTA6Map
{
	private const uint WorldCollisionMagic = 0x31434E56; // VNC1
	private const int MaxCollisionTileBytes = 32 * 1024 * 1024;
	private const int MaxCollisionMeshes = 512;
	internal const int WorldCollisionLoadBudget = 2;
	private readonly List<WorldCollisionTile> _worldCollisionTiles = new();
	private readonly List<(WorldCollisionTile Tile, float DistanceSquared)> _worldCollisionLoads = new();

	internal sealed record WorldCollisionTile(string Path, Vector3 Minimum, Vector3 Maximum)
	{
		public Entity[] Entities { get; set; }
		public bool Failed { get; set; }

		public float DistanceSquaredTo(Vector3 position) =>
			Vector3.DistanceSquared(position, Vector3.Clamp(position, Minimum, Maximum));
	}

	internal readonly record struct WorldCollisionReadiness(Vector3 Minimum, Vector3 Maximum, Entity[] Entities);

	// Published from the content thread. The editor/physics thread must not enumerate
	// the mutable tile list or mistake decoded meshes for colliders already in Bepu.
	private WorldCollisionReadiness[] _worldCollisionReadiness = Array.Empty<WorldCollisionReadiness>();

	private void PublishWorldCollisionReadiness()
	{
		if (_worldCollisionTiles.Count == 0)
			return;
		var snapshot = new WorldCollisionReadiness[_worldCollisionTiles.Count];
		for (int i = 0; i < snapshot.Length; i++)
		{
			var tile = _worldCollisionTiles[i];
			snapshot[i] = new WorldCollisionReadiness(tile.Minimum, tile.Maximum, tile.Entities);
		}
		Volatile.Write(ref _worldCollisionReadiness, snapshot);
	}

	internal static bool IsWorldCollisionReady(IReadOnlyList<WorldCollisionReadiness> tiles, Vector3 position, float range, float margin = 2f)
	{
		if (!(float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z)
			&& float.IsFinite(range) && range >= 0f && float.IsFinite(margin) && margin >= 0f))
			return false;
		foreach (var tile in tiles)
		{
			// A falling preview cares about indexed coverage under/around its footprint,
			// not unloaded tiles elsewhere in the world.
			float verticalDistance = MathF.Max(0f, MathF.Max(tile.Minimum.Z - position.Z, position.Z - tile.Maximum.Z));
			if (position.X < tile.Minimum.X - margin || position.X > tile.Maximum.X + margin
				|| position.Y < tile.Minimum.Y - margin || position.Y > tile.Maximum.Y + margin
				|| verticalDistance > range)
				continue;
			if (tile.Entities is not { Length: > 0 })
				return false;
			foreach (var entity in tile.Entities)
				if (entity == null || Volatile.Read(ref entity.PhysicsHandle) < 0)
					return false;
		}
		// If no regional collision tile is indexed here, preserve the existing local
		// prop collision preview rather than inventing a floor or blocking globally.
		return true;
	}

	internal bool IsWorldCollisionReady(Vector3 position, Collider collider)
	{
		float margin = MathF.Max(2f, collider.PartSize.Length() + collider.Position.Length());
		return IsWorldCollisionReady(Volatile.Read(ref _worldCollisionReadiness), position, StreamPhysicsRange, margin);
	}

	private void LoadWorldCollisionIndex() =>
		LoadWorldCollisionIndex(Environment.GetEnvironmentVariable("VANTA_WORLD_COLLISION_DIR"));

	internal void LoadWorldCollisionIndex(string directory)
	{
		if (string.IsNullOrWhiteSpace(directory))
			return;

		try
		{
			foreach (string path in Directory.EnumerateFiles(directory, "*.vanta-collision"))
			{
				try
				{
					using var reader = OpenCollisionTile(path);
					var minimum = ReadCollisionVector(reader);
					var maximum = ReadCollisionVector(reader);
					if (minimum.X > maximum.X || minimum.Y > maximum.Y || minimum.Z > maximum.Z)
						throw new InvalidDataException("Invalid world collision bounds.");
					_worldCollisionTiles.Add(new WorldCollisionTile(path, minimum, maximum));
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
				{
					Vanta.Core.Engine.Console.Write("GTA6Map", $"World collision index: {path}: {ex.Message}");
				}
			}
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
		{
			Vanta.Core.Engine.Console.Write("GTA6Map", $"World collision directory: {ex.Message}");
		}
		PublishWorldCollisionReadiness();
	}

	protected override void StreamingPhysicsUpdate()
	{
		_worldCollisionLoads.Clear();
		Vector3 position = StreamPosition;
		float rangeSquared = StreamPhysicsRange * StreamPhysicsRange;
		foreach (var tile in _worldCollisionTiles)
		{
			float distanceSquared = tile.DistanceSquaredTo(position);
			if (distanceSquared > rangeSquared)
			{
				tile.Entities = null;
				continue;
			}

			if (tile.Entities != null)
			{
				// Collision entities stay out of the render and editor selection sets.
				foreach (var entity in tile.Entities)
					StreamPhysics.Add(entity);
			}
			else if (!tile.Failed)
			{
				_worldCollisionLoads.Add((tile, distanceSquared));
			}
		}

		if (_worldCollisionLoads.Count > 1)
			_worldCollisionLoads.Sort(CompareCollisionTilePriority);
		if (_worldCollisionLoads.Count > WorldCollisionLoadBudget)
			StreamUpdateRequest = true;
		int loadCount = Math.Min(_worldCollisionLoads.Count, WorldCollisionLoadBudget);
		for (int i = 0; i < loadCount; i++)
		{
			WorldCollisionTile tile = _worldCollisionLoads[i].Tile;
			try
			{
				tile.Entities = LoadCollisionTile(tile, this);
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
			{
				tile.Failed = true;
				Vanta.Core.Engine.Console.Write("GTA6Map", $"World collision tile: {tile.Path}: {ex.Message}");
				continue;
			}
			foreach (var entity in tile.Entities)
				StreamPhysics.Add(entity);
		}
		// Publish removals/decoded additions before queuing physics changes. Additions
		// remain unready until the physics thread assigns the actual collider handles.
		PublishWorldCollisionReadiness();
		base.StreamingPhysicsUpdate();
	}

	internal static int CompareCollisionTilePriority(
		(WorldCollisionTile Tile, float DistanceSquared) first,
		(WorldCollisionTile Tile, float DistanceSquared) second)
	{
		int distance = first.DistanceSquared.CompareTo(second.DistanceSquared);
		return distance != 0 ? distance : StringComparer.Ordinal.Compare(first.Tile.Path, second.Tile.Path);
	}

	internal static Entity[] LoadCollisionTile(WorldCollisionTile tile, Level level)
	{
		using var reader = OpenCollisionTile(tile.Path);
		if (ReadCollisionVector(reader) != tile.Minimum || ReadCollisionVector(reader) != tile.Maximum)
			throw new InvalidDataException("World collision tile bounds changed since indexing.");
		int count = reader.ReadInt32();
		if (count is <= 0 or > MaxCollisionMeshes)
			throw new InvalidDataException("Invalid world collision mesh count.");

		var entities = new List<Entity>(count);
		for (int meshIndex = 0; meshIndex < count; meshIndex++)
		{
			int vertices = reader.ReadInt32(), indices = reader.ReadInt32();
			long requiredBytes = 12L * vertices + 2L * indices;
			if (vertices is < 3 or > 65536 || indices < 3 || indices % 3 != 0
				|| requiredBytes > reader.BaseStream.Length - reader.BaseStream.Position)
				throw new InvalidDataException("Invalid world collision mesh size.");
			var positions = new byte[12 * vertices];
			reader.BaseStream.ReadExactly(positions);
			ValidateCollisionVertices(positions, tile.Minimum, tile.Maximum);
			var triangles = new ushort[indices];
			for (int i = 0; i < triangles.Length; i++)
			{
				ushort index = reader.ReadUInt16();
				if (index >= vertices)
					throw new InvalidDataException("World collision index outside the vertex buffer.");
				triangles[i] = index;
			}
			triangles = RemoveDegenerateCollisionTriangles(positions, triangles);
			if (triangles.Length == 0)
				continue;

			var mesh = new Mesh
			{
				VertexLayout = new VertexLayout("P"),
				VertexStride = 12,
				VertexCount = vertices,
				VertexData = positions,
				Indices = triangles,
				Topology = MeshTopology.TriangleList,
			};
			var collider = new Collider(ColliderType.Mesh) { PartMesh = mesh };
			entities.Add(new Entity(new Piece { Collider = collider })
			{
				Name = Path.GetFileNameWithoutExtension(tile.Path),
				Level = level,
				PhysicsType = PhysicsObjectType.Static,
			});
		}
		if (reader.BaseStream.Position != reader.BaseStream.Length)
			throw new InvalidDataException("Extra bytes in world collision tile.");
		if (entities.Count == 0)
			throw new InvalidDataException("World collision tile contains no non-degenerate triangles.");
		return entities.ToArray();
	}

	// Clipping or float32 storage can create collinear or coincident vertices.
	// Such faces enclose no collision surface. Preserve order/winding of every
	// surviving triangle, and don't use an area tolerance that removes tiny faces.
	internal static ushort[] RemoveDegenerateCollisionTriangles(ReadOnlySpan<byte> positions, ushort[] triangles)
	{
		const int stride = 3 * sizeof(float);
		int write = 0;
		for (int i = 0; i < triangles.Length; i += 3)
		{
			int a = triangles[i] * stride, b = triangles[i + 1] * stride, c = triangles[i + 2] * stride;
			if (a == b || b == c || a == c)
				continue;
			var origin = ReadCollisionVertex(positions, a);
			var endU = ReadCollisionVertex(positions, b);
			var endV = ReadCollisionVertex(positions, c);
			double ux = (double)endU.X - origin.X, uy = (double)endU.Y - origin.Y, uz = (double)endU.Z - origin.Z;
			double vx = (double)endV.X - origin.X, vy = (double)endV.Y - origin.Y, vz = (double)endV.Z - origin.Z;
			if (uy * vz == uz * vy && uz * vx == ux * vz && ux * vy == uy * vx)
				continue;
			triangles[write++] = triangles[i];
			triangles[write++] = triangles[i + 1];
			triangles[write++] = triangles[i + 2];
		}
		if (write != triangles.Length)
			Array.Resize(ref triangles, write);
		return triangles;
	}

	private static Vector3 ReadCollisionVertex(ReadOnlySpan<byte> positions, int offset) => new(
		BitConverter.ToSingle(positions.Slice(offset, sizeof(float))),
		BitConverter.ToSingle(positions.Slice(offset + sizeof(float), sizeof(float))),
		BitConverter.ToSingle(positions.Slice(offset + 2 * sizeof(float), sizeof(float))));

	internal static void ValidateCollisionVertices(ReadOnlySpan<byte> positions, Vector3 minimum, Vector3 maximum)
	{
		const int stride = 3 * sizeof(float);
		for (int offset = 0; offset < positions.Length; offset += stride)
		{
			float x = BitConverter.ToSingle(positions.Slice(offset, sizeof(float)));
			float y = BitConverter.ToSingle(positions.Slice(offset + sizeof(float), sizeof(float)));
			float z = BitConverter.ToSingle(positions.Slice(offset + 2 * sizeof(float), sizeof(float)));
			if (!IsValidCollisionCoordinate(x) || !IsValidCollisionCoordinate(y) || !IsValidCollisionCoordinate(z))
				throw new InvalidDataException("Non-finite or out-of-range world collision vertex.");
			if (x < minimum.X || x > maximum.X || y < minimum.Y || y > maximum.Y || z < minimum.Z || z > maximum.Z)
				throw new InvalidDataException("World collision vertex outside tile bounds.");
		}
	}

	private static BinaryReader OpenCollisionTile(string path)
	{
		var stream = File.OpenRead(path);
		try
		{
			var reader = new BinaryReader(stream);
			if (stream.Length > MaxCollisionTileBytes || reader.ReadUInt32() != WorldCollisionMagic)
				throw new InvalidDataException("Unsupported world collision tile.");
			return reader;
		}
		catch
		{
			stream.Dispose();
			throw;
		}
	}

	private static bool IsValidCollisionCoordinate(float value) => float.IsFinite(value) && MathF.Abs(value) <= 100000f;

	private static Vector3 ReadCollisionVector(BinaryReader reader)
	{
		var value = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
		if (!IsValidCollisionCoordinate(value.X) || !IsValidCollisionCoordinate(value.Y) || !IsValidCollisionCoordinate(value.Z))
			throw new InvalidDataException("Non-finite world collision bounds.");
		return value;
	}
}
