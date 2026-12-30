using System;
using System.Linq;
using System.Numerics;
using System.Threading;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Games.GTA6.Integration.Map;

namespace Vanta.Games.GTA6;

/// <summary>More of the selected objects, and the selected objects back to how the base map has them.</summary>
public partial class GTA6Map : IMapArrangeSession
{
	private static readonly BoundingBox UnknownBox = new(new Vector3(-0.5f), new Vector3(0.5f));

	public MapSelectionShape DescribeSelection(EditorScene editor)
	{
		if (GetEditableSelection(editor) is not { } selected)
			return null;
		var axes = selected[0].Rotation;
		var boxes = editor.CurrentSelection.Items.Select(item => (item.Entity.Piece?.BoundingBox ?? UnknownBox,
			new Transform(item.Entity.Position, item.Entity.Orientation, item.Entity.Scale)));
		var right = Vector3.Cross(editor.CurrentPlayer?.Camera?.ViewDirection ?? Vector3.UnitY, Vector3.UnitZ);
		var (side, back) = MapArrange.Side(axes, right.LengthSquared() > 1e-6f ? Vector3.Normalize(right) : Vector3.UnitX);
		return new MapSelectionShape(selected[0].Name ?? selected[0].ModelId, selected.Length, MapArrange.Size(boxes, axes), axes, side, back);
	}

	public bool PlaceMore(EditorScene editor) =>
		GetEditableSelection(editor) is { } selected && editor.CurrentPlayer != null
		&& BeginGhost(editor, selected[0].ModelId, selected[0].Name, selected[0].Rotation, selected[0].Scale);

	public int Repeat(EditorScene editor, MapRepeat repeat)
	{
		if (GetEditableSelection(editor) is not { } selected)
			return 0;
		if (repeat.Copies * selected.Length > MapArrange.MaxObjects)
			throw new InvalidOperationException($"São objetos demais de uma vez. O limite é {MapArrange.MaxObjects}.");
		var copies = selected.SelectMany(placement => MapArrange.Row(new Transform(placement.Position, placement.Rotation, placement.Scale),
			selected[0].Position, selected[0].Rotation, repeat).Select(to => placement with { Position = to.Position, Rotation = to.Orientation })).ToArray();
		return copies.Length > 0 && CreatePlacementCopies(editor, copies, Vector3.Zero) ? copies.Length : 0;
	}

	public int SelectNear(EditorScene editor, float radius, bool sameModel)
	{
		if (GetEditableSelection(editor) is not { } selected)
			return 0;
		var models = selected.Select(p => p.ModelId).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var centres = selected.Select(p => p.Position).ToArray();
		var near = (RenderData?.Entities ?? []).OfType<EditablePlacement>().Where(e => Owns(e) && !e.Accepted.Deleted && !e.EditorLocked)
			.Where(e => sameModel
				? models.Contains(e.ModelId) && EditorArea.Within([e.Position], centres, radius)
				: e.Piece != null && EditorArea.Within(EditorArea.Corners(e.Piece.BoundingBox, new Transform(e.Position, e.Orientation, e.Scale)), centres, radius))
			// The nearest first: when there are too many, those stay.
			.OrderBy(e => centres.Min(c => Vector3.DistanceSquared(c, e.Position))).ToArray();
		return editor.SelectEntities(near, add: true);
	}

	public int RevertSelection(EditorScene editor)
	{
		if (GetEditableSelection(editor) is not { } selected)
			return 0;
		return RevertChanges(editor, selected.Select(p => p.Key).Where(key => !IsNewPlacement(key)).ToList());
	}
}
