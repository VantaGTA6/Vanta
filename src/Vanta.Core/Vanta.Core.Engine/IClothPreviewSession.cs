using System.Numerics;

namespace Vanta.Core.Engine;

public interface IClothPreviewSession
{
	Entity ClothPreviewOverlay { get; }
	ClothPreviewStatus ShowClothPreview(Vector3 position, int steps, bool showSurface);
	CurtainPreviewStatus ShowCurtainPreview(int steps, string model, bool contact, bool surfaceContact, bool convexContact, bool useAuthoredMass);
	void ClearClothPreview();
}

public sealed record ClothPreviewStatus(int Steps, int Particles, int Constraints, int PinnedParticles, int SurfaceFaces, bool ShowSurface,
	Vector3 FreeEdgePosition, float MaximumRelativeError);

public sealed record CurtainPreviewStatus(int Steps, int Vertices, float MaximumDisplacement, string Model, int Colliders, int Contacts, int SurfaceCorrections, int ConvexColliders, bool AuthoredMass);
