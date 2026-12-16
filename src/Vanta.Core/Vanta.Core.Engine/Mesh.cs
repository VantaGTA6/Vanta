using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class Mesh : BaseObject, MetaNode
{
	public ShaderConfig ShaderConfig;

	public int PositionOffset;

	public int PositionStride;

	public VertexElementFormat PositionFormat;

	public uint MeshTransformMode;

	public Matrix3x4 MeshTransform;

	public bool NonInterleaved;

	public MeshRigMode RigMode;

	public SkeletonRig Rig;

	public bool UpdateThisFrame;

	public MeshUpdateType UpdateType;

	public MeshPolygon[] Polygons;

	public int[] PolygonsMap;

	public int EditorVersion;

	public Material MaterialInst;

	public MeshTopology Topology { get; set; }

	public VertexLayout VertexLayout { get; set; }

	public int VertexStride { get; set; }

	public int VertexCount { get; set; }

	public byte[] VertexData { get; set; }

	public ushort[] Indices { get; set; }

	public MeshBVH BVH { get; set; }

	public MeshSnapPoints SnapPoints { get; set; }

	public BoundingBox BoundingBox { get; set; }

	public BoundingSphere BoundingSphere { get; set; }

	public Shader Shader
	{
		get
		{
			return ShaderConfig.Shader;
		}
		set
		{
			ShaderConfig.Shader = value;
		}
	}

	public ShaderState ShaderState
	{
		get
		{
			return ShaderConfig.State;
		}
		set
		{
			ShaderConfig.State = value;
		}
	}

	public ShaderBucket ShaderBucket
	{
		get
		{
			return ShaderConfig.Bucket;
		}
		set
		{
			ShaderConfig.Bucket = value;
		}
	}

	public DataBag2 ShaderInputs
	{
		get
		{
			return ShaderConfig.Inputs;
		}
		set
		{
			ShaderConfig.Inputs = value;
		}
	}

	public Texture[] Textures { get; set; }

	public bool IsSkin { get; set; }

	public int BoneIndex { get; set; } = -1;

	public int AnimateUVWIndex { get; set; } = -1;

	public bool DontCastShadows { get; set; }

	// Runtime-only opt-in for validated cutout meshes. No change to the
	// serialized state or to multisample rendering.
	public bool PreviewSingleSampleCutoutDepth { get; set; }
	public bool PreviewSingleSampleCutoutClip { get; set; }

	public object Tag { get; set; }

	public Mesh Clone()
	{
		Mesh obj = MemberwiseClone() as Mesh;
		obj.SnapPoints = null;
		obj.PolygonsMap = null;
		return obj;
	}

	public void UpdateVertexLayoutDependencies()
	{
		if (VertexLayout.IsValid)
		{
			PositionOffset = VertexLayout.GetPositionOffset();
			PositionStride = VertexLayout.GetPositionStride();
			PositionFormat = VertexLayout.GetPositionFormat();
			NonInterleaved = VertexLayout.NonInterleaved;
		}
		else
		{
			PositionOffset = 0;
			PositionStride = 12;
			PositionFormat = VertexElementFormat.Float3;
			NonInterleaved = false;
		}
	}

	public void EnsureBVH()
	{
		if (BVH == null)
		{
			BuildBVH();
		}
	}

	public void BuildBVH()
	{
		UpdateVertexLayoutDependencies();
		if (VertexData != null && Indices != null && Topology == MeshTopology.TriangleList)
		{
			BVH = new MeshBVH(this);
			SnapPoints = null;
		}
	}

	public void EnsureSnapPoints()
	{
		if (SnapPoints == null)
		{
			BuildSnapPoints();
		}
	}

	public void BuildSnapPoints()
	{
		EnsureBVH();
		if (BVH != null)
		{
			SnapPoints = new MeshSnapPoints(this);
		}
	}

	public void UpdateBounds()
	{
		if (VertexData != null)
		{
			Vector3 vector = new Vector3(float.MaxValue);
			Vector3 vector2 = new Vector3(float.MinValue);
			Vector3 zero = Vector3.Zero;
			float num = 0f;
			for (int i = 0; i < VertexCount; i++)
			{
				Vector3 vertexPosition = GetVertexPosition(i);
				vector = Vector3.Min(vector, vertexPosition);
				vector2 = Vector3.Max(vector2, vertexPosition);
				zero += vertexPosition;
			}
			zero *= 1f / (float)VertexCount;
			for (int j = 0; j < VertexCount; j++)
			{
				float val = (GetVertexPosition(j) - zero).Length();
				num = Math.Max(num, val);
			}
			BoundingBox = new BoundingBox(vector, vector2);
			BoundingSphere = new BoundingSphere(zero, num);
		}
	}

	public void UpdateTransform(in Matrix3x4 t)
	{
		MeshTransformMode = 1u;
		MeshTransform = t;
		UpdateType = ((!UpdateThisFrame) ? MeshUpdateType.Transform : UpdateType);
		UpdateThisFrame = true;
		UpdateBounds();
		BuildBVH();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector3 GetVertexPosition(int i)
	{
		if (PositionFormat == VertexElementFormat.None)
		{
			UpdateVertexLayoutDependencies();
		}
		int vertexElementOffset = GetVertexElementOffset(i, PositionStride, PositionOffset);
		Vector3 v = default;
		switch (PositionFormat)
		{
		case VertexElementFormat.Short4N:
			v.X = BufferUtil.ReadShort(VertexData, vertexElementOffset);
			v.Y = BufferUtil.ReadShort(VertexData, vertexElementOffset + 2);
			v.Z = BufferUtil.ReadShort(VertexData, vertexElementOffset + 4);
			v *= 1f / 32767f;
			break;
		case VertexElementFormat.Float3:
		case VertexElementFormat.Float4:
			v = BufferUtil.ReadVector3(VertexData, vertexElementOffset);
			break;
		case VertexElementFormat.Half4:
			v = (Vector3)BufferUtil.ReadStruct<Half4>(VertexData, vertexElementOffset);
			break;
		default:
			v = GetVertexValue(i, PositionFormat, PositionStride, PositionOffset).XYZ();
			break;
		}
		if (MeshTransformMode == 1)
		{
			v = MeshTransform.Transform(in v);
		}
		return v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void SetVertexPosition(int i, Vector3 p)
	{
		if (PositionFormat == VertexElementFormat.None)
		{
			UpdateVertexLayoutDependencies();
		}
		int vertexElementOffset = GetVertexElementOffset(i, PositionStride, PositionOffset);
		if (MeshTransformMode == 1)
		{
			p = MeshTransform.TransformInv(in p);
		}
		switch (PositionFormat)
		{
		case VertexElementFormat.Short4N:
			p *= 32767f;
			BufferUtil.WriteShort(VertexData, vertexElementOffset, (short)p.X);
			BufferUtil.WriteShort(VertexData, vertexElementOffset + 2, (short)p.Y);
			BufferUtil.WriteShort(VertexData, vertexElementOffset + 4, (short)p.Z);
			break;
		case VertexElementFormat.Float3:
		case VertexElementFormat.Float4:
			BufferUtil.WriteVector3(VertexData, vertexElementOffset, ref p);
			break;
		case VertexElementFormat.Half4:
		{
			Half4 s = new Half4(p.X, p.Y, p.Z, 0f);
			BufferUtil.WriteStruct(VertexData, vertexElementOffset, ref s);
			break;
		}
		default:
			SetVertexValue(i, PositionFormat, PositionStride, PositionOffset, new Vector4(p, 0f));
			break;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector4 GetVertexValue(int i, VertexElementFormat f, int elementStride, int elementOffset)
	{
		int vertexElementOffset = GetVertexElementOffset(i, elementStride, elementOffset);
		return f switch
		{
			VertexElementFormat.None => default(Vector4), 
			VertexElementFormat.Float => new Vector4(BufferUtil.ReadSingle(VertexData, vertexElementOffset), 0f, 0f, 0f), 
			VertexElementFormat.Float2 => new Vector4(BufferUtil.ReadVector2(VertexData, vertexElementOffset), 0f, 0f), 
			VertexElementFormat.Float3 => new Vector4(BufferUtil.ReadVector3(VertexData, vertexElementOffset), 0f), 
			VertexElementFormat.Float4 => BufferUtil.ReadVector4(VertexData, vertexElementOffset), 
			VertexElementFormat.Colour => BufferUtil.ReadColour(VertexData, vertexElementOffset).ToVector4(), 
			VertexElementFormat.UByte4 => BufferUtil.ReadColour(VertexData, vertexElementOffset).ToVector4(), 
			VertexElementFormat.Half2 => new Vector4(BufferUtil.ReadStruct<Half2>(VertexData, vertexElementOffset), 0f, 0f), 
			VertexElementFormat.Half4 => (Vector4)BufferUtil.ReadStruct<Half4>(VertexData, vertexElementOffset), 
			VertexElementFormat.Dec3N => FloatUtil.Dec3NToVector4(BufferUtil.ReadUint(VertexData, vertexElementOffset)), 
			VertexElementFormat.Short4N => FloatUtil.Short4NToVector4(BufferUtil.ReadUlong(VertexData, vertexElementOffset)), 
			VertexElementFormat.UShort2 => new Vector4(FloatUtil.UShort2ToVector2(BufferUtil.ReadUint(VertexData, vertexElementOffset)), 0f, 0f), 
			VertexElementFormat.Short2N => new Vector4(FloatUtil.Short2NToVector2(BufferUtil.ReadUint(VertexData, vertexElementOffset)), 0f, 0f), 
			_ => default(Vector4), 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void SetVertexValue(int i, VertexElementFormat f, int elementStride, int elementOffset, in Vector4 v)
	{
		int vertexElementOffset = GetVertexElementOffset(i, elementStride, elementOffset);
		switch (f)
		{
		case VertexElementFormat.Float:
			BufferUtil.WriteSingle(VertexData, vertexElementOffset, v.X);
			break;
		case VertexElementFormat.Float2:
			BufferUtil.WriteVector2in(VertexData, vertexElementOffset, v.XY());
			break;
		case VertexElementFormat.Float3:
			BufferUtil.WriteVector3in(VertexData, vertexElementOffset, v.XYZ());
			break;
		case VertexElementFormat.Float4:
			BufferUtil.WriteVector4in(VertexData, vertexElementOffset, in v);
			break;
		case VertexElementFormat.Colour:
			BufferUtil.WriteColourin(VertexData, vertexElementOffset, (Colour)v);
			break;
		case VertexElementFormat.UByte4:
			BufferUtil.WriteColourin(VertexData, vertexElementOffset, (Colour)v);
			break;
		case VertexElementFormat.Half2:
			BufferUtil.WriteStructin<Half2>(VertexData, vertexElementOffset, (Half2)v.XY());
			break;
		case VertexElementFormat.Half4:
			BufferUtil.WriteStructin<Half4>(VertexData, vertexElementOffset, (Half4)v);
			break;
		case VertexElementFormat.Dec3N:
			BufferUtil.WriteUint(VertexData, vertexElementOffset, FloatUtil.Vector4ToDec3N(in v));
			break;
		case VertexElementFormat.Short4N:
			BufferUtil.WriteUlong(VertexData, vertexElementOffset, FloatUtil.Vector4ToShort4N(in v));
			break;
		case VertexElementFormat.UShort2:
			BufferUtil.WriteUint(VertexData, vertexElementOffset, FloatUtil.Vector2ToUShort2(v.XY()));
			break;
		case VertexElementFormat.Short2N:
			BufferUtil.WriteUint(VertexData, vertexElementOffset, FloatUtil.Vector2ToShort2N(v.XY()));
			break;
		case VertexElementFormat.None:
			break;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void GetTriangle(int i, out Vector3 p0, out Vector3 p1, out Vector3 p2)
	{
		int num = Indices?.Length ?? 0;
		int num2 = i * 3;
		int num3 = num2 + 1;
		int num4 = num2 + 2;
		p0 = ((num2 < num) ? GetVertexPosition(Indices[num2]) : Vector3.Zero);
		p1 = ((num3 < num) ? GetVertexPosition(Indices[num3]) : Vector3.Zero);
		p2 = ((num4 < num) ? GetVertexPosition(Indices[num4]) : Vector3.Zero);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void GetTriangleIndices(int i, out int ind0, out int ind1, out int ind2)
	{
		int num = Indices?.Length ?? 0;
		int num2 = i * 3;
		int num3 = num2 + 1;
		int num4 = num2 + 2;
		ind0 = ((num2 < num) ? Indices[num2] : (-1));
		ind1 = ((num3 < num) ? Indices[num3] : (-1));
		ind2 = ((num4 < num) ? Indices[num4] : (-1));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void GetTriangleCenter(int i, out Vector3 c)
	{
		GetTriangle(i, out var p, out var p2, out var p3);
		c = (p + p2 + p3) / 3f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void GetTriangleNormal(int i, out Vector3 n)
	{
		GetTriangle(i, out var p, out var p2, out var p3);
		Vector3 vector = Vector3.Normalize(p2 - p);
		Vector3 vector2 = Vector3.Normalize(p3 - p);
		n = Vector3.Normalize(Vector3.Cross(vector, vector2));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void GetPolygon(int i, out MeshPolygon p)
	{
		if (Polygons == null || i >= Polygons.Length || i < 0)
		{
			p = default;
		}
		else
		{
			p = Polygons[i];
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void GetPolygonCenter(int i, out Vector3 c)
	{
		if (Polygons == null || i >= Polygons.Length || i < 0)
		{
			c = default;
			return;
		}
		MeshPolygon meshPolygon = Polygons[i];
		Vector3 zero = Vector3.Zero;
		for (int j = 0; j < meshPolygon.TriangleCount; j++)
		{
			GetTriangle((int)meshPolygon.TriangleIndex + j, out var p, out var p2, out var p3);
			zero += (p + p2 + p3) / 3f;
		}
		c = zero / Math.Max(1u, meshPolygon.TriangleCount);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void GetEdge(int i, out Vector3 p0, out Vector3 p1)
	{
		GetEdgeIndicesIB(i, out var ind, out var ind2);
		int num = Indices?.Length ?? 0;
		p0 = ((ind < num) ? GetVertexPosition(Indices[ind]) : Vector3.Zero);
		p1 = ((ind2 < num) ? GetVertexPosition(Indices[ind2]) : Vector3.Zero);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void GetEdgeIndices(int i, out int ind0, out int ind1)
	{
		GetEdgeIndicesIB(i, out var ind2, out var ind3);
		int num = Indices?.Length ?? 0;
		ind0 = ((ind2 < num) ? Indices[ind2] : (-1));
		ind1 = ((ind3 < num) ? Indices[ind3] : (-1));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void GetEdgeIndicesIB(int i, out int ind0, out int ind1)
	{
		int num = i / 3 * 3;
		int num2 = i % 3;
		int num3 = (num2 + 1) % 3;
		ind0 = num + num2;
		ind1 = num + num3;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int GetVertexElementOffset(int vertexIndex, int elementStride, int elementOffset)
	{
		if (!NonInterleaved)
		{
			return VertexStride * vertexIndex + elementOffset;
		}
		return elementStride * vertexIndex + elementOffset * VertexCount;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public T GetVertexElement<T>(int v, int es, int eo) where T : unmanaged
	{
		int vertexElementOffset = GetVertexElementOffset(v, es, eo);
		return BufferUtil.ReadStruct<T>(VertexData, vertexElementOffset);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public T GetVertexElement<T>(int v, int e) where T : unmanaged
	{
		int elementStride = VertexLayout.GetElementStride(e);
		int elementOffset = VertexLayout.GetElementOffset(e);
		return GetVertexElement<T>(v, elementStride, elementOffset);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public string GetVertexElementString(int v, int es, int eo, VertexElementFormat f)
	{
		return f switch
		{
			VertexElementFormat.Float => FloatUtil.ToString(GetVertexElement<float>(v, es, eo)), 
			VertexElementFormat.Float2 => FloatUtil.GetVector2String(GetVertexElement<Vector2>(v, es, eo), " "), 
			VertexElementFormat.Float3 => FloatUtil.GetVector3String(GetVertexElement<Vector3>(v, es, eo), " "), 
			VertexElementFormat.Float4 => FloatUtil.GetVector4String(GetVertexElement<Vector4>(v, es, eo), " "), 
			VertexElementFormat.Colour => FloatUtil.GetColourString(GetVertexElement<Colour>(v, es, eo), " "), 
			VertexElementFormat.UByte4 => FloatUtil.GetColourString(GetVertexElement<Colour>(v, es, eo), " "), 
			VertexElementFormat.Half2 => FloatUtil.GetHalf2String(GetVertexElement<Half2>(v, es, eo), " "), 
			VertexElementFormat.Half4 => FloatUtil.GetHalf4String(GetVertexElement<Half4>(v, es, eo), " "), 
			VertexElementFormat.Dec3N => FloatUtil.GetDec3NString(GetVertexElement<uint>(v, es, eo), " "), 
			VertexElementFormat.Short4N => FloatUtil.GetShort4NString(GetVertexElement<ulong>(v, es, eo), " "), 
			VertexElementFormat.UShort2 => FloatUtil.GetUShort2String(GetVertexElement<uint>(v, es, eo), " "), 
			VertexElementFormat.Short2N => FloatUtil.GetShort2NString(GetVertexElement<uint>(v, es, eo), " "), 
			_ => "", 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void SetVertexElement<T>(int v, int es, int eo, T val) where T : unmanaged
	{
		int vertexElementOffset = GetVertexElementOffset(v, es, eo);
		BufferUtil.WriteStruct(VertexData, vertexElementOffset, ref val);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void SetVertexElement<T>(int v, int e, T val) where T : unmanaged
	{
		int elementStride = VertexLayout.GetElementStride(e);
		int elementOffset = VertexLayout.GetElementOffset(e);
		SetVertexElement(v, elementStride, elementOffset, val);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void SetVertexElementString(int v, int es, int eo, VertexElementFormat f, string str)
	{
		switch (f)
		{
		case VertexElementFormat.Float:
			SetVertexElement(v, es, eo, FloatUtil.Parse(str));
			break;
		case VertexElementFormat.Float2:
			SetVertexElement(v, es, eo, FloatUtil.ParseVector2String(str, ' '));
			break;
		case VertexElementFormat.Float3:
			SetVertexElement(v, es, eo, FloatUtil.ParseVector3String(str, ' '));
			break;
		case VertexElementFormat.Float4:
			SetVertexElement(v, es, eo, FloatUtil.ParseVector4String(str, ' '));
			break;
		case VertexElementFormat.Colour:
			SetVertexElement(v, es, eo, FloatUtil.ParseColourString(str, ' '));
			break;
		case VertexElementFormat.UByte4:
			SetVertexElement(v, es, eo, FloatUtil.ParseColourString(str, ' '));
			break;
		case VertexElementFormat.Half2:
			SetVertexElement(v, es, eo, FloatUtil.ParseHalf2String(str, ' '));
			break;
		case VertexElementFormat.Half4:
			SetVertexElement(v, es, eo, FloatUtil.ParseHalf4String(str, ' '));
			break;
		case VertexElementFormat.Dec3N:
			SetVertexElement(v, es, eo, FloatUtil.ParseDec3NString(str, ' '));
			break;
		case VertexElementFormat.Short4N:
			SetVertexElement(v, es, eo, FloatUtil.ParseShort4NString(str, ' '));
			break;
		case VertexElementFormat.UShort2:
			SetVertexElement(v, es, eo, FloatUtil.ParseUShort2String(str, ' '));
			break;
		case VertexElementFormat.Short2N:
			SetVertexElement(v, es, eo, FloatUtil.ParseShort2NString(str, ' '));
			break;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void GetVertexData(int i, byte[] dest, int destOffset, byte[] source = null, int sourceTotalCount = 0)
	{
		if (source == null)
		{
			source = VertexData;
		}
		if (source == null)
		{
			return;
		}
		if (NonInterleaved)
		{
			if (VertexLayout.IsEmpty)
			{
				return;
			}
			if (sourceTotalCount == 0)
			{
				sourceTotalCount = VertexCount;
			}
			int num = 0;
			int elementCount = VertexLayout.ElementCount;
			for (int j = 0; j < elementCount; j++)
			{
				int elementStride = VertexLayout.GetElementStride(j);
				if (elementStride != 0)
				{
					int srcOffset = num * sourceTotalCount + elementStride * i;
					int dstOffset = destOffset + num;
					Buffer.BlockCopy(source, srcOffset, dest, dstOffset, elementStride);
					num += elementStride;
				}
			}
		}
		else
		{
			Buffer.BlockCopy(source, i * VertexStride, dest, destOffset, VertexStride);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public byte[] GetVertexData(int i, byte[] source = null, int sourceTotalCount = 0)
	{
		byte[] array = new byte[VertexStride];
		GetVertexData(i, array, 0, source, sourceTotalCount);
		return array;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void SetVertexData(int i, byte[] source, int sourceOffset, byte[] dest = null, int destTotalCount = 0)
	{
		if (dest == null)
		{
			dest = VertexData;
		}
		if (dest == null)
		{
			return;
		}
		if (NonInterleaved)
		{
			if (VertexLayout.IsEmpty)
			{
				return;
			}
			if (destTotalCount == 0)
			{
				destTotalCount = VertexCount;
			}
			int num = 0;
			int elementCount = VertexLayout.ElementCount;
			for (int j = 0; j < elementCount; j++)
			{
				int elementStride = VertexLayout.GetElementStride(j);
				if (elementStride != 0)
				{
					int dstOffset = num * destTotalCount + elementStride * i;
					int srcOffset = sourceOffset + num;
					Buffer.BlockCopy(source, srcOffset, dest, dstOffset, elementStride);
					num += elementStride;
				}
			}
		}
		else
		{
			Buffer.BlockCopy(source, sourceOffset, dest, i * VertexStride, VertexStride);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void SetVertexData(int i, byte[] data, byte[] dest = null, int destTotalCount = 0)
	{
		SetVertexData(i, data, 0, dest, destTotalCount);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void CopyVertexData(byte[] source, int sourceIndex, int sourceTotalCount, byte[] dest, int destIndex, int destTotalCount)
	{
		if (source == null || dest == null)
		{
			return;
		}
		if (NonInterleaved)
		{
			if (VertexLayout.IsEmpty)
			{
				return;
			}
			int num = 0;
			int elementCount = VertexLayout.ElementCount;
			for (int i = 0; i < elementCount; i++)
			{
				int elementStride = VertexLayout.GetElementStride(i);
				if (elementStride != 0)
				{
					int srcOffset = num * sourceTotalCount + elementStride * sourceIndex;
					int dstOffset = num * destTotalCount + elementStride * destIndex;
					Buffer.BlockCopy(source, srcOffset, dest, dstOffset, elementStride);
					num += elementStride;
				}
			}
		}
		else
		{
			Buffer.BlockCopy(source, sourceIndex * VertexStride, dest, destIndex * VertexStride, VertexStride);
		}
	}

	public string GetVertexDataString()
	{
		int elementCount = VertexLayout.ElementCount;
		int[] array = new int[elementCount];
		int[] array2 = new int[elementCount];
		VertexElementFormat[] array3 = new VertexElementFormat[elementCount];
		int num = 0;
		for (int i = 0; i < elementCount; i++)
		{
			array[i] = VertexLayout.GetElementStride(i);
			array3[i] = VertexLayout.GetElementFormat(i);
			array2[i] = num;
			num += array[i];
		}
		StringBuilder stringBuilder = new StringBuilder();
		for (int j = 0; j < VertexCount; j++)
		{
			for (int k = 0; k < elementCount; k++)
			{
				string vertexElementString = GetVertexElementString(j, array[k], array2[k], array3[k]);
				if (k > 0)
				{
					stringBuilder.Append("\t");
				}
				stringBuilder.Append(vertexElementString);
			}
			stringBuilder.AppendLine();
		}
		return stringBuilder.ToString();
	}

	public void SetVertexDataString(string str)
	{
		if (VertexLayout.IsEmpty)
		{
			return;
		}
		string[] array = str.Trim().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		int num = array.Length;
		int elementCount = VertexLayout.ElementCount;
		int[] array2 = new int[elementCount];
		int[] array3 = new int[elementCount];
		VertexElementFormat[] array4 = new VertexElementFormat[elementCount];
		int num2 = 0;
		for (int i = 0; i < elementCount; i++)
		{
			array2[i] = VertexLayout.GetElementStride(i);
			array4[i] = VertexLayout.GetElementFormat(i);
			array3[i] = num2;
			num2 += array2[i];
		}
		int stride = VertexLayout.Stride;
		VertexCount = num;
		VertexStride = stride;
		VertexData = new byte[num * stride];
		for (int j = 0; j < VertexCount; j++)
		{
			string[] array5 = array[j].Split('\t', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			int num3 = array5.Length;
			for (int k = 0; k < elementCount && k < num3; k++)
			{
				SetVertexElementString(j, array2[k], array3[k], array4[k], array5[k]);
			}
		}
	}

	public virtual void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("Name");
		BoneIndex = reader.ReadInt32("BoneIndex", -1);
		Topology = reader.ReadEnum("Topology", MeshTopology.TriangleList);
		VertexLayout = reader.ReadNode<VertexLayout>("VertexLayout");
		NonInterleaved = VertexLayout.NonInterleaved;
		SetVertexDataString(reader.ReadString("Vertices"));
		Indices = reader.ReadUInt16Array("Indices");
		UpdateBounds();
		BuildBVH();
	}

	public virtual void Write(MetaNodeWriter writer)
	{
		if (!string.IsNullOrEmpty(Name))
		{
			writer.WriteString("Name", Name);
		}
		if (BoneIndex != -1)
		{
			writer.WriteInt32("BoneIndex", BoneIndex);
		}
		if (Topology != MeshTopology.TriangleList)
		{
			writer.WriteEnum<MeshTopology>("Topology", Topology);
		}
		if (!VertexLayout.IsEmpty)
		{
			writer.WriteNode("VertexLayout", VertexLayout);
			writer.WriteString("Vertices", GetVertexDataString());
			writer.WriteUInt16Array("Indices", Indices);
		}
	}

	public void SetCoreShader(string name, ShaderBucket b)
	{
		Shader = CoreShaders.Get(name);
		ShaderState = ShaderState.FromShaderBucket(b);
		ShaderBucket = b;
	}

	public void SetCoreShader<T>(ShaderBucket b) where T : Shader, new()
	{
		Shader = CoreShaders.Get<T>();
		ShaderState = ShaderState.FromShaderBucket(b);
		ShaderBucket = b;
	}

	public void SetCoreShader<T>(ShaderBucket b, in ShaderState s) where T : Shader, new()
	{
		Shader = CoreShaders.Get<T>();
		ShaderState = s;
		ShaderBucket = b;
	}

	public void SetOverlayShader<T>(ShaderBucket b) where T : Shader, new()
	{
		Shader = CoreShaders.Get<T>();
		ShaderState = ShaderState.FromOverlayShaderBucket(b);
		ShaderBucket = b;
	}

	public void SetDefaultShader()
	{
		Shader = CoreShaders.Get<DefaultShader>();
		ShaderState = ShaderState.Solid;
		ShaderBucket = ShaderBucket.Solid;
	}

	public void SetShaderBucket(ShaderBucket b)
	{
		ShaderState = ShaderState.FromShaderBucket(b);
		ShaderBucket = b;
	}

	public void SetDefaultTextures(Texture albedo, Texture normal, Texture attrs)
	{
		Textures = new Texture[3] { albedo, normal, attrs };
	}

	public bool RayIntersect(SceneRayIntersection ri)
	{
		if (BVH == null)
		{
			EnsureBVH();
		}
		if (BVH == null)
		{
			return false;
		}
		if (Topology != MeshTopology.TriangleList)
		{
			return false;
		}
		float hitdist = ri.CurrentHitDist;
		int num = BVH.RayIntersect(ref ri.Ray, ref hitdist);
		if (num >= 0 && hitdist > ri.MinHitDist && hitdist <= ri.MaxHitDist)
		{
			ri.CurrentHitDist = hitdist;
			ri.CurrentHitRay = ri.Ray;
			ri.CurrentHitMesh = this;
			ri.CurrentHitMeshFaceID = num;
			ri.CurrentHitMeshEdgeID = -1;
			ri.CurrentHitMeshVertexID = -1;
			ri.CurrentHitMeshPolygonID = -1;
			if (Polygons != null && PolygonsMap != null && num < PolygonsMap.Length)
			{
				ri.CurrentHitMeshPolygonID = PolygonsMap[num];
			}
			if (ri.VertexHitDist > 0f || ri.EdgeHitDist > 0f)
			{
				MeshBVH.Triangle[] triangles = BVH.Triangles;
				if (triangles != null && num < triangles.Length)
				{
					ref MeshBVH.Triangle reference = ref triangles[num];
					Vector3 v = ri.Ray.Position + ri.Ray.Direction * hitdist;
					if (ri.VertexHitDist > 0f)
					{
						float num2 = ri.VertexHitDist * hitdist;
						float num3 = (v - reference.Vertex1).Length();
						float num4 = (v - reference.Vertex2).Length();
						float num5 = (v - reference.Vertex3).Length();
						if (num3 < num2)
						{
							ri.CurrentHitMeshVertexID = reference.Index1;
						}
						if (num4 < num2 && num4 < num3)
						{
							ri.CurrentHitMeshVertexID = reference.Index2;
						}
						if (num5 < num2 && num5 < num3 && num5 < num4)
						{
							ri.CurrentHitMeshVertexID = reference.Index3;
						}
					}
					if (ri.EdgeHitDist > 0f)
					{
						int num6 = num * 3;
						float num7 = ri.EdgeHitDist * hitdist;
						float num8 = LineMath.PointSegmentDistance(in v, in reference.Vertex1, in reference.Vertex2);
						float num9 = LineMath.PointSegmentDistance(in v, in reference.Vertex2, in reference.Vertex3);
						float num10 = LineMath.PointSegmentDistance(in v, in reference.Vertex3, in reference.Vertex1);
						if (num8 < num7)
						{
							ri.CurrentHitMeshEdgeID = num6;
						}
						if (num9 < num7 && num9 < num8)
						{
							ri.CurrentHitMeshEdgeID = num6 + 1;
						}
						if (num10 < num7 && num10 < num8 && num10 < num9)
						{
							ri.CurrentHitMeshEdgeID = num6 + 2;
						}
					}
				}
			}
			return true;
		}
		return false;
	}

	public bool TrySnapBox(in Vector3 pos, in Vector3 norm, in Vector3 snapOffset, float snapDist, out Vector3 snapPos, out Quaternion snapOri)
	{
		EnsureSnapPoints();
		if (SnapPoints == null)
		{
			snapPos = Vector3.Zero;
			snapOri = Quaternion.Identity;
			return false;
		}
		return SnapPoints.TrySnapBox(in pos, in norm, in snapOffset, snapDist, out snapPos, out snapOri);
	}

	public void EnsureTextures(int minCount)
	{
		if (minCount > 0)
		{
			if (Textures == null)
			{
				Textures = new Texture[minCount];
			}
			else if (Textures.Length < minCount)
			{
				Texture[] array = Textures;
				Array.Resize(ref array, minCount);
				Textures = array;
			}
		}
	}

	public void DeleteGeometry(HashSet<int> delVerts, HashSet<int> delFaces, HashSet<int> delPolys, MeshGeometrySubset undoState = null)
	{
		List<(int, byte[])> list = ((undoState != null) ? new List<(int, byte[])>() : null);
		List<(int, ushort)> list2 = ((undoState != null) ? new List<(int, ushort)>() : null);
		List<(int, MeshPolygon)> list3 = ((undoState != null) ? new List<(int, MeshPolygon)>() : null);
		int vertexCount = VertexCount;
		int vertexStride = VertexStride;
		byte[] vertexData = VertexData;
		ushort[] indices = Indices;
		if (indices == null || vertexData == null)
		{
			return;
		}
		if (delVerts != null)
		{
			foreach (int delVert in delVerts)
			{
				for (int i = 0; i < indices.Length; i++)
				{
					if (indices[i] == delVert)
					{
						if (delFaces == null)
						{
							delFaces = new HashSet<int>();
						}
						delFaces.Add(i / 3);
					}
				}
			}
		}
		if (delPolys != null && Polygons != null)
		{
			foreach (int delPoly in delPolys)
			{
				if (delPoly < 0 || delPoly >= Polygons.Length)
				{
					continue;
				}
				ref MeshPolygon reference = ref Polygons[delPoly];
				for (int j = 0; j < reference.TriangleCount; j++)
				{
					if (delFaces == null)
					{
						delFaces = new HashSet<int>();
					}
					delFaces.Add((int)reference.TriangleIndex + j);
				}
			}
		}
		if (delFaces != null)
		{
			bool[] array = new bool[vertexCount];
			for (int k = 0; k < indices.Length; k++)
			{
				ushort num = indices[k];
				if (num >= 0 && num < vertexCount && !delFaces.Contains(k / 3))
				{
					array[num] = true;
				}
			}
			for (int l = 0; l < vertexCount; l++)
			{
				if (!array[l])
				{
					if (delVerts == null)
					{
						delVerts = new HashSet<int>();
					}
					delVerts.Add(l);
				}
			}
			if (PolygonsMap != null)
			{
				foreach (int delFace in delFaces)
				{
					if (delFace < 0 || delFace >= PolygonsMap.Length)
					{
						continue;
					}
					int num2 = PolygonsMap[delFace];
					if (num2 >= 0)
					{
						if (delPolys == null)
						{
							delPolys = new HashSet<int>();
						}
						delPolys.Add(num2);
					}
				}
			}
		}
		if (delFaces == null)
		{
			return;
		}
		getDeletionMap(vertexCount, delVerts, out var map, out var newcount);
		if (newcount != vertexCount)
		{
			byte[] array2 = new byte[newcount * vertexStride];
			for (int m = 0; m < vertexCount; m++)
			{
				int num3 = map[m];
				if (num3 < 0)
				{
					list?.Add((m, GetVertexData(m, vertexData, vertexCount)));
				}
				else
				{
					CopyVertexData(vertexData, m, vertexCount, array2, num3, newcount);
				}
			}
			VertexData = array2;
			VertexCount = newcount;
		}
		int num4 = indices.Length / 3;
		getDeletionMap(num4, delFaces, out var map2, out var newcount2);
		if (newcount2 != num4 || newcount != vertexCount)
		{
			List<ushort> list4 = new List<ushort>();
			for (int n = 0; n < indices.Length; n++)
			{
				int num5 = n / 3;
				ushort num6 = indices[n];
				if (map2[num5] < 0)
				{
					list2?.Add((n, num6));
					continue;
				}
				if (num6 >= vertexCount)
				{
					num6 = (ushort)(vertexCount - 1);
				}
				int num7 = map[num6];
				if (num7 < 0)
				{
					num7 = 0;
				}
				list4.Add((ushort)num7);
			}
			Indices = list4.ToArray();
		}
		if (Polygons != null)
		{
			MeshPolygon[] polygons = Polygons;
			int num8 = polygons.Length;
			getDeletionMap(num8, delPolys, out var map3, out var newcount3);
			if (newcount3 != num8 || newcount2 != num4)
			{
				List<MeshPolygon> list5 = new List<MeshPolygon>();
				for (int num9 = 0; num9 < polygons.Length; num9++)
				{
					MeshPolygon meshPolygon = polygons[num9];
					if (map3[num9] < 0)
					{
						list3?.Add((num9, meshPolygon));
						continue;
					}
					uint num10 = meshPolygon.TriangleIndex;
					if (num10 >= num4)
					{
						num10 = (uint)(num4 - 1);
					}
					int num11 = map2[num10];
					if (num11 < 0)
					{
						num11 = 0;
					}
					meshPolygon.TriangleIndex = (uint)num11;
					list5.Add(meshPolygon);
				}
				SetPolygons(list5.ToArray());
			}
		}
		EditorVersion++;
		if (undoState != null)
		{
			undoState.UndoVersion = EditorVersion;
			undoState.Vertices = ((list == null || list.Count <= 0) ? null : list?.ToArray());
			undoState.Indices = ((list2 == null || list2.Count <= 0) ? null : list2?.ToArray());
			undoState.Polygons = ((list3 == null || list3.Count <= 0) ? null : list3?.ToArray());
		}
		BVH = null;
		UpdateType = MeshUpdateType.Full;
		UpdateThisFrame = true;
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		static void getDeletionMap(int count, HashSet<int> deletions, out int[] reference2, out int reference3)
		{
			reference2 = new int[count];
			reference3 = 0;
			if (deletions != null)
			{
				foreach (int deletion in deletions)
				{
					if (deletion >= 0 && deletion < count)
					{
						reference2[deletion] = -1;
					}
				}
			}
			for (int num12 = 0; num12 < count; num12++)
			{
				if (reference2[num12] >= 0)
				{
					reference2[num12] = reference3;
					reference3++;
				}
			}
		}
	}

	public void InsertGeometry(MeshGeometrySubset geom)
	{
		if (geom == null)
		{
			return;
		}
		(int, byte[])[] vertices = geom.Vertices;
		(int, ushort)[] indices = geom.Indices;
		(int, MeshPolygon)[] polygons = geom.Polygons;
		if ((vertices == null || vertices.Length == 0) && (indices == null || indices.Length == 0))
		{
			return;
		}
		int vertexCount = VertexCount;
		int vertexStride = VertexStride;
		byte[] vertexData = VertexData;
		ushort[] indices2 = Indices;
		MeshPolygon[] polygons2 = Polygons;
		if (indices2 == null || vertexData == null || (geom.UndoVersion > 0 && geom.UndoVersion != EditorVersion))
		{
			return;
		}
		int[] array = new int[vertexCount];
		for (int i = 0; i < vertexCount; i++)
		{
			array[i] = i;
		}
		int num = indices2.Length / 3;
		int[] array2 = new int[num];
		for (int j = 0; j < num; j++)
		{
			array2[j] = j;
		}
		if (vertices != null)
		{
			int num2 = vertexCount + vertices.Length;
			byte[] array3 = new byte[num2 * vertexStride];
			bool[] array4 = new bool[num2];
			int num3 = 0;
			(int, byte[])[] array5 = vertices;
			for (int k = 0; k < array5.Length; k++)
			{
				if (array5[k].Item1 >= 0)
				{
					num3++;
				}
			}
			int num4 = vertexCount + num3;
			array5 = vertices;
			for (int k = 0; k < array5.Length; k++)
			{
				(int, byte[]) tuple = array5[k];
				var (num5, _) = tuple;
				if (num5 < 0)
				{
					num5 = num4;
					num4++;
				}
				array4[num5] = true;
				if (tuple.Item2 != null)
				{
					SetVertexData(num5, tuple.Item2, 0, array3, num2);
				}
			}
			int num6 = 0;
			for (int l = 0; l < num2; l++)
			{
				if (!array4[l])
				{
					CopyVertexData(vertexData, num6, vertexCount, array3, l, num2);
					array[num6] = l;
					num6++;
					if (num6 >= vertexCount)
					{
						break;
					}
				}
			}
			VertexData = array3;
			VertexCount = num2;
		}
		if (indices != null)
		{
			int num7 = indices2.Length + indices.Length;
			ushort[] array6 = new ushort[num7];
			bool[] array7 = new bool[num7];
			int num8 = 0;
			(int, ushort)[] array8 = indices;
			for (int k = 0; k < array8.Length; k++)
			{
				if (array8[k].Item1 >= 0)
				{
					num8++;
				}
			}
			int num9 = indices2.Length + num8;
			array8 = indices;
			for (int k = 0; k < array8.Length; k++)
			{
				(int, ushort) tuple3 = array8[k];
				var (num10, _) = tuple3;
				if (num10 < 0)
				{
					num10 = num9;
					num9++;
				}
				array7[num10] = true;
				array6[num10] = tuple3.Item2;
			}
			int num11 = 0;
			for (int m = 0; m < num7; m++)
			{
				if (!array7[m])
				{
					ushort num12 = indices2[num11];
					int num13 = ((num12 < vertexCount) ? array[num12] : 0);
					array6[m] = (ushort)num13;
					if (num11 % 3 == 0)
					{
						array2[num11 / 3] = m / 3;
					}
					num11++;
					if (num11 >= indices2.Length)
					{
						break;
					}
				}
			}
			Indices = array6;
		}
		if (polygons2 != null)
		{
			int num14 = polygons?.Length ?? 0;
			int num15 = polygons2.Length + num14;
			MeshPolygon[] array9 = new MeshPolygon[num15];
			bool[] array10 = new bool[num15];
			int num16 = 0;
			if (polygons != null)
			{
				(int, MeshPolygon)[] array11 = polygons;
				for (int k = 0; k < array11.Length; k++)
				{
					if (array11[k].Item1 >= 0)
					{
						num16++;
					}
				}
			}
			int num17 = polygons2.Length + num16;
			if (polygons != null)
			{
				(int, MeshPolygon)[] array11 = polygons;
				for (int k = 0; k < array11.Length; k++)
				{
					(int, MeshPolygon) tuple5 = array11[k];
					var (num18, _) = tuple5;
					if (num18 < 0)
					{
						num18 = num17;
						num17++;
					}
					array10[num18] = true;
					array9[num18] = tuple5.Item2;
				}
			}
			int num19 = 0;
			for (int n = 0; n < num15; n++)
			{
				if (!array10[n])
				{
					MeshPolygon meshPolygon = polygons2[num19];
					uint num20 = meshPolygon.TriangleIndex;
					if (num20 >= num)
					{
						num20 = (uint)(num - 1);
					}
					int num21 = array2[num20];
					if (num21 < 0)
					{
						num21 = 0;
					}
					meshPolygon.TriangleIndex = (uint)num21;
					array9[n] = meshPolygon;
					num19++;
					if (num19 >= polygons2.Length)
					{
						break;
					}
				}
			}
			SetPolygons(array9);
		}
		if (geom.UndoVersion > 0)
		{
			EditorVersion = geom.UndoVersion - 1;
		}
		else
		{
			EditorVersion++;
		}
		BVH = null;
		UpdateType = MeshUpdateType.Full;
		UpdateThisFrame = true;
	}

	public void SetPolygons(MeshPolygon[] polys)
	{
		Polygons = polys;
		int num = (Indices?.Length ?? 0) / 3;
		if (num == 0 || polys == null || polys.Length == 0)
		{
			PolygonsMap = null;
			return;
		}
		if (PolygonsMap == null || PolygonsMap.Length != num)
		{
			PolygonsMap = new int[num];
		}
		for (int i = 0; i < num; i++)
		{
			PolygonsMap[i] = -1;
		}
		for (int j = 0; j < polys.Length; j++)
		{
			ref MeshPolygon reference = ref polys[j];
			uint triangleIndex = reference.TriangleIndex;
			uint triangleCount = reference.TriangleCount;
			for (uint num2 = 0u; num2 < triangleCount; num2++)
			{
				uint num3 = triangleIndex + num2;
				if (num3 >= num)
				{
					break;
				}
				PolygonsMap[num3] = j;
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Material GetMaterial()
	{
		if (MaterialInst == null)
		{
			CreateMaterial();
		}
		return MaterialInst;
	}

	protected virtual void CreateMaterial()
	{
	}

	public virtual void ApplyMaterial(Material m)
	{
	}

	public override string ToString()
	{
		string text = $"{VertexCount} vertices, {VertexLayout}";
		if (!string.IsNullOrEmpty(Name))
		{
			return Name + " : " + text;
		}
		return text;
	}
}
