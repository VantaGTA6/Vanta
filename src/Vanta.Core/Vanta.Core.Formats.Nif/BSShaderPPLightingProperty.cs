using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSShaderPPLightingProperty : BSShaderProperty
{
	public uint textureClampMode;

	public NiPtr<BSShaderTextureSet> textureSet;

	public float refractionStrength;

	public uint refractionFirePeriod;

	public float parallaxMaxPasses;

	public float parallaxScale;

	public Vector4 emissiveColor;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.UserVersion <= 11)
		{
			textureClampMode = r.ReadUInt32();
		}
		textureSet = r.ReadPtr<BSShaderTextureSet>();
		if (r.UserVersion == 11)
		{
			if (r.UserVersion2 > 14)
			{
				refractionStrength = r.ReadSingle();
				refractionFirePeriod = r.ReadUInt32();
			}
			if (r.UserVersion2 > 24)
			{
				parallaxMaxPasses = r.ReadSingle();
				parallaxScale = r.ReadSingle();
			}
		}
		if (r.UserVersion >= 12)
		{
			emissiveColor = r.ReadVector4();
		}
	}
}
