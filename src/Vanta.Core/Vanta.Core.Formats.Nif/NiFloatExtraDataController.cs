namespace Vanta.Core.Formats.Nif;

public class NiFloatExtraDataController : NiExtraDataController
{
	public string controllerData;

	public byte numExtraBytes;

	public byte[] unknownBytes;

	public byte[] unknownExtraBytes;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_2_0_0)
		{
			controllerData = r.ReadIndexString();
		}
		if (r.Version <= NiFileVersion.V10_1_0_0)
		{
			numExtraBytes = r.ReadByte();
			unknownBytes = r.ReadBytes(7);
			unknownExtraBytes = r.ReadBytes(numExtraBytes);
		}
	}
}
