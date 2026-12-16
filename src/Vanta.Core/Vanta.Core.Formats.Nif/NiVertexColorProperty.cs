namespace Vanta.Core.Formats.Nif;

public class NiVertexColorProperty : NiProperty
{
	public ushort flags;

	public VertMode vertexMode;

	public LightMode lightingMode;

	public override void Read(NifReader r)
	{
		base.Read(r);
		flags = r.ReadUInt16();
		if (r.Version <= NiFileVersion.V20_0_0_5)
		{
			vertexMode = (VertMode)r.ReadUInt32();
			lightingMode = (LightMode)r.ReadUInt32();
		}
		if (r.Version > NiFileVersion.V20_0_0_5)
		{
			lightingMode = (LightMode)((flags >> 3) & 1);
			vertexMode = (VertMode)((flags >> 4) & 3);
		}
	}
}
