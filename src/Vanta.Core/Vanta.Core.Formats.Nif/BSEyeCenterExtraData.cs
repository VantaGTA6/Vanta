namespace Vanta.Core.Formats.Nif;

public class BSEyeCenterExtraData : NiExtraData
{
	public uint numData;

	public float[] data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numData = r.ReadUInt32();
		data = r.ReadFloats(numData);
	}
}
