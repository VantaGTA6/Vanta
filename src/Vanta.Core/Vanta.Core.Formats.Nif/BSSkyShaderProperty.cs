using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSSkyShaderProperty : NiProperty
{
	public enum SkyObjectType : uint
	{
		BSSM_SKY_TEXTURE = 0u,
		BSSM_SKY_SUNGLARE = 1u,
		BSSM_SKY = 2u,
		BSSM_SKY_CLOUDS = 3u,
		BSSM_SKY_STARS = 5u,
		BSSM_SKY_MOON_STARS_MASK = 7u
	}

	public SkyrimShaderPropertyFlags1 shaderFlags1;

	public SkyrimShaderPropertyFlags2 shaderFlags2;

	public Vector2 uvOffset;

	public Vector2 uvScale;

	public string sourceTexture;

	public SkyObjectType skyObjectType;

	public override void Read(NifReader r)
	{
		base.Read(r);
		shaderFlags1 = (SkyrimShaderPropertyFlags1)r.ReadUInt32();
		shaderFlags2 = (SkyrimShaderPropertyFlags2)r.ReadUInt32();
		uvOffset = r.ReadVector2();
		uvScale = r.ReadVector2();
		sourceTexture = r.ReadString4bLen();
		skyObjectType = (SkyObjectType)r.ReadUInt32();
	}
}
