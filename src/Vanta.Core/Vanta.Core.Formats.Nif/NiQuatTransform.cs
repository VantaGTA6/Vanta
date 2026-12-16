using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public struct NiQuatTransform : INifReadable
{
	public Vector3 translation;

	public Quaternion rotation;

	public float scale;

	public byte trsValid0;

	public byte trsValid1;

	public byte trsValid2;

	public void Read(NifReader r)
	{
		translation = r.ReadVector3();
		rotation = r.ReadVector4().ToQuaternion();
		scale = r.ReadSingle();
		if (r.Version <= NiFileVersion.V10_1_0_109)
		{
			trsValid0 = r.ReadByte();
			trsValid1 = r.ReadByte();
			trsValid2 = r.ReadByte();
		}
	}
}
