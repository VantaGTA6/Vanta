using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using Vanta.Core.Editor;

namespace Vanta.Core.Engine;

/// <summary>Where the camera is and where it looks (heading and pitch, as <see cref="Camera"/> keeps them).</summary>
public readonly record struct CameraView(Vector3 Position, Vector2 Rotation);

public enum MapPlaceKind { Saved, Point, Interior, Scene }

/// <summary>A place the camera can go to. <paramref name="Details"/>: the rooms of an interior.</summary>
public sealed record MapPlace(string Name, MapPlaceKind Kind, string Details, Vector3 Position, object Handle = null);

public enum MapChangeKind { Added, Changed, Deleted }

/// <summary>What a project does to one object. <paramref name="Moved"/> in metres.</summary>
public sealed record MapChange(string Key, string Name, string ModelId, MapChangeKind Kind, Vector3 Position, float Moved, bool Turned, bool Scaled);

/// <summary>Optional: the places of the loaded map and the changes of its project.</summary>
public interface IMapPlacesSession
{
	/// <summary>Interiors and mission scenes with a known place. Reads files: call it off the editor thread.</summary>
	IReadOnlyList<MapPlace> ListPlaces(CancellationToken cancellation);

	/// <summary>
	/// A spot inside an interior and the way to look from it, or null for a place seen from outside. A room the words name comes first. Reads files.
	/// </summary>
	(Vector3 Position, Vector3 Direction)? ViewInside(MapPlace place, IReadOnlyList<string> words);

	IReadOnlyList<MapChange> ListChanges();

	/// <summary>Puts objects back as the base map has them (those added go away), as one undo step (editor thread).</summary>
	int RevertChanges(EditorScene editor, IReadOnlyCollection<string> keys);
}

/// <summary>Coordinates as people write them, and the places the user keeps.</summary>
public static partial class MapPlaces
{
	[GeneratedRegex(@"vec(tor)?[234]|[xyzwh]\s*[=:]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex Words();
	[GeneratedRegex(@"^[\s,;(){}\[\]]*(?:([-+]?\d+(?:\.\d+)?)f?(?:[\s,;(){}\[\]]+|$)){3,4}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex Numbers();

	/// <summary>"x, y, z", "x y z", "vector3(x, y, z)", "{ x = 1, y = 2, z = 3 }"; a fourth number (heading) is left out.</summary>
	public static bool TryParsePoint(string text, out Vector3 point)
	{
		point = default;
		var match = Numbers().Match(Words().Replace(text ?? "", " "));
		if (!match.Success)
			return false;
		var n = match.Groups[1].Captures.Select(c => float.Parse(c.Value, NumberStyles.Float, CultureInfo.InvariantCulture)).ToArray();
		point = new Vector3(n[0], n[1], n[2]);
		return n.All(v => float.IsFinite(v) && MathF.Abs(v) < 100_000f);
	}

	public static string PointText(Vector3 p) => string.Create(CultureInfo.InvariantCulture, $"{p.X:0.00}, {p.Y:0.00}, {p.Z:0.00}");

	private sealed record Kept(string Name, float[] At);

	public static List<(string Name, CameraView View)> ReadSaved(string text)
	{
		try
		{
			return (JsonSerializer.Deserialize<List<Kept>>(string.IsNullOrWhiteSpace(text) ? "[]" : text) ?? [])
				.Where(k => k is { Name.Length: > 0 } && ViewOf(k.At) != null)
				.Select(k => (k.Name, ViewOf(k.At).Value)).ToList();
		}
		catch (JsonException) { return []; }
	}

	public static string WriteSaved(IEnumerable<(string Name, CameraView View)> places) =>
		JsonSerializer.Serialize(places.Select(p => new Kept(p.Name, NumbersOf(p.View))));

	/// <summary>Position, heading and pitch: a view as it is kept in the settings.</summary>
	public static float[] NumbersOf(CameraView view) => [view.Position.X, view.Position.Y, view.Position.Z, view.Rotation.X, view.Rotation.Y];

	public static CameraView? ViewOf(float[] at) => at is { Length: 5 } && at.All(float.IsFinite)
		? new CameraView(new(at[0], at[1], at[2]), new(at[3], at[4])) : null;

	/// <summary>
	/// Inside the largest room, at eye height, a third of the way along it and looking down its length: the middle is often taken by furniture.
	/// </summary>
	public static (Vector3 Position, Vector3 Direction)? Inside(IReadOnlyList<IndoorSpace> rooms)
	{
		static Vector3 Size(IndoorSpace r) => r.Max - r.Min;
		var fit = rooms.Where(r => Size(r) is { X: > 0.5f, Y: > 0.5f, Z: > 0.5f }).ToList();
		if (fit.Count == 0)
			return null;
		var room = fit.MaxBy(r => Size(r).X * Size(r).Y);
		var size = Size(room);
		var along = size.X >= size.Y ? Vector3.UnitX : Vector3.UnitY;
		var local = (room.Min + room.Max) * 0.5f - along * (MathF.Max(size.X, size.Y) / 6f);
		local.Z = room.Min.Z + MathF.Min(1.65f, size.Z * 0.6f);
		return (room.Position + Vector3.Transform(local, room.Rotation), Vector3.Transform(along, room.Rotation));
	}

	/// <summary>The rooms whose names have one of the words, or all of them when none does.</summary>
	public static IReadOnlyList<IndoorSpace> Named(IReadOnlyList<IndoorSpace> rooms, IReadOnlyList<string> names, IReadOnlyList<string> words)
	{
		var named = rooms.Where((_, i) => i < names.Count && words.Any(w => RoomWords([names[i]]).Contains(w, StringComparison.OrdinalIgnoreCase))).ToList();
		return named.Count > 0 ? named : rooms;
	}

	/// <summary>"room_retail_1", "room_retail_2", "3a378850" → "retail".</summary>
	public static string RoomWords(IEnumerable<string> rooms) => string.Join(", ", rooms
		.Where(r => !string.IsNullOrEmpty(r) && !(r.Length == 8 && r.All(char.IsAsciiHexDigit)))
		.Select(r => TrailingNumber().Replace(r.ToLowerInvariant().Replace("room_", ""), "").Replace('_', ' ').Trim())
		.Where(r => r.Length > 0).Distinct());

	[GeneratedRegex(@"[_ ]?\d+$")]
	private static partial Regex TrailingNumber();
}
