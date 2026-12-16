namespace Vanta.Core.Formats.Nif;

public class NiZBufferProperty : NiProperty
{
	public ushort flags;

	public ZCompareMode function;

	public override void Read(NifReader r)
	{
		base.Read(r);
		flags = r.ReadUInt16();
		if (r.Version >= NiFileVersion.V4_1_0_12 && r.Version <= NiFileVersion.V20_0_0_5)
		{
			function = (ZCompareMode)r.ReadUInt32();
		}
	}
}
