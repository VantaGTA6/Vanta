using System;

namespace Vanta.Core.Formats.Nif;

public class NiRawImageData : NiObject
{
	public uint width;

	public uint height;

	public ImageType imageType;

	public byte[] imageData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		width = r.ReadUInt32();
		height = r.ReadUInt32();
		imageType = (ImageType)r.ReadUInt32();
		switch (imageType)
		{
		case ImageType.RGB:
			imageData = r.ReadBytes((int)(width * height * 3));
			break;
		case ImageType.RGBA:
			imageData = r.ReadBytes((int)(width * height * 4));
			break;
		default:
			throw new Exception("Unknown ImageType " + imageType.ToString() + " found in NiRawImageData");
		}
	}
}
