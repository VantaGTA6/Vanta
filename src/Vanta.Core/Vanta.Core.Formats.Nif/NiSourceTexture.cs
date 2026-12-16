namespace Vanta.Core.Formats.Nif;

public class NiSourceTexture : NiTexture
{
	public byte useExternal;

	public string fileName;

	public NiPtr<NiObject> unknownLink;

	public byte unknownByte2;

	public NiPtr<ATextureRenderData> pixelData;

	public PixelLayout pixelLayout;

	public MipMapFormat useMipmaps;

	public AlphaFormat alphaFormat;

	public byte isStatic;

	public bool directRender;

	public bool persistRenderData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		useExternal = r.ReadByte();
		if (useExternal == 1)
		{
			fileName = r.ReadIndexString();
		}
		if (r.Version >= NiFileVersion.V10_1_0_0 && useExternal == 1)
		{
			unknownLink = r.ReadPtr<NiObject>();
		}
		if (r.Version <= NiFileVersion.V10_0_1_0 && useExternal == 0)
		{
			unknownByte2 = r.ReadByte();
		}
		if (r.Version >= NiFileVersion.V10_1_0_0 && useExternal == 0)
		{
			fileName = r.ReadIndexString();
		}
		if (useExternal == 0)
		{
			pixelData = r.ReadPtr<ATextureRenderData>();
		}
		pixelLayout = (PixelLayout)r.ReadUInt32();
		useMipmaps = (MipMapFormat)r.ReadUInt32();
		alphaFormat = (AlphaFormat)r.ReadUInt32();
		isStatic = r.ReadByte();
		if (r.Version >= NiFileVersion.V10_1_0_106)
		{
			directRender = r.ReadBoolNi();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7)
		{
			persistRenderData = r.ReadBoolNi();
		}
	}
}
