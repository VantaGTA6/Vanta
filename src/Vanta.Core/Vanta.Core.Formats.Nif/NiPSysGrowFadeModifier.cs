namespace Vanta.Core.Formats.Nif;

public class NiPSysGrowFadeModifier : NiPSysModifier
{
	public float growTime;

	public ushort growGeneration;

	public float fadeTime;

	public ushort fadeGeneration;

	public float baseScale;

	public override void Read(NifReader r)
	{
		base.Read(r);
		growTime = r.ReadSingle();
		growGeneration = r.ReadUInt16();
		fadeTime = r.ReadSingle();
		fadeGeneration = r.ReadUInt16();
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion == 11)
		{
			baseScale = r.ReadSingle();
		}
	}
}
