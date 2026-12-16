namespace Vanta.Core.Formats.Nif;

public class NodeGroup : INifReadable
{
	public uint numNodes;

	public NiPtr<NiNode>[] nodes;

	public void Read(NifReader r)
	{
		numNodes = r.ReadUInt32();
		nodes = r.ReadPtrArr<NiNode>(numNodes);
	}
}
