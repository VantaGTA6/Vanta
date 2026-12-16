using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class hkTriangle : INifReadable
{
	public ushort triangleIndex1;

	public ushort triangleIndex2;

	public ushort triangleIndex3;

	public ushort weldingInfo;

	public Vector3 normal;

	public void Read(NifReader r)
	{
		triangleIndex1 = r.ReadUInt16();
		triangleIndex2 = r.ReadUInt16();
		triangleIndex3 = r.ReadUInt16();
		weldingInfo = r.ReadUInt16();
		if (r.Version <= NiFileVersion.V20_0_0_5)
		{
			normal = r.ReadVector3();
		}
	}
}
