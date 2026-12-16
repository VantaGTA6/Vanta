namespace Vanta.Core.Formats.Nif;

public class NiKeyIndexString : NiKey<string>, INifReadable
{
	public void Read(NifReader r)
	{
		Read(r, (NifReader rdr) => rdr.ReadIndexString(), KeyType.LINEAR_KEY);
	}
}
