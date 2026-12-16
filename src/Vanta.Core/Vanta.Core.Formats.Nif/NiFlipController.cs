namespace Vanta.Core.Formats.Nif;

public class NiFlipController : NiFloatInterpController
{
	public TexType textureSlot;

	public uint unknownInt2;

	public float delta;

	public uint numSources;

	public NiPtr<NiSourceTexture>[] sources;

	public NiPtr<NiImage>[] images;

	public override void Read(NifReader r)
	{
		base.Read(r);
		textureSlot = (TexType)r.ReadInt32();
		if (r.Version >= NiFileVersion.V4_0_0_0 && r.Version <= NiFileVersion.V10_1_0_0)
		{
			unknownInt2 = r.ReadUInt32();
		}
		if (r.Version <= NiFileVersion.V10_1_0_0)
		{
			delta = r.ReadSingle();
		}
		numSources = r.ReadUInt32();
		if (r.Version >= NiFileVersion.V4_0_0_0)
		{
			sources = r.ReadPtrArr<NiSourceTexture>(numSources);
		}
		if (r.Version <= NiFileVersion.V3_1)
		{
			images = r.ReadPtrArr<NiImage>(numSources);
		}
	}
}
