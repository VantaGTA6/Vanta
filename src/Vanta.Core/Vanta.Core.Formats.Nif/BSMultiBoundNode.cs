namespace Vanta.Core.Formats.Nif;

public class BSMultiBoundNode : NiNode
{
	public NiPtr<BSMultiBound> multiBound;

	public uint unknownInt;

	public override void Read(NifReader r)
	{
		base.Read(r);
		multiBound = r.ReadPtr<BSMultiBound>();
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion >= 12)
		{
			unknownInt = r.ReadUInt32();
		}
	}
}
