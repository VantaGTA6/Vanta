using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;

namespace Vanta.Core.Editor;

public class EditorVertexDataMesh : Mesh
{
	public Mesh SourceMesh;

	public static VertexLayout DefaultLayout = new VertexLayout(1331uL, 1072uL);

	public static VertexLayout SkinLayout = new VertexLayout(107304243uL, 35722288uL);

	public EditorVertexDataMesh(Mesh source, EditorVertexDataMode mode, int semanticIndex, bool wireframe)
	{
		if (source == null)
		{
			return;
		}
		SourceMesh = source;
		Topology = source.Topology;
		VertexLayout = (source.IsSkin ? SkinLayout : DefaultLayout);
		VertexStride = VertexLayout.Stride;
		VertexCount = source.VertexCount;
		VertexData = new byte[VertexStride * VertexCount];
		Indices = source.Indices;
		BoundingBox = source.BoundingBox;
		BoundingSphere = source.BoundingSphere;
		IsSkin = source.IsSkin;
		BoneIndex = source.BoneIndex;
		DontCastShadows = source.DontCastShadows;
		PositionOffset = 0;
		PositionStride = 12;
		PositionFormat = VertexElementFormat.Float3;
		NonInterleaved = false;
		RigMode = source.RigMode;
		Rig = source.Rig;
		Polygons = source.Polygons;
		PolygonsMap = source.PolygonsMap;
		Enabled = source.Enabled;
		SetDefaultShader();
		if (wireframe)
		{
			ShaderState = new ShaderState(ShaderState.Raster.WireframeDS, ShaderState.Blend.Default, ShaderState.Depth.Enabled);
		}
		uint num = 0u;
		if (IsSkin)
		{
			DataBag2 shaderInputs = source.ShaderInputs;
			if (shaderInputs != null)
			{
				num = shaderInputs.GetUInt32(3563889113u);
				if (num != 0)
				{
					ShaderInputs = Shader.CreateShaderInputs();
					ShaderInputs.SetUInt32(3563889113u, num);
				}
			}
		}
		if (source.VertexData == null)
		{
			return;
		}
		char c = 'C';
		int num2 = 0;
		switch (mode)
		{
		case EditorVertexDataMode.Texcoord:
			c = 'T';
			break;
		case EditorVertexDataMode.Normals:
			c = 'N';
			break;
		case EditorVertexDataMode.Tangents:
			c = 'X';
			break;
		case EditorVertexDataMode.Binormals:
			c = 'Y';
			break;
		case EditorVertexDataMode.BoneWeights:
			c = 'W';
			num2 = semanticIndex;
			semanticIndex = 0;
			break;
		}
		VertexLayout vertexLayout = source.VertexLayout;
		(VertexElementFormat, int, int) tuple = (VertexElementFormat.None, 0, 0);
		(VertexElementFormat, int, int) tuple2 = (VertexElementFormat.None, 0, 0);
		(VertexElementFormat, int, int) tuple3 = (VertexElementFormat.None, 0, 0);
		(VertexElementFormat, int, int) tuple4 = (VertexElementFormat.None, 0, 0);
		(VertexElementFormat, int, int) tuple5 = (VertexElementFormat.None, 0, 0);
		(VertexElementFormat, int, int) tuple6 = (VertexElementFormat.None, 0, 0);
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		int num6 = 0;
		bool flag = false;
		for (int i = 0; i < 16; i++)
		{
			VertexElementFormat elementFormat = vertexLayout.GetElementFormat(i);
			if (elementFormat == VertexElementFormat.None)
			{
				break;
			}
			int sizeInBytes = VertexElementFormats.GetSizeInBytes(elementFormat);
			char elementSemantic = vertexLayout.GetElementSemantic(i);
			if (elementSemantic == 'N' && tuple.Item1 == VertexElementFormat.None)
			{
				tuple = (elementFormat, sizeInBytes, num3);
				if (elementFormat == VertexElementFormat.Colour || elementFormat == VertexElementFormat.Dec3N)
				{
					flag = true;
				}
			}
			if (elementSemantic == c)
			{
				if (num4 == semanticIndex)
				{
					tuple2 = (elementFormat, sizeInBytes, num3);
				}
				num4++;
			}
			if (elementSemantic == 'W')
			{
				if (num5 == 0)
				{
					tuple3 = (elementFormat, sizeInBytes, num3);
				}
				if (num5 == 1)
				{
					tuple4 = (elementFormat, sizeInBytes, num3);
				}
				num5++;
			}
			if (elementSemantic == 'I')
			{
				if (num6 == 0)
				{
					tuple5 = (elementFormat, sizeInBytes, num3);
				}
				if (num6 == 1)
				{
					tuple6 = (elementFormat, sizeInBytes, num3);
				}
				num6++;
			}
			num3 += sizeInBytes;
		}
		for (int num7 = 0; num7 < VertexCount; num7++)
		{
			Vector3 vertexPosition = source.GetVertexPosition(num7);
			Vector4 v = ((tuple.Item1 != VertexElementFormat.None) ? source.GetVertexValue(num7, tuple.Item1, tuple.Item2, tuple.Item3) : Vector4.UnitZ);
			Vector4 v2 = ((tuple2.Item1 != VertexElementFormat.None) ? source.GetVertexValue(num7, tuple2.Item1, tuple2.Item2, tuple2.Item3) : Vector4.UnitW);
			switch (mode)
			{
			case EditorVertexDataMode.None:
				v2 = Vector4.One;
				break;
			case EditorVertexDataMode.ColourA:
				v2 = new Vector4(new Vector3(v2.W), 1f);
				break;
			case EditorVertexDataMode.ColourRGB:
			case EditorVertexDataMode.Texcoord:
				v2 = new Vector4(v2.XYZ(), 1f);
				break;
			case EditorVertexDataMode.Normals:
			case EditorVertexDataMode.Tangents:
			case EditorVertexDataMode.Binormals:
				v2 = new Vector4(v2.XYZ() * 0.5f + new Vector3(0.5f), 1f);
				break;
			case EditorVertexDataMode.BoneWeights:
				v2 = Vector4.One;
				break;
			}
			Vector4 v3;
			Vector4 v4;
			Colour val;
			Colour val2;
			float value;
			if (IsSkin)
			{
				v3 = ((tuple3.Item1 != VertexElementFormat.None) ? source.GetVertexValue(num7, tuple3.Item1, tuple3.Item2, tuple3.Item3) : Vector4.Zero);
				v4 = ((tuple4.Item1 != VertexElementFormat.None) ? source.GetVertexValue(num7, tuple4.Item1, tuple4.Item2, tuple4.Item3) : Vector4.Zero);
				val = ((tuple5.Item1 != VertexElementFormat.None) ? source.GetVertexElement<Colour>(num7, tuple5.Item2, tuple5.Item3) : default(Colour));
				val2 = ((tuple6.Item1 != VertexElementFormat.None) ? source.GetVertexElement<Colour>(num7, tuple6.Item2, tuple6.Item3) : default(Colour));
				if (tuple3.Item1 != VertexElementFormat.None)
				{
					SetVertexValue(num7, VertexElementFormat.Colour, 4, 28, in v3);
				}
				if (tuple4.Item1 != VertexElementFormat.None)
				{
					SetVertexValue(num7, VertexElementFormat.Colour, 4, 32, in v4);
				}
				if (tuple5.Item1 != VertexElementFormat.None)
				{
					SetVertexElement(num7, 4, 36, val);
				}
				if (tuple6.Item1 != VertexElementFormat.None)
				{
					SetVertexElement(num7, 4, 40, val2);
				}
				if (mode == EditorVertexDataMode.BoneWeights)
				{
					value = 0f;
					bool num8;
					if (num != 1)
					{
						if (num != 2)
						{
							goto IL_0567;
						}
						num8 = val.R > 254;
					}
					else
					{
						num8 = val.B > 254;
					}
					if (!num8)
					{
						goto IL_0567;
					}
					goto IL_05ff;
				}
			}
			goto IL_0612;
			IL_05ff:
			v2 = new Vector4(new Vector3(value), 1f);
			goto IL_0612;
			IL_0567:
			if (val.R == num2)
			{
				value = v3.X;
			}
			if (val.G == num2)
			{
				value = v3.Y;
			}
			if (val.B == num2)
			{
				value = v3.Z;
			}
			if (val.A == num2)
			{
				value = v3.W;
			}
			if (val2.R == num2)
			{
				value = v4.X;
			}
			if (val2.G == num2)
			{
				value = v4.Y;
			}
			if (val2.B == num2)
			{
				value = v4.Z;
			}
			if (val2.A == num2)
			{
				value = v4.W;
			}
			goto IL_05ff;
			IL_0612:
			if (flag)
			{
				v = new Vector4(v.XYZ() * 2f - Vector3.One, 0f);
			}
			SetVertexPosition(num7, vertexPosition);
			SetVertexValue(num7, VertexElementFormat.Float3, 12, 12, in v);
			SetVertexValue(num7, VertexElementFormat.Colour, 4, 24, in v2);
		}
	}
}
