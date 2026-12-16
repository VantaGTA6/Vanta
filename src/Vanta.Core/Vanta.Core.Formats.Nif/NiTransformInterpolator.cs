using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiTransformInterpolator : NiKeyBasedInterpolator
{
	public Vector3 translation;

	public Quaternion rotation;

	public float scale;

	public byte[] unknownBytes;

	public NiPtr<NiTransformData> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		translation = r.ReadVector3();
		rotation = r.ReadVector4().ToQuaternion();
		scale = r.ReadSingle();
		if (r.Version >= NiFileVersion.V10_1_0_106 && r.Version <= NiFileVersion.V10_1_0_106)
		{
			unknownBytes = r.ReadBytes(3);
		}
		data = r.ReadPtr<NiTransformData>();
	}
}
