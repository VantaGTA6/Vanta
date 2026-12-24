using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Vanta.Core.Numerics;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>Produces the SixM v1 worldpkg input. The official CLI packs and validates the cells.</summary>
internal static partial class SixMWorldScene
{
	private const double CellSizeMetres = 60;
	// Protocol v1 (SixM sixm-protocol::limits): the server emits one compact JSON list of GUIDs per entered cell.
	private const int MaxCellEnterEventPayload = 4 * 1024;
	private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

	private static bool IsNew(MapEditPlacement placement) => placement.Key.StartsWith("new:", StringComparison.Ordinal);

	internal static (int BaseChanges, int Scaled) CountUnsupported(IEnumerable<MapEditPlacement> placements)
	{
		var all = placements.ToArray();
		return (all.Count(p => !IsNew(p)), all.Count(p => IsNew(p) && !p.Deleted && p.Scale != Vector3.One));
	}

	internal static int Save(string path, string worldId, string packageVersion, BoundingBox bounds,
		IEnumerable<MapEditPlacement> placements, IEnumerable<ArchetypeLod> catalog, Vector3? spawnPosition, bool leaveOutUnsupported = false)
	{
		if (!WorldIdPattern().IsMatch(worldId ?? ""))
			throw new ArgumentException("Use um ID de mundo de até 64 caracteres, com letras minúsculas, números, ponto, hífen ou sublinhado.");
		if (!PackageVersionPattern().IsMatch(packageVersion ?? ""))
			throw new ArgumentException("Informe a versão do pacote no formato 1.0.0.");
		if (!IsFinite(bounds.Minimum) || !IsFinite(bounds.Maximum) || bounds.Minimum.X >= bounds.Maximum.X
			|| bounds.Minimum.Y >= bounds.Maximum.Y || bounds.Minimum.Z >= bounds.Maximum.Z)
			throw new InvalidDataException("Os limites do mapa são inválidos.");
		var exportMin = Coordinates(bounds.Minimum);
		var exportMax = Coordinates(bounds.Maximum);
		if (Enumerable.Range(0, 3).Any(i => exportMin[i] >= exportMax[i]))
			throw new InvalidDataException("Os limites do mapa ficam inválidos após o arredondamento do SixM.");

		var snapshot = placements.Where(p => !leaveOutUnsupported || (IsNew(p) && p.Scale == Vector3.One)).ToArray();
		int baseChanges = snapshot.Count(p => !IsNew(p));
		if (baseChanges > 0)
			throw new InvalidDataException($"Este projeto tem {baseChanges} alteração(ões) no mapa base. O SixM World Package v1 aceita objetos novos, mas ainda não representa essas mudanças.");

		var active = snapshot.Where(p => !p.Deleted).ToArray();
		if (active.Length == 0 && !spawnPosition.HasValue)
			throw new InvalidDataException("Adicione um objeto ou inclua um ponto de spawn para exportar a cena.");
		int scaled = active.Count(p => p.Scale != Vector3.One);
		if (scaled > 0)
			throw new InvalidDataException($"Este projeto tem {scaled} objeto(s) com escala diferente de 1. O SixM World Package v1 ainda não representa escala.");

		var usedModels = active.Select(p => p.ModelId).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var archetypes = catalog.Where(a => a.Archetype != 0 && usedModels.Contains(a.ModelId))
			.GroupBy(a => a.ModelId, StringComparer.OrdinalIgnoreCase)
			.ToDictionary(g => g.Key, g => g.Select(a => a.Archetype).Distinct().ToArray(), StringComparer.OrdinalIgnoreCase);
		var entities = new List<SceneEntity>();
		var guids = new HashSet<string>(StringComparer.Ordinal);
		foreach (var placement in active)
		{
			if (!Guid.TryParseExact(placement.Key.AsSpan(4), "N", out var guid))
				throw new InvalidDataException($"A entidade {placement.Key} tem um identificador inválido.");
			if (!archetypes.TryGetValue(placement.ModelId, out var hashes) || hashes.Length != 1)
				throw new InvalidDataException($"O modelo {placement.ModelId} precisa de um arquétipo único no catálogo para exportar ao SixM.");
			AddEntity(guid.ToString("D"), "prop", placement.Position, placement.Rotation, $"joaat:0x{hashes[0]:x8}");
		}
		if (spawnPosition is Vector3 spawn)
			AddEntity(SpawnId(worldId), "spawn_point", spawn, Quaternion.Identity, null);

		var cellCounts = entities.GroupBy(e => (X: GetCell(e.transform.position[0]), Y: GetCell(e.transform.position[1]))).ToArray();
		if (cellCounts.Length > 4096 || cellCounts.Any(g => g.Key.X is < -1000000 or > 1000000 ||
			g.Key.Y is < -1000000 or > 1000000 || g.Count() > 16384))
			throw new InvalidDataException("A cena excede os limites de células do SixM World Package v1.");
		// SixM's cell rectangle is half-open. A cell that touches only the maximum
		// edge of the exported world is not a valid manifest cell.
		if (cellCounts.Any(g => (g.Key.X + 1) * CellSizeMetres <= exportMin[0] ||
			g.Key.X * CellSizeMetres >= exportMax[0] || (g.Key.Y + 1) * CellSizeMetres <= exportMin[1] ||
			g.Key.Y * CellSizeMetres >= exportMax[1]))
			throw new InvalidDataException("A cena contém objeto ou spawn na fronteira de uma célula fora dos limites do mapa após o arredondamento do SixM.");

		// The offline World Package schema allows more entities per cell than the
		// current dedicated server can advertise at once. NetHost drops a too-large
		// sixm:cell:enter event without splitting it; preflight the exact UTF-8 payload.
		// Coordinates are signed integers and every exported GUID is canonical ASCII.
		foreach (var cell in cellCounts)
		{
			int bytes = JsonSerializer.SerializeToUtf8Bytes(new[]
			{
				new { x = (int)cell.Key.X, y = (int)cell.Key.Y, entities = cell.Select(e => e.guid).ToArray() }
			}).Length;
			if (bytes > MaxCellEnterEventPayload)
				throw new InvalidDataException($"A célula ({cell.Key.X:0},{cell.Key.Y:0}) tem {cell.Count()} entidades e exige {bytes} bytes no evento sixm:cell:enter; o protocolo v1 aceita até {MaxCellEnterEventPayload}. Redistribua objetos entre células ou aguarde suporte a eventos segmentados no SixM.");
		}
		var scene = new
		{
			format = "sixm.world-scene",
			schema_version = 1,
			world_id = worldId,
			package_version = packageVersion,
			grid = new { cell_size_m = CellSizeMetres },
			bounds = new { min = exportMin, max = exportMax },
			dimensions = new[] { new { id = 0, name = "default" } },
			entities = entities.OrderBy(e => e.guid, StringComparer.Ordinal).ToArray()
		};
		WriteScene(path, scene);
		return entities.Count;

		void AddEntity(string guid, string kind, Vector3 position, Quaternion rotation, string archetype)
		{
			if (!IsFinite(position) || position.X < bounds.Minimum.X || position.X > bounds.Maximum.X ||
				position.Y < bounds.Minimum.Y || position.Y > bounds.Maximum.Y ||
				position.Z < bounds.Minimum.Z || position.Z > bounds.Maximum.Z)
				throw new InvalidDataException($"A entidade {guid} está fora dos limites do mapa.");
			double[] p = Coordinates(position);
			if (Enumerable.Range(0, 3).Any(i => p[i] < exportMin[i] || p[i] > exportMax[i]))
				throw new InvalidDataException($"A entidade {guid} está fora dos limites do mapa após o arredondamento do SixM.");
			double[] r = [rotation.X, rotation.Y, rotation.Z, rotation.W];
			double length = Math.Sqrt(r.Sum(v => v * v));
			if (!(length > 0) || !double.IsFinite(length))
				throw new InvalidDataException($"A entidade {guid} tem uma rotação inválida.");
			if (!guids.Add(guid))
				throw new InvalidDataException($"A cena repete o identificador {guid}.");
			entities.Add(new SceneEntity(guid, kind, 0, new SceneTransform(p,
				r.Select(v => Round(v / length, 6)).ToArray()), archetype));
		}
	}

	private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

	private static double[] Coordinates(Vector3 v) => [Round(v.X, 4), Round(v.Y, 4), Round(v.Z, 4)];

	private static double Round(double value, int places)
	{
		double rounded = Math.Round(value, places, MidpointRounding.AwayFromZero);
		return rounded == 0 ? 0 : rounded;
	}

	private static double GetCell(double coordinate) => Math.Floor(coordinate / CellSizeMetres);

	private static string SpawnId(string worldId)
	{
		byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"vanta.sixm/{worldId}/spawn"));
		hash[6] = (byte)(hash[6] & 0x0F | 0x80);
		hash[8] = (byte)(hash[8] & 0x3F | 0x80);
		return new Guid(hash.AsSpan(0, 16), bigEndian: true).ToString("D");
	}

	private static void WriteScene<T>(string path, T scene)
	{
		string target = Path.GetFullPath(path);
		if (!target.EndsWith(".sixm-scene.json", StringComparison.OrdinalIgnoreCase))
			throw new ArgumentException("Use a extensão .sixm-scene.json para exportar a cena.");

		string temporary = Path.Combine(Path.GetDirectoryName(target)!, $".vanta-sixm-{Guid.NewGuid():N}.tmp");
		bool created = false;
		try
		{
			using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
				created = true;
				JsonSerializer.Serialize(file, scene, JsonOptions);
				file.WriteByte((byte)'\n');
				file.Flush(flushToDisk: true);
			}
			File.Move(temporary, target, overwrite: true);
			created = false;
		}
		finally
		{
			if (created)
			{
				try { File.Delete(temporary); }
				catch (IOException) { }
				catch (UnauthorizedAccessException) { }
			}
		}
	}

	private sealed record SceneEntity(string guid, string kind, int dimension, SceneTransform transform,
		[property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
		string archetype);

	private sealed record SceneTransform(double[] position, double[] rotation);

	[GeneratedRegex(@"\A[a-z0-9][a-z0-9._-]{0,63}\z", RegexOptions.CultureInvariant)]
	private static partial Regex WorldIdPattern();

	[GeneratedRegex(@"\A(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\z", RegexOptions.CultureInvariant)]
	private static partial Regex PackageVersionPattern();
}
