namespace Vanta.Core.Formats.Nif;

public class TallGrassShaderProperty : BSShaderProperty
{
	public string fileName;

	public override void Read(NifReader r)
	{
		base.Read(r);
		fileName = r.ReadString4bLen();
	}
}
