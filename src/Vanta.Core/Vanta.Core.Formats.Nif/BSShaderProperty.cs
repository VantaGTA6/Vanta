namespace Vanta.Core.Formats.Nif;

public class BSShaderProperty : NiProperty
{
	public ushort flags;

	public BSShaderType shaderType;

	public BSShaderFlags shaderFlags;

	public int unknownInt2;

	public float envmapScale;

	public uint numSF1;

	public uint numSF2;

	public uint[] SF1;

	public uint[] SF2;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.UserVersion == 12 && r.UserVersion2 == 155 && name != null)
		{
			return;
		}
		if (r.UserVersion2 == 155)
		{
			shaderType = (BSShaderType)r.ReadUInt32();
			numSF1 = r.ReadUInt32();
			numSF2 = r.ReadUInt32();
			SF1 = r.ReadUints(numSF1);
			SF2 = r.ReadUints(numSF2);
			return;
		}
		flags = r.ReadUInt16();
		shaderType = (BSShaderType)r.ReadUInt32();
		shaderFlags = (BSShaderFlags)r.ReadUInt32();
		unknownInt2 = r.ReadInt32();
		if (r.UserVersion == 11)
		{
			envmapScale = r.ReadSingle();
		}
	}
}
