using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiPalette : NiObject
{
	public byte unknownByte;

	public uint numEntries;

	public Colour[] palette;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknownByte = r.ReadByte();
		numEntries = r.ReadUInt32();
		palette = r.ReadColours(numEntries);
	}
}
