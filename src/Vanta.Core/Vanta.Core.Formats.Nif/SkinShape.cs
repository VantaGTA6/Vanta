namespace Vanta.Core.Formats.Nif;

public class SkinShape : INifReadable
{
	public NiPtr<NiTriBasedGeom> shape;

	public NiPtr<NiSkinInstance> skinInstance;

	public void Read(NifReader r)
	{
		shape = r.ReadPtr<NiTriBasedGeom>();
		skinInstance = r.ReadPtr<NiSkinInstance>();
	}
}
