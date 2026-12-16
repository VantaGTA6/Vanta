namespace Vanta.Core.Formats.Nif;

public class BSConnectPointChildren : NiExtraData
{
	public byte unkByte;

	public int numTargets;

	public string[] targets;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unkByte = r.ReadByte();
		numTargets = r.ReadInt32();
		targets = r.ReadString4bArr((uint)numTargets);
	}
}
