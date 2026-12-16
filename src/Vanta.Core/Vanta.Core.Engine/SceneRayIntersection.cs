using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public class SceneRayIntersection
{
	public Ray Ray;

	public SceneRayIntersectionMode Mode;

	public SceneViewProjection CurrentHitProjection;

	public Entity CurrentHitEntity;

	public Piece CurrentHitPiece;

	public Light CurrentHitLight;

	public Model CurrentHitModel;

	public Mesh CurrentHitMesh;

	public Bone CurrentHitBone;

	public Ray CurrentHitRay;

	public int CurrentHitEntityInst = -1;

	public int CurrentHitModelInst = -1;

	public int CurrentHitMeshFaceID = -1;

	public int CurrentHitMeshEdgeID = -1;

	public int CurrentHitMeshVertexID = -1;

	public int CurrentHitMeshPolygonID = -1;

	public float CurrentHitDist = float.MaxValue;

	public float VertexHitDist;

	public float EdgeHitDist;

	public float MinHitDist;

	public float MaxHitDist = float.MaxValue;

	public bool CanHitInstances = true;

	public void Reset()
	{
		Mode = SceneRayIntersectionMode.Mesh;
		CurrentHitProjection = null;
		CurrentHitEntity = null;
		CurrentHitPiece = null;
		CurrentHitLight = null;
		CurrentHitModel = null;
		CurrentHitMesh = null;
		CurrentHitBone = null;
		CurrentHitRay = default;
		CurrentHitEntityInst = -1;
		CurrentHitModelInst = -1;
		CurrentHitMeshFaceID = -1;
		CurrentHitMeshEdgeID = -1;
		CurrentHitMeshVertexID = -1;
		CurrentHitMeshPolygonID = -1;
		CurrentHitDist = float.MaxValue;
		VertexHitDist = 0f;
		EdgeHitDist = 0f;
		MinHitDist = 0f;
		MaxHitDist = float.MaxValue;
	}

	public void ResetMeshIDs()
	{
		CurrentHitMeshFaceID = -1;
		CurrentHitMeshEdgeID = -1;
		CurrentHitMeshVertexID = -1;
		CurrentHitMeshPolygonID = -1;
	}

	public Vector3 GetHitPosition()
	{
		return Ray.Position + Ray.Direction * CurrentHitDist;
	}

	public Vector3 GetHitNormal()
	{
		Vector3 v = GetLocalHitNormal();
		if (CurrentHitBone != null)
		{
			v = Vector3.Normalize(CurrentHitBone.AnimTransform.MultiplyRot(in v));
		}
		if (CurrentHitEntity != null)
		{
			CurrentHitEntity.GetTransform(CurrentHitEntityInst, out var _, out var ori, out var _);
			v = Vector3.Normalize(ori.Multiply(in v));
		}
		return v;
	}

	public Vector3 GetLocalHitPosition()
	{
		return CurrentHitRay.Position + CurrentHitRay.Direction * CurrentHitDist;
	}

	public Vector3 GetLocalHitNormal()
	{
		if (CurrentHitModelInst >= 0)
		{
			return Vector3.Zero;
		}
		if (CurrentHitMeshFaceID < 0)
		{
			return Vector3.Zero;
		}
		if (CurrentHitMesh == null)
		{
			return Vector3.Zero;
		}
		CurrentHitMesh.GetTriangleNormal(CurrentHitMeshFaceID, out var n);
		return n;
	}
}
