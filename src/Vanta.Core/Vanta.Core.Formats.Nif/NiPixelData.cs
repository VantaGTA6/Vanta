namespace Vanta.Core.Formats.Nif;

public class NiPixelData : ATextureRenderData
{
	public uint pixelsCount;

	public uint facesCount;

	public byte[,] pixelData;

	public override void Read(NifReader r)
	{
		base.Read(r);
		pixelsCount = r.ReadUInt32();
		facesCount = r.ReadUInt32();
		pixelData = new byte[facesCount, pixelsCount];
		for (int i = 0; i < facesCount; i++)
		{
			for (int j = 0; j < pixelsCount; j++)
			{
				pixelData[i, j] = r.ReadByte();
			}
		}
	}
}
