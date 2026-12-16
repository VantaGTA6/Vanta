using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Formats.Nif;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class NiMesh : Mesh
{
	public NiObject NiObject { get; set; }

	public string[] textureSet { get; set; }

	public bool IsEditorMarker { get; set; }

	public NiMesh(NiTriShape triShape)
	{
		if (triShape != null)
		{
			SetNiObject(triShape);
			SetBounds(triShape.boundingBox);
			SetTriShapeData(triShape.data?.Item as NiTriShapeData, triShape);
			SetupShader(triShape.bsProperties ?? triShape.properties);
		}
	}

	public NiMesh(NiTriStrips triStrips)
	{
		if (triStrips != null)
		{
			SetNiObject(triStrips);
			SetTriStripsData(triStrips.data?.Item as NiTriStripsData, triStrips);
			SetupShader(triStrips.bsProperties ?? triStrips.properties);
		}
	}

	public NiMesh(BSLODTriShape triShape)
	{
		if (triShape != null)
		{
			SetNiObject(triShape);
			SetBounds(triShape.boundingBox);
			SetTriShapeData(triShape.data?.Item as NiTriShapeData, triShape);
			SetupShader(triShape.bsProperties);
		}
	}

	public NiMesh(BSTriShape triShape)
	{
		if (triShape == null)
		{
			return;
		}
		SetNiObject(triShape);
		BoundingSphere boundingSphere = new BoundingSphere(triShape.boundingSphere.XYZ(), triShape.boundingSphere.W);
		if (boundingSphere.Radius <= 0f)
		{
			boundingSphere.Radius = 100f;
		}
		NiHeader header = NiObject.File.Header;
		if (header.UserVersion == 12)
		{
			if (header.UserVersion2 >= 130)
			{
				VertexLayout = GetEngineLayoutFO4(triShape.vertexDesc);
			}
			else if (header.UserVersion2 == 100)
			{
				VertexLayout = GetEngineLayoutSSE(triShape.vertexDesc);
			}
		}
		if (VertexLayout.IsEmpty)
		{
			throw new Exception($"Can't create NiMesh for {header.UserVersion} - {header.UserVersion2}");
		}
		VertexData = triShape.vertexData;
		Indices = triShape.indexData;
		VertexCount = triShape.numVertices;
		VertexStride = VertexLayout.Stride;
		BoundingSphere = boundingSphere;
		BoundingBox = new BoundingBox(boundingSphere.Center - new Vector3(boundingSphere.Radius), boundingSphere.Center + new Vector3(boundingSphere.Radius));
		if (triShape.skin?.Item is NiSkinInstance niSkinInstance)
		{
			NiSkinPartition niSkinPartition = niSkinInstance?.skinPartition?.Item;
			if (niSkinPartition != null)
			{
				_ = VertexData;
				VertexData = niSkinPartition.vertexData;
				if (niSkinPartition.skinPartitionBlocks != null && niSkinPartition.skinPartitionBlocks.Length != 0)
				{
					_ = niSkinPartition.skinPartitionBlocks.Length;
					_ = 1;
					SkinPartition skinPartition = niSkinPartition.skinPartitionBlocks[0];
					Indices = skinPartition.triangles;
					VertexCount = skinPartition.numVertices;
				}
			}
		}
		SetupShader(triShape.shaderProperty?.Item);
	}

	public NiMesh(BSDynamicTriShape triShape)
	{
		if (triShape != null)
		{
			SetNiObject(triShape);
		}
	}

	private void SetNiObject(NiObject o)
	{
		NiObject = o;
		if (o is NiAVObject niAVObject)
		{
			IsEditorMarker = niAVObject.name?.ToLowerInvariant().Contains("editormarker") ?? false;
		}
	}

	private void SetBounds(NiBoundingBox box)
	{
		_ = box.translation != Vector3.Zero;
		_ = box.radius != Vector3.Zero;
	}

	private void SetTriShapeData(NiTriShapeData tsdata, NiGeometry geom)
	{
		if (tsdata != null)
		{
			SetGeometryData(tsdata, geom);
			Indices = tsdata.triangles;
			_ = Indices;
		}
	}

	private void SetTriStripsData(NiTriStripsData tsdata, NiGeometry geom)
	{
		if (tsdata == null)
		{
			return;
		}
		SetGeometryData(tsdata, geom);
		if (tsdata.points == null)
		{
			return;
		}
		List<ushort> list = new List<ushort>();
		ushort[][] points = tsdata.points;
		foreach (ushort[] array in points)
		{
			if (array == null)
			{
				continue;
			}
			int num = array.Length - 2;
			if (num > 0)
			{
				list.Add(array[0]);
				list.Add(array[1]);
				list.Add(array[2]);
				for (int j = 1; j < num; j++)
				{
					bool flag = (j & 1) == 1;
					list.Add(array[j]);
					list.Add(array[j + ((!flag) ? 1 : 2)]);
					list.Add(array[j + (flag ? 1 : 2)]);
				}
			}
		}
		Indices = list.ToArray();
	}

	private void SetGeometryData(NiGeometryData gdata, NiGeometry geom)
	{
		if (gdata == null)
		{
			return;
		}
		VertexLayout = GetEngineLayout(gdata);
		VertexStride = VertexLayout.Stride;
		VertexCount = gdata.numVertices;
		byte[] array = new byte[VertexStride * VertexCount];
		int num = 0;
		if (gdata.vertices != null)
		{
			BufferUtil.WriteArray(array, num, gdata.vertices);
			num += VertexCount * 12;
		}
		if (gdata.normals != null)
		{
			BufferUtil.WriteArray(array, num, gdata.normals);
			num += VertexCount * 12;
		}
		if (gdata.vertexColors != null)
		{
			BufferUtil.WriteArray(array, num, gdata.vertexColors);
			num += VertexCount * 16;
		}
		if (gdata.uvSets != null)
		{
			for (int i = 0; i < gdata.uvSets.Length; i++)
			{
				if (gdata.uvSets[i] != null)
				{
					BufferUtil.WriteArray(array, num, gdata.uvSets[i]);
					num += VertexCount * 8;
				}
			}
		}
		if (gdata.tangents != null)
		{
			BufferUtil.WriteArray(array, num, gdata.tangents);
			num += VertexCount * 12;
		}
		if (gdata.bitangents != null)
		{
			BufferUtil.WriteArray(array, num, gdata.bitangents);
			num += VertexCount * 12;
		}
		if (gdata.uvSets != null && gdata.normals != null && gdata.tangents == null)
		{
			NiBinaryExtraData niBinaryExtraData = null;
			if (geom.extraDataList != null)
			{
				NiPtr<NiExtraData>[] extraDataList = geom.extraDataList;
				foreach (NiPtr<NiExtraData> niPtr in extraDataList)
				{
					if (niPtr.Item != null && niPtr.Item is NiBinaryExtraData { data: not null } niBinaryExtraData2 && niBinaryExtraData2.data.Length == VertexCount * 24 && niBinaryExtraData2.name == "Tangent space (binormal & tangent vectors)")
					{
						niBinaryExtraData = niBinaryExtraData2;
						break;
					}
				}
			}
			if (niBinaryExtraData != null)
			{
				int num2 = VertexCount * 12;
				Buffer.BlockCopy(niBinaryExtraData.data, num2, array, num, num2);
				num += num2;
			}
			else
			{
				Vector3 s = Vector3.UnitX;
				for (int k = 0; k < VertexCount; k++)
				{
					BufferUtil.WriteStruct(array, num, ref s);
					num += 12;
				}
			}
		}
		_ = array.Length;
		VertexData = array;
		BoundingSphere boundingSphere = new BoundingSphere(gdata.center, gdata.radius);
		if (boundingSphere.Radius <= 0f)
		{
			boundingSphere.Radius = 100f;
		}
		BoundingSphere = boundingSphere;
		BoundingBox = new BoundingBox(boundingSphere.Center - new Vector3(boundingSphere.Radius), boundingSphere.Center + new Vector3(boundingSphere.Radius));
	}

	private void SetupShader(NiPtr<NiProperty>[] properties)
	{
		NiProperty sp = null;
		NiMaterialProperty niMaterialProperty = null;
		NiTexturingProperty niTexturingProperty = null;
		if (properties != null)
		{
			for (int i = 0; i < properties.Length; i++)
			{
				NiProperty niProperty = properties[i]?.Item;
				if (niProperty is BSLightingShaderProperty bSLightingShaderProperty)
				{
					sp = bSLightingShaderProperty;
				}
				else if (niProperty is BSShaderNoLightingProperty bSShaderNoLightingProperty)
				{
					sp = bSShaderNoLightingProperty;
				}
				else if (niProperty is BSShaderPPLightingProperty bSShaderPPLightingProperty)
				{
					sp = bSShaderPPLightingProperty;
				}
				else if (niProperty is TallGrassShaderProperty tallGrassShaderProperty)
				{
					sp = tallGrassShaderProperty;
				}
				else if (niProperty is BSEffectShaderProperty bSEffectShaderProperty)
				{
					sp = bSEffectShaderProperty;
				}
				else if (niProperty is BSWaterShaderProperty bSWaterShaderProperty)
				{
					sp = bSWaterShaderProperty;
				}
				else if (niProperty is BSSkyShaderProperty bSSkyShaderProperty)
				{
					sp = bSSkyShaderProperty;
				}
				else if (niProperty is NiMaterialProperty niMaterialProperty2)
				{
					niMaterialProperty = niMaterialProperty2;
				}
				else if (niProperty is NiTexturingProperty niTexturingProperty2)
				{
					niTexturingProperty = niTexturingProperty2;
				}
				else
				{
					NiVertexColorProperty niVertexColorProperty = niProperty as NiVertexColorProperty;
				}
			}
		}
		SetupShader(sp);
		List<string> texs;
		if (niTexturingProperty != null)
		{
			_ = niTexturingProperty.shaderTextures;
			texs = new List<string>();
			addtex(niTexturingProperty.baseTexture);
			addtex(niTexturingProperty.normalTexture ?? niTexturingProperty.bumpMapTexture);
			addtex(niTexturingProperty.glossTexture);
			addtex(niTexturingProperty.glowTexture);
			if (string.IsNullOrEmpty(texs[1]) && !string.IsNullOrEmpty(texs[0]))
			{
				texs[1] = texs[0].Replace(".dds", "_n.dds");
			}
			textureSet = texs.ToArray();
			if (niTexturingProperty.applyMode == ApplyMode.APPLY_MODULATE)
			{
				ShaderBucket = ShaderBucket.Alpha1;
				ShaderState = ShaderState.Alpha;
			}
			ShaderInputs.SetFloat(3750856789u, 2f);
			ShaderInputs.SetUInt32(3772097924u, 0u);
		}
		if (niMaterialProperty != null)
		{
			_ = niMaterialProperty.alpha;
			_ = 1f;
		}
		void addtex(TexDesc td)
		{
			texs.Add(td?.source?.Item?.fileName);
		}
	}

	private void SetupShader(NiProperty sp)
	{
		SetDefaultShader();
		ShaderInputs = Shader.CreateShaderInputs();
		ShaderInputs.SetFloat(3750856789u, 1.5f);
		ShaderInputs.SetFloat(1297270271u, 1f);
		ShaderInputs.SetUInt32(3772097924u, 50u);
		ShaderInputs.SetUInt32(614040573u, 50u);
		ShaderInputs.SetUInt32(688242391u, 1u);
		if (sp is BSLightingShaderProperty bSLightingShaderProperty)
		{
			textureSet = bSLightingShaderProperty.textureSet?.Item?.textures;
			_ = textureSet;
			SkyrimShaderPropertyFlags1 shaderFlags = bSLightingShaderProperty.shaderFlags1;
			SkyrimShaderPropertyFlags2 shaderFlags2 = bSLightingShaderProperty.shaderFlags2;
			if ((shaderFlags & SkyrimShaderPropertyFlags1.SLSF1_DECAL) != 0)
			{
				ShaderBucket = ShaderBucket.Decal1;
				ShaderState = ShaderState.Decal;
			}
			if ((shaderFlags & SkyrimShaderPropertyFlags1.SLSF1_DYNAMIC_DECAL) != 0)
			{
				ShaderBucket = ShaderBucket.Decal1;
				ShaderState = ShaderState.Decal;
			}
			if ((shaderFlags2 & SkyrimShaderPropertyFlags2.SLSF2_DOUBLE_SIDED) != 0)
			{
				ShaderBucket = ShaderBucket.Alpha1;
				ShaderState = ShaderState.Alpha;
			}
			if ((shaderFlags2 & SkyrimShaderPropertyFlags2.SLSF2_LOD_LANDSCAPE) != 0)
			{
				ShaderInputs.SetFloat(1297270271u, 0f);
			}
			if ((shaderFlags2 & SkyrimShaderPropertyFlags2.SLSF2_LOD_OBJECTS) != 0)
			{
				ShaderInputs.SetUInt32(614040573u, 51u);
			}
			switch (bSLightingShaderProperty.skyrimShaderType)
			{
			case ShaderType.WORLDMAP4:
				ShaderInputs.SetUInt32(614040573u, 51u);
				ShaderInputs.SetUInt32(3772097924u, 2u);
				break;
			case ShaderType.DEFAULT:
			case ShaderType.ENVIRONMENT_MAP:
			case ShaderType.GLOW_SHADER:
			case ShaderType.HEIGHTMAP:
			case ShaderType.FACE_TINT:
			case ShaderType.SKIN_TINT:
			case ShaderType.HAIR_TINT:
			case ShaderType.PARALLAX_OCC_MATERIAL:
			case ShaderType.WORLD_MULTITEXTURE:
			case ShaderType.WORLDMAP1:
			case ShaderType.UNKNOWN_10:
			case ShaderType.MULTILAYER_PARALLAX:
			case ShaderType.UNKNOWN_12:
			case ShaderType.WORLDMAP2:
			case ShaderType.SPARKLE_SNOW:
			case ShaderType.WORLDMAP3:
			case ShaderType.EYE_ENVMAP:
			case ShaderType.UNKNOWN_17:
				break;
			}
		}
		else if (sp is BSShaderPPLightingProperty bSShaderPPLightingProperty)
		{
			textureSet = bSShaderPPLightingProperty.textureSet?.Item?.textures;
			_ = textureSet;
		}
		else if (sp is BSShaderNoLightingProperty bSShaderNoLightingProperty)
		{
			textureSet = new string[3];
			textureSet[0] = bSShaderNoLightingProperty.rootMaterialName;
		}
		else if (sp is TallGrassShaderProperty tallGrassShaderProperty)
		{
			textureSet = new string[3];
			textureSet[0] = tallGrassShaderProperty.fileName;
		}
		else if (sp is BSEffectShaderProperty bSEffectShaderProperty)
		{
			SetCoreShader<CloudShader>(ShaderBucket.CloudAndFog);
			ShaderInputs = Shader.CreateShaderInputs();
			ShaderInputs.SetUInt32(1362856664u, 1u);
			textureSet = new string[3];
			textureSet[0] = (string.IsNullOrEmpty(bSEffectShaderProperty.sourceTexture) ? bSEffectShaderProperty.greyscaleTexture : bSEffectShaderProperty.sourceTexture);
			textureSet[2] = bSEffectShaderProperty.greyscaleTexture;
		}
		else if (!(sp is BSWaterShaderProperty) && sp is BSSkyShaderProperty bSSkyShaderProperty)
		{
			textureSet = new string[3];
			textureSet[0] = bSSkyShaderProperty.sourceTexture;
		}
	}

	private VertexLayout GetEngineLayoutSSE(BSVertexDesc desc)
	{
		ulong formats = 0uL;
		ulong semantics = 0uL;
		int offset = 0;
		if (desc.IsFullPrecision)
		{
			addElement(VertexElementFormat.Float4, 'P');
		}
		if (desc.HasPosition)
		{
			addElement(VertexElementFormat.Float4, 'P');
		}
		if (desc.HasTexcoord0)
		{
			addElement(VertexElementFormat.Half2, 'T');
		}
		if (desc.HasTexcoord1)
		{
			addElement(VertexElementFormat.Half2, 'T');
		}
		if (desc.HasNormals)
		{
			addElement(VertexElementFormat.Colour, 'N');
		}
		if (desc.HasTangents)
		{
			addElement(VertexElementFormat.Colour, 'X');
		}
		if (desc.HasColours)
		{
			addElement(VertexElementFormat.Colour, 'C');
		}
		if (desc.HasBoneWeights)
		{
			addElement(VertexElementFormat.Half4, 'W');
		}
		if (desc.HasBoneWeights)
		{
			addElement(VertexElementFormat.UByte4, 'I');
		}
		VertexLayout result = new VertexLayout(formats, semantics);
		_ = result.Stride;
		_ = desc.Stride;
		return result;
		void addElement(VertexElementFormat f, char s)
		{
			int semanticIndex = VertexLayout.GetSemanticIndex(s);
			formats += ((ulong)f & 0xFuL) << offset;
			semantics += ((ulong)semanticIndex & 7uL) << offset;
			offset += 4;
		}
	}

	private VertexLayout GetEngineLayoutFO4(BSVertexDesc desc)
	{
		ulong formats = 0uL;
		ulong semantics = 0uL;
		int offset = 0;
		if (desc.HasPosition && desc.IsFullPrecision)
		{
			addElement(VertexElementFormat.Float4, 'P');
		}
		if (desc.HasPosition && !desc.IsFullPrecision)
		{
			addElement(VertexElementFormat.Half4, 'P');
		}
		if (desc.HasTexcoord0)
		{
			addElement(VertexElementFormat.Half2, 'T');
		}
		if (desc.HasTexcoord1)
		{
			addElement(VertexElementFormat.Half2, 'T');
		}
		if (desc.HasNormals)
		{
			addElement(VertexElementFormat.Colour, 'N');
		}
		if (desc.HasTangents)
		{
			addElement(VertexElementFormat.Colour, 'X');
		}
		if (desc.HasColours)
		{
			addElement(VertexElementFormat.Colour, 'C');
		}
		if (desc.HasBoneWeights)
		{
			addElement(VertexElementFormat.Half4, 'W');
		}
		if (desc.HasBoneWeights)
		{
			addElement(VertexElementFormat.UByte4, 'I');
		}
		if (desc.HasEyeData)
		{
			addElement(VertexElementFormat.Float, 'E');
		}
		VertexLayout result = new VertexLayout(formats, semantics);
		_ = result.Stride;
		_ = desc.Stride;
		return result;
		void addElement(VertexElementFormat f, char s)
		{
			int semanticIndex = VertexLayout.GetSemanticIndex(s);
			formats += ((ulong)f & 0xFuL) << offset;
			semantics += ((ulong)semanticIndex & 7uL) << offset;
			offset += 4;
		}
	}

	private VertexLayout GetEngineLayout(NiGeometryData data)
	{
		ulong formats = 0uL;
		ulong semantics = 0uL;
		int offset = 0;
		if (data.vertices != null)
		{
			addElement(VertexElementFormat.Float3, 'P');
		}
		if (data.normals != null)
		{
			addElement(VertexElementFormat.Float3, 'N');
		}
		if (data.vertexColors != null)
		{
			addElement(VertexElementFormat.Float4, 'C');
		}
		if (data.uvSets != null)
		{
			for (int i = 0; i < data.uvSets.Length; i++)
			{
				if (data.uvSets[i] != null)
				{
					addElement(VertexElementFormat.Float2, 'T');
				}
			}
		}
		if (data.tangents != null)
		{
			addElement(VertexElementFormat.Float3, 'X');
		}
		if (data.bitangents != null)
		{
			addElement(VertexElementFormat.Float3, 'Y');
		}
		if (data.uvSets != null && data.normals != null && data.tangents == null)
		{
			addElement(VertexElementFormat.Float3, 'X');
		}
		VertexLayout result = new VertexLayout(formats, semantics);
		result.NonInterleaved = true;
		return result;
		void addElement(VertexElementFormat f, char s)
		{
			int semanticIndex = VertexLayout.GetSemanticIndex(s);
			formats += ((ulong)f & 0xFuL) << offset;
			semantics += ((ulong)semanticIndex & 7uL) << offset;
			offset += 4;
		}
	}
}
