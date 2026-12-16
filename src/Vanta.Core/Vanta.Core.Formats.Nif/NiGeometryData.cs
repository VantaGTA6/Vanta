using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiGeometryData : NiObject
{
	public enum ConsistencyType : ushort
	{
		CT_MUTABLE = 0,
		CT_STATIC = 0x4000,
		CT_VOLATILE = 0x8000
	}

	public uint unknownInt;

	public ushort numVertices;

	public ushort bsMaxVertices;

	public byte keepFlags;

	public byte compressFlags;

	public bool hasVertices;

	public Vector3[] vertices;

	public ushort numUvSets;

	public ushort bsNumUvSets;

	public SkyrimHavokMaterial skyrimMaterial;

	public bool hasNormals;

	public Vector3[] normals;

	public Vector3[] tangents;

	public Vector3[] bitangents;

	public Vector3 center;

	public float radius;

	public ushort[] unknown13Shorts;

	public bool hasVertexColors;

	public Vector4[] vertexColors;

	public bool hasUv;

	public Vector2[][] uvSets;

	public ConsistencyType consistencyFlags;

	public NiPtr<NiAbstractAdditionalGeometryData> additionalData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_2_0_0)
		{
			unknownInt = r.ReadUInt32();
		}
		if (!(this is NiPSysData))
		{
			numVertices = r.ReadUInt16();
		}
		if ((r.Version < NiFileVersion.V20_2_0_7 || r.UserVersion < 11) && this is NiPSysData)
		{
			numVertices = r.ReadUInt16();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion >= 11 && this is NiPSysData)
		{
			bsMaxVertices = r.ReadUInt16();
		}
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			keepFlags = r.ReadByte();
			compressFlags = r.ReadByte();
		}
		hasVertices = r.ReadBoolNi();
		if (hasVertices)
		{
			vertices = r.ReadVector3s(numVertices);
		}
		if (r.Version >= NiFileVersion.V10_0_1_0 && (r.Version < NiFileVersion.V20_2_0_7 || r.UserVersion < 11))
		{
			numUvSets = r.ReadUInt16();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion >= 11)
		{
			bsNumUvSets = r.ReadUInt16();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion == 12 && !(this is NiPSysData))
		{
			skyrimMaterial = (SkyrimHavokMaterial)r.ReadUInt32();
		}
		hasNormals = r.ReadBoolNi();
		if (hasNormals)
		{
			normals = r.ReadVector3s(numVertices);
		}
		if (r.Version >= NiFileVersion.V10_1_0_0 && hasNormals && ((numUvSets & 0xF000) != 0 || (bsNumUvSets & 0xF000) != 0))
		{
			tangents = r.ReadVector3s(numVertices);
			bitangents = r.ReadVector3s(numVertices);
		}
		center = r.ReadVector3();
		radius = r.ReadSingle();
		if (r.Version >= NiFileVersion.V20_3_0_9 && r.Version <= NiFileVersion.V20_3_0_9 && r.UserVersion == 131072)
		{
			unknown13Shorts = r.ReadUshorts(13u);
		}
		hasVertexColors = r.ReadBoolNi();
		if (hasVertexColors)
		{
			vertexColors = r.ReadVector4s(numVertices);
		}
		if (r.Version <= NiFileVersion.V4_2_2_0)
		{
			numUvSets = r.ReadUInt16();
		}
		if (r.Version <= NiFileVersion.V4_0_0_2)
		{
			hasUv = r.ReadBoolNi();
		}
		uvSets = new Vector2[(numUvSets & 0x3F) | (bsNumUvSets & 1)][];
		for (uint num = 0u; num < uvSets.Length; num++)
		{
			uvSets[num] = r.ReadVector2s(numVertices);
		}
		if (r.Version >= NiFileVersion.V10_0_1_0 && r.UserVersion < 12)
		{
			consistencyFlags = (ConsistencyType)r.ReadUInt16();
		}
		if (r.Version >= NiFileVersion.V10_0_1_0 && r.UserVersion >= 12 && !(this is NiPSysData))
		{
			consistencyFlags = (ConsistencyType)r.ReadUInt16();
		}
		if (r.Version >= NiFileVersion.V20_0_0_4 && r.UserVersion < 12)
		{
			additionalData = r.ReadPtr<NiAbstractAdditionalGeometryData>();
		}
		if (r.Version >= NiFileVersion.V20_0_0_4 && r.UserVersion >= 12 && !(this is NiPSysData))
		{
			additionalData = r.ReadPtr<NiAbstractAdditionalGeometryData>();
		}
	}
}
