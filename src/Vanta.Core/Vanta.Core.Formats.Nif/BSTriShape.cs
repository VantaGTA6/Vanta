using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSTriShape : NiAVObject
{
	public Vector4 boundingSphere;

	public BoundingBox boundingBox2;

	public NiPtr<NiObject> skin;

	public NiPtr<NiProperty> shaderProperty;

	public NiPtr<NiAlphaProperty> alphaProperty;

	public BSVertexDesc vertexDesc;

	public uint numTriangles;

	public ushort numVertices;

	public uint dataSize;

	public byte[] vertexData;

	public ushort[] indexData;

	public uint particleDataSize;

	public byte[] particleVertexData;

	public ushort[] particleIndexData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		boundingSphere = r.ReadVector4();
		if (r.Version == NiFileVersion.V20_3_0_9 && r.UserVersion != 131072)
		{
			_ = r.UserVersion;
			_ = 196608;
		}
		if (r.UserVersion2 == 155)
		{
			boundingBox2.Minimum = r.ReadVector3();
			boundingBox2.Maximum = r.ReadVector3();
		}
		skin = r.ReadPtr<NiObject>();
		shaderProperty = r.ReadPtr<NiProperty>();
		alphaProperty = r.ReadPtr<NiAlphaProperty>();
		vertexDesc = r.ReadUInt64();
		if (r.UserVersion >= 12 && r.UserVersion2 < 130)
		{
			numTriangles = r.ReadUInt16();
		}
		else
		{
			numTriangles = r.ReadUInt32();
		}
		numVertices = r.ReadUInt16();
		dataSize = r.ReadUInt32();
		if (dataSize != 0)
		{
			_ = dataSize;
			_ = vertexDesc.Stride * numVertices + numTriangles * 6;
			vertexData = r.ReadBytes(vertexDesc.Stride * numVertices);
			indexData = r.ReadUshorts(numTriangles * 3);
		}
		if (r.UserVersion == 12 && r.UserVersion2 == 100)
		{
			particleDataSize = r.ReadUInt32();
			if (particleDataSize != 0)
			{
				_ = particleDataSize;
				_ = numVertices * 6 + numTriangles * 3;
				particleVertexData = r.ReadBytes(numVertices * 12);
				particleIndexData = r.ReadUshorts(numTriangles * 3);
			}
		}
	}
}
