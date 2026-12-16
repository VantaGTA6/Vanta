using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiLookAtInterpolator : NiInterpolator
{
	public ushort unknownShort;

	public NiPtr<NiNode> lookAt;

	public string target;

	public Vector3 translation;

	public Vector4 rotation;

	public float scale;

	public NiPtr<NiPoint3Interpolator> unknownLink1;

	public NiPtr<NiFloatInterpolator> unknownLink2;

	public NiPtr<NiFloatInterpolator> unknownLink3;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownShort = r.ReadUInt16();
		lookAt = r.ReadPtr<NiNode>();
		target = r.ReadIndexString();
		if (r.Version <= NiFileVersion.V20_5_0_0)
		{
			translation = r.ReadVector3();
			rotation = r.ReadVector4();
			scale = r.ReadSingle();
		}
		unknownLink1 = r.ReadPtr<NiPoint3Interpolator>();
		unknownLink2 = r.ReadPtr<NiFloatInterpolator>();
		unknownLink3 = r.ReadPtr<NiFloatInterpolator>();
	}
}
