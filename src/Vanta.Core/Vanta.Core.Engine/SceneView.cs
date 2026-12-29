using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;

namespace Vanta.Core.Engine;

public class SceneView
{
	public Scene Scene;

	/// <summary>Latest occlusion depth grid read back for this view (written by the render thread).</summary>
	public Vanta.Core.Rendering.OcclusionCulling.Snapshot Occlusion;

	public Camera Camera;

	public Light Light;

	public SceneView Cascade;

	public ShadowView ShadowView;

	public bool RenderEveryFrame;

	public bool RenderThisFrame;

	public bool RenderCompleted;

	/// <summary>Whether the last picture has everything; false when something it shows was still loading.</summary>
	public bool LastRenderWhole = true;

	/// <summary>Leaves the last picture as it is while a part of the model is not loaded, instead of drawing the rest.</summary>
	public bool KeepWholePicture;

	public SceneViewParams Params;

	public List<SceneViewProjection> Projections;

	public SceneViewProjection LocalProjection;

	public HashSet<Entity> ViewEntities;

	public Level LightLevel;

	public Level EnvLevel;

	public Vector3 EnvLevelPos;

	public Vector3L EnvLevelPos64;

	public Quaternion EnvLevelOri;

	public Quaternion EnvLevelRel;

	public bool LocalOnly;

	public bool IsInvalidated;

	private List<SceneViewProjection> ProjectionsPool = new List<SceneViewProjection>();

	private int ProjectionsPoolIndex;

	private static readonly Vector3[] CubemapFwd = new Vector3[6]
	{
		Vector3.UnitX,
		-Vector3.UnitX,
		Vector3.UnitY,
		-Vector3.UnitY,
		Vector3.UnitZ,
		-Vector3.UnitZ
	};

	private static readonly Vector3[] CubemapUp = new Vector3[6]
	{
		Vector3.UnitY,
		Vector3.UnitY,
		-Vector3.UnitZ,
		Vector3.UnitZ,
		Vector3.UnitY,
		Vector3.UnitY
	};

	public SceneViewType Type => Params.Type;

	public SceneViewShading Shading => Params.Shading;

	public void Invalidate(bool immediate)
	{
		IsInvalidated = true;
	}

	private SceneViewProjection GetPooledProjection()
	{
		while (ProjectionsPool.Count <= ProjectionsPoolIndex)
		{
			ProjectionsPool.Add(new SceneViewProjection(this));
		}
		return ProjectionsPool[ProjectionsPoolIndex++];
	}

	private void ResetPooledProjections()
	{
		ProjectionsPoolIndex = 0;
		foreach (SceneViewProjection item in ProjectionsPool)
		{
			if (item != null)
			{
				item.Level = null;
				item.Clear();
			}
		}
	}

	public SceneView()
	{
		Projections = new List<SceneViewProjection>();
		LocalProjection = new SceneViewProjection(this);
	}

	public virtual bool UpdateAndClear(Camera camera)
	{
		Camera = camera;
		bool result = Update();
		ClearProjections();
		return result;
	}

	public virtual bool Update()
	{
		switch (Type)
		{
		case SceneViewType.Screen:
		case SceneViewType.Overlay:
		case SceneViewType.Texture:
			UpdateDefault();
			break;
		case SceneViewType.CubeMap:
			UpdateCubemap();
			break;
		case SceneViewType.EnviroMap:
			UpdateEnviromap();
			break;
		case SceneViewType.ShadowMap:
			if (Light != null)
			{
				switch (Light.Params.Type)
				{
				case LightType.Directional:
					UpdateCSMShadowmap();
					break;
				case LightType.Spot:
					UpdateSpotShadowmap();
					break;
				case LightType.Point:
					UpdatePointShadowmap();
					break;
				case LightType.Capsule:
					UpdateCapsuleShadowmap();
					break;
				}
			}
			break;
		}
		if (!RenderEveryFrame && !RenderThisFrame)
		{
			return false;
		}
		return true;
	}

	public virtual bool RenderThreadSync()
	{
		if (Type == SceneViewType.None)
		{
			return false;
		}
		if (!RenderCompleted)
		{
			RenderThisFrame = true;
		}
		if (!RenderEveryFrame && !RenderThisFrame)
		{
			return false;
		}
		if (RenderCompleted)
		{
			IsInvalidated = false;
		}
		RenderThisFrame = false;
		if (ShadowView != null)
		{
			ShadowView.UpdateRenderData();
		}
		return true;
	}

	private void UpdateDefault()
	{
		SceneViewProjectionParams sceneViewProjectionParams = LocalProjection.Params;
		if (Camera != null)
		{
			sceneViewProjectionParams.RelMatrix = Matrix4x4.Identity;
			sceneViewProjectionParams.RelInvMatrix = Matrix4x4.Identity;
			sceneViewProjectionParams.ViewMatrix = Camera.ViewMatrix;
			sceneViewProjectionParams.ViewInvMatrix = Matrix4x4Ext.Invert(in sceneViewProjectionParams.ViewMatrix);
			sceneViewProjectionParams.ProjMatrix = Camera.ProjMatrix;
			sceneViewProjectionParams.ProjInvMatrix = Matrix4x4Ext.Invert(in sceneViewProjectionParams.ProjMatrix);
			sceneViewProjectionParams.ViewProjMatrix = Camera.ViewProjMatrix;
			sceneViewProjectionParams.ViewProjInvMatrix = Camera.ViewProjInvMatrix;
			sceneViewProjectionParams.Position = Camera.Position;
			sceneViewProjectionParams.Position64 = Camera.FollowEntity?.Position64 ?? default(Vector3L);
			Params.Width = Camera.Width;
			Params.Height = Camera.Height;
			Params.Indoors = IndoorSpace.AnyContains(Scene?.Rooms, Camera.Position);
		}
		LocalProjection.Params = sceneViewProjectionParams;
		LocalProjection.Frustum.Update(ref sceneViewProjectionParams.ViewProjMatrix);
		LocalProjection.Frustum.Position = sceneViewProjectionParams.Position;
		LocalProjection.Frustum.Position64 = sceneViewProjectionParams.Position64;
		LocalProjection.Level = Camera?.FollowEntity?.Level;
		UpdateProjections();
	}

	private void UpdateEnviromap()
	{
		int num = 0;
		SceneView sceneView = this;
		float zNear = Camera.ZNear;
		float zFar = Camera.ZFar;
		Vector3 vector = Camera.Position;
		Vector3L vector3L = Camera.FollowEntity?.Position64 ?? default(Vector3L);
		Level level = Camera.FollowEntity?.Level;
		if (EnvLevel != null)
		{
			vector = EnvLevelPos;
			vector3L = EnvLevelPos64;
			level = EnvLevel;
		}
		float num2 = (EnvironmentMap.AutoUpdateSetting.GetBool() ? (LocalProjection.Params.Position - vector).Length() : 0f);
		bool flag = (RenderThisFrame = IsInvalidated || num2 > 15f);
		while (sceneView != null)
		{
			Vector3 vector2 = CubemapFwd[num];
			Vector3 vector3 = CubemapUp[num];
			Vector3 value = Vector3.Cross(vector3, vector2);
			SceneViewProjectionParams sceneViewProjectionParams = sceneView.LocalProjection.Params;
			sceneViewProjectionParams.RelMatrix = Matrix4x4.Identity;
			sceneViewProjectionParams.RelInvMatrix = Matrix4x4.Identity;
			sceneViewProjectionParams.ViewMatrix.Row1(new Vector4(value, 0f));
			sceneViewProjectionParams.ViewMatrix.Row2(new Vector4(vector3, 0f));
			sceneViewProjectionParams.ViewMatrix.Row3(new Vector4(vector2, 0f));
			sceneViewProjectionParams.ViewMatrix.Row4(Vector4.UnitW);
			sceneViewProjectionParams.ViewInvMatrix = Matrix4x4Ext.Invert(in sceneViewProjectionParams.ViewMatrix);
			sceneViewProjectionParams.ProjMatrix = Matrix4x4Ext.PerspectiveFovRH((float)Math.PI / 2f, 1f, zFar, zNear);
			sceneViewProjectionParams.ProjInvMatrix = Matrix4x4Ext.Invert(in sceneViewProjectionParams.ProjMatrix);
			sceneViewProjectionParams.ViewProjMatrix = Matrix4x4.Multiply(sceneViewProjectionParams.ViewMatrix, sceneViewProjectionParams.ProjMatrix);
			sceneViewProjectionParams.ViewProjInvMatrix = Matrix4x4Ext.Invert(in sceneViewProjectionParams.ViewProjMatrix);
			sceneViewProjectionParams.Position = (flag ? vector : sceneViewProjectionParams.Position);
			sceneViewProjectionParams.Position64 = (flag ? vector3L : sceneViewProjectionParams.Position64);
			sceneView.LocalProjection.Params = sceneViewProjectionParams;
			sceneView.LocalProjection.Frustum.Update(ref sceneViewProjectionParams.ViewProjMatrix);
			sceneView.LocalProjection.Frustum.Position = sceneViewProjectionParams.Position;
			sceneView.LocalProjection.Frustum.Position64 = sceneViewProjectionParams.Position64;
			sceneView.LocalProjection.Level = level;
			sceneView.EnvLevel = EnvLevel;
			sceneView.EnvLevelPos = EnvLevelPos;
			sceneView.EnvLevelPos64 = EnvLevelPos64;
			sceneView.EnvLevelOri = EnvLevelOri;
			sceneView.UpdateProjections();
			num++;
			sceneView = sceneView.Cascade;
		}
	}

	private void UpdateCubemap()
	{
		int num = 0;
		SceneView sceneView = this;
		float zNear = Camera.ZNear;
		float zFar = Camera.ZFar;
		Vector3 position = Camera.Position;
		Vector3L position2 = Camera.FollowEntity?.Position64 ?? default(Vector3L);
		Level level = Camera.FollowEntity?.Level;
		if (EnvLevel != null)
		{
			position = EnvLevelPos;
			position2 = EnvLevelPos64;
			level = EnvLevel;
		}
		while (sceneView != null)
		{
			Vector3 vector = CubemapFwd[num];
			Vector3 vector2 = CubemapUp[num];
			Vector3 value = Vector3.Cross(vector2, vector);
			SceneViewProjectionParams sceneViewProjectionParams = sceneView.LocalProjection.Params;
			sceneViewProjectionParams.RelMatrix = Matrix4x4.Identity;
			sceneViewProjectionParams.RelInvMatrix = Matrix4x4.Identity;
			sceneViewProjectionParams.ViewMatrix.Row1(new Vector4(value, 0f));
			sceneViewProjectionParams.ViewMatrix.Row2(new Vector4(vector2, 0f));
			sceneViewProjectionParams.ViewMatrix.Row3(new Vector4(vector, 0f));
			sceneViewProjectionParams.ViewMatrix.Row4(Vector4.UnitW);
			sceneViewProjectionParams.ViewInvMatrix = Matrix4x4Ext.Invert(in sceneViewProjectionParams.ViewMatrix);
			sceneViewProjectionParams.ProjMatrix = Matrix4x4Ext.PerspectiveFovRH((float)Math.PI / 2f, 1f, zFar, zNear);
			sceneViewProjectionParams.ProjInvMatrix = Matrix4x4Ext.Invert(in sceneViewProjectionParams.ProjMatrix);
			sceneViewProjectionParams.ViewProjMatrix = Matrix4x4.Multiply(sceneViewProjectionParams.ViewMatrix, sceneViewProjectionParams.ProjMatrix);
			sceneViewProjectionParams.ViewProjInvMatrix = Matrix4x4Ext.Invert(in sceneViewProjectionParams.ViewProjMatrix);
			sceneViewProjectionParams.Position = position;
			sceneViewProjectionParams.Position64 = position2;
			sceneView.RenderThisFrame = true;
			sceneView.LocalProjection.Params = sceneViewProjectionParams;
			sceneView.LocalProjection.Frustum.Update(ref sceneViewProjectionParams.ViewProjMatrix);
			sceneView.LocalProjection.Frustum.Position = sceneViewProjectionParams.Position;
			sceneView.LocalProjection.Frustum.Position64 = sceneViewProjectionParams.Position64;
			sceneView.LocalProjection.Level = level;
			sceneView.EnvLevel = EnvLevel;
			sceneView.EnvLevelPos = EnvLevelPos;
			sceneView.EnvLevelPos64 = EnvLevelPos64;
			sceneView.EnvLevelOri = EnvLevelOri;
			sceneView.UpdateProjections();
			num++;
			sceneView = sceneView.Cascade;
		}
	}

	private void UpdateCSMShadowmap()
	{
		if (!(ShadowView is CSMShadowView cSMShadowView))
		{
			return;
		}
		cSMShadowView.Update(Camera, Light.Params.Direction);
		Level currentLevel = Camera.CurrentLevel;
		Level[] array = currentLevel?.Levels.Array;
		Level[] array2 = currentLevel?.Level?.Levels.Array;
		int num = 0;
		for (SceneView sceneView = this; sceneView != null; sceneView = sceneView.Cascade)
		{
			CSMShadowmapCascade cSMShadowmapCascade = cSMShadowView.Cascades[num];
			SceneViewProjection localProjection = sceneView.LocalProjection;
			localProjection.Params.RelMatrix = Matrix4x4.Identity;
			localProjection.Params.RelInvMatrix = Matrix4x4.Identity;
			localProjection.Params.ViewMatrix = cSMShadowView.LightView;
			localProjection.Params.ViewInvMatrix = Matrix4x4Ext.Invert(in localProjection.Params.ViewMatrix);
			localProjection.Params.ProjMatrix = cSMShadowmapCascade.RenderData.Ortho;
			localProjection.Params.ProjInvMatrix = Matrix4x4Ext.Invert(in localProjection.Params.ProjMatrix);
			localProjection.Params.ViewProjMatrix = cSMShadowmapCascade.RenderData.Matrix;
			localProjection.Params.ViewProjInvMatrix = cSMShadowmapCascade.RenderData.MatrixInv;
			localProjection.Params.Position = cSMShadowView.SceneOrigin;
			localProjection.Params.Position64 = Camera.FollowEntity?.Position64 ?? default(Vector3L);
			localProjection.Frustum.Update(ref localProjection.Params.ViewProjMatrix);
			localProjection.Frustum.Position = cSMShadowView.SceneOrigin;
			localProjection.Frustum.Position64 = localProjection.Params.Position64;
			localProjection.Level = currentLevel;
			localProjection.MinEntitySize = cSMShadowmapCascade.RenderData.WorldUnitsPerTexel * 4f * (float)Math.Max(num * num, 1);
			sceneView.ResetPooledProjections();
			sceneView.Projections.Clear();
			sceneView.Projections.Add(localProjection);
			Level level = currentLevel?.Level;
			if (level != null && !level.Use64bitCoords)
			{
				Level level2 = currentLevel;
				Matrix4x4 m = Matrix4x4.Identity;
				while (level != null && !level.Use64bitCoords)
				{
					if (level.RenderInShadowView)
					{
						Matrix4x4 value = Matrix4x4Ext.Transformation(new Vector3(level2.MetersPerUnit * level.UnitsPerMeter), level2.Orientation, level2.Position);
						m = Matrix4x4.Multiply(m, value);
						Matrix4x4 value2 = Matrix4x4Ext.Invert(in m).ToRotationMatrix();
						SceneViewProjection pooledProjection = sceneView.GetPooledProjection();
						pooledProjection.Params.RelMatrix = Matrix4x4.Identity;
						pooledProjection.Params.RelInvMatrix = Matrix4x4.Identity;
						pooledProjection.Params.ViewMatrix = Matrix4x4.Multiply(value2, cSMShadowView.LightView);
						pooledProjection.Params.ViewInvMatrix = Matrix4x4Ext.Invert(in pooledProjection.Params.ViewMatrix);
						pooledProjection.Params.ProjMatrix = cSMShadowmapCascade.RenderData.Ortho;
						pooledProjection.Params.ProjInvMatrix = Matrix4x4Ext.Invert(in pooledProjection.Params.ProjMatrix);
						pooledProjection.Params.ViewProjMatrix = Matrix4x4.Multiply(value2, cSMShadowmapCascade.RenderData.Matrix);
						pooledProjection.Params.ViewProjInvMatrix = Matrix4x4Ext.Invert(in pooledProjection.Params.ViewProjMatrix);
						pooledProjection.Params.Position = m.Multiply(in cSMShadowView.SceneOrigin);
						pooledProjection.Params.Position64 = default;
						pooledProjection.Frustum.Update(ref pooledProjection.Params.ViewProjMatrix);
						pooledProjection.Frustum.Position = pooledProjection.Params.Position;
						pooledProjection.Frustum.Position64 = pooledProjection.Params.Position64;
						pooledProjection.Level = level;
						pooledProjection.MinEntitySize = localProjection.MinEntitySize;
						sceneView.Projections.Add(pooledProjection);
						level2 = level;
						level = level.Level;
					}
				}
				level = currentLevel?.Level;
			}
			if (array != null)
			{
				Level[] array3 = array;
				foreach (Level level3 in array3)
				{
					if (level3 != null && !level3.Use64bitCoords && level3.UseSubProjection && level3.RenderInShadowView)
					{
						Matrix4x4 m2 = Matrix4x4Ext.Transformation(new Vector3(currentLevel.MetersPerUnit * level3.UnitsPerMeter), level3.Orientation, level3.Position);
						Matrix4x4 value3 = m2.ToRotationMatrix();
						Matrix4x4 m3 = Matrix4x4Ext.Invert(in m2);
						SceneViewProjection pooledProjection2 = sceneView.GetPooledProjection();
						pooledProjection2.Params.RelMatrix = Matrix4x4.Identity;
						pooledProjection2.Params.RelInvMatrix = Matrix4x4.Identity;
						pooledProjection2.Params.ViewMatrix = Matrix4x4.Multiply(value3, cSMShadowView.LightView);
						pooledProjection2.Params.ViewInvMatrix = Matrix4x4Ext.Invert(in pooledProjection2.Params.ViewMatrix);
						pooledProjection2.Params.ProjMatrix = cSMShadowmapCascade.RenderData.Ortho;
						pooledProjection2.Params.ProjInvMatrix = Matrix4x4Ext.Invert(in pooledProjection2.Params.ProjMatrix);
						pooledProjection2.Params.ViewProjMatrix = Matrix4x4.Multiply(value3, cSMShadowmapCascade.RenderData.Matrix);
						pooledProjection2.Params.ViewProjInvMatrix = Matrix4x4Ext.Invert(in pooledProjection2.Params.ViewProjMatrix);
						pooledProjection2.Params.Position = m3.Multiply(in cSMShadowView.SceneOrigin);
						pooledProjection2.Params.Position64 = default;
						pooledProjection2.Frustum.Update(ref pooledProjection2.Params.ViewProjMatrix);
						pooledProjection2.Frustum.Position = pooledProjection2.Params.Position;
						pooledProjection2.Frustum.Position64 = pooledProjection2.Params.Position64;
						pooledProjection2.Level = level3;
						pooledProjection2.MinEntitySize = localProjection.MinEntitySize;
						sceneView.Projections.Add(pooledProjection2);
					}
				}
			}
			if (array2 != null)
			{
				Matrix4x4 value4 = Matrix4x4Ext.Invert(Matrix4x4Ext.Transformation(new Vector3(currentLevel.MetersPerUnit), currentLevel.Orientation, currentLevel.Position));
				Vector3L v = currentLevel.Position64;
				Level[] array3 = array2;
				foreach (Level level4 in array3)
				{
					if (level4 != null && level4 != currentLevel && !level4.Use64bitCoords && level4.UseSubProjection && level4.RenderInShadowView)
					{
						Vector3 translation = (level.Use64bitCoords ? level4.Position64.RelativeTo(in v, level.MetersPerUnit * level4.UnitsPerMeter) : level4.Position);
						Matrix4x4 m4 = Matrix4x4.Multiply(Matrix4x4Ext.Transformation(new Vector3(level4.MetersPerUnit), level4.Orientation, translation), value4);
						Matrix4x4 value5 = m4.ToRotationMatrix();
						Matrix4x4 m5 = Matrix4x4Ext.Invert(in m4);
						SceneViewProjection pooledProjection3 = sceneView.GetPooledProjection();
						pooledProjection3.Params.RelMatrix = Matrix4x4.Identity;
						pooledProjection3.Params.RelInvMatrix = Matrix4x4.Identity;
						pooledProjection3.Params.ViewMatrix = Matrix4x4.Multiply(value5, cSMShadowView.LightView);
						pooledProjection3.Params.ViewInvMatrix = Matrix4x4Ext.Invert(in pooledProjection3.Params.ViewMatrix);
						pooledProjection3.Params.ProjMatrix = cSMShadowmapCascade.RenderData.Ortho;
						pooledProjection3.Params.ProjInvMatrix = Matrix4x4Ext.Invert(in pooledProjection3.Params.ProjMatrix);
						pooledProjection3.Params.ViewProjMatrix = Matrix4x4.Multiply(value5, cSMShadowmapCascade.RenderData.Matrix);
						pooledProjection3.Params.ViewProjInvMatrix = Matrix4x4Ext.Invert(in pooledProjection3.Params.ViewProjMatrix);
						pooledProjection3.Params.Position = m5.Multiply(in cSMShadowView.SceneOrigin);
						pooledProjection3.Params.Position64 = default;
						pooledProjection3.Frustum.Update(ref pooledProjection3.Params.ViewProjMatrix);
						pooledProjection3.Frustum.Position = pooledProjection3.Params.Position;
						pooledProjection3.Frustum.Position64 = pooledProjection3.Params.Position64;
						pooledProjection3.Level = level4;
						pooledProjection3.MinEntitySize = localProjection.MinEntitySize;
						sceneView.Projections.Add(pooledProjection3);
					}
				}
			}
			num++;
		}
	}

	private void UpdateSpotShadowmap()
	{
		if (ShadowView is SpotShadowView && Light != null)
		{
			Light.GetAnimatedBasis(worldSpace: true, out var pos, out var dir, out var tan);
			Vector3 up = Vector3.Normalize(Vector3.Cross(dir, tan));
			ref SceneViewProjectionParams reference = ref LocalProjection.Params;
			reference.RelMatrix = Matrix4x4.Identity;
			reference.RelInvMatrix = Matrix4x4.Identity;
			reference.ViewMatrix = Matrix4x4Ext.LookAtRH(Vector3.Zero, dir, up);
			reference.ViewInvMatrix = Matrix4x4Ext.Invert(in reference.ViewMatrix);
			reference.ProjMatrix = Matrix4x4Ext.PerspectiveFovRH(Light.Params.Angle2 * 2f, 1f, Light.Params.ShadowNearClip, Light.Params.Range);
			reference.ProjInvMatrix = Matrix4x4Ext.Invert(in reference.ProjMatrix);
			reference.ViewProjMatrix = Matrix4x4.Multiply(reference.ViewMatrix, reference.ProjMatrix);
			reference.ViewProjInvMatrix = Matrix4x4Ext.Invert(in reference.ViewProjMatrix);
			reference.Position = pos;
			reference.Position64 = Vector3L.Zero;
			LocalProjection.Frustum.Update(ref reference.ViewProjMatrix);
			LocalProjection.Frustum.Position = reference.Position;
			LocalProjection.Frustum.Position64 = reference.Position64;
			LocalProjection.Frustum.EnableFarClip = true;
			LocalProjection.Level = LightLevel;
			Projections.Clear();
			Projections.Add(LocalProjection);
			RenderThisFrame = true;
		}
	}

	private void UpdatePointShadowmap()
	{
	}

	private void UpdateCapsuleShadowmap()
	{
	}

	private void UpdateProjections()
	{
		ResetPooledProjections();
		Projections.Clear();
		if (LocalOnly || Camera?.FollowEntity == null)
		{
			Projections.Add(LocalProjection);
			return;
		}
		SceneViewProjection localProjection = LocalProjection;
		Level level = EnvLevel ?? Camera.CurrentLevel;
		Vector3L a = localProjection.Params.Position64;
		Vector3D a2 = new Vector3D(in localProjection.Params.Position);
		Vector3 b = -localProjection.Params.ViewMatrix.Column3().XYZ();
		Vector3 b2 = localProjection.Params.ViewMatrix.Column2().XYZ();
		Matrix4x4 projMatrix = localProjection.Params.ProjMatrix;
		Matrix4x4 projInvMatrix = localProjection.Params.ProjInvMatrix;
		Quaternion quaternion = Quaternion.Identity;
		if (EnvLevel != null)
		{
			b = EnvLevelOri.Multiply(in b);
			b2 = EnvLevelOri.Multiply(in b2);
			quaternion = EnvLevelRel;
		}
		SceneViewProjection sceneViewProjection = null;
		Level level2 = null;
		while (level != null)
		{
			SceneViewProjection pooledProjection = GetPooledProjection();
			pooledProjection.Level = level;
			pooledProjection.IsSubProjection = false;
			pooledProjection.Params.ProjMatrix = projMatrix;
			pooledProjection.Params.ProjInvMatrix = projInvMatrix;
			pooledProjection.Params.RelMatrix = quaternion.ToMatrix();
			pooledProjection.Params.RelInvMatrix = Quaternion.Inverse(quaternion).ToMatrix();
			pooledProjection.Params.ViewMatrix = Matrix4x4.CreateLookAt(Vector3.Zero, b, b2);
			pooledProjection.Params.ViewInvMatrix = Matrix4x4Ext.Invert(in pooledProjection.Params.ViewMatrix);
			pooledProjection.Params.ViewProjMatrix = Matrix4x4.Multiply(pooledProjection.Params.ViewMatrix, pooledProjection.Params.ProjMatrix);
			pooledProjection.Params.ViewProjInvMatrix = Matrix4x4Ext.Invert(in pooledProjection.Params.ViewProjMatrix);
			pooledProjection.Params.Position64 = a + new Vector3L(a2 * (double)level.UnitsPerMeter);
			pooledProjection.Params.Position = a2.ToVector3();
			pooledProjection.Frustum.Update(ref pooledProjection.Params.ViewProjMatrix);
			pooledProjection.Frustum.Position64 = pooledProjection.Params.Position64;
			pooledProjection.Frustum.Position = pooledProjection.Params.Position;
			pooledProjection.ChildProjection = sceneViewProjection;
			if (sceneViewProjection != null)
			{
				sceneViewProjection.ParentProjection = pooledProjection;
			}
			Projections.Add(pooledProjection);
			if (EnvLevel == null)
			{
				Level[] array = level?.Levels.Array;
				if (array != null)
				{
					Level[] array2 = array;
					foreach (Level level3 in array2)
					{
						if (level3 != null && level3 != level2 && level3.UseSubProjection)
						{
							float num = level.MetersPerUnit * level3.UnitsPerMeter;
							Vector3D b3 = (level.Use64bitCoords ? ((pooledProjection.Params.Position64.ToVector3D() - level3.Position64.ToVector3D()) * num) : (a2 - new Vector3D(level3.Position)));
							Quaternion orientationInv = level3.OrientationInv;
							Quaternion quaternion2 = orientationInv * quaternion;
							Vector3 cameraTarget = orientationInv.Multiply(in b);
							Vector3 cameraUpVector = orientationInv.Multiply(in b2);
							Vector3D vector3D = orientationInv.Multiply(in b3);
							SceneViewProjection pooledProjection2 = GetPooledProjection();
							pooledProjection2.Level = level3;
							pooledProjection2.IsSubProjection = true;
							pooledProjection2.Params.ProjMatrix = projMatrix;
							pooledProjection2.Params.ProjInvMatrix = projInvMatrix;
							pooledProjection2.Params.RelMatrix = quaternion2.ToMatrix();
							pooledProjection2.Params.RelInvMatrix = Quaternion.Inverse(quaternion2).ToMatrix();
							pooledProjection2.Params.ViewMatrix = Matrix4x4.CreateLookAt(Vector3.Zero, cameraTarget, cameraUpVector);
							pooledProjection2.Params.ViewInvMatrix = Matrix4x4Ext.Invert(in pooledProjection2.Params.ViewMatrix);
							pooledProjection2.Params.ViewProjMatrix = Matrix4x4.Multiply(pooledProjection2.Params.ViewMatrix, pooledProjection2.Params.ProjMatrix);
							pooledProjection2.Params.ViewProjInvMatrix = Matrix4x4Ext.Invert(in pooledProjection2.Params.ViewProjMatrix);
							pooledProjection2.Params.Position64 = Vector3L.Zero;
							pooledProjection2.Params.Position = vector3D.ToVector3();
							pooledProjection2.Frustum.Update(ref pooledProjection2.Params.ViewProjMatrix);
							pooledProjection2.Frustum.Position64 = pooledProjection2.Params.Position64;
							pooledProjection2.Frustum.Position = pooledProjection2.Params.Position;
							pooledProjection2.ParentProjection = pooledProjection;
							pooledProjection2.ChildProjection = null;
							Projections.Add(pooledProjection2);
						}
					}
				}
			}
			Level level4 = level.Level;
			if (level4 != null)
			{
				float num2 = level.MetersPerUnit * level4.UnitsPerMeter;
				Quaternion orientation = level.Orientation;
				b = orientation.Multiply(in b);
				b2 = orientation.Multiply(in b2);
				a2 = orientation.Multiply(in a2) + new Vector3D(level.Position);
				a = new Vector3L(orientation.Multiply(a.ToVector3D()) * num2) + level.Position64;
				quaternion = orientation * quaternion;
			}
			sceneViewProjection = pooledProjection;
			level2 = level;
			level = level4;
		}
	}

	public void ClearProjections()
	{
		for (int i = 0; i < Projections.Count; i++)
		{
			Projections[i].Clear();
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public SceneViewProjection FindProjection(Level level)
	{
		if (level == null)
		{
			return null;
		}
		if (Projections == null)
		{
			return null;
		}
		for (int i = 0; i < Projections.Count; i++)
		{
			SceneViewProjection sceneViewProjection = Projections[i];
			if (sceneViewProjection.Level == level)
			{
				return sceneViewProjection;
			}
		}
		return null;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public SceneViewProjection GetFirstProjection()
	{
		if (Projections == null)
		{
			return null;
		}
		if (Projections.Count == 0)
		{
			return null;
		}
		return Projections[0];
	}

	public static SceneView CreateDefault(Scene s)
	{
		return new SceneView
		{
			Scene = s,
			Camera = s.Camera,
			RenderEveryFrame = true,
			Params = 
			{
				Type = SceneViewType.Screen,
				Shading = SceneViewShading.Deferred,
				LodLevel = 0,
				Order = 100000,
				PostProcessing = true
			}
		};
	}

	public static SceneView CreateEnviromap(Scene s, Light l)
	{
		SceneView sceneView = null;
		SceneView sceneView2 = null;
		int envMapSize = EnvironmentMap.EnvMapSize;
		for (int i = 0; i < 6; i++)
		{
			SceneView sceneView3 = new SceneView();
			sceneView3.Scene = s;
			sceneView3.Camera = s.Camera;
			sceneView3.Light = l;
			sceneView3.RenderEveryFrame = false;
			sceneView3.RenderThisFrame = true;
			sceneView3.IsInvalidated = true;
			sceneView3.Params.Type = SceneViewType.EnviroMap;
			sceneView3.Params.Shading = SceneViewShading.Forward;
			sceneView3.Params.LodLevel = 2;
			sceneView3.Params.Order = 1000 + i;
			sceneView3.Params.Cascade = i;
			sceneView3.Params.Width = envMapSize;
			sceneView3.Params.Height = envMapSize;
			sceneView3.Params.SampleCount = 1;
			sceneView3.Params.PostProcessing = true;
			if (sceneView == null)
			{
				sceneView = sceneView3;
			}
			if (sceneView2 != null)
			{
				sceneView2.Cascade = sceneView3;
			}
			sceneView2 = sceneView3;
		}
		return sceneView;
	}

	public static SceneView CreateCSMShadowmap(Scene s, Light l)
	{
		SceneView sceneView = null;
		SceneView sceneView2 = null;
		int num = CSMShadowmap.CascadeCount.GetInt();
		int num2 = CSMShadowmap.TextureSize.GetInt();
		for (int i = 0; i < num; i++)
		{
			SceneView sceneView3 = new SceneView();
			sceneView3.Scene = s;
			sceneView3.Camera = s.Camera;
			sceneView3.Light = l;
			sceneView3.RenderEveryFrame = true;
			sceneView3.Params.Type = SceneViewType.ShadowMap;
			sceneView3.Params.Shading = SceneViewShading.DepthOnly;
			sceneView3.Params.LodLevel = 0;
			sceneView3.Params.Order = 100 + i;
			sceneView3.Params.Cascade = i;
			sceneView3.Params.Width = num2;
			sceneView3.Params.Height = num2;
			if (sceneView == null)
			{
				sceneView = sceneView3;
			}
			if (sceneView2 != null)
			{
				sceneView2.Cascade = sceneView3;
			}
			sceneView2 = sceneView3;
		}
		sceneView.ShadowView = new CSMShadowView();
		return sceneView;
	}

	public static SceneView CreateSpotShadowmap(Scene s, Light l, Level level)
	{
		int num = SpotShadowmap.TextureSize.GetInt();
		return new SceneView
		{
			Scene = s,
			Light = l,
			LightLevel = level,
			Camera = s.Camera,
			Params = 
			{
				Type = SceneViewType.ShadowMap,
				Shading = SceneViewShading.DepthOnly,
				LodLevel = 0,
				Order = 200,
				Width = num,
				Height = num
			},
			ShadowView = new SpotShadowView(l)
		};
	}

	public static SceneView CreatePointShadowmap(Scene s, Light l, Level level)
	{
		return new SceneView
		{
			Scene = s,
			Light = l,
			LightLevel = level,
			Camera = s.Camera,
			Params = 
			{
				Type = SceneViewType.ShadowMap,
				Shading = SceneViewShading.DepthOnly,
				LodLevel = 0,
				Order = 300
			}
		};
	}

	public static SceneView CreateCapsuleShadowmap(Scene s, Light l, Level level)
	{
		return new SceneView
		{
			Scene = s,
			Light = l,
			LightLevel = level,
			Camera = s.Camera,
			Params = 
			{
				Type = SceneViewType.ShadowMap,
				Shading = SceneViewShading.DepthOnly,
				LodLevel = 0,
				Order = 400
			}
		};
	}

	public static SceneView CreateOverlay(Scene s)
	{
		return new SceneView
		{
			Scene = s,
			RenderEveryFrame = true,
			Params = 
			{
				Type = SceneViewType.Overlay,
				Shading = SceneViewShading.LDR,
				LodLevel = 0,
				Order = 1000000
			}
		};
	}

	public static SceneView CreateTexture(Scene s, int w, int h, int sc = 1, int sq = 0)
	{
		return new SceneView
		{
			Scene = s,
			RenderEveryFrame = true,
			Params = 
			{
				Type = SceneViewType.Texture,
				Shading = SceneViewShading.Forward,
				LodLevel = 0,
				Order = 10000,
				Width = w,
				Height = h,
				SampleCount = sc,
				SampleQuality = sq
			}
		};
	}

	public static SceneView CreateTexture(Scene s, int w, int h, float alpha, out Entity overlayEntity, uint disableRGBMultAlpha = 1u)
	{
		SceneView sceneView = CreateTexture(s, w, h, -1, -1);
		Mesh mesh = OverlayShader.CreateFullScreenQuad(new Texture
		{
			SourceView = sceneView,
			Sampler = TextureSampler.PointClamp
		}, alpha, disableRGBMultAlpha);
		overlayEntity = new Entity(mesh);
		return sceneView;
	}

	public static SceneView CreateCubemap(Scene s, int res)
	{
		SceneView sceneView = null;
		SceneView sceneView2 = null;
		for (int i = 0; i < 6; i++)
		{
			SceneView sceneView3 = new SceneView();
			sceneView3.Scene = s;
			sceneView3.Camera = s.Camera;
			sceneView3.RenderEveryFrame = true;
			sceneView3.Params.Type = SceneViewType.CubeMap;
			sceneView3.Params.Shading = SceneViewShading.Forward;
			sceneView3.Params.LodLevel = 0;
			sceneView3.Params.Order = 10000 + i;
			sceneView3.Params.Cascade = i;
			sceneView3.Params.Width = res;
			sceneView3.Params.Height = res;
			sceneView3.Params.SampleCount = 1;
			if (sceneView == null)
			{
				sceneView = sceneView3;
			}
			if (sceneView2 != null)
			{
				sceneView2.Cascade = sceneView3;
			}
			sceneView2 = sceneView3;
		}
		return sceneView;
	}

	public override string ToString()
	{
		return Type.ToString() + ": " + Shading;
	}
}
