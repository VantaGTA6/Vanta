using System;
using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSWaterShaderProperty : NiProperty
{
	[Flags]
	public enum SkyrimWaterShaderFlags : byte
	{
		SWSF1_UNKNOWN0 = 1,
		SWSF1_BYPASS_REFRACTION_MAP = 2,
		SWSF1_WATER_TOGGLE = 4,
		SWSF1_UNKNOWN3 = 8,
		SWSF1_UNKNOWN4 = 0x10,
		SWSF1_UNKNOWN5 = 0x20,
		SWSF1_HIGHLIGHT_LAYER_TOGGLE = 0x40,
		SWSF1_ENABLED = 0x80
	}

	public SkyrimShaderPropertyFlags1 shaderFlags1;

	public SkyrimShaderPropertyFlags2 shaderFlags2;

	public Vector2 uvOffset;

	public Vector2 uvScale;

	public SkyrimWaterShaderFlags waterShaderFlags;

	public byte waterDirection;

	public ushort unknownShort3;

	public override void Read(NifReader r)
	{
		base.Read(r);
		shaderFlags1 = (SkyrimShaderPropertyFlags1)r.ReadUInt32();
		shaderFlags2 = (SkyrimShaderPropertyFlags2)r.ReadUInt32();
		uvOffset = r.ReadVector2();
		uvScale = r.ReadVector2();
		waterShaderFlags = (SkyrimWaterShaderFlags)r.ReadByte();
		waterDirection = r.ReadByte();
		unknownShort3 = r.ReadUInt16();
	}
}
