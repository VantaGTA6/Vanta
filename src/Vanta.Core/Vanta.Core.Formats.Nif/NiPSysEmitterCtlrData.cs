namespace Vanta.Core.Formats.Nif;

public class NiPSysEmitterCtlrData : NiObject
{
	public KeyGroup<float> floatKeys_;

	public uint numVisibilityKeys_;

	public Key<byte>[] visibilityKeys_;

	public override void Read(NifReader r)
	{
		base.Read(r);
		floatKeys_ = new KeyGroup<float>(r, (NifReader rdr) => (int)rdr.ReadByte());
		numVisibilityKeys_ = r.ReadUInt32();
		visibilityKeys_ = new Key<byte>[numVisibilityKeys_];
		for (int num = 0; num < numVisibilityKeys_; num++)
		{
			visibilityKeys_[num] = new Key<byte>(r, (NifReader rdr) => rdr.ReadByte(), KeyType.LINEAR_KEY);
		}
	}
}
