using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Map;

namespace Vanta.Games.GTA6;

// Map lights from SixNG's `sixng lights` export (see Integration/Map/MapLights.cs). PROVISIONAL:
// intensity units and cone angles are not verified, so the feature is off by default.
public partial class GTA6Map
{
	public static Setting MapLightsSetting = Settings.Register("GTA6Map.MapLights", SettingType.Bool, false,
		"Show placed map lights from SixNG's lights/levels/world.jsonl (provisional: intensity and cone units unverified)");

	public static Setting MapLightsDistanceSetting = Settings.Register("GTA6Map.MapLightsDistance", SettingType.Float, 120f,
		"Metres around the camera in which map lights are placed");

	public static Setting MapLightsMaxSetting = Settings.Register("GTA6Map.MapLightsMax", SettingType.Int, 256,
		"Most map lights placed at once (nearest first)");

	public static Setting MapLightsIntensitySetting = Settings.Register("GTA6Map.MapLightsIntensity", SettingType.Float, 1f,
		"Multiplier on the exported light intensity (its unit is not verified)");

	private Task<MapLightGrid> _mapLightsLoad;
	private readonly Dictionary<MapLight, Entity> _mapLightEntities = new();
	private readonly List<MapLight> _mapLightScratch = new();
	private float _mapLightsIntensityBuilt = float.NaN;

	/// <summary>Number of map lights submitted in the last streaming pass.</summary>
	public int MapLightsSubmitted { get; private set; }

	private void StreamMapLights(Vector3 camera)
	{
		MapLightsSubmitted = 0;
		if (!MapLightsSetting.GetBool() || _dump == null)
			return;
		if (_mapLightsLoad == null)
		{
			string path = MapLightGrid.FindFile(_dump.Root);
			if (path == null)
			{
				_mapLightsLoad = Task.FromResult<MapLightGrid>(null);
				Console.Write("GTA6Map", "Map lights: no lights/levels/world.jsonl next to the dumps (run `sixng lights levels`).");
				return;
			}
			_mapLightsLoad = Task.Run(() =>
			{
				try
				{
					var grid = MapLightGrid.Load(path);
					Console.Write("GTA6Map", $"Map lights (provisional): {grid.Count} world lights, {grid.Skipped} skipped.");
					StreamUpdateRequest = true;
					return grid;
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
				{
					Console.Write("GTA6Map", $"Map lights: {ex.Message}");
					return null;
				}
			});
			return;
		}
		if (!_mapLightsLoad.IsCompletedSuccessfully || _mapLightsLoad.Result is not { } lights)
			return;

		float intensity = MathF.Max(0f, MapLightsIntensitySetting.GetFloat());
		if (intensity != _mapLightsIntensityBuilt)
		{
			_mapLightEntities.Clear();
			_mapLightsIntensityBuilt = intensity;
		}
		int hour = (int)MathF.Floor(((TimeOfDay % 24f) + 24f) % 24f);
		_mapLightScratch.Clear();
		lights.Query(camera, Math.Clamp(MapLightsDistanceSetting.GetFloat(), 10f, 1000f), _mapLightScratch);
		_mapLightScratch.Sort((a, b) => Vector3.DistanceSquared(a.Position, camera).CompareTo(Vector3.DistanceSquared(b.Position, camera)));
		int max = Math.Clamp(MapLightsMaxSetting.GetInt(), 0, 4096);
		foreach (var def in _mapLightScratch)
		{
			if (MapLightsSubmitted >= max)
				break;
			if (!def.IsOnAt(hour) || def.Range <= 0f)
				continue;
			if (!_mapLightEntities.TryGetValue(def, out var entity))
			{
				var light = CreateMapLight(def, intensity);
				if (light == null)
					continue;
				entity = new Entity(light, def.Position)
				{
					EditorLocked = true,
					DisablePhysics = true,
					StreamAutoCleanup = false,
				};
				entity.Level = this;
				_mapLightEntities[def] = entity;
			}
			entity.StreamingDistance = Vector3.Distance(def.Position, camera);
			StreamEntities.Add(entity);
			MapLightsSubmitted++;
		}
		// Drop entities of lights far outside the radius so the dictionary does not grow forever.
		if (_mapLightEntities.Count > max * 4)
		{
			var keep = new HashSet<MapLight>(_mapLightScratch);
			var stale = new List<MapLight>();
			foreach (var key in _mapLightEntities.Keys)
				if (!keep.Contains(key))
					stale.Add(key);
			foreach (var key in stale)
				_mapLightEntities.Remove(key);
		}
	}

	internal static Light CreateMapLight(MapLight def, float intensityScale)
	{
		var colour = def.Colour;
		float intensity = def.Intensity * intensityScale;
		float range = def.Range;
		float power = def.FalloffExponent > 0f ? def.FalloffExponent : 8f;
		Light light;
		switch (def.Type)
		{
			case 1:
				light = Light.CreatePoint(Vector3.Zero, colour, intensity, range, power);
				break;
			case 2:
			{
				var dir = SafeNormalize(def.Direction, -Vector3.UnitZ);
				var tx = SafeNormalize(def.Tangent - dir * Vector3.Dot(def.Tangent, dir), Perpendicular(dir));
				var ty = Vector3.Cross(dir, tx);
				float outer = Math.Clamp(def.ConeOuterDeg, 1f, 89f) * MathF.PI / 180f;
				float inner = Math.Clamp(def.ConeInnerDeg, 0f, def.ConeOuterDeg) * MathF.PI / 180f;
				light = Light.CreateSpot(Vector3.Zero, dir, tx, ty, colour, intensity, range, power, MathF.Min(inner, outer), outer);
				light.Params.CastShadows = false;
				break;
			}
			case 4:
			{
				var dir = SafeNormalize(def.Direction, Vector3.UnitZ);
				var tx = SafeNormalize(def.Tangent - dir * Vector3.Dot(def.Tangent, dir), Perpendicular(dir));
				light = Light.CreateCapsule(Vector3.Zero, def.Extents, dir, tx, Vector3.Cross(dir, tx), colour, intensity, range, power);
				break;
			}
			default:
				return null; // other types (SixNG "32 rare") are not mapped
		}
		light.Name = "map_light";
		return light;
	}

	private static Vector3 SafeNormalize(Vector3 v, Vector3 fallback)
	{
		float len = v.Length();
		return len > 1e-5f && float.IsFinite(len) ? v / len : fallback;
	}

	private static Vector3 Perpendicular(Vector3 d) =>
		Vector3.Normalize(MathF.Abs(d.Z) < 0.9f ? Vector3.Cross(d, Vector3.UnitZ) : Vector3.Cross(d, Vector3.UnitX));
}
