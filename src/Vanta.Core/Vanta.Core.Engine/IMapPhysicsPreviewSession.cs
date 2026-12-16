using System.Numerics;
using Vanta.Core.Editor;

namespace Vanta.Core.Engine;

public interface IMapPhysicsPreviewSession
{
	bool PhysicsPreviewAvailable { get; }
	MapPhysicsPreviewStatus PhysicsPreviewStatus { get; }
	void StartPhysicsPreview(EditorScene editor);
	void StopPhysicsPreview();
}

public sealed record MapPhysicsPreviewStatus(string PlacementKey, Vector3 Position, Vector3 Velocity,
	Vector3 CollisionCenter, string CollisionShape, Vector3 CollisionSize, float? CollisionRadius);
