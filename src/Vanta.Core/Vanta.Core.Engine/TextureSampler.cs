using SharpDX.Direct3D11;

namespace Vanta.Core.Engine;

public struct TextureSampler
{
	public uint Value;

	public static TextureSampler PointWrap = Create(TextureSamplerFilter.Point, TextureAddressMode.Wrap);

	public static TextureSampler PointClamp = Create(TextureSamplerFilter.Point, TextureAddressMode.Clamp);

	public static TextureSampler PointMirror = Create(TextureSamplerFilter.Point, TextureAddressMode.Mirror);

	public static TextureSampler LinearWrap = Create(TextureSamplerFilter.Linear, TextureAddressMode.Wrap);

	public static TextureSampler LinearClamp = Create(TextureSamplerFilter.Linear, TextureAddressMode.Clamp);

	public static TextureSampler LinearMirror = Create(TextureSamplerFilter.Linear, TextureAddressMode.Mirror);

	public static TextureSampler AnisotropicWrap = Create(TextureSamplerFilter.Anisotropic, TextureAddressMode.Wrap);

	public static TextureSampler AnisotropicClamp = Create(TextureSamplerFilter.Anisotropic, TextureAddressMode.Clamp);

	public static TextureSampler AnisotropicMirror = Create(TextureSamplerFilter.Anisotropic, TextureAddressMode.Mirror);

	public TextureSamplerFilter Filter
	{
		get
		{
			return (TextureSamplerFilter)(Value & 0xF);
		}
		set
		{
			Value = (Value & 0xFFF0) + (uint)(value & (TextureSamplerFilter)0xF);
		}
	}

	public TextureAddressMode ModeU
	{
		get
		{
			return (TextureAddressMode)((Value >> 4) & 0xF);
		}
		set
		{
			Value = (Value & 0xFF0F) + (uint)((int)(value & (TextureAddressMode)0xF) << 4);
		}
	}

	public TextureAddressMode ModeV
	{
		get
		{
			return (TextureAddressMode)((Value >> 8) & 0xF);
		}
		set
		{
			Value = (Value & 0xF0FF) + (uint)((int)(value & (TextureAddressMode)0xF) << 8);
		}
	}

	public TextureAddressMode ModeW
	{
		get
		{
			return (TextureAddressMode)((Value >> 12) & 0xF);
		}
		set
		{
			Value = (Value & 0xFFF) + (uint)((int)(value & (TextureAddressMode)0xF) << 12);
		}
	}

	public static TextureSampler Create(TextureSamplerFilter filter, TextureAddressMode modeU, TextureAddressMode modeV, TextureAddressMode modeW)
	{
		return new TextureSampler
		{
			Filter = filter,
			ModeU = modeU,
			ModeV = modeV,
			ModeW = modeW
		};
	}

	public static TextureSampler Create(TextureSamplerFilter filter, TextureAddressMode mode)
	{
		return new TextureSampler
		{
			Filter = filter,
			ModeU = mode,
			ModeV = mode,
			ModeW = mode
		};
	}

	public static TextureSampler GetPreset(TextureSamplerPreset preset, bool mips = true)
	{
		switch (preset)
		{
		default:
			return PointWrap;
		case TextureSamplerPreset.PointClamp:
			return PointClamp;
		case TextureSamplerPreset.PointMirror:
			return PointMirror;
		case TextureSamplerPreset.LinearWrap:
			return LinearWrap;
		case TextureSamplerPreset.LinearClamp:
			return LinearClamp;
		case TextureSamplerPreset.LinearMirror:
			return LinearMirror;
		case TextureSamplerPreset.AnisotropicWrap:
			if (!mips)
			{
				return LinearWrap;
			}
			return AnisotropicWrap;
		case TextureSamplerPreset.AnisotropicClamp:
			if (!mips)
			{
				return LinearClamp;
			}
			return AnisotropicClamp;
		case TextureSamplerPreset.AnisotropicMirror:
			if (!mips)
			{
				return LinearMirror;
			}
			return AnisotropicMirror;
		}
	}

	public override string ToString()
	{
		return Filter.ToString() + ", " + ModeU.ToString() + ", " + ModeV.ToString() + ", " + ModeW;
	}
}
