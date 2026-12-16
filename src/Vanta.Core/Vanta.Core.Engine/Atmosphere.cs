using System;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;

namespace Vanta.Core.Engine;

public class Atmosphere : Model
{
	public AtmosphereParams Params;

	public AtmosphereLightSource[] LightSources;

	public AtmosphereShadowSphere[] ShadowSpheres;

	public AtmosphereShadowRing[] ShadowRings;

	public AtmospherePostPass[] PostPasses;

	private Mesh QuadMesh = Shape.CreateQuad(signed: true, invert: true);

	public Atmosphere()
	{
		Mesh quadMesh = QuadMesh;
		quadMesh.SetCoreShader<AtmosphereShader>(ShaderBucket.Atmosphere);
		Meshes = new Mesh[1] { quadMesh };
		Name = "Atmosphere";
	}

	public static Atmosphere CreateEarthLike(float innerRad, float outerRad)
	{
		Atmosphere atmosphere = new Atmosphere();
		atmosphere.Params.AtmosphereInnerRad = innerRad;
		atmosphere.Params.AtmosphereOuterRad = outerRad;
		atmosphere.Params.AtmosphereBrightness = 4f;
		atmosphere.Params.AtmosphereOpacity = 1f;
		atmosphere.Params.AtmosphereColour = new Vector4(5.602f, 9.478f, 19.646f, 1f);
		atmosphere.Params.AtmosphereK.X = 8f;
		atmosphere.Params.AtmosphereK.Y = 7f;
		atmosphere.Params.AtmosphereK.Z = 0f;
		atmosphere.Params.AtmosphereK.W = 0f;
		atmosphere.Params.AtmosphereG = new Vector4(-0.95f);
		atmosphere.Params.AtmosphereKEStar = new Vector4(2f / atmosphere.Params.AtmosphereK.X, 2f / atmosphere.Params.AtmosphereK.Y, 0f, 0f);
		Vector4 vector = new Vector4(-Vector3.Normalize(new Vector3(0.9f, 0.7f, -1f)), 0f);
		atmosphere.LightSources = new AtmosphereLightSource[2]
		{
			new AtmosphereLightSource
			{
				Direction = vector,
				Colour = new Vector4(3f, 3f, 3f, 1f)
			},
			new AtmosphereLightSource
			{
				Direction = -vector,
				Colour = new Vector4(0.004f, 0.004f, 0.004f, 1f)
			}
		};
		return atmosphere;
	}

	public Vector3 GetAttenuatedLight(in Vector3L pos64, in Vector3 lightcolour, in Vector3 lightdir)
	{
		return GetAttenuatedLight(pos64.ToVector3() * 0.0001f, in lightcolour, in lightdir);
	}

	public Vector3 GetAttenuatedLight(in Vector3 pos, in Vector3 lightcolour, in Vector3 lightdir)
	{
		float atmosphereInnerRad = Params.AtmosphereInnerRad;
		float atmosphereOuterRad = Params.AtmosphereOuterRad;
		Ray ray = new Ray(pos, lightdir);
		BoundingSphere sphere = new BoundingSphere(Vector3.Zero, atmosphereInnerRad * 0.98f);
		BoundingSphere sphere2 = new BoundingSphere(Vector3.Zero, atmosphereOuterRad);
		if (ray.Intersects(ref sphere))
		{
			return Vector3.Zero;
		}
		if (!ray.Intersects(ref sphere2, out Vector3 point))
		{
			return lightcolour;
		}
		float num = atmosphereOuterRad - atmosphereInnerRad;
		float fRadius = atmosphereOuterRad * atmosphereOuterRad;
		float num2 = 2f / num;
		float raylength = SphereFarIntersection(in point, in lightdir, Vector3.Dot(point, point), fRadius);
		Vector3 vector = Params.AtmosphereColour.XYZ();
		float x = Params.AtmosphereK.X;
		float y = Params.AtmosphereK.Y;
		float num3 = 1f / x * 4f * 0.031415f;
		float num4 = 1f / y * 4f * 0.031415f;
		float num5 = AtmosphereOpticalDepth(in point, in lightdir, raylength, x, atmosphereInnerRad, atmosphereOuterRad) * num2 * num3;
		float value = AtmosphereOpticalDepth(in point, in lightdir, raylength, y, atmosphereInnerRad, atmosphereOuterRad) * num2 * num4;
		Vector3 v = (vector * (0f - num5) - new Vector3(value)).Exp().Abs() * 1f;
		return lightcolour * v.Min(1f);
	}

	private float AtmosphereOpticalDepth(in Vector3 start, in Vector3 dir, float raylength, float k0, float r1, float r2)
	{
		Vector3 p = start;
		Vector3 p2 = start + dir * raylength * 0.5f;
		Vector3 p3 = start + dir * raylength;
		float num = AtmosphereDensityEval(in p, r1, r2, k0);
		float num2 = AtmosphereDensityEval(in p2, r1, r2, k0);
		float num3 = AtmosphereDensityEval(in p3, r1, r2, k0);
		return 2f * raylength / 3f * (num + 4f * num2 + num3);
	}

	private float AtmosphereDensityEval(in Vector3 p, float r1, float r2, float k0)
	{
		float num = r2 - r1;
		float num2 = FloatUtil.Saturate((p.Length() - r1) / num);
		return MathF.Exp((0f - k0) * num2);
	}

	private float SphereFarIntersection(in Vector3 v3Pos, in Vector3 v3Ray, float fDistance2, float fRadius2)
	{
		float num = 2f * Vector3.Dot(v3Pos, v3Ray);
		float num2 = fDistance2 - fRadius2;
		float x = Math.Max(0f, num * num - 4f * num2);
		return 0.5f * (0f - num + MathF.Sqrt(x));
	}
}
