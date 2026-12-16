namespace Vanta.Core.Formats.Nif;

public class ChannelData : INifReadable
{
	public ChannelType type;

	public ChannelConvention convention;

	public byte bitsPerChannel;

	public byte unknownByte1;

	public void Read(NifReader r)
	{
		type = (ChannelType)r.ReadUInt32();
		convention = (ChannelConvention)r.ReadUInt32();
		bitsPerChannel = r.ReadByte();
		unknownByte1 = r.ReadByte();
	}
}
