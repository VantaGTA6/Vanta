namespace Vanta.Core.Formats.Nif;

public class DistantObjectInstancedTextures : INifReadable
{
	public char hasTextureArrays;

	public int numTextureArrays;

	public BSTextureArray[] textureArrays;

	public void Read(NifReader r)
	{
		hasTextureArrays = r.ReadChar();
		if (hasTextureArrays != '\0')
		{
			numTextureArrays = r.ReadInt32();
			textureArrays = new BSTextureArray[numTextureArrays];
			for (int i = 0; i < numTextureArrays; i++)
			{
				textureArrays[i] = new BSTextureArray();
				textureArrays[i].Read(r);
			}
		}
	}
}
