namespace Vanta.Core.Formats.Nif;

public class bhkRagdollSystem : BSExtraData
{
	public uint numBytes;

	public byte[] bytes;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numBytes = r.ReadUInt32();
		bytes = r.ReadBytes((int)numBytes);
	}
}
