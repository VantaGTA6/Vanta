using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class CSMShadowView : ShadowView
{
	public List<CSMShadowmapCascade> Cascades;

	public Vector3 SceneCamPos;

	public Matrix4x4 SceneCamView;

	public Matrix4x4 LightView;

	public Vector3 LightDirection;

	public Vector3 SceneOrigin;

	public CSMShadowmapVars RenderVars;

	public CSMShadowmapCascadeRenderData[] RenderCascades;

	private float[] CascadeIntervals = new float[8] { 7f, 20f, 65f, 500f, 1000f, 3000f, 5000f, 10000f };

	private Vector4[] vFrustumPoints = new Vector4[8];

	private CSMShadowmapTriangle[] triangleList = new CSMShadowmapTriangle[16];

	private int[] iPointPassesCollision = new int[3];

	private static readonly Vector3[] vExtentsMap = new Vector3[8]
	{
		new Vector3(1f, 1f, -1f),
		new Vector3(-1f, 1f, -1f),
		new Vector3(1f, -1f, -1f),
		new Vector3(-1f, -1f, -1f),
		new Vector3(1f, 1f, 1f),
		new Vector3(-1f, 1f, 1f),
		new Vector3(1f, -1f, 1f),
		new Vector3(-1f, -1f, 1f)
	};

	private static readonly Vector4[] HomogeneousPoints = new Vector4[6]
	{
		new Vector4(1f, 0f, 1f, 1f),
		new Vector4(-1f, 0f, 1f, 1f),
		new Vector4(0f, 1f, 1f, 1f),
		new Vector4(0f, -1f, 1f, 1f),
		new Vector4(0f, 0f, 0f, 1f),
		new Vector4(0f, 0f, 1f, 1f)
	};

	private static readonly int[] iAABBTriIndexes = new int[36]
	{
		0, 1, 2, 1, 2, 3, 4, 5, 6, 5,
		6, 7, 0, 2, 4, 2, 4, 6, 1, 3,
		5, 3, 5, 7, 0, 1, 4, 1, 4, 5,
		2, 3, 6, 3, 6, 7
	};

	public CSMShadowView()
	{
		int num = CSMShadowmap.TextureSize.GetInt();
		int num2 = Math.Min(CSMShadowmap.CascadeCount.GetInt(), 8);
		Cascades = new List<CSMShadowmapCascade>(num2);
		for (int i = 0; i < num2; i++)
		{
			CSMShadowmapCascade item = new CSMShadowmapCascade
			{
				Index = i,
				ZNear = 0f,
				ZFar = 1f,
				RenderData = 
				{
					IntervalNear = 0f,
					IntervalFar = 1f
				},
				DepthRenderVP = new Viewport
				{
					Height = num,
					Width = num,
					MaxDepth = 1f,
					MinDepth = 0f,
					X = num * i,
					Y = 0f
				}
			};
			Cascades.Add(item);
		}
		RenderCascades = new CSMShadowmapCascadeRenderData[num2];
	}

	public void Update(Camera cam, Vector3 lightDir)
	{
		lightDir = -lightDir;
		Vector3 position = cam.Position;
		Matrix4x4 viewMatrix = cam.ViewMatrix;
		Matrix4x4 projMatrix = cam.ProjMatrix;
		int num = CSMShadowmap.TextureSize.GetInt();
		Vector3 vector = position;
		float num2 = 20f;
		SceneOrigin.X = vector.X - vector.X % num2;
		SceneOrigin.Y = vector.Y - vector.Y % num2;
		SceneOrigin.Z = vector.Z - vector.Z % num2;
		SceneCamPos = vector - SceneOrigin;
		Matrix4x4 value = Matrix4x4.CreateTranslation(-SceneCamPos);
		SceneCamView = Matrix4x4.Multiply(value, viewMatrix);
		Matrix4x4 m = Matrix4x4Ext.Invert(in SceneCamView);
		// A directional light parallel to the reference up axis has no valid look-at basis.
		// Use an alternate axis near the pole; ordinary directions retain the existing convention.
		Vector3 lightUp = MathF.Abs(Vector3.Dot(Vector3.Normalize(lightDir), Vector3.UnitY)) > 0.9999f
			? Vector3.UnitZ : Vector3.UnitY;
		LightView = Matrix4x4Ext.LookAtLH(up: lightUp, eye: lightDir, target: Vector3.Zero);
		LightDirection = lightDir;
		Vector4 vector2 = new Vector4(float.MaxValue);
		Vector4 vector3 = new Vector4(float.MinValue);
		CascadeIntervals[0] = CSMShadowmap.CascadeInterval0.GetFloat();
		CascadeIntervals[1] = CSMShadowmap.CascadeInterval1.GetFloat();
		CascadeIntervals[2] = CSMShadowmap.CascadeInterval2.GetFloat();
		CascadeIntervals[3] = CSMShadowmap.CascadeInterval3.GetFloat();
		CascadeIntervals[4] = CSMShadowmap.CascadeInterval4.GetFloat();
		CascadeIntervals[5] = CSMShadowmap.CascadeInterval5.GetFloat();
		CascadeIntervals[6] = CSMShadowmap.CascadeInterval6.GetFloat();
		CascadeIntervals[7] = CSMShadowmap.CascadeInterval7.GetFloat();
		int num3 = Math.Min(Cascades.Count, 8);
		for (int i = 0; i < num3; i++)
		{
			CSMShadowmapCascade cSMShadowmapCascade = Cascades[i];
			float num4 = 0f;
			float num5 = CascadeIntervals[i];
			CreateFrustumPointsFromCascadeInterval(num4, num5, projMatrix, ref vFrustumPoints);
			// A near-to-far diagonal does not bound a wide perspective slice: two
			// far-plane corners can be farther apart. Use the complete diameter
			// so any light orientation contains all eight receiver corners. Compute
			// in camera space to keep texel size independent of camera translation.
			float diameter = 0f;
			for (int a = 0; a < 8; a++)
				for (int b = a + 1; b < 8; b++)
					diameter = MathF.Max(diameter, (vFrustumPoints[a] - vFrustumPoints[b]).XYZ().Length());
			Vector4 vector4 = vector2;
			Vector4 vector5 = vector3;
			for (int j = 0; j < 8; j++)
			{
				vFrustumPoints[j] = m.Multiply(in vFrustumPoints[j]);
				Vector4 value2 = LightView.Multiply(in vFrustumPoints[j]);
				vector4 = Vector4.Min(value2, vector4);
				vector5 = Vector4.Max(value2, vector5);
			}
			// Keep one texel on either side before snapping the minimum. The
			// extent then stays fixed and the positive edge cannot shrink.
			diameter = MathF.Max(diameter, MathF.Max(vector5.X - vector4.X, vector5.Y - vector4.Y));
			float num6 = diameter * num / Math.Max(1, num - 2);
			float num7 = num6 / num;
			Vector4 vector6 = (new Vector4(num6) - (vector5 - vector4)) * 0.5f;
			vector6.Z = 0f;
			vector6.W = 0f;
			vector5 += vector6;
			vector4 -= vector6;
			vector4.X = MathF.Floor(vector4.X / num7) * num7;
			vector4.Y = MathF.Floor(vector4.Y / num7) * num7;
			vector5.X = vector4.X + num6;
			vector5.Y = vector4.Y + num6;
			vector4.Z = MathF.Floor(vector4.Z);
			vector5.Z = MathF.Floor(vector5.Z);
			float num8 = vector4.Z - num2;
			float num9 = vector5.Z + num2;
			cSMShadowmapCascade.RenderData.Ortho = Matrix4x4Ext.OrthoOffCenterLH(vector4.X, vector5.X, vector4.Y, vector5.Y, num8, num9);
			cSMShadowmapCascade.ZNear = num8;
			cSMShadowmapCascade.ZFar = num9;
			cSMShadowmapCascade.RenderData.Matrix = Matrix4x4.Multiply(LightView, cSMShadowmapCascade.RenderData.Ortho);
			cSMShadowmapCascade.RenderData.MatrixInv = Matrix4x4Ext.Invert(in cSMShadowmapCascade.RenderData.Matrix);
			cSMShadowmapCascade.RenderData.IntervalNear = num4;
			cSMShadowmapCascade.RenderData.IntervalFar = num5;
			cSMShadowmapCascade.RenderData.WorldUnitsPerTexel = num7;
			cSMShadowmapCascade.RenderData.WorldUnitsToCascadeUnits = 2f / num6;
		}
	}

	public override Shadowmap CreateShadowmap(Device device)
	{
		return new CSMShadowmap(device, this);
	}

	public override long EstimateVramUsage()
	{
		return CSMShadowmap.EstimateVramUsage();
	}

	public override void UpdateRenderData()
	{
		for (int i = 0; i < Cascades.Count; i++)
		{
			RenderCascades[i] = Cascades[i].RenderData;
		}
		RenderVars.CamScenePos = new Vector4(SceneCamPos, 0f);
		RenderVars.CamSceneView = SceneCamView;
		RenderVars.LightView = LightView;
		RenderVars.LightDir = new Vector4(LightDirection, 0f);
		Matrix4x4 value = Matrix4x4.CreateScale(0.5f, -0.5f, 1f);
		Matrix4x4 value2 = Matrix4x4.CreateTranslation(0.5f, 0.5f, 0f);
		Matrix4x4 value3 = Matrix4x4.Multiply(value, value2);
		int num = Math.Min(RenderCascades.Length, 8);
		for (int j = 0; j < num; j++)
		{
			CSMShadowmapCascadeRenderData cSMShadowmapCascadeRenderData = RenderCascades[j];
			Matrix4x4 matrix4x = Matrix4x4.Multiply(cSMShadowmapCascadeRenderData.Ortho, value3);
			RenderVars.CascadeScales.Set(j, new Vector4(matrix4x.M11, matrix4x.M22, matrix4x.M33, 1f));
			RenderVars.CascadeOffsets.Set(j, new Vector4(matrix4x.M41, matrix4x.M42, matrix4x.M43, 0f));
			RenderVars.CascadeDepths.Set(j, new Vector4(cSMShadowmapCascadeRenderData.IntervalFar, 0f, 0f, 0f));
		}
		RenderVars.CascadeCount = num;
		RenderVars.CascadeVisual = 0;
		RenderVars.PCFLoopStart = CSMShadowmap.PCFSize.GetInt() / -2;
		RenderVars.PCFLoopEnd = CSMShadowmap.PCFSize.GetInt() / 2 + 1;
		float num2 = CSMShadowmap.TextureSize.GetInt();
		RenderVars.BorderPaddingMax = (num2 - 1f) / num2;
		RenderVars.BorderPaddingMin = 1f / num2;
		RenderVars.Bias = CSMShadowmap.PCFOffset.GetFloat();
		RenderVars.BlurBetweenCascades = CSMShadowmap.BlurBetweenCascades.GetFloat();
		RenderVars.CascadeCountInv = 1f / (float)num;
		RenderVars.TexelSize = 1f / num2;
		RenderVars.TexelSizeX = RenderVars.TexelSize / (float)num;
		RenderVars.ShadowMaxDistance = CSMShadowmap.MaxShadowDistance.GetFloat();
	}

	private void CreateAABBPoints(ref Vector4[] vAABBPoints, Vector3 vCenter, Vector3 vExtents)
	{
		for (int i = 0; i < 8; i++)
		{
			vAABBPoints[i] = new Vector4(vExtentsMap[i] * vExtents + vCenter, 1f);
		}
	}

	private void ComputeFrustumFromProjection(out CSMShadowmapFrustum sf, Matrix4x4 pProjection)
	{
		Matrix4x4.Invert(pProjection, out var result);
		Vector4 vector = result.Multiply(in HomogeneousPoints[0]);
		Vector4 vector2 = result.Multiply(in HomogeneousPoints[1]);
		Vector4 vector3 = result.Multiply(in HomogeneousPoints[2]);
		Vector4 vector4 = result.Multiply(in HomogeneousPoints[3]);
		Vector4 vector5 = result.Multiply(in HomogeneousPoints[4]);
		Vector4 vector6 = result.Multiply(in HomogeneousPoints[5]);
		sf = default;
		sf.Origin = new Vector3(0f, 0f, 0f);
		sf.Orientation = new Quaternion(0f, 0f, 0f, 1f);
		vector *= 1f / vector.Z;
		vector2 *= 1f / vector2.Z;
		vector3 *= 1f / vector3.Z;
		vector4 *= 1f / vector4.Z;
		sf.RightSlope = vector.X;
		sf.LeftSlope = vector2.X;
		sf.TopSlope = vector3.Y;
		sf.BottomSlope = vector4.Y;
		vector5 *= 1f / vector5.W;
		vector6 *= 1f / vector6.W;
		sf.Near = vector5.Z;
		sf.Far = vector6.Z;
	}

	private void CreateFrustumPointsFromCascadeInterval(float fCascadeIntervalBegin, float fCascadeIntervalEnd, Matrix4x4 vProjection, ref Vector4[] pvCornerPointsWorld)
	{
		ComputeFrustumFromProjection(out var sf, vProjection);
		sf.Near = 0f - fCascadeIntervalBegin;
		sf.Far = 0f - fCascadeIntervalEnd;
		Vector3 control = new Vector3(0f, 1f, 0f);
		Vector3 control2 = new Vector3(1f, 0f, 0f);
		Vector3 vector = new Vector3(sf.RightSlope, sf.TopSlope, 1f);
		Vector3 vector2 = new Vector3(sf.LeftSlope, sf.BottomSlope, 1f);
		Vector3 vector3 = new Vector3(sf.Near, sf.Near, sf.Near);
		Vector3 vector4 = new Vector3(sf.Far, sf.Far, sf.Far);
		Vector3 vector5 = vector * vector3;
		Vector3 vector6 = vector * vector4;
		Vector3 vector7 = vector2 * vector3;
		Vector3 vector8 = vector2 * vector4;
		pvCornerPointsWorld[0] = new Vector4(vector5, 1f);
		pvCornerPointsWorld[1] = new Vector4(control2.Select(vector5, vector7), 1f);
		pvCornerPointsWorld[2] = new Vector4(vector7, 1f);
		pvCornerPointsWorld[3] = new Vector4(control.Select(vector5, vector7), 1f);
		pvCornerPointsWorld[4] = new Vector4(vector6, 1f);
		pvCornerPointsWorld[5] = new Vector4(control2.Select(vector6, vector8), 1f);
		pvCornerPointsWorld[6] = new Vector4(vector8, 1f);
		pvCornerPointsWorld[7] = new Vector4(control.Select(vector6, vector8), 1f);
	}

	private void ComputeNearAndFar(out float fNearPlane, out float fFarPlane, Vector4 vLightCameraOrthographicMin, Vector4 vLightCameraOrthographicMax, Vector4[] pvPointsInCameraView)
	{
		fNearPlane = float.MaxValue;
		fFarPlane = float.MinValue;
		int num = 1;
		triangleList[0].pt0 = pvPointsInCameraView[0];
		triangleList[0].pt1 = pvPointsInCameraView[1];
		triangleList[0].pt2 = pvPointsInCameraView[2];
		triangleList[0].culled = false;
		float x = vLightCameraOrthographicMin.X;
		float x2 = vLightCameraOrthographicMax.X;
		float y = vLightCameraOrthographicMin.Y;
		float y2 = vLightCameraOrthographicMax.Y;
		for (int i = 0; i < 12; i++)
		{
			triangleList[0].pt0 = pvPointsInCameraView[iAABBTriIndexes[i * 3]];
			triangleList[0].pt1 = pvPointsInCameraView[iAABBTriIndexes[i * 3 + 1]];
			triangleList[0].pt2 = pvPointsInCameraView[iAABBTriIndexes[i * 3 + 2]];
			num = 1;
			triangleList[0].culled = false;
			for (int j = 0; j < 4; j++)
			{
				float num2;
				int index;
				switch (j)
				{
				case 0:
					num2 = x;
					index = 0;
					break;
				case 1:
					num2 = x2;
					index = 0;
					break;
				case 2:
					num2 = y;
					index = 1;
					break;
				default:
					num2 = y2;
					index = 1;
					break;
				}
				for (int k = 0; k < num; k++)
				{
					if (triangleList[k].culled)
					{
						continue;
					}
					int num3 = 0;
					switch (j)
					{
					case 0:
					{
						for (int num4 = 0; num4 < 3; num4++)
						{
							if (triangleList[k].pt(num4).X > vLightCameraOrthographicMin.X)
							{
								iPointPassesCollision[num4] = 1;
							}
							else
							{
								iPointPassesCollision[num4] = 0;
							}
							num3 += iPointPassesCollision[num4];
						}
						break;
					}
					case 1:
					{
						for (int m = 0; m < 3; m++)
						{
							if (triangleList[k].pt(m).X < vLightCameraOrthographicMax.X)
							{
								iPointPassesCollision[m] = 1;
							}
							else
							{
								iPointPassesCollision[m] = 0;
							}
							num3 += iPointPassesCollision[m];
						}
						break;
					}
					case 2:
					{
						for (int n = 0; n < 3; n++)
						{
							if (triangleList[k].pt(n).Y > vLightCameraOrthographicMin.Y)
							{
								iPointPassesCollision[n] = 1;
							}
							else
							{
								iPointPassesCollision[n] = 0;
							}
							num3 += iPointPassesCollision[n];
						}
						break;
					}
					default:
					{
						for (int l = 0; l < 3; l++)
						{
							if (triangleList[k].pt(l).Y < vLightCameraOrthographicMax.Y)
							{
								iPointPassesCollision[l] = 1;
							}
							else
							{
								iPointPassesCollision[l] = 0;
							}
							num3 += iPointPassesCollision[l];
						}
						break;
					}
					}
					if (iPointPassesCollision[1] != 0 && iPointPassesCollision[0] == 0)
					{
						Vector4 pt = triangleList[k].pt0;
						triangleList[k].pt0 = triangleList[k].pt1;
						triangleList[k].pt1 = pt;
						iPointPassesCollision[0] = 1;
						iPointPassesCollision[1] = 0;
					}
					if (iPointPassesCollision[2] != 0 && iPointPassesCollision[1] == 0)
					{
						Vector4 pt = triangleList[k].pt1;
						triangleList[k].pt1 = triangleList[k].pt2;
						triangleList[k].pt2 = pt;
						iPointPassesCollision[1] = 1;
						iPointPassesCollision[2] = 0;
					}
					if (iPointPassesCollision[1] != 0 && iPointPassesCollision[0] == 0)
					{
						Vector4 pt = triangleList[k].pt0;
						triangleList[k].pt0 = triangleList[k].pt1;
						triangleList[k].pt1 = pt;
						iPointPassesCollision[0] = 1;
						iPointPassesCollision[1] = 0;
					}
					switch (num3)
					{
					case 0:
						triangleList[k].culled = true;
						break;
					case 1:
					{
						triangleList[k].culled = false;
						Vector4 pt4 = triangleList[k].pt1 - triangleList[k].pt0;
						Vector4 pt5 = triangleList[k].pt2 - triangleList[k].pt0;
						float num7 = num2 - triangleList[k].pt0[index];
						float num8 = num7 / pt4[index];
						float num9 = num7 / pt5[index];
						pt4 *= num8;
						pt4 += triangleList[k].pt0;
						pt5 *= num9;
						pt5 += triangleList[k].pt0;
						triangleList[k].pt1 = pt5;
						triangleList[k].pt2 = pt4;
						break;
					}
					case 2:
					{
						triangleList[num] = triangleList[k + 1];
						triangleList[k].culled = false;
						triangleList[k + 1].culled = false;
						Vector4 pt2 = triangleList[k].pt0 - triangleList[k].pt2;
						Vector4 pt3 = triangleList[k].pt1 - triangleList[k].pt2;
						float num5 = (num2 - triangleList[k].pt2[index]) / pt2[index];
						pt2 *= num5;
						pt2 += triangleList[k].pt2;
						triangleList[k + 1].pt0 = triangleList[k].pt0;
						triangleList[k + 1].pt1 = triangleList[k].pt1;
						triangleList[k + 1].pt2 = pt2;
						float num6 = (num2 - triangleList[k].pt2[index]) / pt3[index];
						pt3 *= num6;
						pt3 += triangleList[k].pt2;
						triangleList[k].pt0 = triangleList[k + 1].pt1;
						triangleList[k].pt1 = triangleList[k + 1].pt2;
						triangleList[k].pt2 = pt3;
						num++;
						k++;
						break;
					}
					default:
						triangleList[k].culled = false;
						break;
					}
				}
			}
			for (int num10 = 0; num10 < num; num10++)
			{
				if (triangleList[num10].culled)
				{
					continue;
				}
				for (int num11 = 0; num11 < 3; num11++)
				{
					float z = triangleList[num10].pt(num11).Z;
					if (fNearPlane > z)
					{
						fNearPlane = z;
					}
					if (fFarPlane < z)
					{
						fFarPlane = z;
					}
				}
			}
		}
	}
}
