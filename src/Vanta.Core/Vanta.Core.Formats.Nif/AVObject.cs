namespace Vanta.Core.Formats.Nif;

public class AVObject : INifReadable
{
	public string name;

	public NiPtr<NiAVObject> avObject;

	public void Read(NifReader r)
	{
		name = r.ReadString4bLen();
		avObject = r.ReadPtr<NiAVObject>();
	}

	public override string ToString()
	{
		return GetType().Name + " : " + (name ?? "(no name)");
	}
}
