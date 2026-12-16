namespace Vanta.Core.Formats.Nif;

public class NiFooter
{
	public uint NumRoots;

	public uint[] Roots;

	public NiFooter(NifReader r)
	{
		if (r.Version >= NiFileVersion.V3_3_0_13)
		{
			NumRoots = r.ReadUInt32();
			Roots = r.ReadUints(NumRoots);
		}
	}
}
