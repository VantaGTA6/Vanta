using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class HingeDescriptor : INifReadable
{
	public Vector4 pivotA;

	public Vector4 perp2AxleInA1;

	public Vector4 perp2AxleInA2;

	public Vector4 pivotB;

	public Vector4 axleB;

	public Vector4 axleA;

	public Vector4 perp2AxleInB1;

	public Vector4 perp2AxleInB2;

	public void Read(NifReader r)
	{
		if (r.Version <= NiFileVersion.V20_0_0_5)
		{
			pivotA = r.ReadVector4();
			perp2AxleInA1 = r.ReadVector4();
			perp2AxleInA2 = r.ReadVector4();
			pivotB = r.ReadVector4();
			axleB = r.ReadVector4();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7)
		{
			axleA = r.ReadVector4();
			perp2AxleInA1 = r.ReadVector4();
			perp2AxleInA2 = r.ReadVector4();
			pivotA = r.ReadVector4();
			axleB = r.ReadVector4();
			perp2AxleInB1 = r.ReadVector4();
			perp2AxleInB2 = r.ReadVector4();
			pivotB = r.ReadVector4();
		}
	}
}
