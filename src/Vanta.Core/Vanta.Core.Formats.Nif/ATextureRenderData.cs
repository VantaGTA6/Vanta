namespace Vanta.Core.Formats.Nif;

public class ATextureRenderData : NiObject
{
	public PixelFormat pixelFormat;

	public uint redMask;

	public uint greenMask;

	public uint blueMask;

	public uint alphaMask;

	public byte bitsPerPixel;

	public byte[] unknown3Bytes;

	public byte[] unknown8Bytes;

	public uint unknownInt;

	public int unknownInt2;

	public uint unknownInt3;

	public byte flags;

	public uint unknownInt4;

	public byte unknownByte1;

	public ChannelData[] channels;

	public NiPtr<NiPalette> palette;

	public uint numMipmaps;

	public uint bytesPerPixel;

	public MipMap[] mipmaps;

	public override void Read(NifReader r)
	{
		base.Read(r);
		pixelFormat = (PixelFormat)r.ReadUInt32();
		if (r.Version <= NiFileVersion.V10_2_0_0)
		{
			redMask = r.ReadUInt32();
			greenMask = r.ReadUInt32();
			blueMask = r.ReadUInt32();
			alphaMask = r.ReadUInt32();
			bitsPerPixel = r.ReadByte();
			unknown3Bytes = r.ReadBytes(3);
			unknown8Bytes = r.ReadBytes(8);
		}
		if (r.Version >= NiFileVersion.V10_1_0_0 && r.Version <= NiFileVersion.V10_2_0_0)
		{
			unknownInt = r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V20_0_0_4)
		{
			bitsPerPixel = r.ReadByte();
			unknownInt2 = r.ReadInt32();
			unknownInt3 = r.ReadUInt32();
			flags = r.ReadByte();
			unknownInt4 = r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V20_3_0_6)
		{
			unknownByte1 = r.ReadByte();
		}
		if (r.Version >= NiFileVersion.V20_0_0_4)
		{
			channels = r.ReadNifArray<ChannelData>(4u);
		}
		palette = r.ReadPtr<NiPalette>();
		numMipmaps = r.ReadUInt32();
		bytesPerPixel = r.ReadUInt32();
		mipmaps = r.ReadNifArray<MipMap>(numMipmaps);
	}
}
