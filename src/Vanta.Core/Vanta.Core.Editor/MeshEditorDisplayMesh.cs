using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;

namespace Vanta.Core.Editor;

public class MeshEditorDisplayMesh : Shape
{
	public ShapeVertex[] Vertices;

	public MeshEditorDisplayMesh(ShapeVertex[] vertices, MeshTopology topology, bool selection)
	{
		Name = "MeshEditorDisplayMesh";
		Vertices = vertices;
		Topology = topology;
		CalculateVertexNormals();
		SetVertices(Vertices);
		UpdateBounds();
		uint v = 2u;
		float v2 = 0f;
		float v3 = 6f;
		switch (Topology)
		{
		case MeshTopology.TriangleList:
			if (selection)
			{
				v = 0u;
			}
			break;
		case MeshTopology.LineList:
			v = 0u;
			v2 = 1f;
			break;
		case MeshTopology.PointList:
			v = 0u;
			v2 = 5f;
			break;
		}
		SetOverlayShader<OverlayShader>(ShaderBucket.Overlay1);
		ShaderInputs = Shader.CreateShaderInputs();
		ShaderInputs.SetUInt32(1061757832u, v);
		ShaderInputs.SetFloat(402313102u, 2f);
		ShaderInputs.SetFloat(2302701152u, 8f);
		ShaderInputs.SetFloat(691835170u, 1f);
		ShaderInputs.SetFloat3(1506905892u, new Vector3(0.5f, 0f, 0f));
		ShaderInputs.SetFloat(3084573439u, v2);
		ShaderInputs.SetFloat(708786941u, v3);
	}

	public void UpdateVertices(ShapeVertex[] vertices)
	{
		Vertices = vertices;
		CalculateVertexNormals();
		SetVertices(Vertices);
		UpdateBounds();
		UpdateThisFrame = true;
	}

	private void CalculateVertexNormals()
	{
		if (Vertices != null && Topology == MeshTopology.TriangleList)
		{
			int num = Vertices.Length / 3;
			for (int i = 0; i < num; i++)
			{
				int num2 = i * 3;
				int num3 = num2 + 1;
				int num4 = num2 + 2;
				Vector3 vector = Vertices[num2].Position.XYZ();
				Vector3 vector2 = Vertices[num3].Position.XYZ();
				Vector3 vector3 = Vertices[num4].Position.XYZ();
				Vector3 vector4 = Vector3.Normalize(vector2 - vector);
				Vector3 vector5 = Vector3.Normalize(vector3 - vector);
				Vector3 normal = Vector3.Normalize(Vector3.Cross(vector4, vector5));
				Vertices[num2].Normal = normal;
				Vertices[num3].Normal = normal;
				Vertices[num4].Normal = normal;
				Vertices[num2].Tangent = Vector4.UnitX;
				Vertices[num3].Tangent = Vector4.UnitX;
				Vertices[num4].Tangent = Vector4.UnitX;
			}
		}
	}
}
