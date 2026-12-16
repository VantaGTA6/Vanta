using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.UI;

public class UISpline : UIControl
{
	public int Resolution = 100;

	public float Thickness = 2f;

	public Vector2 Point0;

	public Vector2 Point1;

	public Vector2 Point2;

	public Vector2 Point3;

	private Vector2 TargetPos;

	private byte[] MeshData;

	private bool MeshDataUpdate;

	private VertexLayout MeshVertexLayout = new VertexLayout("PC", "35");

	public UISpline(float thickness = 2f, int resolution = 100)
	{
		Thickness = thickness;
		Resolution = resolution;
		SetDesignSize(1f, 1f);
		BackColour = ColourF.White;
	}

	public void SetControlPoints(in Vector2 targetPos, in Vector2 p0, in Vector2 p1, in Vector2 p2, in Vector2 p3)
	{
		if (!(TargetPos == targetPos) || !(Point0 == p0) || !(Point1 == p1) || !(Point2 == p2) || !(Point3 == p3))
		{
			Point0 = p0;
			Point1 = p1;
			Point2 = p2;
			Point3 = p3;
			TargetPos = targetPos;
			BuildMesh();
		}
	}

	public void SetResolution(int resolution)
	{
		if (Resolution != resolution)
		{
			Resolution = resolution;
			BuildMesh();
		}
	}

	public void SetThickness(float thickness)
	{
		if (Thickness != thickness)
		{
			Thickness = thickness;
			BuildMesh();
		}
	}

	private void BuildMesh()
	{
		int num = Resolution * 6;
		int num2 = 16;
		int num3 = num * num2;
		if (MeshData == null || MeshData.Length != num3)
		{
			MeshData = new byte[num3];
			for (int i = 0; i < num; i++)
			{
				BufferUtil.WriteUint(MeshData, i * num2 + 12, uint.MaxValue);
			}
		}
		float num4 = Thickness * 0.5f;
		for (int j = 0; j < Resolution; j++)
		{
			float t = (float)j / (float)Resolution;
			float t2 = (float)(j + 1) / (float)Resolution;
			Vector2 vector = FloatUtil.CubicBezier(t, in Point0, in Point1, in Point2, in Point3, out var td);
			Vector2 vector2 = FloatUtil.CubicBezier(t2, in Point0, in Point1, in Point2, in Point3, out var td2);
			Vector2 vector3 = new Vector2(td.Y, 0f - td.X).GetSafeNormal(default(Vector2)) * num4;
			Vector2 vector4 = new Vector2(td2.Y, 0f - td2.X).GetSafeNormal(default(Vector2)) * num4;
			Vector3 v = new Vector3(vector + vector3, 0f);
			Vector3 v2 = new Vector3(vector - vector3, 0f);
			Vector3 v3 = new Vector3(vector2 + vector4, 0f);
			Vector3 v4 = new Vector3(vector2 - vector4, 0f);
			int num5 = j * 6 * num2;
			BufferUtil.WriteVector3(MeshData, num5, ref v);
			num5 += num2;
			BufferUtil.WriteVector3(MeshData, num5, ref v2);
			num5 += num2;
			BufferUtil.WriteVector3(MeshData, num5, ref v3);
			num5 += num2;
			BufferUtil.WriteVector3(MeshData, num5, ref v3);
			num5 += num2;
			BufferUtil.WriteVector3(MeshData, num5, ref v2);
			num5 += num2;
			BufferUtil.WriteVector3(MeshData, num5, ref v4);
		}
		if (Mesh == null)
		{
			Mesh mesh = new Mesh();
			mesh.Name = "UISpline";
			mesh.VertexLayout = MeshVertexLayout;
			mesh.VertexStride = mesh.VertexLayout.Stride;
			mesh.VertexData = new byte[MeshData.Length];
			mesh.VertexCount = Resolution * 6;
			mesh.VertexData = MeshData;
			MeshData = null;
			Mesh = mesh;
			SetDesignPosition(TargetPos.X, TargetPos.Y);
		}
		else
		{
			MeshDataUpdate = true;
			SetNeedsRenderSync(needsRenderSync: true);
		}
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		SetNeedsRenderSync(needsRenderSync: false);
		if (Mesh != null && MeshData != null && MeshDataUpdate)
		{
			MeshDataUpdate = false;
			if (Mesh.VertexData?.Length != MeshData.Length)
			{
				Mesh.VertexCount = Resolution * 6;
				Mesh.VertexData = new byte[MeshData.Length];
			}
			Buffer.BlockCopy(MeshData, 0, Mesh.VertexData, 0, MeshData.Length);
			Mesh.UpdateThisFrame = true;
			SetDesignPosition(TargetPos.X, TargetPos.Y);
		}
	}
}
