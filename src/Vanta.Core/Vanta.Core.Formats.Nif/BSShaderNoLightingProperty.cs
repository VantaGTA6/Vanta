namespace Vanta.Core.Formats.Nif;

public class BSShaderNoLightingProperty : BSShaderProperty
{
	public uint textureClampMode;

	public string rootMaterialName;

	public float falloffStartAngle;

	public float falloffStopAngle;

	public float falloffStartOpacity;

	public float falloffStopOpacity;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.UserVersion <= 11)
		{
			textureClampMode = r.ReadUInt32();
		}
		rootMaterialName = r.ReadIndexString();
		if (r.UserVersion2 > 26)
		{
			falloffStartAngle = r.ReadSingle();
			falloffStopAngle = r.ReadSingle();
			falloffStartOpacity = r.ReadSingle();
			falloffStopOpacity = r.ReadSingle();
		}
	}
}
