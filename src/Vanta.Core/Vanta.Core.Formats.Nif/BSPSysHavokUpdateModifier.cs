namespace Vanta.Core.Formats.Nif;

public class BSPSysHavokUpdateModifier : NiPSysModifier
{
	public uint numNodes;

	public NiPtr<NiNode>[] nodes;

	public NiPtr<NiPSysModifier> modifier;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numNodes = r.ReadUInt32();
		nodes = r.ReadPtrArr<NiNode>(numNodes);
		modifier = r.ReadPtr<NiPSysModifier>();
	}
}
