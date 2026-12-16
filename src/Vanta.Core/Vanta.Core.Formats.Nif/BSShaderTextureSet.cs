namespace Vanta.Core.Formats.Nif;

public class BSShaderTextureSet : NiObject
{
	public uint numTextures;

	public string[] textures;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numTextures = r.ReadUInt32();
		textures = r.ReadString4bArr(numTextures);
	}
}
