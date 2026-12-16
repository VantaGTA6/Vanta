namespace Vanta.Core.Formats.Nif;

public class NiSwitchNode : NiNode
{
	public ushort unknownFlags1;

	public int unknownInt1;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			unknownFlags1 = r.ReadUInt16();
		}
		unknownInt1 = r.ReadInt32();
	}
}
