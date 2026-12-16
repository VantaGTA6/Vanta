using System;
using SharpDX.DXGI;

namespace Vanta.Core.Engine;

public static class TextureFormats
{
	public static Format GetDXGIFormat(TextureFormat fmt)
	{
		return (Format)fmt;
	}

	public static void ComputePitch(Format fmt, int width, int height, out int rowPitch, out int slicePitch, uint flags)
	{
		switch (fmt)
		{
		case Format.BC1_Typeless:
		case Format.BC1_UNorm:
		case Format.BC1_UNorm_SRgb:
		case Format.BC4_Typeless:
		case Format.BC4_UNorm:
		case Format.BC4_SNorm:
		{
			int num2 = Math.Max(1, (width + 3) / 4);
			int num3 = Math.Max(1, (height + 3) / 4);
			rowPitch = num2 * 8;
			slicePitch = checked(rowPitch * num3);
			break;
		}
		case Format.BC2_Typeless:
		case Format.BC2_UNorm:
		case Format.BC2_UNorm_SRgb:
		case Format.BC3_Typeless:
		case Format.BC3_UNorm:
		case Format.BC3_UNorm_SRgb:
		case Format.BC5_Typeless:
		case Format.BC5_UNorm:
		case Format.BC5_SNorm:
		case Format.BC6H_Typeless:
		case Format.BC6H_Uf16:
		case Format.BC6H_Sf16:
		case Format.BC7_Typeless:
		case Format.BC7_UNorm:
		case Format.BC7_UNorm_SRgb:
		{
			int num2 = Math.Max(1, (width + 3) / 4);
			int num3 = Math.Max(1, (height + 3) / 4);
			rowPitch = num2 * 16;
			slicePitch = checked(rowPitch * num3);
			break;
		}
		case Format.R8G8_B8G8_UNorm:
		case Format.G8R8_G8B8_UNorm:
		case Format.YUY2:
			rowPitch = (width + 1 >> 1) * 4;
			slicePitch = checked(rowPitch * height);
			break;
		case Format.Y210:
		case Format.Y216:
			rowPitch = (width + 1 >> 1) * 8;
			slicePitch = checked(rowPitch * height);
			break;
		case Format.NV12:
		case Format.Opaque420:
			rowPitch = (width + 1 >> 1) * 2;
			slicePitch = checked(rowPitch * (height + (height + 1 >> 1)));
			break;
		case Format.P010:
		case Format.P016:
			rowPitch = (width + 1 >> 1) * 4;
			slicePitch = checked(rowPitch * (height + (height + 1 >> 1)));
			break;
		case Format.NV11:
			rowPitch = (width + 3 >> 2) * 4;
			slicePitch = checked(rowPitch * height * 2);
			break;
		default:
		{
			int num = fmt.SizeOfInBytes() * 8;
			rowPitch = (width * num + 7) / 8;
			slicePitch = checked(rowPitch * height);
			break;
		}
		}
	}
}
