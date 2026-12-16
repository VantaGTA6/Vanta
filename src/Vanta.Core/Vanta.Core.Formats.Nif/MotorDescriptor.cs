namespace Vanta.Core.Formats.Nif;

public class MotorDescriptor : INifReadable
{
	public float unknownFloat1;

	public float unknownFloat2;

	public float unknownFloat3;

	public float unknownFloat4;

	public float unknownFloat5;

	public float unknownFloat6;

	public byte unknownByte1;

	public void Read(NifReader r)
	{
		unknownFloat1 = r.ReadSingle();
		unknownFloat2 = r.ReadSingle();
		unknownFloat3 = r.ReadSingle();
		unknownFloat4 = r.ReadSingle();
		unknownFloat5 = r.ReadSingle();
		unknownFloat6 = r.ReadSingle();
		unknownByte1 = r.ReadByte();
	}
}
