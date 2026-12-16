using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.UI;

public class UIShape : UIControl
{
	private static VertexLayout MeshVertexLayout = new VertexLayout("PC", "35");

	private Vector2 TargetPos;

	private bool UseTargetPos;

	private byte[] MeshData;

	private bool MeshDataUpdate;

	private int MeshVertexCount;

	private List<UIShapeVertex> Vertices = new List<UIShapeVertex>();

	private string ShapeName;

	public Colour DrawColour = Colour.White;

	public UIShape(string name = null)
	{
		ShapeName = name;
		BackColour = ColourF.White;
		SetDesignSize(1f, 1f);
	}

	public void SetTargetPos(float x, float y)
	{
		TargetPos = new Vector2(x, y);
		UseTargetPos = true;
	}

	public void ClearVertices()
	{
		Vertices.Clear();
	}

	public void AddVertex(in Vector2 p, Colour colour)
	{
		Vertices.Add(new UIShapeVertex
		{
			Position = new Vector3(p, 0f),
			Colour = colour
		});
	}

	public void DrawTri(in Vector2 p0, in Vector2 p1, in Vector2 p2, Colour colour)
	{
		AddVertex(in p0, colour);
		AddVertex(in p1, colour);
		AddVertex(in p2, colour);
	}

	public void DrawQuad(in Vector2 p00, in Vector2 p01, in Vector2 p10, in Vector2 p11, Colour colour)
	{
		AddVertex(in p00, colour);
		AddVertex(in p01, colour);
		AddVertex(in p10, colour);
		AddVertex(in p10, colour);
		AddVertex(in p01, colour);
		AddVertex(in p11, colour);
	}

	public void DrawPoint(in Vector2 p, float thickness = 2f, Colour colour = default(Colour))
	{
		if (colour == default(Colour))
		{
			colour = DrawColour;
		}
		float num = thickness * 0.5f;
		DrawQuad(p + new Vector2(0f - num, 0f - num), p + new Vector2(0f - num, num), p + new Vector2(num, 0f - num), p + new Vector2(num, num), colour);
	}

	public void DrawLine(in Vector2 p0, in Vector2 p1, float thickness = 2f, Colour colour = default(Colour))
	{
		if (colour == default(Colour))
		{
			colour = DrawColour;
		}
		float num = thickness * 0.5f;
		Vector2 vector = p1 - p0;
		Vector2 vector2 = new Vector2(vector.Y, 0f - vector.X).GetSafeNormal(default(Vector2)) * num;
		DrawQuad(p0 + vector2, p0 - vector2, p1 + vector2, p1 - vector2, colour);
	}

	public void DrawSpline(in Vector2 p0, in Vector2 p1, in Vector2 p2, in Vector2 p3, float thickness = 2f, int segments = 32, Colour colour = default(Colour))
	{
		if (colour == default(Colour))
		{
			colour = DrawColour;
		}
		float num = thickness * 0.5f;
		for (int i = 0; i < segments; i++)
		{
			float t = (float)i / (float)segments;
			float t2 = (float)(i + 1) / (float)segments;
			Vector2 vector = FloatUtil.CubicBezier(t, in p0, in p1, in p2, in p3, out var td);
			Vector2 vector2 = FloatUtil.CubicBezier(t2, in p0, in p1, in p2, in p3, out var td2);
			Vector2 vector3 = new Vector2(td.Y, 0f - td.X).GetSafeNormal(default(Vector2)) * num;
			Vector2 vector4 = new Vector2(td2.Y, 0f - td2.X).GetSafeNormal(default(Vector2)) * num;
			DrawQuad(vector + vector3, vector - vector3, vector2 + vector4, vector2 - vector4, colour);
		}
	}

	public void DrawArc(in Vector2 cen, float rad, float g0 = 0f, float g1 = 1f, float thickness = 2f, int segments = 32, Colour colour = default(Colour))
	{
		if (colour == default(Colour))
		{
			colour = DrawColour;
		}
		float num = thickness * 0.5f;
		float num2 = MathF.Min(g0, g1);
		float num3 = MathF.Max(g0, g1) - num2;
		for (int i = 0; i < segments; i++)
		{
			float num4 = (float)i / (float)segments;
			float num5 = (float)(i + 1) / (float)segments;
			Vector2 vector = FloatUtil.Circle(num2 + num3 * num4, rad);
			Vector2 vector2 = FloatUtil.Circle(num2 + num3 * num5, rad);
			Vector2 vector3 = vector.GetSafeNormal(default(Vector2)) * num;
			Vector2 vector4 = vector2.GetSafeNormal(default(Vector2)) * num;
			DrawQuad(cen + (vector + vector3), cen + (vector - vector3), cen + (vector2 + vector4), cen + (vector2 - vector4), colour);
		}
	}

	public void DrawArcSector(in Vector2 cen, float rad, float g0 = 0f, float g1 = 1f, int segments = 32, Colour colour = default(Colour))
	{
		if (colour == default(Colour))
		{
			colour = DrawColour;
		}
		float num = MathF.Min(g0, g1);
		float num2 = MathF.Max(g0, g1) - num;
		for (int i = 0; i < segments; i++)
		{
			float num3 = (float)i / (float)segments;
			float num4 = (float)(i + 1) / (float)segments;
			Vector2 vector = FloatUtil.Circle(num + num2 * num3, rad);
			Vector2 vector2 = FloatUtil.Circle(num + num2 * num4, rad);
			DrawTri(in cen, cen + vector2, cen + vector, colour);
		}
	}

	public void BuildMesh()
	{
		MeshVertexCount = Vertices.Count;
		int meshVertexCount = MeshVertexCount;
		int num = 16;
		int num2 = meshVertexCount * num;
		if (MeshData == null || MeshData.Length != num2)
		{
			MeshData = new byte[num2];
		}
		for (int i = 0; i < Vertices.Count; i++)
		{
			UIShapeVertex s = Vertices[i];
			BufferUtil.WriteStruct(MeshData, i * num, ref s);
		}
		if (Mesh == null)
		{
			Mesh mesh = new Mesh();
			mesh.Name = ShapeName ?? "UIShape";
			mesh.VertexLayout = MeshVertexLayout;
			mesh.VertexStride = mesh.VertexLayout.Stride;
			mesh.VertexData = new byte[MeshData.Length];
			mesh.VertexCount = MeshVertexCount;
			mesh.VertexData = MeshData;
			MeshData = null;
			Mesh = mesh;
			if (UseTargetPos)
			{
				SetDesignPosition(TargetPos.X, TargetPos.Y);
			}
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
				Mesh.VertexCount = MeshVertexCount;
				Mesh.VertexData = new byte[MeshData.Length];
			}
			Buffer.BlockCopy(MeshData, 0, Mesh.VertexData, 0, MeshData.Length);
			Mesh.UpdateThisFrame = true;
			if (UseTargetPos)
			{
				SetDesignPosition(TargetPos.X, TargetPos.Y);
			}
		}
	}
}
