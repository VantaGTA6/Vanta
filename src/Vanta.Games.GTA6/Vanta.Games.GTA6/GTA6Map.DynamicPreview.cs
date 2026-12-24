using System;
using System.Numerics;
using System.Threading;
using BepuUtilities;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Core.Physics;
using Vanta.Games.GTA6.Integration.Map;

namespace Vanta.Games.GTA6;

public partial class GTA6Map : IMapPhysicsPreviewSession
{
	internal const string DynamicPreviewModelId = "levels.rpf@104a6d6010";
	internal const string BeachBallPreviewModelId = "levels.rpf@10470be010";
	internal const string MedicalBoxPreviewModelId = "levels.rpf@10282b1010";
	internal const string EcolaBottlePreviewModelId = "levels.rpf@fe26e2010";
	internal const string SnackBagPreviewModelId = "levels.rpf@fe242f010";
	private readonly bool _previewEditableDynamics =
		Environment.GetEnvironmentVariable("VANTA_PREVIEW_EDITABLE_DYNAMIC_COLLISION") == "1";
	private DynamicPreview _dynamicPreview;

	private sealed record DynamicPreview(EditablePlacement Author, MapEditPlacement AuthoredPlacement,
		EditorScene Editor, Camera Camera, Entity Body, Entity Display, bool AuthorWasEnabled);

	internal static bool SupportsDynamicPreview(string modelId) => DynamicPreviewBoundType(modelId).HasValue;

	private static Gta6BoundType? DynamicPreviewBoundType(string modelId) => modelId?.ToLowerInvariant() switch
	{
		DynamicPreviewModelId or BeachBallPreviewModelId => Gta6BoundType.Sphere,
		MedicalBoxPreviewModelId or SnackBagPreviewModelId => Gta6BoundType.Box,
		EcolaBottlePreviewModelId => Gta6BoundType.Capsule,
		_ => null,
	};

	internal static Collider DecodeDynamicPreviewBounds(string modelId, Gta6DecodedBound bounds)
	{
		var expected = DynamicPreviewBoundType(modelId);
		return expected.HasValue && bounds is { Type: Gta6BoundType.Composite, Children.Count: 1 }
			&& bounds.Children[0].Type == expected ? bounds.ToEngineCollider() : null;
	}

	bool IMapPhysicsPreviewSession.PhysicsPreviewAvailable => _previewEditableDynamics;

	MapPhysicsPreviewStatus IMapPhysicsPreviewSession.PhysicsPreviewStatus
	{
		get
		{
			if (_dynamicPreview is not { } preview)
				return null;
			var body = preview.Body;
			var collider = body.Piece.Collider;
			new PhysicsObjectRef(body, collider).SyncToPhysics(out var state);
			return new(preview.AuthoredPlacement.Key, body.Position, body.Velocity, state.Position,
				collider.ColliderType.ToString(), collider.PartSize,
				collider.ColliderType is ColliderType.Sphere or ColliderType.Capsule ? collider.PartSize.X : null);
		}
	}

	void IMapPhysicsPreviewSession.StartPhysicsPreview(EditorScene editor)
	{
		if (!_previewEditableDynamics || PhysicsSim == null || !LevelPhysics.Running.GetBool())
			throw new InvalidOperationException("A prévia de física dinâmica está indisponível.");
		if (editor?.CurrentSelection?.Items is not { Length: 1 } items
			|| items[0].Type != EditorSelectionType.Entity || items[0].InstanceID >= 0
			|| items[0].Entity is not EditablePlacement author || !Owns(author)
			|| editor.CurrentPlayer?.Camera is not { } camera)
			throw new InvalidOperationException("Selecione um único objeto compatível adicionado ao projeto.");
		var state = Volatile.Read(ref _editState);
		if (!state.Placements.TryGetValue(author.Key, out var placement)
			|| placement.Deleted || !IsNewPlacement(author.Key) || !SupportsDynamicPreview(placement.ModelId)
			|| Vector3.Distance(camera.Position, placement.Position) > StreamPhysicsRange)
			throw new InvalidOperationException("Use um dos modelos compatíveis adicionados ao projeto, perto da câmera.");
		if (_dynamicPreview is { } active && active.Author == author && active.AuthoredPlacement == placement)
			return;
		if (author.Piece is not { } piece || CreateDynamicPreviewCollider(piece.Collider, placement.Scale) is not { } collider)
			throw new InvalidOperationException("Use uma escala positiva compatível com o colisor do modelo. Esferas e cápsulas exigem escala uniforme.");

		if (!IsWorldCollisionReady(placement.Position, collider))
			throw new InvalidOperationException("A colisão regional desta posição ainda não está disponível. Aguarde o carregamento antes de simular.");

		StopDynamicPreview();
		var body = new Entity(new Piece { Collider = collider }, placement.Position, placement.Rotation)
		{
			Level = this,
			PhysicsType = PhysicsObjectType.Dynamic,
		};
		var display = new Entity(piece, placement.Position, placement.Rotation, placement.Scale)
		{
			Name = author.Name,
			DisablePhysics = true,
			EditorLocked = true,
		};
		Add(display, temp: true);
		PhysicsSim.Add(body);
		// Physics and rendering use temporary entities. Edits still target the authored placement.
		_dynamicPreview = new DynamicPreview(author, placement, editor, camera, body, display, author.Enabled);
		author.Enabled = false;
	}

	void IMapPhysicsPreviewSession.StopPhysicsPreview() => StopDynamicPreview();

	private void StopDynamicPreview()
	{
		if (_dynamicPreview is not { } preview)
			return;
		_dynamicPreview = null;
		preview.Author.Enabled = preview.AuthorWasEnabled;
		Remove(preview.Display);
		PhysicsSim?.Remove(preview.Body);
	}

	public override void Update(float elapsed)
	{
		if (_dynamicPreview is { } preview)
		{
			var state = Volatile.Read(ref _editState);
			if (state.Generation != preview.Author.Generation
				|| !state.Placements.TryGetValue(preview.Author.Key, out var current)
				|| current != preview.AuthoredPlacement || !LevelPhysics.Running.GetBool()
				|| preview.Editor.CurrentPlayer?.Mode != PlayerMode.Editor || preview.Editor.CurrentScene != Scene
				|| Vector3.Distance(preview.Camera.Position, preview.Body.Position) > StreamPhysicsRange)
				StopDynamicPreview();
			else if (!IsWorldCollisionReady(preview.Body.Position, preview.Body.Piece.Collider))
			{
				// Restore the authored placement rather than simulating motion through a
				// temporarily unloaded regional collision surface.
				StopDynamicPreview();
				Console.Write("GTA6Map", "Prévia de física encerrada: colisão regional indisponível.");
			}
		}

		UpdatePropAnimations();
		base.Update(elapsed);

		if (_dynamicPreview is { } updated)
			updated.Display.SetTransform(updated.Body.Position, updated.Body.Orientation);
	}

	internal static Collider CreateDynamicPreviewCollider(Collider source, float scale = 1f) =>
		CreateDynamicPreviewCollider(source, new Vector3(scale));

	internal static Collider CreateDynamicPreviewCollider(Collider source, Vector3 scale)
	{
		if (source is not { ColliderType: ColliderType.Compound, CompoundParts.Length: 1 }
			|| source.CompoundParts[0] is not { ColliderType: ColliderType.Sphere or ColliderType.Box or ColliderType.Capsule } part
			|| !(scale.X > 0f && scale.Y > 0f && scale.Z > 0f && float.IsFinite(scale.LengthSquared())))
			return null;

		var partScale = scale;
		var mass = part.Mass * scale.X * scale.Y * scale.Z;
		var transform = part.PartTransform;
		transform.Translation *= scale;
		if (!(mass > 0f && float.IsFinite(mass) && float.IsFinite(transform.Translation.LengthSquared())))
			return null;

		if (scale != new Vector3(scale.X))
		{
			if (part.ColliderType != ColliderType.Box)
				return null;

			var rotation = part.Orientation;
			var x = Vector3.Transform(Vector3.UnitX, rotation) * scale;
			var y = Vector3.Transform(Vector3.UnitY, rotation) * scale;
			var z = Vector3.Transform(Vector3.UnitZ, rotation) * scale;
			partScale = new Vector3(x.Length(), y.Length(), z.Length());
			if (!(partScale.X > 0f && partScale.Y > 0f && partScale.Z > 0f && float.IsFinite(partScale.LengthSquared())))
				return null;

			// The primitive box is exact when the transformed edges remain orthogonal.
			const float tolerance = 0.00001f;
			var axisX = x / partScale.X;
			var axisY = y / partScale.Y;
			var axisZ = z / partScale.Z;
			if (!(MathF.Abs(Vector3.Dot(axisX, axisY)) < tolerance
				&& MathF.Abs(Vector3.Dot(axisY, axisZ)) < tolerance
				&& MathF.Abs(Vector3.Dot(axisZ, axisX)) < tolerance))
				return CreateDynamicBoxHull(part, scale, mass, x * part.PartSize.X, y * part.PartSize.Y, z * part.PartSize.Z);
		}
		var size = part.PartSize * partScale;
		var margin = part.SpeculativeMargin * MathF.Min(partScale.X, MathF.Min(partScale.Y, partScale.Z));
		if (!(size.X > 0f && size.Y > 0f && size.Z > 0f && float.IsFinite(size.LengthSquared())
			&& margin >= 0f && float.IsFinite(margin)))
			return null;

		var collider = new Collider(part.ColliderType)
		{
			PartSize = size,
			PartTransform = transform,
			SpeculativeMargin = margin,
			Mass = mass,
		};
		collider.ComputeBodyInertia();
		return HasUsableInertia(collider) ? collider : null;
	}

	private static Collider CreateDynamicBoxHull(Collider box, Vector3 scale, float mass, Vector3 x, Vector3 y, Vector3 z)
	{
		var size = Vector3.Abs(x) + Vector3.Abs(y) + Vector3.Abs(z);
		float margin = box.SpeculativeMargin * MathF.Min(scale.X, MathF.Min(scale.Y, scale.Z));
		if (!(box.PartSize.X > 0f && box.PartSize.Y > 0f && box.PartSize.Z > 0f
			&& float.IsFinite(size.LengthSquared()) && margin >= 0f && float.IsFinite(margin)))
			return null;

		// Each full edge contributes edge*edge^T/12 to the covariance
		// of the uniform solid about its center.
		var columnX = new Vector3(x.X, y.X, z.X);
		var columnY = new Vector3(x.Y, y.Y, z.Y);
		var columnZ = new Vector3(x.Z, y.Z, z.Z);
		float factor = mass / 12f;
		var inertia = new Symmetric3x3
		{
			XX = factor * (columnY.LengthSquared() + columnZ.LengthSquared()),
			YY = factor * (columnX.LengthSquared() + columnZ.LengthSquared()),
			ZZ = factor * (columnX.LengthSquared() + columnY.LengthSquared()),
			YX = -factor * Vector3.Dot(columnX, columnY),
			ZX = -factor * Vector3.Dot(columnX, columnZ),
			ZY = -factor * Vector3.Dot(columnY, columnZ),
		};
		Symmetric3x3.Invert(in inertia, out var inverseInertia);
		var hull = CreateScaledBoxHull(box, scale);
		hull.PartSize = size;
		hull.Mass = mass;
		hull.SpeculativeMargin = margin;
		hull.BodyInertia.InverseMass = 1f / mass;
		hull.BodyInertia.InverseInertiaTensor = inverseInertia;
		return HasUsableInertia(hull) ? hull : null;
	}

	private static bool HasUsableInertia(Collider collider)
	{
		var inertia = collider.BodyInertia.InverseInertiaTensor;
		return float.IsFinite(collider.BodyInertia.InverseMass)
			&& inertia.XX > 0f && inertia.YY > 0f && inertia.ZZ > 0f
			&& float.IsFinite(inertia.XX + inertia.YY + inertia.ZZ)
			&& float.IsFinite(inertia.YX + inertia.ZX + inertia.ZY);
	}
}
