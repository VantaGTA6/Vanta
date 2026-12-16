namespace Vanta.Core.Formats.Nif;

public class NiBillboardNode : NiNode
{
	public BillboardMode billboardMode;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			billboardMode = (BillboardMode)r.ReadUInt16();
		}
	}
}
