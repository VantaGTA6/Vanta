using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSEffectShaderProperty : NiProperty
{
	public SkyrimShaderPropertyFlags1 shaderFlags1;

	public SkyrimShaderPropertyFlags2 shaderFlags2;

	public Vector2 uvOffset;

	public Vector2 uvScale;

	public string sourceTexture;

	public uint textureClampMode;

	public float falloffStartAngle;

	public float falloffStopAngle;

	public float falloffStartOpacity;

	public float falloffStopOpacity;

	public Vector4 emissiveColor;

	public float emissiveMultiple;

	public float softFalloffDepth;

	public string greyscaleTexture;

	public string envMapTexture;

	public string normalTexture;

	public string envMaskTexture;

	public float envMapScale;

	public BSShaderType shaderType;

	public uint numSF1;

	public uint numSF2;

	public uint[] SF1;

	public uint[] SF2;

	public float refractionPower;

	public string reflectanceTexture;

	public string lightingTexture;

	public Vector3 emittanceColor;

	public string emitGradientTexture;

	public float lumEmittance;

	public float exposureOffset;

	public float finalExposureMin;

	public float finalExposureMax;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.UserVersion == 12 && r.UserVersion2 == 155 && name != null)
		{
			return;
		}
		if (r.UserVersion2 > 130)
		{
			if (r.UserVersion2 == 155)
			{
				shaderType = (BSShaderType)r.ReadUInt32();
			}
			if (r.UserVersion2 >= 132)
			{
				numSF1 = r.ReadUInt32();
			}
			if (r.UserVersion2 >= 152)
			{
				numSF2 = r.ReadUInt32();
			}
			if (r.UserVersion2 >= 132)
			{
				SF1 = r.ReadUints(numSF1);
			}
			if (r.UserVersion2 >= 152)
			{
				SF2 = r.ReadUints(numSF2);
			}
			if (r.UserVersion2 >= 132)
			{
				uvOffset = r.ReadVector2();
				uvScale = r.ReadVector2();
			}
		}
		else
		{
			shaderFlags1 = (SkyrimShaderPropertyFlags1)r.ReadUInt32();
			shaderFlags2 = (SkyrimShaderPropertyFlags2)r.ReadUInt32();
			uvOffset = r.ReadVector2();
			uvScale = r.ReadVector2();
		}
		sourceTexture = r.ReadString4bLen();
		textureClampMode = r.ReadUInt32();
		falloffStartAngle = r.ReadSingle();
		falloffStopAngle = r.ReadSingle();
		falloffStartOpacity = r.ReadSingle();
		falloffStopOpacity = r.ReadSingle();
		if (r.UserVersion == 12 && r.UserVersion2 == 155)
		{
			refractionPower = r.ReadSingle();
		}
		emissiveColor = r.ReadVector4();
		emissiveMultiple = r.ReadSingle();
		softFalloffDepth = r.ReadSingle();
		greyscaleTexture = r.ReadString4bLen();
		if (r.UserVersion == 12 && r.UserVersion2 >= 130)
		{
			envMapTexture = r.ReadString4bLen();
			normalTexture = r.ReadString4bLen();
			envMaskTexture = r.ReadString4bLen();
			envMapScale = r.ReadSingle();
		}
		if (r.UserVersion == 12 && r.UserVersion2 >= 155)
		{
			reflectanceTexture = r.ReadString4bLen();
			lightingTexture = r.ReadString4bLen();
			emittanceColor = r.ReadVector3();
			emitGradientTexture = r.ReadString4bLen();
			lumEmittance = r.ReadSingle();
			exposureOffset = r.ReadSingle();
			finalExposureMin = r.ReadSingle();
			finalExposureMax = r.ReadSingle();
		}
	}
}
