namespace Vanta.Core.Formats.Nif;

public class NiTextureTransformController : NiFloatInterpController
{
	public byte unknown2;

	public TexType textureSlot;

	public TexTransform operation;

	public NiPtr<NiFloatData> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknown2 = r.ReadByte();
		textureSlot = (TexType)r.ReadUInt32();
		operation = (TexTransform)r.ReadUInt32();
		if (r.Version <= NiFileVersion.V10_1_0_0)
		{
			data = r.ReadPtr<NiFloatData>();
		}
	}
}
