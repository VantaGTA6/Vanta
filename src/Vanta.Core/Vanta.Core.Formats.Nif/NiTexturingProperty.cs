using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiTexturingProperty : NiProperty
{
	public ushort flags;

	public ApplyMode applyMode;

	public uint textureCount;

	public bool hasBaseTexture;

	public TexDesc baseTexture;

	public bool hasDarkTexture;

	public TexDesc darkTexture;

	public bool hasDetailTexture;

	public TexDesc detailTexture;

	public bool hasGlossTexture;

	public TexDesc glossTexture;

	public bool hasGlowTexture;

	public TexDesc glowTexture;

	public bool hasBumpMapTexture;

	public TexDesc bumpMapTexture;

	public float bumpMapLumaScale;

	public float bumpMapLumaOffset;

	public Vector4 bumpMapMatrix;

	public bool hasNormalTexture;

	public TexDesc normalTexture;

	public bool hasUnknown2Texture;

	public TexDesc unknown2Texture;

	public float unknown2Float;

	public bool hasDecal0Texture;

	public TexDesc decal0Texture;

	public bool hasDecal1Texture;

	public TexDesc decal1Texture;

	public bool hasDecal2Texture;

	public TexDesc decal2Texture;

	public bool hasDecal3Texture;

	public TexDesc decal3Texture;

	public uint numShaderTextures;

	public ShaderTexDesc[] shaderTextures;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version <= NiFileVersion.V10_0_1_2)
		{
			flags = r.ReadUInt16();
		}
		if (r.Version >= NiFileVersion.V20_1_0_3)
		{
			flags = r.ReadUInt16();
		}
		if (r.Version <= NiFileVersion.V20_0_0_5)
		{
			applyMode = (ApplyMode)r.ReadUInt32();
		}
		textureCount = r.ReadUInt32();
		hasBaseTexture = r.ReadBoolNi();
		if (hasBaseTexture)
		{
			baseTexture = r.ReadNif<TexDesc>();
		}
		hasDarkTexture = r.ReadBoolNi();
		if (hasDarkTexture)
		{
			darkTexture = r.ReadNif<TexDesc>();
		}
		hasDetailTexture = r.ReadBoolNi();
		if (hasDetailTexture)
		{
			detailTexture = r.ReadNif<TexDesc>();
		}
		hasGlossTexture = r.ReadBoolNi();
		if (hasGlossTexture)
		{
			glossTexture = r.ReadNif<TexDesc>();
		}
		hasGlowTexture = r.ReadBoolNi();
		if (hasGlowTexture)
		{
			glowTexture = r.ReadNif<TexDesc>();
		}
		hasBumpMapTexture = r.ReadBoolNi();
		if (hasBumpMapTexture)
		{
			bumpMapTexture = r.ReadNif<TexDesc>();
			bumpMapLumaScale = r.ReadSingle();
			bumpMapLumaOffset = r.ReadSingle();
			bumpMapMatrix = r.ReadVector4();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7)
		{
			hasNormalTexture = r.ReadBoolNi();
			if (hasNormalTexture)
			{
				normalTexture = r.ReadNif<TexDesc>();
			}
			hasUnknown2Texture = r.ReadBoolNi();
			if (hasUnknown2Texture)
			{
				unknown2Texture = r.ReadNif<TexDesc>();
			}
		}
		if (hasUnknown2Texture)
		{
			unknown2Float = r.ReadSingle();
		}
		hasDecal0Texture = r.ReadBoolNi();
		if (hasDecal0Texture)
		{
			decal0Texture = r.ReadNif<TexDesc>();
		}
		if (r.Version <= NiFileVersion.V20_1_0_3 && textureCount >= 8)
		{
			hasDecal1Texture = r.ReadBoolNi();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && textureCount >= 10)
		{
			hasDecal1Texture = r.ReadBoolNi();
		}
		if (hasDecal1Texture)
		{
			decal1Texture = r.ReadNif<TexDesc>();
		}
		if (r.Version <= NiFileVersion.V20_1_0_3 && textureCount >= 9)
		{
			hasDecal2Texture = r.ReadBoolNi();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && textureCount >= 11)
		{
			hasDecal2Texture = r.ReadBoolNi();
		}
		if (hasDecal2Texture)
		{
			decal2Texture = r.ReadNif<TexDesc>();
		}
		if (r.Version <= NiFileVersion.V20_1_0_3 && textureCount >= 10)
		{
			hasDecal3Texture = r.ReadBoolNi();
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && textureCount >= 12)
		{
			hasDecal3Texture = r.ReadBoolNi();
		}
		if (hasDecal3Texture)
		{
			decal3Texture = r.ReadNif<TexDesc>();
		}
		if (r.Version >= NiFileVersion.V10_0_1_0)
		{
			numShaderTextures = r.ReadUInt32();
			shaderTextures = r.ReadNifArray<ShaderTexDesc>(numShaderTextures);
		}
	}
}
