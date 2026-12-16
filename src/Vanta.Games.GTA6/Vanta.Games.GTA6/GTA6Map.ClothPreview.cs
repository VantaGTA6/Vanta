using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;
using Vanta.Games.GTA6.Integration.Physics;

namespace Vanta.Games.GTA6;

public partial class GTA6Map : IClothPreviewSession
{
	private ClothGridPreview _clothGridPreview;
	private Entity _clothPreviewDisplay;
	private (string ModelId, Piece Piece) _curtainPreview;

	Entity IClothPreviewSession.ClothPreviewOverlay => _clothPreviewDisplay;

	ClothPreviewStatus IClothPreviewSession.ShowClothPreview(Vector3 position, int steps, bool showSurface)
	{
		if (FileManager?.Folder is not { Length: > 0 } folder)
			throw new InvalidOperationException("O mapa base ainda está carregando.");
		var grid = _clothGridPreview ??= ClothGridPreview.Load(Path.Combine(folder, "packs.rpf"));
		var simulation = grid.CreateSimulation(new Vector3(0f, 0f, -9.81f));
		for (int i = 0; i < steps; i++)
			simulation.Step();

		var vertices = showSurface ? null : new ShapeVertex[grid.Constraints.Length * 2];
		var positions = simulation.Positions;
		float maxError = 0f;
		int vertex = 0;
		foreach (int index in grid.Constraints)
		{
			var edge = grid.Source.Edges[index];
			var a = positions[edge.A];
			var b = positions[edge.B];
			maxError = MathF.Max(maxError, MathF.Abs(Vector3.Distance(a, b) - edge.Rest) / edge.Rest);
			if (vertices != null)
			{
				var colour = grid.Pins.Contains(edge.A) && grid.Pins.Contains(edge.B) ? Colour.Orange : Colour.Cyan;
				vertices[vertex++] = new ShapeVertex(new Vector4(a, 1f), Vector3.UnitZ, colour);
				vertices[vertex++] = new ShapeVertex(new Vector4(b, 1f), Vector3.UnitZ, colour);
			}
		}

		var piece = showSurface ? CreateClothSurface(grid.Surface, positions)
			: Shape.CreateLineListPiece(vertices, "Prévia de tecido", lodDist: 100f);
		piece.GetFirstMesh().SetOverlayShader<OverlayShader>(ShaderBucket.Overlay3);
		ClearClothPreview();
		_clothPreviewDisplay = new Entity(piece, position) { Level = this, EditorLocked = true };
		return new ClothPreviewStatus(steps, positions.Length, grid.Constraints.Length, grid.Pins.Length,
			grid.Surface.Length, showSurface, positions[ClothGridPreview.FreeEdgeCentre], maxError);
	}

	private static Piece CreateClothSurface(ClothQuad[] quads, ReadOnlySpan<Vector3> positions)
	{
		// The editor overlay pass culls back faces. Cloth must be visible on both sides.
		var vertices = new ShapeVertex[quads.Length * 12];
		int start = 0;
		foreach (var (a, b, c, d) in quads)
		{
			WriteClothTriangle(vertices, start, positions[a], positions[b], positions[c]);
			WriteClothTriangle(vertices, start + 3, positions[a], positions[c], positions[d]);
			WriteClothTriangle(vertices, start + 6, positions[a], positions[c], positions[b]);
			WriteClothTriangle(vertices, start + 9, positions[a], positions[d], positions[c]);
			start += 12;
		}
		var shape = Shape.Create("Superfície de tecido", vertices, null);
		return new Piece("Superfície de tecido", 100f, shape) { ImmediateLoad = true };
	}

	private static void WriteClothTriangle(ShapeVertex[] vertices, int start, Vector3 a, Vector3 b, Vector3 c)
	{
		var cross = Vector3.Cross(b - a, c - a);
		var normal = cross.LengthSquared() > 1e-12f ? Vector3.Normalize(cross) : Vector3.UnitZ;
		var colour = Colour.Cyan;
		vertices[start] = new ShapeVertex(new Vector4(a, 1f), normal, colour);
		vertices[start + 1] = new ShapeVertex(new Vector4(b, 1f), normal, colour);
		vertices[start + 2] = new ShapeVertex(new Vector4(c, 1f), normal, colour);
	}

	void IClothPreviewSession.ClearClothPreview() => ClearClothPreview();

	CurtainPreviewStatus IClothPreviewSession.ShowCurtainPreview(int steps, string model, bool contact, bool surfaceContact, bool convexContact, bool useAuthoredMass)
	{
		if (FileManager?.Folder is not { Length: > 0 } folder)
			throw new InvalidOperationException("O mapa base ainda está carregando.");
		var asset = string.IsNullOrEmpty(model) ? CurtainMeshPreview.Curtains[0]
			: CurtainMeshPreview.Curtains.FirstOrDefault(c => c.Name.Equals(model, StringComparison.OrdinalIgnoreCase))
			?? throw new ArgumentException("Cortina sem vínculo de tecido validado.", nameof(model));
		var drawable = CurtainMeshPreview.LoadDrawable(folder, asset);
		if (drawable == null || drawable.Geometries.Count == 0)
			throw new InvalidDataException("Não foi possível abrir a malha original da cortina.");
		var interior = contact ? GetOrLoadInteriorFile(CurtainContact.InteriorId) : null;
		var colliders = interior != null ? CurtainContact.Load(folder, interior, asset.ModelId, convexContact) : Array.Empty<CurtainCollider>();
		var deltas = CurtainMeshPreview.Simulate(folder, asset, steps, colliders, out int contacts, useAuthoredMass);
		var (vertices, maximum, surfaceCorrections) = Gta6DrawableDecoder.DeformCurtain(drawable, deltas,
			surfaceContact ? colliders : ReadOnlySpan<CurtainCollider>.Empty);
		var piece = Gta6DrawableDecoder.BuildPiece(drawable, FileManager.TryLoadTextureByHash, FileManager.TexturesByHash)
			?? throw new InvalidDataException("Não foi possível preparar a malha da cortina para renderização.");
		_clothPreviewDisplay = null;
		_curtainPreview = (asset.ModelId, piece);
		StreamUpdateRequest = true;
		return new CurtainPreviewStatus(steps, vertices, maximum, asset.Name, colliders.Length, contacts, surfaceCorrections,
			colliders.Count(collider => collider.Planes != null), useAuthoredMass);
	}

	private void ClearClothPreview()
	{
		_clothPreviewDisplay = null;
		if (_curtainPreview.Piece != null)
			StreamUpdateRequest = true;
		_curtainPreview = default;
	}
}
