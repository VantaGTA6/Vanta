using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSDynamicTriShape : BSTriShape
{
	public uint dynamicDataSize;

	public Vector4[] dynamicVertexData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		dynamicDataSize = r.ReadUInt32();
		dynamicVertexData = r.ReadVector4s(dynamicDataSize / 16);
	}
}
