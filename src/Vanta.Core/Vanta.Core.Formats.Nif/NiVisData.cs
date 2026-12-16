namespace Vanta.Core.Formats.Nif;

public class NiVisData : NiObject
{
	public uint numKeys;

	public Key<byte>[] keys;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numKeys = r.ReadUInt32();
		keys = new Key<byte>[numKeys];
		for (int i = 0; i < numKeys; i++)
		{
			keys[i] = new Key<byte>(r, (NifReader rdr) => rdr.ReadByte(), KeyType.LINEAR_KEY);
		}
	}
}
