using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSLightingShaderProperty : NiProperty
{
	public ShaderType skyrimShaderType;

	public SkyrimShaderPropertyFlags1 shaderFlags1;

	public SkyrimShaderPropertyFlags2 shaderFlags2;

	public Vector2 uvOffset;

	public Vector2 uvScale;

	public NiPtr<BSShaderTextureSet> textureSet;

	public Vector3 emissiveColor;

	public float emissiveMultiple;

	public TexClampMode textureClampMode;

	public float alpha;

	public float unknownFloat2;

	public float glossiness;

	public Vector3 specularColor;

	public float specularStrength;

	public float lightingEffect1;

	public float lightingEffect2;

	public float environmentMapScale;

	public Vector3 skinTintColor;

	public Vector3 hairTintColor;

	public float maxPasses;

	public float scale;

	public float parallaxInnerLayerThickness;

	public float parallaxRefractionScale;

	public Vector2 parallaxInnerLayerTextureScale;

	public float parallaxEnvmapStrength;

	public Vector4 sparkleParameters;

	public float eyeCubemapScale;

	public Vector3 leftEyeReflectionCenter;

	public Vector3 rightEyeReflectionCenter;

	public string rootMaterialName;

	public float subsurfaceRolloff;

	public float unkFloat1;

	public float backlightPower;

	public float grayscaleToPaletteScale;

	public float fresnelPower;

	public float wetnessSpecScale;

	public float wetnessSpecPower;

	public float wetnessMinVar;

	public float wetnessEnvmapScale;

	public float wetnessFresnelPower;

	public float wetnessMetalness;

	public byte useSSR;

	public byte wetnessUseSSR;

	public float skinTintAlpha;

	public uint numSF1;

	public uint numSF2;

	public uint[] SF1;

	public uint[] SF2;

	public float wetnessUnknown1;

	public float wetnessUnknown2;

	public float lumEmittance;

	public float exposureOffset;

	public float finalExposureMin;

	public float finalExposureMax;

	public byte doTranslucency;

	public Vector3 subsurfaceColor;

	public float transmissiveScale;

	public float turbulence;

	public byte thickObject;

	public byte mixAlbedo;

	public bool hasTextureArrays;

	public uint numTextureArrays;

	public BSTextureArray[] textureArray;

	public override void Read(NifReader r)
	{
		if (r.UserVersion >= 12 && r.UserVersion2 <= 132)
		{
			skyrimShaderType = (ShaderType)r.ReadUInt32();
		}
		base.Read(r);
		if (r.UserVersion == 12 && r.UserVersion2 == 155 && name != null)
		{
			return;
		}
		if (r.UserVersion >= 12 && r.UserVersion2 == 155)
		{
			skyrimShaderType = (ShaderType)r.ReadUInt32();
		}
		if (r.UserVersion >= 12)
		{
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
			else
			{
				shaderFlags1 = (SkyrimShaderPropertyFlags1)r.ReadUInt32();
				shaderFlags2 = (SkyrimShaderPropertyFlags2)r.ReadUInt32();
				uvOffset = r.ReadVector2();
				uvScale = r.ReadVector2();
			}
		}
		textureSet = r.ReadPtr<BSShaderTextureSet>();
		if (r.UserVersion == 12 && r.UserVersion2 >= 130)
		{
			rootMaterialName = r.ReadIndexString();
		}
		emissiveColor = r.ReadVector3();
		emissiveMultiple = r.ReadSingle();
		textureClampMode = (TexClampMode)r.ReadUInt32();
		alpha = r.ReadSingle();
		unknownFloat2 = r.ReadSingle();
		glossiness = r.ReadSingle();
		specularColor = r.ReadVector3();
		specularStrength = r.ReadSingle();
		if (r.UserVersion <= 12 && r.UserVersion2 < 130)
		{
			lightingEffect1 = r.ReadSingle();
			lightingEffect2 = r.ReadSingle();
		}
		if (r.UserVersion == 12 && r.UserVersion2 >= 130)
		{
			if (r.UserVersion2 <= 139)
			{
				subsurfaceRolloff = r.ReadSingle();
				unkFloat1 = r.ReadSingle();
				backlightPower = r.ReadSingle();
			}
			grayscaleToPaletteScale = r.ReadSingle();
			fresnelPower = r.ReadSingle();
			wetnessSpecScale = r.ReadSingle();
			wetnessSpecPower = r.ReadSingle();
			wetnessMinVar = r.ReadSingle();
			if (r.UserVersion2 == 130)
			{
				wetnessEnvmapScale = r.ReadSingle();
			}
			wetnessFresnelPower = r.ReadSingle();
			wetnessMetalness = r.ReadSingle();
			if (r.UserVersion2 > 130)
			{
				wetnessUnknown1 = r.ReadSingle();
			}
			if (r.UserVersion2 == 155)
			{
				wetnessUnknown2 = r.ReadSingle();
			}
		}
		if (r.UserVersion == 12 && r.UserVersion2 == 155)
		{
			lumEmittance = r.ReadSingle();
			exposureOffset = r.ReadSingle();
			finalExposureMin = r.ReadSingle();
			finalExposureMax = r.ReadSingle();
			doTranslucency = r.ReadByte();
			if (doTranslucency != 0)
			{
				subsurfaceColor = r.ReadVector3();
				transmissiveScale = r.ReadSingle();
				turbulence = r.ReadSingle();
				thickObject = r.ReadByte();
				mixAlbedo = r.ReadByte();
			}
			hasTextureArrays = r.ReadBoolean();
			if (hasTextureArrays)
			{
				numTextureArrays = r.ReadUInt32();
				textureArray = new BSTextureArray[numTextureArrays];
				for (int i = 0; i < numTextureArrays; i++)
				{
					textureArray[i].Read(r);
				}
			}
		}
		if (skyrimShaderType == ShaderType.ENVIRONMENT_MAP)
		{
			if (r.UserVersion == 12 && r.UserVersion2 <= 139)
			{
				environmentMapScale = r.ReadSingle();
			}
			if (r.UserVersion == 12 && r.UserVersion2 >= 130 && r.UserVersion2 <= 139)
			{
				useSSR = r.ReadByte();
				wetnessUseSSR = r.ReadByte();
			}
		}
		if (skyrimShaderType == ShaderType.FACE_TINT && r.UserVersion == 12 && r.UserVersion2 == 155)
		{
			skinTintColor = r.ReadVector3();
			skinTintAlpha = r.ReadSingle();
		}
		if (skyrimShaderType == ShaderType.SKIN_TINT)
		{
			if (r.UserVersion == 12 && r.UserVersion2 == 155)
			{
				hairTintColor = r.ReadVector3();
			}
			if (r.UserVersion == 12 && r.UserVersion2 <= 139)
			{
				skinTintColor = r.ReadVector3();
			}
			if (r.UserVersion == 12 && r.UserVersion2 >= 130 && r.UserVersion <= 139)
			{
				skinTintAlpha = r.ReadSingle();
			}
		}
		if (skyrimShaderType == ShaderType.HAIR_TINT && r.UserVersion == 12 && r.UserVersion2 <= 139)
		{
			hairTintColor = r.ReadVector3();
		}
		if (skyrimShaderType == ShaderType.PARALLAX_OCC_MATERIAL)
		{
			maxPasses = r.ReadSingle();
			scale = r.ReadSingle();
		}
		if (skyrimShaderType == ShaderType.MULTILAYER_PARALLAX)
		{
			parallaxInnerLayerThickness = r.ReadSingle();
			parallaxRefractionScale = r.ReadSingle();
			parallaxInnerLayerTextureScale = r.ReadVector2();
			parallaxEnvmapStrength = r.ReadSingle();
		}
		if (skyrimShaderType == ShaderType.SPARKLE_SNOW)
		{
			sparkleParameters = r.ReadVector4();
		}
		if (skyrimShaderType == ShaderType.EYE_ENVMAP)
		{
			eyeCubemapScale = r.ReadSingle();
			leftEyeReflectionCenter = r.ReadVector3();
			rightEyeReflectionCenter = r.ReadVector3();
		}
	}
}
