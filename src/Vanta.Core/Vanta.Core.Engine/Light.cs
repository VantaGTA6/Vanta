using System.ComponentModel;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class Light : BaseObject, MetaNode
{
	public LightParams Params;

	public BoundingBox BoundingBox;

	public Entity Entity;

	public Piece Piece;

	public Light PieceLight;

	public Shader Shader = CoreShaders.Get<LightShader>();

	public SceneView SceneView;

	public bool StreamStaticShadowmap;

	public bool StreamUpdateShadowmap;

	public bool DisableSelfShadow;

	public string Group;

	private static Shape SpotMesh;

	private static Shape PointMesh;

	private static Shape CapsuleMesh;

	private static Piece SpotPiece;

	private static Piece PointPiece;

	private static Piece CapsulePiece;

	public void GetTransform(out Vector3 pos, out Quaternion ori, out Vector3 sca)
	{
		pos = Params.Position;
		ori = Quaternion.Identity;
		sca = Vector3.One;
	}

	public void SetTransform(in Vector3 pos, in Quaternion ori, in Vector3 sca)
	{
	}

	public void GetAnimatedBasis(bool worldSpace, out Vector3 pos, out Vector3 dir, out Vector3 tan)
	{
		Entity entity = Entity;
		Matrix3x4[] array = (entity?.Skeleton ?? entity?.Piece?.Skeleton)?.BoneTransforms;
		int boneIndex = Params.BoneIndex;
		pos = Params.Position;
		dir = Params.Direction;
		tan = Params.TangentX;
		if (Params.UseBone && array != null && boneIndex >= 0 && boneIndex < array.Length)
		{
			Matrix3x4 matrix3x = array[boneIndex];
			pos = matrix3x.Transform(in pos);
			dir = matrix3x.Rotate(in dir);
			tan = matrix3x.Rotate(in tan);
		}
		if (worldSpace && entity != null)
		{
			pos = entity.WorldTransform.MultiplyW(in pos);
			dir = entity.WorldTransform.MultiplyRot(in dir);
			tan = entity.WorldTransform.MultiplyRot(in tan);
		}
	}

	public void UpdateBoundingBox()
	{
		BoundingBox = Params.GetBoundingBox();
	}

	public void EnsureSceneView(Scene scene, Level level)
	{
		if (SceneView == null && (Params.CastShadows || Params.Type == LightType.Ambient))
		{
			switch (Params.Type)
			{
			case LightType.Ambient:
				SceneView = SceneView.CreateEnviromap(scene, this);
				break;
			case LightType.Directional:
				SceneView = SceneView.CreateCSMShadowmap(scene, this);
				break;
			case LightType.Spot:
				SceneView = SceneView.CreateSpotShadowmap(scene, this, level);
				break;
			case LightType.Point:
			case LightType.Capsule:
				break;
			}
		}
	}

	public bool RayIntersect(SceneRayIntersection ri)
	{
		return Params.RayIntersect(ri);
	}

	public static Light CreateAmbient(bool envmap, Vector3 c0up, Vector3 c0dn, Vector3 c1up, Vector3 c1dn, float intensity)
	{
		Light light = new Light();
		light.Params.Type = LightType.Ambient;
		light.Params.Intensity = intensity;
		light.Params.UseEnvironmentMap = envmap;
		light.Params.Colour1 = c0up;
		light.Params.Colour2 = c0dn;
		light.Params.Colour3 = c1up;
		light.Params.Colour4 = c1dn;
		light.UpdateBoundingBox();
		return light;
	}

	public static Light CreateDirectional(Vector3 dir, Vector3 colour, Vector3 ambient, float intensity)
	{
		Light light = new Light();
		light.Params.Type = LightType.Directional;
		light.Params.Direction = dir;
		light.Params.Colour1 = colour;
		light.Params.Colour2 = ambient;
		light.Params.Intensity = intensity;
		light.Params.CastShadows = true;
		light.UpdateBoundingBox();
		return light;
	}

	public static Light CreateSpot(Vector3 pos, Vector3 dir, Vector3 tx, Vector3 ty, Vector3 colour, float intensity, float range, float power, float innerAngle, float outerAngle)
	{
		Light light = new Light();
		light.Params.Type = LightType.Spot;
		light.Params.Position = pos;
		light.Params.Direction = dir;
		light.Params.TangentX = tx;
		light.Params.TangentY = ty;
		light.Params.Colour1 = colour;
		light.Params.Intensity = intensity;
		light.Params.Range = range;
		light.Params.Power = power;
		light.Params.Angle1 = innerAngle;
		light.Params.Angle2 = outerAngle;
		light.Params.CastShadows = true;
		light.Params.ShadowNearClip = range * 0.001f;
		light.UpdateBoundingBox();
		return light;
	}

	public static Light CreatePoint(Vector3 pos, Vector3 colour, float intensity, float range, float power)
	{
		Light light = new Light();
		light.Params.Type = LightType.Point;
		light.Params.Position = pos;
		light.Params.Colour1 = colour;
		light.Params.Intensity = intensity;
		light.Params.Range = range;
		light.Params.Power = power;
		light.UpdateBoundingBox();
		return light;
	}

	public static Light CreateCapsule(Vector3 pos, Vector3 ext, Vector3 dir, Vector3 tx, Vector3 ty, Vector3 colour, float intensity, float range, float power)
	{
		Light light = new Light();
		light.Params.Type = LightType.Capsule;
		light.Params.Extents = ext;
		light.Params.Position = pos;
		light.Params.Direction = dir;
		light.Params.TangentX = tx;
		light.Params.TangentY = ty;
		light.Params.Colour1 = colour;
		light.Params.Intensity = intensity;
		light.Params.Range = range;
		light.Params.Power = power;
		light.UpdateBoundingBox();
		return light;
	}

	public virtual Light Clone()
	{
		return MemberwiseClone() as Light;
	}

	public static Shape GetSpotMesh()
	{
		if (SpotMesh == null)
		{
			SpotMesh = Shape.CreateConeLight();
		}
		return SpotMesh;
	}

	public static Shape GetPointMesh()
	{
		if (PointMesh == null)
		{
			PointMesh = Shape.CreateSphere(4, invert: true);
		}
		return PointMesh;
	}

	public static Shape GetCapsuleMesh()
	{
		if (CapsuleMesh == null)
		{
			CapsuleMesh = Shape.CreateCapsule(5);
		}
		return CapsuleMesh;
	}

	public static Piece GetSpotPiece()
	{
		if (SpotPiece == null)
		{
			SpotPiece = new Piece(GetSpotMesh());
		}
		return SpotPiece;
	}

	public static Piece GetPointPiece()
	{
		if (PointPiece == null)
		{
			PointPiece = new Piece(GetPointMesh());
		}
		return PointPiece;
	}

	public static Piece GetCapsulePiece()
	{
		if (CapsulePiece == null)
		{
			CapsulePiece = new Piece(GetCapsuleMesh());
		}
		return CapsulePiece;
	}

	public virtual void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		Group = reader.ReadString("@Group");
		Params = reader.ReadStructProc<LightParams>();
		Params.Type = reader.ReadEnum("@Type", Params.Type);
		Params.Colour1 = reader.ReadVector3("Colour", in Params.Colour1);
		if (Params.Colour1 == default(Vector3))
		{
			Params.Colour1 = Vector3.One;
		}
		if (Params.Type == LightType.Ambient)
		{
			Params.Type = LightType.Spot;
		}
		if (Params.Type == LightType.Spot)
		{
			Params.CastShadows = reader.ReadBool("CastShadows", def: true);
			Params.ShadowNearClip = reader.ReadSingle("ShadowNearClip", Params.Range * 0.001f);
		}
		UpdateBoundingBox();
	}

	public virtual void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteString("@Group", Group);
		writer.WriteEnum("@Type", in Params.Type);
		writer.WriteVector3("Colour", in Params.Colour1);
		writer.WriteStructFields(in Params);
	}

	public static Light[] Instantiate(Light[] lightDefs, Entity ent, Piece piece)
	{
		Light[] array = new Light[lightDefs.Length];
		for (int i = 0; i < lightDefs.Length; i++)
		{
			Light light = lightDefs[i]?.Clone();
			if (light != null)
			{
				light.Entity = ent;
				light.Piece = piece;
				array[i] = light;
			}
		}
		return array;
	}

	public override string ToString()
	{
		return $"{Name} : {Group} : {Params.Type}";
	}
}
