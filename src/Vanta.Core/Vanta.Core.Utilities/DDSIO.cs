using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public static class DDSIO
{
	public struct TexMetadata
	{
		public int width;

		public int height;

		public int depth;

		public int arraySize;

		public int mipLevels;

		public uint miscFlags;

		public uint miscFlags2;

		public DXGI_FORMAT format;

		public TEX_DIMENSION dimension;

		public int ComputeIndex(int mip, int item, int slice)
		{
			if (mip >= mipLevels)
			{
				return -1;
			}
			switch (dimension)
			{
			case TEX_DIMENSION.TEX_DIMENSION_TEXTURE1D:
			case TEX_DIMENSION.TEX_DIMENSION_TEXTURE2D:
				if (slice > 0)
				{
					return -1;
				}
				if (item >= arraySize)
				{
					return -1;
				}
				return item * mipLevels + mip;
			case TEX_DIMENSION.TEX_DIMENSION_TEXTURE3D:
			{
				if (item > 0)
				{
					return -1;
				}
				int num = 0;
				int num2 = depth;
				for (int i = 0; i < mip; i++)
				{
					num += num2;
					if (num2 > 1)
					{
						num2 >>= 1;
					}
				}
				if (slice >= num2)
				{
					return -1;
				}
				return num + slice;
			}
			default:
				return -1;
			}
		}

		public bool IsCubemap()
		{
			return (miscFlags & 4) != 0;
		}

		public bool IsPMAlpha()
		{
			return (miscFlags2 & 7) == 2;
		}

		public bool IsVolumemap()
		{
			return dimension == TEX_DIMENSION.TEX_DIMENSION_TEXTURE3D;
		}
	}

	public struct Image
	{
		public int width;

		public int height;

		public DXGI_FORMAT format;

		public int rowPitch;

		public int slicePitch;

		public int pixels;
	}

	public static class DXTex
	{
		public static uint DDS_HEADER_FLAGS_TEXTURE = 4103u;

		public static uint DDS_HEADER_FLAGS_MIPMAP = 131072u;

		public static uint DDS_HEADER_FLAGS_VOLUME = 8388608u;

		public static uint DDS_HEADER_FLAGS_PITCH = 8u;

		public static uint DDS_HEADER_FLAGS_LINEARSIZE = 524288u;

		public static uint DDS_HEIGHT = 2u;

		public static uint DDS_WIDTH = 4u;

		public static uint DDS_SURFACE_FLAGS_TEXTURE = 4096u;

		public static uint DDS_SURFACE_FLAGS_MIPMAP = 4194312u;

		public static uint DDS_SURFACE_FLAGS_CUBEMAP = 8u;

		public static uint DDS_CUBEMAP_POSITIVEX = 1536u;

		public static uint DDS_CUBEMAP_NEGATIVEX = 2560u;

		public static uint DDS_CUBEMAP_POSITIVEY = 4608u;

		public static uint DDS_CUBEMAP_NEGATIVEY = 8704u;

		public static uint DDS_CUBEMAP_POSITIVEZ = 16896u;

		public static uint DDS_CUBEMAP_NEGATIVEZ = 33280u;

		public static uint DDS_CUBEMAP_ALLFACES = DDS_CUBEMAP_POSITIVEX | DDS_CUBEMAP_NEGATIVEX | DDS_CUBEMAP_POSITIVEY | DDS_CUBEMAP_NEGATIVEY | DDS_CUBEMAP_POSITIVEZ | DDS_CUBEMAP_NEGATIVEZ;

		public static uint DDS_CUBEMAP = 512u;

		public static uint DDS_FLAGS_VOLUME = 2097152u;

		public static uint DDS_MAGIC = 542327876u;

		public static void ComputePitch(DXGI_FORMAT fmt, int width, int height, out int rowPitch, out int slicePitch, uint flags)
		{
			switch (fmt)
			{
			case DXGI_FORMAT.DXGI_FORMAT_BC1_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM_SRGB:
			case DXGI_FORMAT.DXGI_FORMAT_BC4_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC4_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC4_SNORM:
			{
				assert(IsCompressed(fmt));
				int num3 = Math.Max(1, (width + 3) / 4);
				int num4 = Math.Max(1, (height + 3) / 4);
				rowPitch = num3 * 8;
				slicePitch = rowPitch * num4;
				return;
			}
			case DXGI_FORMAT.DXGI_FORMAT_BC2_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM_SRGB:
			case DXGI_FORMAT.DXGI_FORMAT_BC3_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM_SRGB:
			case DXGI_FORMAT.DXGI_FORMAT_BC5_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC5_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC5_SNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC6H_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC6H_UF16:
			case DXGI_FORMAT.DXGI_FORMAT_BC6H_SF16:
			case DXGI_FORMAT.DXGI_FORMAT_BC7_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM_SRGB:
			{
				assert(IsCompressed(fmt));
				int num = Math.Max(1, (width + 3) / 4);
				int num2 = Math.Max(1, (height + 3) / 4);
				rowPitch = num * 16;
				slicePitch = rowPitch * num2;
				return;
			}
			case DXGI_FORMAT.DXGI_FORMAT_R8G8_B8G8_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_G8R8_G8B8_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_YUY2:
				assert(IsPacked(fmt));
				rowPitch = (width + 1 >> 1) * 4;
				slicePitch = rowPitch * height;
				return;
			case DXGI_FORMAT.DXGI_FORMAT_Y210:
			case DXGI_FORMAT.DXGI_FORMAT_Y216:
				assert(IsPacked(fmt));
				rowPitch = (width + 1 >> 1) * 8;
				slicePitch = rowPitch * height;
				return;
			case DXGI_FORMAT.DXGI_FORMAT_NV12:
			case DXGI_FORMAT.DXGI_FORMAT_420_OPAQUE:
				assert(IsPlanar(fmt));
				rowPitch = (width + 1 >> 1) * 2;
				slicePitch = rowPitch * (height + (height + 1 >> 1));
				return;
			case DXGI_FORMAT.DXGI_FORMAT_P010:
			case DXGI_FORMAT.DXGI_FORMAT_P016:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_D16_UNORM_S8_UINT:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_R16_UNORM_X8_TYPELESS:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_X16_TYPELESS_G8_UINT:
				assert(IsPlanar(fmt));
				rowPitch = (width + 1 >> 1) * 4;
				slicePitch = rowPitch * (height + (height + 1 >> 1));
				return;
			case DXGI_FORMAT.DXGI_FORMAT_NV11:
				assert(IsPlanar(fmt));
				rowPitch = (width + 3 >> 2) * 4;
				slicePitch = rowPitch * height * 2;
				return;
			case DXGI_FORMAT.WIN10_DXGI_FORMAT_P208:
				assert(IsPlanar(fmt));
				rowPitch = (width + 1 >> 1) * 2;
				slicePitch = rowPitch * height * 2;
				return;
			case DXGI_FORMAT.WIN10_DXGI_FORMAT_V208:
				assert(IsPlanar(fmt));
				rowPitch = width;
				slicePitch = rowPitch * (height + (height + 1 >> 1) * 2);
				return;
			case DXGI_FORMAT.WIN10_DXGI_FORMAT_V408:
				assert(IsPlanar(fmt));
				rowPitch = width;
				slicePitch = rowPitch * (height + (height >> 1) * 4);
				return;
			}
			assert(IsValid(fmt));
			assert(!IsCompressed(fmt) && !IsPacked(fmt) && !IsPlanar(fmt));
			int num5;
			if ((flags & 0x10000) != 0)
			{
				num5 = 24;
			}
			else if ((flags & 0x20000) != 0)
			{
				num5 = 16;
			}
			else
			{
				num5 = (((flags & 0x40000) == 0) ? BitsPerPixel(fmt) : 8);
			}
			if ((flags & 0x20F) != 0)
			{
				if ((flags & 0x200) != 0)
				{
					rowPitch = (width * num5 + 32767) / 32768 * 4096;
					slicePitch = rowPitch * height;
				}
				else if ((flags & 8) != 0)
				{
					rowPitch = (width * num5 + 511) / 512 * 64;
					slicePitch = rowPitch * height;
				}
				else if ((flags & 4) != 0)
				{
					rowPitch = (width * num5 + 255) / 256 * 32;
					slicePitch = rowPitch * height;
				}
				else if ((flags & 2) != 0)
				{
					rowPitch = (width * num5 + 127) / 128 * 16;
					slicePitch = rowPitch * height;
				}
				else
				{
					rowPitch = (width * num5 + 31) / 32 * 4;
					slicePitch = rowPitch * height;
				}
			}
			else
			{
				rowPitch = (width * num5 + 7) / 8;
				slicePitch = rowPitch * height;
			}
		}

		public static bool IsCompressed(DXGI_FORMAT fmt)
		{
			if (fmt - 70 <= DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_SINT || fmt - 94 <= DXGI_FORMAT.DXGI_FORMAT_R32G32B32_TYPELESS)
			{
				return true;
			}
			return false;
		}

		public static bool IsPlanar(DXGI_FORMAT fmt)
		{
			switch (fmt)
			{
			case DXGI_FORMAT.DXGI_FORMAT_NV12:
			case DXGI_FORMAT.DXGI_FORMAT_P010:
			case DXGI_FORMAT.DXGI_FORMAT_P016:
			case DXGI_FORMAT.DXGI_FORMAT_420_OPAQUE:
			case DXGI_FORMAT.DXGI_FORMAT_NV11:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_D16_UNORM_S8_UINT:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_R16_UNORM_X8_TYPELESS:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_X16_TYPELESS_G8_UINT:
			case DXGI_FORMAT.WIN10_DXGI_FORMAT_P208:
			case DXGI_FORMAT.WIN10_DXGI_FORMAT_V208:
			case DXGI_FORMAT.WIN10_DXGI_FORMAT_V408:
				return true;
			default:
				return false;
			}
		}

		public static bool IsPacked(DXGI_FORMAT fmt)
		{
			if (fmt - 68 <= DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_TYPELESS || fmt - 107 <= DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_FLOAT)
			{
				return true;
			}
			return false;
		}

		public static void assert(bool b)
		{
			if (!b)
			{
				throw new Exception();
			}
		}

		public static bool IsValid(DXGI_FORMAT fmt)
		{
			if ((int)fmt >= 1)
			{
				return (int)fmt <= 190;
			}
			return false;
		}

		public static bool IsPalettized(DXGI_FORMAT fmt)
		{
			if (fmt - 111 <= DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_UINT)
			{
				return true;
			}
			return false;
		}

		public static int BitsPerPixel(DXGI_FORMAT fmt)
		{
			switch (fmt)
			{
			case DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_FLOAT:
			case DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_SINT:
				return 128;
			case DXGI_FORMAT.DXGI_FORMAT_R32G32B32_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_R32G32B32_FLOAT:
			case DXGI_FORMAT.DXGI_FORMAT_R32G32B32_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R32G32B32_SINT:
				return 96;
			case DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_FLOAT:
			case DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_SNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_SINT:
			case DXGI_FORMAT.DXGI_FORMAT_R32G32_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_R32G32_FLOAT:
			case DXGI_FORMAT.DXGI_FORMAT_R32G32_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R32G32_SINT:
			case DXGI_FORMAT.DXGI_FORMAT_R32G8X24_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_D32_FLOAT_S8X24_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R32_FLOAT_X8X24_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_X32_TYPELESS_G8X24_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_Y416:
			case DXGI_FORMAT.DXGI_FORMAT_Y210:
			case DXGI_FORMAT.DXGI_FORMAT_Y216:
				return 64;
			case DXGI_FORMAT.DXGI_FORMAT_R10G10B10A2_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_R10G10B10A2_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R10G10B10A2_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R11G11B10_FLOAT:
			case DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM_SRGB:
			case DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_SNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_SINT:
			case DXGI_FORMAT.DXGI_FORMAT_R16G16_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_R16G16_FLOAT:
			case DXGI_FORMAT.DXGI_FORMAT_R16G16_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R16G16_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R16G16_SNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R16G16_SINT:
			case DXGI_FORMAT.DXGI_FORMAT_R32_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_D32_FLOAT:
			case DXGI_FORMAT.DXGI_FORMAT_R32_FLOAT:
			case DXGI_FORMAT.DXGI_FORMAT_R32_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R32_SINT:
			case DXGI_FORMAT.DXGI_FORMAT_R24G8_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_D24_UNORM_S8_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R24_UNORM_X8_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_X24_TYPELESS_G8_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R9G9B9E5_SHAREDEXP:
			case DXGI_FORMAT.DXGI_FORMAT_R8G8_B8G8_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_G8R8_G8B8_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_B8G8R8X8_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R10G10B10_XR_BIAS_A2_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM_SRGB:
			case DXGI_FORMAT.DXGI_FORMAT_B8G8R8X8_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_B8G8R8X8_UNORM_SRGB:
			case DXGI_FORMAT.DXGI_FORMAT_AYUV:
			case DXGI_FORMAT.DXGI_FORMAT_Y410:
			case DXGI_FORMAT.DXGI_FORMAT_YUY2:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_R10G10B10_7E3_A2_FLOAT:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_R10G10B10_6E4_A2_FLOAT:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_R10G10B10_SNORM_A2_UNORM:
				return 32;
			case DXGI_FORMAT.DXGI_FORMAT_P010:
			case DXGI_FORMAT.DXGI_FORMAT_P016:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_D16_UNORM_S8_UINT:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_R16_UNORM_X8_TYPELESS:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_X16_TYPELESS_G8_UINT:
			case DXGI_FORMAT.WIN10_DXGI_FORMAT_V408:
				return 24;
			case DXGI_FORMAT.DXGI_FORMAT_R8G8_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_R8G8_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R8G8_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R8G8_SNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R8G8_SINT:
			case DXGI_FORMAT.DXGI_FORMAT_R16_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_R16_FLOAT:
			case DXGI_FORMAT.DXGI_FORMAT_D16_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R16_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R16_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R16_SNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R16_SINT:
			case DXGI_FORMAT.DXGI_FORMAT_B5G6R5_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_B5G5R5A1_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_A8P8:
			case DXGI_FORMAT.DXGI_FORMAT_B4G4R4A4_UNORM:
			case DXGI_FORMAT.WIN10_DXGI_FORMAT_P208:
			case DXGI_FORMAT.WIN10_DXGI_FORMAT_V208:
				return 16;
			case DXGI_FORMAT.DXGI_FORMAT_NV12:
			case DXGI_FORMAT.DXGI_FORMAT_420_OPAQUE:
			case DXGI_FORMAT.DXGI_FORMAT_NV11:
				return 12;
			case DXGI_FORMAT.DXGI_FORMAT_R8_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_R8_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R8_UINT:
			case DXGI_FORMAT.DXGI_FORMAT_R8_SNORM:
			case DXGI_FORMAT.DXGI_FORMAT_R8_SINT:
			case DXGI_FORMAT.DXGI_FORMAT_A8_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_AI44:
			case DXGI_FORMAT.DXGI_FORMAT_IA44:
			case DXGI_FORMAT.DXGI_FORMAT_P8:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_R4G4_UNORM:
				return 8;
			case DXGI_FORMAT.DXGI_FORMAT_R1_UNORM:
				return 1;
			case DXGI_FORMAT.DXGI_FORMAT_BC1_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM_SRGB:
			case DXGI_FORMAT.DXGI_FORMAT_BC4_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC4_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC4_SNORM:
				return 4;
			case DXGI_FORMAT.DXGI_FORMAT_BC2_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM_SRGB:
			case DXGI_FORMAT.DXGI_FORMAT_BC3_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM_SRGB:
			case DXGI_FORMAT.DXGI_FORMAT_BC5_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC5_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC5_SNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC6H_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC6H_UF16:
			case DXGI_FORMAT.DXGI_FORMAT_BC6H_SF16:
			case DXGI_FORMAT.DXGI_FORMAT_BC7_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM_SRGB:
				return 8;
			default:
				return 0;
			}
		}

		public static int ComputeScanlines(DXGI_FORMAT fmt, int height)
		{
			switch (fmt)
			{
			case DXGI_FORMAT.DXGI_FORMAT_BC1_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM_SRGB:
			case DXGI_FORMAT.DXGI_FORMAT_BC2_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM_SRGB:
			case DXGI_FORMAT.DXGI_FORMAT_BC3_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM_SRGB:
			case DXGI_FORMAT.DXGI_FORMAT_BC4_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC4_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC4_SNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC5_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC5_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC5_SNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC6H_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC6H_UF16:
			case DXGI_FORMAT.DXGI_FORMAT_BC6H_SF16:
			case DXGI_FORMAT.DXGI_FORMAT_BC7_TYPELESS:
			case DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM:
			case DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM_SRGB:
				assert(IsCompressed(fmt));
				return Math.Max(1, (height + 3) / 4);
			case DXGI_FORMAT.DXGI_FORMAT_NV11:
			case DXGI_FORMAT.WIN10_DXGI_FORMAT_P208:
				assert(IsPlanar(fmt));
				return height * 2;
			case DXGI_FORMAT.WIN10_DXGI_FORMAT_V208:
				assert(IsPlanar(fmt));
				return height + (height + 1 >> 1) * 2;
			case DXGI_FORMAT.WIN10_DXGI_FORMAT_V408:
				assert(IsPlanar(fmt));
				return height + (height >> 1) * 4;
			case DXGI_FORMAT.DXGI_FORMAT_NV12:
			case DXGI_FORMAT.DXGI_FORMAT_P010:
			case DXGI_FORMAT.DXGI_FORMAT_P016:
			case DXGI_FORMAT.DXGI_FORMAT_420_OPAQUE:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_D16_UNORM_S8_UINT:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_R16_UNORM_X8_TYPELESS:
			case DXGI_FORMAT.XBOX_DXGI_FORMAT_X16_TYPELESS_G8_UINT:
				assert(IsPlanar(fmt));
				return height + (height + 1 >> 1);
			default:
				assert(IsValid(fmt));
				assert(!IsCompressed(fmt) && !IsPlanar(fmt));
				return height;
			}
		}

		public static bool _EncodeDDSHeader(TexMetadata metadata, uint flags, BinaryWriter bw, out int required)
		{
			required = 0;
			if (!IsValid(metadata.format))
			{
				return false;
			}
			if (IsPalettized(metadata.format))
			{
				return false;
			}
			if (metadata.arraySize > 1 && (metadata.arraySize != 6 || metadata.dimension != TEX_DIMENSION.TEX_DIMENSION_TEXTURE2D || !metadata.IsCubemap()))
			{
				flags |= 0x10000;
			}
			if ((flags & 0x20000) != 0)
			{
				flags |= 0x10000;
			}
			DDS_PIXELFORMAT ddspf = new DDS_PIXELFORMAT(0u);
			if ((flags & 0x10000) == 0)
			{
				switch (metadata.format)
				{
				case DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_A8B8G8R8;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_R16G16_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_G16R16;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_R8G8_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_A8L8;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_R16_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_L16;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_R8_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_L8;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_A8_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_A8;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_R8G8_B8G8_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_R8G8_B8G8;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_G8R8_G8B8_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_G8R8_G8B8;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_DXT1;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM:
					ddspf = (metadata.IsPMAlpha() ? DDS_PIXELFORMAT.DDSPF_DXT2 : DDS_PIXELFORMAT.DDSPF_DXT3);
					break;
				case DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM:
					ddspf = (metadata.IsPMAlpha() ? DDS_PIXELFORMAT.DDSPF_DXT4 : DDS_PIXELFORMAT.DDSPF_DXT5);
					break;
				case DXGI_FORMAT.DXGI_FORMAT_BC4_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_BC4_UNORM;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_BC4_SNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_BC4_SNORM;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_BC5_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_BC5_UNORM;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_BC5_SNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_BC5_SNORM;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_B5G6R5_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_R5G6B5;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_B5G5R5A1_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_A1R5G5B5;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_A8R8G8B8;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_B8G8R8X8_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_X8R8G8B8;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_B4G4R4A4_UNORM:
					ddspf = DDS_PIXELFORMAT.DDSPF_A4R4G4B4;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_YUY2:
					ddspf = DDS_PIXELFORMAT.DDSPF_YUY2;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_FLOAT:
					ddspf.dwSize = 32u;
					ddspf.dwFlags = DDS_PIXELFORMAT.DDS_FOURCC;
					ddspf.dwFourCC = 116u;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_FLOAT:
					ddspf.dwSize = 32u;
					ddspf.dwFlags = DDS_PIXELFORMAT.DDS_FOURCC;
					ddspf.dwFourCC = 113u;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_UNORM:
					ddspf.dwSize = 32u;
					ddspf.dwFlags = DDS_PIXELFORMAT.DDS_FOURCC;
					ddspf.dwFourCC = 36u;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_SNORM:
					ddspf.dwSize = 32u;
					ddspf.dwFlags = DDS_PIXELFORMAT.DDS_FOURCC;
					ddspf.dwFourCC = 110u;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_R32G32_FLOAT:
					ddspf.dwSize = 32u;
					ddspf.dwFlags = DDS_PIXELFORMAT.DDS_FOURCC;
					ddspf.dwFourCC = 115u;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_R16G16_FLOAT:
					ddspf.dwSize = 32u;
					ddspf.dwFlags = DDS_PIXELFORMAT.DDS_FOURCC;
					ddspf.dwFourCC = 112u;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_R32_FLOAT:
					ddspf.dwSize = 32u;
					ddspf.dwFlags = DDS_PIXELFORMAT.DDS_FOURCC;
					ddspf.dwFourCC = 114u;
					break;
				case DXGI_FORMAT.DXGI_FORMAT_R16_FLOAT:
					ddspf.dwSize = 32u;
					ddspf.dwFlags = DDS_PIXELFORMAT.DDS_FOURCC;
					ddspf.dwFourCC = 111u;
					break;
				}
			}
			int num = 124;
			int num2 = 20;
			required = 4 + num;
			if (ddspf.dwSize == 0)
			{
				required += num2;
			}
			DDS_HEADER dDS_HEADER = new DDS_HEADER
			{
				dwSize = (uint)num,
				dwFlags = DDS_HEADER_FLAGS_TEXTURE,
				dwCaps = DDS_SURFACE_FLAGS_TEXTURE
			};
			if (metadata.mipLevels > 0)
			{
				dDS_HEADER.dwFlags |= DDS_HEADER_FLAGS_MIPMAP;
				dDS_HEADER.dwMipMapCount = (uint)metadata.mipLevels;
				if (dDS_HEADER.dwMipMapCount > 1)
				{
					dDS_HEADER.dwCaps |= DDS_SURFACE_FLAGS_MIPMAP;
				}
			}
			switch (metadata.dimension)
			{
			case TEX_DIMENSION.TEX_DIMENSION_TEXTURE1D:
				dDS_HEADER.dwWidth = (uint)metadata.width;
				dDS_HEADER.dwHeight = (dDS_HEADER.dwDepth = 1u);
				break;
			case TEX_DIMENSION.TEX_DIMENSION_TEXTURE2D:
				dDS_HEADER.dwHeight = (uint)metadata.height;
				dDS_HEADER.dwWidth = (uint)metadata.width;
				dDS_HEADER.dwDepth = 1u;
				if (metadata.IsCubemap())
				{
					dDS_HEADER.dwCaps |= DDS_SURFACE_FLAGS_CUBEMAP;
					dDS_HEADER.dwCaps2 |= DDS_CUBEMAP_ALLFACES;
				}
				break;
			case TEX_DIMENSION.TEX_DIMENSION_TEXTURE3D:
				dDS_HEADER.dwFlags |= DDS_HEADER_FLAGS_VOLUME;
				dDS_HEADER.dwCaps2 |= DDS_FLAGS_VOLUME;
				dDS_HEADER.dwHeight = (uint)metadata.height;
				dDS_HEADER.dwWidth = (uint)metadata.width;
				dDS_HEADER.dwDepth = (uint)metadata.depth;
				break;
			default:
				return false;
			}
			ComputePitch(metadata.format, metadata.width, metadata.height, out var rowPitch, out var slicePitch, 0u);
			if (IsCompressed(metadata.format))
			{
				dDS_HEADER.dwFlags |= DDS_HEADER_FLAGS_LINEARSIZE;
				dDS_HEADER.dwPitchOrLinearSize = (uint)slicePitch;
			}
			else
			{
				dDS_HEADER.dwFlags |= DDS_HEADER_FLAGS_PITCH;
				dDS_HEADER.dwPitchOrLinearSize = (uint)rowPitch;
			}
			DDS_HEADER_DXT10 dDS_HEADER_DXT = default;
			if (ddspf.dwSize == 0)
			{
				dDS_HEADER.ddspf = DDS_PIXELFORMAT.DDSPF_DX10;
				dDS_HEADER_DXT.dxgiFormat = metadata.format;
				dDS_HEADER_DXT.resourceDimension = (uint)metadata.dimension;
				dDS_HEADER_DXT.miscFlag = metadata.miscFlags & 0xFFFFFFFBu;
				if ((metadata.miscFlags & 4) != 0)
				{
					dDS_HEADER_DXT.miscFlag |= 4u;
					assert(metadata.arraySize % 6 == 0);
					dDS_HEADER_DXT.arraySize = (uint)(metadata.arraySize / 6);
				}
				else
				{
					dDS_HEADER_DXT.arraySize = (uint)metadata.arraySize;
				}
				if ((flags & 0x20000) != 0)
				{
					dDS_HEADER_DXT.miscFlags2 = metadata.miscFlags2;
				}
			}
			else
			{
				dDS_HEADER.ddspf = ddspf;
			}
			bw.Write(DDS_MAGIC);
			bw.Write(dDS_HEADER.dwSize);
			bw.Write(dDS_HEADER.dwFlags);
			bw.Write(dDS_HEADER.dwHeight);
			bw.Write(dDS_HEADER.dwWidth);
			bw.Write(dDS_HEADER.dwPitchOrLinearSize);
			bw.Write(dDS_HEADER.dwDepth);
			bw.Write(dDS_HEADER.dwMipMapCount);
			for (int i = 0; i < 11; i++)
			{
				bw.Write(0);
			}
			bw.Write(dDS_HEADER.ddspf.dwSize);
			bw.Write(dDS_HEADER.ddspf.dwFlags);
			bw.Write(dDS_HEADER.ddspf.dwFourCC);
			bw.Write(dDS_HEADER.ddspf.dwRGBBitCount);
			bw.Write(dDS_HEADER.ddspf.dwRBitMask);
			bw.Write(dDS_HEADER.ddspf.dwGBitMask);
			bw.Write(dDS_HEADER.ddspf.dwBBitMask);
			bw.Write(dDS_HEADER.ddspf.dwABitMask);
			bw.Write(dDS_HEADER.dwCaps);
			bw.Write(dDS_HEADER.dwCaps2);
			bw.Write(dDS_HEADER.dwCaps3);
			bw.Write(dDS_HEADER.dwCaps4);
			bw.Write(dDS_HEADER.dwReserved2);
			if (ddspf.dwSize == 0)
			{
				bw.Write((uint)dDS_HEADER_DXT.dxgiFormat);
				bw.Write(dDS_HEADER_DXT.resourceDimension);
				bw.Write(dDS_HEADER_DXT.miscFlag);
				bw.Write(dDS_HEADER_DXT.arraySize);
				bw.Write(dDS_HEADER_DXT.miscFlags2);
			}
			return true;
		}

		public static bool _ReadDDSHeader(BinaryReader br, out DDS_HEADER header, out DDS_HEADER_DXT10 header10, out bool useheader10)
		{
			if (br.ReadUInt32() != DDS_MAGIC)
			{
				throw new Exception("Invalid DDS magic!");
			}
			int num = 124;
			int num2 = 32;
			header.dwSize = br.ReadUInt32();
			header.dwFlags = br.ReadUInt32();
			header.dwHeight = br.ReadUInt32();
			header.dwWidth = br.ReadUInt32();
			header.dwPitchOrLinearSize = br.ReadUInt32();
			header.dwDepth = br.ReadUInt32();
			header.dwMipMapCount = br.ReadUInt32();
			for (int i = 0; i < 11; i++)
			{
				br.ReadUInt32();
			}
			header.ddspf.dwSize = br.ReadUInt32();
			header.ddspf.dwFlags = br.ReadUInt32();
			header.ddspf.dwFourCC = br.ReadUInt32();
			header.ddspf.dwRGBBitCount = br.ReadUInt32();
			header.ddspf.dwRBitMask = br.ReadUInt32();
			header.ddspf.dwGBitMask = br.ReadUInt32();
			header.ddspf.dwBBitMask = br.ReadUInt32();
			header.ddspf.dwABitMask = br.ReadUInt32();
			header.dwCaps = br.ReadUInt32();
			header.dwCaps2 = br.ReadUInt32();
			header.dwCaps3 = br.ReadUInt32();
			header.dwCaps4 = br.ReadUInt32();
			header.dwReserved2 = br.ReadUInt32();
			if ((DDS_PIXELFORMAT.DDS_FOURCC & header.ddspf.dwFlags) != 0 && DDS_PIXELFORMAT.MAKEFOURCC('D', 'X', '1', '0') == header.ddspf.dwFourCC)
			{
				header10.dxgiFormat = (DXGI_FORMAT)br.ReadUInt32();
				header10.resourceDimension = br.ReadUInt32();
				header10.miscFlag = br.ReadUInt32();
				header10.arraySize = br.ReadUInt32();
				header10.miscFlags2 = br.ReadUInt32();
				useheader10 = true;
			}
			else
			{
				header10 = default;
				useheader10 = false;
			}
			if (header.dwSize != num || header.ddspf.dwSize != num2)
			{
				throw new Exception("Invalid DDS header size");
			}
			return true;
		}
	}

	public enum CP_FLAGS : uint
	{
		CP_FLAGS_NONE = 0u,
		CP_FLAGS_LEGACY_DWORD = 1u,
		CP_FLAGS_PARAGRAPH = 2u,
		CP_FLAGS_YMM = 4u,
		CP_FLAGS_ZMM = 8u,
		CP_FLAGS_PAGE4K = 0x200u,
		CP_FLAGS_24BPP = 0x10000u,
		CP_FLAGS_16BPP = 0x20000u,
		CP_FLAGS_8BPP = 0x40000u
	}

	public class ImageStruct
	{
		public int Width;

		public int Height;

		public int Depth;

		public int Format;

		public int MipMapLevels;

		public byte[] Data;

		private int GetRowPitch()
		{
			DXTex.ComputePitch((DXGI_FORMAT)Format, Width, Height, out var rowPitch, out var _, 0u);
			return rowPitch;
		}

		private int GetSlicePitch()
		{
			DXTex.ComputePitch((DXGI_FORMAT)Format, Width, Height, out var _, out var slicePitch, 0u);
			return slicePitch;
		}
	}

	public enum DXGI_FORMAT : uint
	{
		DXGI_FORMAT_UNKNOWN = 0u,
		DXGI_FORMAT_R32G32B32A32_TYPELESS = 1u,
		DXGI_FORMAT_R32G32B32A32_FLOAT = 2u,
		DXGI_FORMAT_R32G32B32A32_UINT = 3u,
		DXGI_FORMAT_R32G32B32A32_SINT = 4u,
		DXGI_FORMAT_R32G32B32_TYPELESS = 5u,
		DXGI_FORMAT_R32G32B32_FLOAT = 6u,
		DXGI_FORMAT_R32G32B32_UINT = 7u,
		DXGI_FORMAT_R32G32B32_SINT = 8u,
		DXGI_FORMAT_R16G16B16A16_TYPELESS = 9u,
		DXGI_FORMAT_R16G16B16A16_FLOAT = 10u,
		DXGI_FORMAT_R16G16B16A16_UNORM = 11u,
		DXGI_FORMAT_R16G16B16A16_UINT = 12u,
		DXGI_FORMAT_R16G16B16A16_SNORM = 13u,
		DXGI_FORMAT_R16G16B16A16_SINT = 14u,
		DXGI_FORMAT_R32G32_TYPELESS = 15u,
		DXGI_FORMAT_R32G32_FLOAT = 16u,
		DXGI_FORMAT_R32G32_UINT = 17u,
		DXGI_FORMAT_R32G32_SINT = 18u,
		DXGI_FORMAT_R32G8X24_TYPELESS = 19u,
		DXGI_FORMAT_D32_FLOAT_S8X24_UINT = 20u,
		DXGI_FORMAT_R32_FLOAT_X8X24_TYPELESS = 21u,
		DXGI_FORMAT_X32_TYPELESS_G8X24_UINT = 22u,
		DXGI_FORMAT_R10G10B10A2_TYPELESS = 23u,
		DXGI_FORMAT_R10G10B10A2_UNORM = 24u,
		DXGI_FORMAT_R10G10B10A2_UINT = 25u,
		DXGI_FORMAT_R11G11B10_FLOAT = 26u,
		DXGI_FORMAT_R8G8B8A8_TYPELESS = 27u,
		DXGI_FORMAT_R8G8B8A8_UNORM = 28u,
		DXGI_FORMAT_R8G8B8A8_UNORM_SRGB = 29u,
		DXGI_FORMAT_R8G8B8A8_UINT = 30u,
		DXGI_FORMAT_R8G8B8A8_SNORM = 31u,
		DXGI_FORMAT_R8G8B8A8_SINT = 32u,
		DXGI_FORMAT_R16G16_TYPELESS = 33u,
		DXGI_FORMAT_R16G16_FLOAT = 34u,
		DXGI_FORMAT_R16G16_UNORM = 35u,
		DXGI_FORMAT_R16G16_UINT = 36u,
		DXGI_FORMAT_R16G16_SNORM = 37u,
		DXGI_FORMAT_R16G16_SINT = 38u,
		DXGI_FORMAT_R32_TYPELESS = 39u,
		DXGI_FORMAT_D32_FLOAT = 40u,
		DXGI_FORMAT_R32_FLOAT = 41u,
		DXGI_FORMAT_R32_UINT = 42u,
		DXGI_FORMAT_R32_SINT = 43u,
		DXGI_FORMAT_R24G8_TYPELESS = 44u,
		DXGI_FORMAT_D24_UNORM_S8_UINT = 45u,
		DXGI_FORMAT_R24_UNORM_X8_TYPELESS = 46u,
		DXGI_FORMAT_X24_TYPELESS_G8_UINT = 47u,
		DXGI_FORMAT_R8G8_TYPELESS = 48u,
		DXGI_FORMAT_R8G8_UNORM = 49u,
		DXGI_FORMAT_R8G8_UINT = 50u,
		DXGI_FORMAT_R8G8_SNORM = 51u,
		DXGI_FORMAT_R8G8_SINT = 52u,
		DXGI_FORMAT_R16_TYPELESS = 53u,
		DXGI_FORMAT_R16_FLOAT = 54u,
		DXGI_FORMAT_D16_UNORM = 55u,
		DXGI_FORMAT_R16_UNORM = 56u,
		DXGI_FORMAT_R16_UINT = 57u,
		DXGI_FORMAT_R16_SNORM = 58u,
		DXGI_FORMAT_R16_SINT = 59u,
		DXGI_FORMAT_R8_TYPELESS = 60u,
		DXGI_FORMAT_R8_UNORM = 61u,
		DXGI_FORMAT_R8_UINT = 62u,
		DXGI_FORMAT_R8_SNORM = 63u,
		DXGI_FORMAT_R8_SINT = 64u,
		DXGI_FORMAT_A8_UNORM = 65u,
		DXGI_FORMAT_R1_UNORM = 66u,
		DXGI_FORMAT_R9G9B9E5_SHAREDEXP = 67u,
		DXGI_FORMAT_R8G8_B8G8_UNORM = 68u,
		DXGI_FORMAT_G8R8_G8B8_UNORM = 69u,
		DXGI_FORMAT_BC1_TYPELESS = 70u,
		DXGI_FORMAT_BC1_UNORM = 71u,
		DXGI_FORMAT_BC1_UNORM_SRGB = 72u,
		DXGI_FORMAT_BC2_TYPELESS = 73u,
		DXGI_FORMAT_BC2_UNORM = 74u,
		DXGI_FORMAT_BC2_UNORM_SRGB = 75u,
		DXGI_FORMAT_BC3_TYPELESS = 76u,
		DXGI_FORMAT_BC3_UNORM = 77u,
		DXGI_FORMAT_BC3_UNORM_SRGB = 78u,
		DXGI_FORMAT_BC4_TYPELESS = 79u,
		DXGI_FORMAT_BC4_UNORM = 80u,
		DXGI_FORMAT_BC4_SNORM = 81u,
		DXGI_FORMAT_BC5_TYPELESS = 82u,
		DXGI_FORMAT_BC5_UNORM = 83u,
		DXGI_FORMAT_BC5_SNORM = 84u,
		DXGI_FORMAT_B5G6R5_UNORM = 85u,
		DXGI_FORMAT_B5G5R5A1_UNORM = 86u,
		DXGI_FORMAT_B8G8R8A8_UNORM = 87u,
		DXGI_FORMAT_B8G8R8X8_UNORM = 88u,
		DXGI_FORMAT_R10G10B10_XR_BIAS_A2_UNORM = 89u,
		DXGI_FORMAT_B8G8R8A8_TYPELESS = 90u,
		DXGI_FORMAT_B8G8R8A8_UNORM_SRGB = 91u,
		DXGI_FORMAT_B8G8R8X8_TYPELESS = 92u,
		DXGI_FORMAT_B8G8R8X8_UNORM_SRGB = 93u,
		DXGI_FORMAT_BC6H_TYPELESS = 94u,
		DXGI_FORMAT_BC6H_UF16 = 95u,
		DXGI_FORMAT_BC6H_SF16 = 96u,
		DXGI_FORMAT_BC7_TYPELESS = 97u,
		DXGI_FORMAT_BC7_UNORM = 98u,
		DXGI_FORMAT_BC7_UNORM_SRGB = 99u,
		DXGI_FORMAT_AYUV = 100u,
		DXGI_FORMAT_Y410 = 101u,
		DXGI_FORMAT_Y416 = 102u,
		DXGI_FORMAT_NV12 = 103u,
		DXGI_FORMAT_P010 = 104u,
		DXGI_FORMAT_P016 = 105u,
		DXGI_FORMAT_420_OPAQUE = 106u,
		DXGI_FORMAT_YUY2 = 107u,
		DXGI_FORMAT_Y210 = 108u,
		DXGI_FORMAT_Y216 = 109u,
		DXGI_FORMAT_NV11 = 110u,
		DXGI_FORMAT_AI44 = 111u,
		DXGI_FORMAT_IA44 = 112u,
		DXGI_FORMAT_P8 = 113u,
		DXGI_FORMAT_A8P8 = 114u,
		DXGI_FORMAT_B4G4R4A4_UNORM = 115u,
		DXGI_FORMAT_FORCE_UINT = uint.MaxValue,
		XBOX_DXGI_FORMAT_R10G10B10_7E3_A2_FLOAT = 116u,
		XBOX_DXGI_FORMAT_R10G10B10_6E4_A2_FLOAT = 117u,
		XBOX_DXGI_FORMAT_D16_UNORM_S8_UINT = 118u,
		XBOX_DXGI_FORMAT_R16_UNORM_X8_TYPELESS = 119u,
		XBOX_DXGI_FORMAT_X16_TYPELESS_G8_UINT = 120u,
		WIN10_DXGI_FORMAT_P208 = 130u,
		WIN10_DXGI_FORMAT_V208 = 131u,
		WIN10_DXGI_FORMAT_V408 = 132u,
		XBOX_DXGI_FORMAT_R10G10B10_SNORM_A2_UNORM = 189u,
		XBOX_DXGI_FORMAT_R4G4_UNORM = 190u
	}

	public enum TEX_DIMENSION : uint
	{
		TEX_DIMENSION_TEXTURE1D = 2u,
		TEX_DIMENSION_TEXTURE2D,
		TEX_DIMENSION_TEXTURE3D
	}

	public enum TEX_MISC_FLAG : long
	{
		TEX_MISC_TEXTURECUBE = 4L,
		TEX_MISC2_ALPHA_MODE_MASK = 7L
	}

	public enum TEX_ALPHA_MODE
	{
		TEX_ALPHA_MODE_UNKNOWN,
		TEX_ALPHA_MODE_STRAIGHT,
		TEX_ALPHA_MODE_PREMULTIPLIED,
		TEX_ALPHA_MODE_OPAQUE,
		TEX_ALPHA_MODE_CUSTOM
	}

	public struct DDS_HEADER
	{
		public uint dwSize;

		public uint dwFlags;

		public uint dwHeight;

		public uint dwWidth;

		public uint dwPitchOrLinearSize;

		public uint dwDepth;

		public uint dwMipMapCount;

		public DDS_PIXELFORMAT ddspf;

		public uint dwCaps;

		public uint dwCaps2;

		public uint dwCaps3;

		public uint dwCaps4;

		public uint dwReserved2;
	}

	public struct DDS_HEADER_DXT10
	{
		public DXGI_FORMAT dxgiFormat;

		public uint resourceDimension;

		public uint miscFlag;

		public uint arraySize;

		public uint miscFlags2;
	}

	public struct DDS_PIXELFORMAT
	{
		public uint dwSize;

		public uint dwFlags;

		public uint dwFourCC;

		public uint dwRGBBitCount;

		public uint dwRBitMask;

		public uint dwGBitMask;

		public uint dwBBitMask;

		public uint dwABitMask;

		public static uint DDS_FOURCC = 4u;

		public static uint DDS_RGB = 64u;

		public static uint DDS_RGBA = 65u;

		public static uint DDS_LUMINANCE = 131072u;

		public static uint DDS_LUMINANCEA = 131073u;

		public static uint DDS_ALPHA = 2u;

		public static uint DDS_PAL8 = 32u;

		public static DDS_PIXELFORMAT DDSPF_DXT1 = new DDS_PIXELFORMAT(32u, DDS_FOURCC, MAKEFOURCC('D', 'X', 'T', '1'), 0u, 0u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_DXT2 = new DDS_PIXELFORMAT(32u, DDS_FOURCC, MAKEFOURCC('D', 'X', 'T', '2'), 0u, 0u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_DXT3 = new DDS_PIXELFORMAT(32u, DDS_FOURCC, MAKEFOURCC('D', 'X', 'T', '3'), 0u, 0u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_DXT4 = new DDS_PIXELFORMAT(32u, DDS_FOURCC, MAKEFOURCC('D', 'X', 'T', '4'), 0u, 0u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_DXT5 = new DDS_PIXELFORMAT(32u, DDS_FOURCC, MAKEFOURCC('D', 'X', 'T', '5'), 0u, 0u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_BC4_UNORM = new DDS_PIXELFORMAT(32u, DDS_FOURCC, MAKEFOURCC('B', 'C', '4', 'U'), 0u, 0u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_BC4_SNORM = new DDS_PIXELFORMAT(32u, DDS_FOURCC, MAKEFOURCC('B', 'C', '4', 'S'), 0u, 0u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_BC5_UNORM = new DDS_PIXELFORMAT(32u, DDS_FOURCC, MAKEFOURCC('B', 'C', '5', 'U'), 0u, 0u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_BC5_SNORM = new DDS_PIXELFORMAT(32u, DDS_FOURCC, MAKEFOURCC('B', 'C', '5', 'S'), 0u, 0u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_R8G8_B8G8 = new DDS_PIXELFORMAT(32u, DDS_FOURCC, MAKEFOURCC('R', 'G', 'B', 'G'), 0u, 0u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_G8R8_G8B8 = new DDS_PIXELFORMAT(32u, DDS_FOURCC, MAKEFOURCC('G', 'R', 'G', 'B'), 0u, 0u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_YUY2 = new DDS_PIXELFORMAT(32u, DDS_FOURCC, MAKEFOURCC('Y', 'U', 'Y', '2'), 0u, 0u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_A8R8G8B8 = new DDS_PIXELFORMAT(32u, DDS_RGBA, 0u, 32u, 16711680u, 65280u, 255u, 4278190080u);

		public static DDS_PIXELFORMAT DDSPF_X8R8G8B8 = new DDS_PIXELFORMAT(32u, DDS_RGB, 0u, 32u, 16711680u, 65280u, 255u, 0u);

		public static DDS_PIXELFORMAT DDSPF_A8B8G8R8 = new DDS_PIXELFORMAT(32u, DDS_RGBA, 0u, 32u, 255u, 65280u, 16711680u, 4278190080u);

		public static DDS_PIXELFORMAT DDSPF_X8B8G8R8 = new DDS_PIXELFORMAT(32u, DDS_RGB, 0u, 32u, 255u, 65280u, 16711680u, 0u);

		public static DDS_PIXELFORMAT DDSPF_G16R16 = new DDS_PIXELFORMAT(32u, DDS_RGB, 0u, 32u, 65535u, 4294901760u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_R5G6B5 = new DDS_PIXELFORMAT(32u, DDS_RGB, 0u, 16u, 63488u, 2016u, 31u, 0u);

		public static DDS_PIXELFORMAT DDSPF_A1R5G5B5 = new DDS_PIXELFORMAT(32u, DDS_RGBA, 0u, 16u, 31744u, 992u, 31u, 32768u);

		public static DDS_PIXELFORMAT DDSPF_A4R4G4B4 = new DDS_PIXELFORMAT(32u, DDS_RGBA, 0u, 16u, 3840u, 240u, 15u, 61440u);

		public static DDS_PIXELFORMAT DDSPF_R8G8B8 = new DDS_PIXELFORMAT(32u, DDS_RGB, 0u, 24u, 16711680u, 65280u, 255u, 0u);

		public static DDS_PIXELFORMAT DDSPF_L8 = new DDS_PIXELFORMAT(32u, DDS_LUMINANCE, 0u, 8u, 255u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_L16 = new DDS_PIXELFORMAT(32u, DDS_LUMINANCE, 0u, 16u, 65535u, 0u, 0u, 0u);

		public static DDS_PIXELFORMAT DDSPF_A8L8 = new DDS_PIXELFORMAT(32u, DDS_LUMINANCEA, 0u, 16u, 255u, 0u, 0u, 65280u);

		public static DDS_PIXELFORMAT DDSPF_A8 = new DDS_PIXELFORMAT(32u, DDS_ALPHA, 0u, 8u, 0u, 0u, 0u, 255u);

		public static DDS_PIXELFORMAT DDSPF_DX10 = new DDS_PIXELFORMAT(32u, DDS_FOURCC, MAKEFOURCC('D', 'X', '1', '0'), 0u, 0u, 0u, 0u, 0u);

		public DDS_PIXELFORMAT(uint val)
		{
			dwSize = val;
			dwFlags = val;
			dwFourCC = val;
			dwRGBBitCount = val;
			dwRBitMask = val;
			dwGBitMask = val;
			dwBBitMask = val;
			dwABitMask = val;
		}

		public DDS_PIXELFORMAT(uint size, uint flags, uint fourcc, uint rgbbitcount, uint rmask, uint gmask, uint bmask, uint amask)
		{
			dwSize = size;
			dwFlags = flags;
			dwFourCC = fourcc;
			dwRGBBitCount = rgbbitcount;
			dwRBitMask = rmask;
			dwGBitMask = gmask;
			dwBBitMask = bmask;
			dwABitMask = amask;
		}

		public static uint MAKEFOURCC(char ch0, char ch1, char ch2, char ch3)
		{
			return (uint)((byte)ch0 | ((byte)ch1 << 8) | ((byte)ch2 << 16) | ((byte)ch3 << 24));
		}

		private bool ISBITMASK(uint r, uint g, uint b, uint a)
		{
			if (dwRBitMask == r && dwGBitMask == g && dwBBitMask == b)
			{
				return dwABitMask == a;
			}
			return false;
		}

		public DXGI_FORMAT GetDXGIFormat()
		{
			if ((dwFlags & DDS_RGB) != 0)
			{
				switch (dwRGBBitCount)
				{
				case 32u:
					if (ISBITMASK(255u, 65280u, 16711680u, 4278190080u))
					{
						return DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM;
					}
					if (ISBITMASK(16711680u, 65280u, 255u, 4278190080u))
					{
						return DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM;
					}
					if (ISBITMASK(16711680u, 65280u, 255u, 0u))
					{
						return DXGI_FORMAT.DXGI_FORMAT_B8G8R8X8_UNORM;
					}
					if (ISBITMASK(1072693248u, 1047552u, 1023u, 3221225472u))
					{
						return DXGI_FORMAT.DXGI_FORMAT_R10G10B10A2_UNORM;
					}
					if (ISBITMASK(65535u, 4294901760u, 0u, 0u))
					{
						return DXGI_FORMAT.DXGI_FORMAT_R16G16_UNORM;
					}
					if (ISBITMASK(uint.MaxValue, 0u, 0u, 0u))
					{
						return DXGI_FORMAT.DXGI_FORMAT_R32_FLOAT;
					}
					break;
				case 16u:
					if (ISBITMASK(31744u, 992u, 31u, 32768u))
					{
						return DXGI_FORMAT.DXGI_FORMAT_B5G5R5A1_UNORM;
					}
					if (ISBITMASK(63488u, 2016u, 31u, 0u))
					{
						return DXGI_FORMAT.DXGI_FORMAT_B5G6R5_UNORM;
					}
					if (ISBITMASK(3840u, 240u, 15u, 61440u))
					{
						return DXGI_FORMAT.DXGI_FORMAT_B4G4R4A4_UNORM;
					}
					break;
				}
			}
			else if ((dwFlags & DDS_LUMINANCE) != 0)
			{
				if (8 == dwRGBBitCount && ISBITMASK(255u, 0u, 0u, 0u))
				{
					return DXGI_FORMAT.DXGI_FORMAT_R8_UNORM;
				}
				if (16 == dwRGBBitCount)
				{
					if (ISBITMASK(65535u, 0u, 0u, 0u))
					{
						return DXGI_FORMAT.DXGI_FORMAT_R16_UNORM;
					}
					if (ISBITMASK(255u, 0u, 0u, 65280u))
					{
						return DXGI_FORMAT.DXGI_FORMAT_R8G8_UNORM;
					}
				}
			}
			else if ((dwFlags & DDS_ALPHA) != 0)
			{
				if (8 == dwRGBBitCount)
				{
					return DXGI_FORMAT.DXGI_FORMAT_A8_UNORM;
				}
			}
			else if ((dwFlags & DDS_FOURCC) != 0)
			{
				if (MAKEFOURCC('D', 'X', 'T', '1') == dwFourCC)
				{
					return DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM;
				}
				if (MAKEFOURCC('D', 'X', 'T', '3') == dwFourCC)
				{
					return DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM;
				}
				if (MAKEFOURCC('D', 'X', 'T', '5') == dwFourCC)
				{
					return DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM;
				}
				if (MAKEFOURCC('D', 'X', 'T', '2') == dwFourCC)
				{
					return DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM;
				}
				if (MAKEFOURCC('D', 'X', 'T', '4') == dwFourCC)
				{
					return DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM;
				}
				if (MAKEFOURCC('A', 'T', 'I', '1') == dwFourCC)
				{
					return DXGI_FORMAT.DXGI_FORMAT_BC4_UNORM;
				}
				if (MAKEFOURCC('B', 'C', '4', 'U') == dwFourCC)
				{
					return DXGI_FORMAT.DXGI_FORMAT_BC4_UNORM;
				}
				if (MAKEFOURCC('B', 'C', '4', 'S') == dwFourCC)
				{
					return DXGI_FORMAT.DXGI_FORMAT_BC4_SNORM;
				}
				if (MAKEFOURCC('A', 'T', 'I', '2') == dwFourCC)
				{
					return DXGI_FORMAT.DXGI_FORMAT_BC5_UNORM;
				}
				if (MAKEFOURCC('B', 'C', '5', 'U') == dwFourCC)
				{
					return DXGI_FORMAT.DXGI_FORMAT_BC5_UNORM;
				}
				if (MAKEFOURCC('B', 'C', '5', 'S') == dwFourCC)
				{
					return DXGI_FORMAT.DXGI_FORMAT_BC5_SNORM;
				}
				if (MAKEFOURCC('R', 'G', 'B', 'G') == dwFourCC)
				{
					return DXGI_FORMAT.DXGI_FORMAT_R8G8_B8G8_UNORM;
				}
				if (MAKEFOURCC('G', 'R', 'G', 'B') == dwFourCC)
				{
					return DXGI_FORMAT.DXGI_FORMAT_G8R8_G8B8_UNORM;
				}
				switch (dwFourCC)
				{
				case 36u:
					return DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_UNORM;
				case 110u:
					return DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_SNORM;
				case 111u:
					return DXGI_FORMAT.DXGI_FORMAT_R16_FLOAT;
				case 112u:
					return DXGI_FORMAT.DXGI_FORMAT_R16G16_FLOAT;
				case 113u:
					return DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_FLOAT;
				case 114u:
					return DXGI_FORMAT.DXGI_FORMAT_R32_FLOAT;
				case 115u:
					return DXGI_FORMAT.DXGI_FORMAT_R32G32_FLOAT;
				case 116u:
					return DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_FLOAT;
				}
			}
			return DXGI_FORMAT.DXGI_FORMAT_UNKNOWN;
		}
	}

	public enum DDS_FLAGS : uint
	{
		DDS_FLAGS_NONE = 0u,
		DDS_FLAGS_LEGACY_DWORD = 1u,
		DDS_FLAGS_NO_LEGACY_EXPANSION = 2u,
		DDS_FLAGS_NO_R10B10G10A2_FIXUP = 4u,
		DDS_FLAGS_FORCE_RGB = 8u,
		DDS_FLAGS_NO_16BPP = 0x10u,
		DDS_FLAGS_EXPAND_LUMINANCE = 0x20u,
		DDS_FLAGS_FORCE_DX10_EXT = 0x10000u,
		DDS_FLAGS_FORCE_DX10_EXT_MISC2 = 0x20000u
	}

	private struct BC7_TempData1
	{
		private LDRColour c0;

		private LDRColour c1;

		private LDRColour c2;

		private LDRColour c3;

		private LDRColour c4;

		private LDRColour c5;

		public LDRColour Get(int i)
		{
			return i switch
			{
				0 => c0, 
				1 => c1, 
				2 => c2, 
				3 => c3, 
				4 => c4, 
				5 => c5, 
				_ => default, 
			};
		}

		public void Set(int i, LDRColour v)
		{
			switch (i)
			{
			case 0:
				c0 = v;
				break;
			case 1:
				c1 = v;
				break;
			case 2:
				c2 = v;
				break;
			case 3:
				c3 = v;
				break;
			case 4:
				c4 = v;
				break;
			case 5:
				c5 = v;
				break;
			}
		}

		public void SetR(int i, byte r)
		{
			switch (i)
			{
			case 0:
				c0.R = r;
				break;
			case 1:
				c1.R = r;
				break;
			case 2:
				c2.R = r;
				break;
			case 3:
				c3.R = r;
				break;
			case 4:
				c4.R = r;
				break;
			case 5:
				c5.R = r;
				break;
			}
		}

		public void SetG(int i, byte g)
		{
			switch (i)
			{
			case 0:
				c0.G = g;
				break;
			case 1:
				c1.G = g;
				break;
			case 2:
				c2.G = g;
				break;
			case 3:
				c3.G = g;
				break;
			case 4:
				c4.G = g;
				break;
			case 5:
				c5.G = g;
				break;
			}
		}

		public void SetB(int i, byte b)
		{
			switch (i)
			{
			case 0:
				c0.B = b;
				break;
			case 1:
				c1.B = b;
				break;
			case 2:
				c2.B = b;
				break;
			case 3:
				c3.B = b;
				break;
			case 4:
				c4.B = b;
				break;
			case 5:
				c5.B = b;
				break;
			}
		}

		public void SetA(int i, byte a)
		{
			switch (i)
			{
			case 0:
				c0.A = a;
				break;
			case 1:
				c1.A = a;
				break;
			case 2:
				c2.A = a;
				break;
			case 3:
				c3.A = a;
				break;
			case 4:
				c4.A = a;
				break;
			case 5:
				c5.A = a;
				break;
			}
		}

		public void Set(int i, int ch, byte v)
		{
			switch (ch)
			{
			case 0:
				SetR(i, v);
				break;
			case 1:
				SetG(i, v);
				break;
			case 2:
				SetB(i, v);
				break;
			case 3:
				SetA(i, v);
				break;
			}
		}

		public byte Get(int i, int ch)
		{
			return ch switch
			{
				0 => GetR(i), 
				1 => GetG(i), 
				2 => GetB(i), 
				3 => GetA(i), 
				_ => (byte)0, 
			};
		}

		public byte GetR(int i)
		{
			return i switch
			{
				0 => c0.R, 
				1 => c1.R, 
				2 => c2.R, 
				3 => c3.R, 
				4 => c4.R, 
				5 => c5.R, 
				_ => (byte)0, 
			};
		}

		public byte GetG(int i)
		{
			return i switch
			{
				0 => c0.G, 
				1 => c1.G, 
				2 => c2.G, 
				3 => c3.G, 
				4 => c4.G, 
				5 => c5.G, 
				_ => (byte)0, 
			};
		}

		public byte GetB(int i)
		{
			return i switch
			{
				0 => c0.B, 
				1 => c1.B, 
				2 => c2.B, 
				3 => c3.B, 
				4 => c4.B, 
				5 => c5.B, 
				_ => (byte)0, 
			};
		}

		public byte GetA(int i)
		{
			return i switch
			{
				0 => c0.A, 
				1 => c1.A, 
				2 => c2.A, 
				3 => c3.A, 
				4 => c4.A, 
				5 => c5.A, 
				_ => (byte)0, 
			};
		}
	}

	private struct BC7_TempData2
	{
		public byte b00;

		public byte b01;

		public byte b02;

		public byte b03;

		public byte b04;

		public byte b05;

		public byte b06;

		public byte b07;

		public byte b08;

		public byte b09;

		public byte b10;

		public byte b11;

		public byte b12;

		public byte b13;

		public byte b14;

		public byte b15;

		public byte Get(int i)
		{
			return i switch
			{
				0 => b00, 
				1 => b01, 
				2 => b02, 
				3 => b03, 
				4 => b04, 
				5 => b05, 
				6 => b06, 
				7 => b07, 
				8 => b08, 
				9 => b09, 
				10 => b10, 
				11 => b11, 
				12 => b12, 
				13 => b13, 
				14 => b14, 
				15 => b15, 
				_ => (byte)0, 
			};
		}

		public void Set(int i, byte v)
		{
			switch (i)
			{
			case 0:
				b00 = v;
				break;
			case 1:
				b01 = v;
				break;
			case 2:
				b02 = v;
				break;
			case 3:
				b03 = v;
				break;
			case 4:
				b04 = v;
				break;
			case 5:
				b05 = v;
				break;
			case 6:
				b06 = v;
				break;
			case 7:
				b07 = v;
				break;
			case 8:
				b08 = v;
				break;
			case 9:
				b09 = v;
				break;
			case 10:
				b10 = v;
				break;
			case 11:
				b11 = v;
				break;
			case 12:
				b12 = v;
				break;
			case 13:
				b13 = v;
				break;
			case 14:
				b14 = v;
				break;
			case 15:
				b15 = v;
				break;
			}
		}
	}

	private struct BC1_TempData
	{
		public HDRColour b00;

		public HDRColour b01;

		public HDRColour b02;

		public HDRColour b03;

		public HDRColour b04;

		public HDRColour b05;

		public HDRColour b06;

		public HDRColour b07;

		public HDRColour b08;

		public HDRColour b09;

		public HDRColour b10;

		public HDRColour b11;

		public HDRColour b12;

		public HDRColour b13;

		public HDRColour b14;

		public HDRColour b15;

		public HDRColour Get(int i)
		{
			return i switch
			{
				0 => b00, 
				1 => b01, 
				2 => b02, 
				3 => b03, 
				4 => b04, 
				5 => b05, 
				6 => b06, 
				7 => b07, 
				8 => b08, 
				9 => b09, 
				10 => b10, 
				11 => b11, 
				12 => b12, 
				13 => b13, 
				14 => b14, 
				15 => b15, 
				_ => default, 
			};
		}

		public void Set(int i, ref HDRColour v)
		{
			switch (i)
			{
			case 0:
				b00 = v;
				break;
			case 1:
				b01 = v;
				break;
			case 2:
				b02 = v;
				break;
			case 3:
				b03 = v;
				break;
			case 4:
				b04 = v;
				break;
			case 5:
				b05 = v;
				break;
			case 6:
				b06 = v;
				break;
			case 7:
				b07 = v;
				break;
			case 8:
				b08 = v;
				break;
			case 9:
				b09 = v;
				break;
			case 10:
				b10 = v;
				break;
			case 11:
				b11 = v;
				break;
			case 12:
				b12 = v;
				break;
			case 13:
				b13 = v;
				break;
			case 14:
				b14 = v;
				break;
			case 15:
				b15 = v;
				break;
			}
		}
	}

	private struct BC3_TempData
	{
		public float b00;

		public float b01;

		public float b02;

		public float b03;

		public float b04;

		public float b05;

		public float b06;

		public float b07;

		public float b08;

		public float b09;

		public float b10;

		public float b11;

		public float b12;

		public float b13;

		public float b14;

		public float b15;

		public float Get(int i)
		{
			return i switch
			{
				0 => b00, 
				1 => b01, 
				2 => b02, 
				3 => b03, 
				4 => b04, 
				5 => b05, 
				6 => b06, 
				7 => b07, 
				8 => b08, 
				9 => b09, 
				10 => b10, 
				11 => b11, 
				12 => b12, 
				13 => b13, 
				14 => b14, 
				15 => b15, 
				_ => 0f, 
			};
		}

		public void Set(int i, float v)
		{
			switch (i)
			{
			case 0:
				b00 = v;
				break;
			case 1:
				b01 = v;
				break;
			case 2:
				b02 = v;
				break;
			case 3:
				b03 = v;
				break;
			case 4:
				b04 = v;
				break;
			case 5:
				b05 = v;
				break;
			case 6:
				b06 = v;
				break;
			case 7:
				b07 = v;
				break;
			case 8:
				b08 = v;
				break;
			case 9:
				b09 = v;
				break;
			case 10:
				b10 = v;
				break;
			case 11:
				b11 = v;
				break;
			case 12:
				b12 = v;
				break;
			case 13:
				b13 = v;
				break;
			case 14:
				b14 = v;
				break;
			case 15:
				b15 = v;
				break;
			}
		}
	}

	private struct LDRColour(byte r, byte g, byte b, byte a)
	{
		public byte R = r;

		public byte G = g;

		public byte B = b;

		public byte A = a;

		public byte Get(int ch)
		{
			return ch switch
			{
				0 => R, 
				1 => G, 
				2 => B, 
				3 => A, 
				_ => (byte)0, 
			};
		}

		public void Set(int ch, byte v)
		{
			switch (ch)
			{
			case 0:
				R = v;
				break;
			case 1:
				G = v;
				break;
			case 2:
				B = v;
				break;
			case 3:
				A = v;
				break;
			}
		}
	}

	private struct HDRColour
	{
		public float R;

		public float G;

		public float B;

		public float A;

		public HDRColour(float r, float g, float b, float a)
		{
			R = r;
			G = g;
			B = b;
			A = a;
		}

		public HDRColour(ref LDRColour c)
		{
			R = (float)(int)c.R / 255f;
			G = (float)(int)c.G / 255f;
			B = (float)(int)c.B / 255f;
			A = (float)(int)c.A / 255f;
		}

		public float Get(int ch)
		{
			return ch switch
			{
				0 => R, 
				1 => G, 
				2 => B, 
				3 => A, 
				_ => 0f, 
			};
		}

		public void Set(int ch, float v)
		{
			switch (ch)
			{
			case 0:
				R = v;
				break;
			case 1:
				G = v;
				break;
			case 2:
				B = v;
				break;
			case 3:
				A = v;
				break;
			}
		}
	}

	private struct BC1Block(ushort rgb0, ushort rgb1, uint bitmap)
	{
		public ushort RGB0 = rgb0;

		public ushort RGB1 = rgb1;

		public uint Bitmap = bitmap;
	}

	private struct BC3Block
	{
		public byte Alpha0;

		public byte Alpha1;

		public byte Bitmap0;

		public byte Bitmap1;

		public byte Bitmap2;

		public byte Bitmap3;

		public byte Bitmap4;

		public byte Bitmap5;

		public BC1Block BC1;

		public void SetBitmap(int i, byte b)
		{
			switch (i)
			{
			case 0:
				Bitmap0 = b;
				break;
			case 1:
				Bitmap1 = b;
				break;
			case 2:
				Bitmap2 = b;
				break;
			case 3:
				Bitmap3 = b;
				break;
			case 4:
				Bitmap4 = b;
				break;
			case 5:
				Bitmap5 = b;
				break;
			}
		}
	}

	private static byte[] BC7_Partitions = new byte[8] { 2, 1, 2, 1, 0, 0, 0, 1 };

	private static byte[] BC7_PartitionBits = new byte[8] { 4, 6, 6, 6, 0, 0, 0, 6 };

	private static byte[] BC7_PBits = new byte[8] { 6, 2, 0, 4, 0, 0, 2, 4 };

	private static byte[] BC7_RotationBits = new byte[8] { 0, 0, 0, 0, 2, 2, 0, 0 };

	private static byte[] BC7_IndexModeBits = new byte[8] { 0, 0, 0, 0, 1, 0, 0, 0 };

	private static byte[] BC7_IndexPrec = new byte[8] { 3, 3, 2, 2, 2, 2, 4, 2 };

	private static byte[] BC7_IndexPrec2 = new byte[8] { 0, 0, 0, 0, 3, 2, 0, 0 };

	private static LDRColour[] BC7_RGBAPrec = new LDRColour[8]
	{
		new LDRColour(4, 4, 4, 0),
		new LDRColour(6, 6, 6, 0),
		new LDRColour(5, 5, 5, 0),
		new LDRColour(7, 7, 7, 0),
		new LDRColour(5, 5, 5, 6),
		new LDRColour(7, 7, 7, 8),
		new LDRColour(7, 7, 7, 7),
		new LDRColour(5, 5, 5, 5)
	};

	private static LDRColour[] BC7_RGBAPrecWithP = new LDRColour[8]
	{
		new LDRColour(5, 5, 5, 0),
		new LDRColour(7, 7, 7, 0),
		new LDRColour(5, 5, 5, 0),
		new LDRColour(8, 8, 8, 0),
		new LDRColour(5, 5, 5, 6),
		new LDRColour(7, 7, 7, 8),
		new LDRColour(8, 8, 8, 8),
		new LDRColour(6, 6, 6, 6)
	};

	private static byte[,,] BC7_FixUp = new byte[3, 64, 3]
	{
		{
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 },
			{ 0, 0, 0 }
		},
		{
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 2, 0 },
			{ 0, 8, 0 },
			{ 0, 2, 0 },
			{ 0, 2, 0 },
			{ 0, 8, 0 },
			{ 0, 8, 0 },
			{ 0, 15, 0 },
			{ 0, 2, 0 },
			{ 0, 8, 0 },
			{ 0, 2, 0 },
			{ 0, 2, 0 },
			{ 0, 8, 0 },
			{ 0, 8, 0 },
			{ 0, 2, 0 },
			{ 0, 2, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 6, 0 },
			{ 0, 8, 0 },
			{ 0, 2, 0 },
			{ 0, 8, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 2, 0 },
			{ 0, 8, 0 },
			{ 0, 2, 0 },
			{ 0, 2, 0 },
			{ 0, 2, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 6, 0 },
			{ 0, 6, 0 },
			{ 0, 2, 0 },
			{ 0, 6, 0 },
			{ 0, 8, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 2, 0 },
			{ 0, 2, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 15, 0 },
			{ 0, 2, 0 },
			{ 0, 2, 0 },
			{ 0, 15, 0 }
		},
		{
			{ 0, 3, 15 },
			{ 0, 3, 8 },
			{ 0, 15, 8 },
			{ 0, 15, 3 },
			{ 0, 8, 15 },
			{ 0, 3, 15 },
			{ 0, 15, 3 },
			{ 0, 15, 8 },
			{ 0, 8, 15 },
			{ 0, 8, 15 },
			{ 0, 6, 15 },
			{ 0, 6, 15 },
			{ 0, 6, 15 },
			{ 0, 5, 15 },
			{ 0, 3, 15 },
			{ 0, 3, 8 },
			{ 0, 3, 15 },
			{ 0, 3, 8 },
			{ 0, 8, 15 },
			{ 0, 15, 3 },
			{ 0, 3, 15 },
			{ 0, 3, 8 },
			{ 0, 6, 15 },
			{ 0, 10, 8 },
			{ 0, 5, 3 },
			{ 0, 8, 15 },
			{ 0, 8, 6 },
			{ 0, 6, 10 },
			{ 0, 8, 15 },
			{ 0, 5, 15 },
			{ 0, 15, 10 },
			{ 0, 15, 8 },
			{ 0, 8, 15 },
			{ 0, 15, 3 },
			{ 0, 3, 15 },
			{ 0, 5, 10 },
			{ 0, 6, 10 },
			{ 0, 10, 8 },
			{ 0, 8, 9 },
			{ 0, 15, 10 },
			{ 0, 15, 6 },
			{ 0, 3, 15 },
			{ 0, 15, 8 },
			{ 0, 5, 15 },
			{ 0, 15, 3 },
			{ 0, 15, 6 },
			{ 0, 15, 6 },
			{ 0, 15, 8 },
			{ 0, 3, 15 },
			{ 0, 15, 3 },
			{ 0, 5, 15 },
			{ 0, 5, 15 },
			{ 0, 5, 15 },
			{ 0, 8, 15 },
			{ 0, 5, 15 },
			{ 0, 10, 15 },
			{ 0, 5, 15 },
			{ 0, 10, 15 },
			{ 0, 8, 15 },
			{ 0, 13, 15 },
			{ 0, 15, 3 },
			{ 0, 12, 15 },
			{ 0, 3, 15 },
			{ 0, 3, 8 }
		}
	};

	private static byte[,,] BC7_PartitionTable = new byte[3, 64, 16]
	{
		{
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0, 0, 0
			}
		},
		{
			{
				0, 0, 1, 1, 0, 0, 1, 1, 0, 0,
				1, 1, 0, 0, 1, 1
			},
			{
				0, 0, 0, 1, 0, 0, 0, 1, 0, 0,
				0, 1, 0, 0, 0, 1
			},
			{
				0, 1, 1, 1, 0, 1, 1, 1, 0, 1,
				1, 1, 0, 1, 1, 1
			},
			{
				0, 0, 0, 1, 0, 0, 1, 1, 0, 0,
				1, 1, 0, 1, 1, 1
			},
			{
				0, 0, 0, 0, 0, 0, 0, 1, 0, 0,
				0, 1, 0, 0, 1, 1
			},
			{
				0, 0, 1, 1, 0, 1, 1, 1, 0, 1,
				1, 1, 1, 1, 1, 1
			},
			{
				0, 0, 0, 1, 0, 0, 1, 1, 0, 1,
				1, 1, 1, 1, 1, 1
			},
			{
				0, 0, 0, 0, 0, 0, 0, 1, 0, 0,
				1, 1, 0, 1, 1, 1
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 1, 0, 0, 1, 1
			},
			{
				0, 0, 1, 1, 0, 1, 1, 1, 1, 1,
				1, 1, 1, 1, 1, 1
			},
			{
				0, 0, 0, 0, 0, 0, 0, 1, 0, 1,
				1, 1, 1, 1, 1, 1
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 1, 0, 1, 1, 1
			},
			{
				0, 0, 0, 1, 0, 1, 1, 1, 1, 1,
				1, 1, 1, 1, 1, 1
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 1, 1,
				1, 1, 1, 1, 1, 1
			},
			{
				0, 0, 0, 0, 1, 1, 1, 1, 1, 1,
				1, 1, 1, 1, 1, 1
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 1, 1, 1, 1
			},
			{
				0, 0, 0, 0, 1, 0, 0, 0, 1, 1,
				1, 0, 1, 1, 1, 1
			},
			{
				0, 1, 1, 1, 0, 0, 0, 1, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 1, 0,
				0, 0, 1, 1, 1, 0
			},
			{
				0, 1, 1, 1, 0, 0, 1, 1, 0, 0,
				0, 1, 0, 0, 0, 0
			},
			{
				0, 0, 1, 1, 0, 0, 0, 1, 0, 0,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 1, 0, 0, 0, 1, 1,
				0, 0, 1, 1, 1, 0
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 1, 0,
				0, 0, 1, 1, 0, 0
			},
			{
				0, 1, 1, 1, 0, 0, 1, 1, 0, 0,
				1, 1, 0, 0, 0, 1
			},
			{
				0, 0, 1, 1, 0, 0, 0, 1, 0, 0,
				0, 1, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 1, 0, 0, 0, 1, 0,
				0, 0, 1, 1, 0, 0
			},
			{
				0, 1, 1, 0, 0, 1, 1, 0, 0, 1,
				1, 0, 0, 1, 1, 0
			},
			{
				0, 0, 1, 1, 0, 1, 1, 0, 0, 1,
				1, 0, 1, 1, 0, 0
			},
			{
				0, 0, 0, 1, 0, 1, 1, 1, 1, 1,
				1, 0, 1, 0, 0, 0
			},
			{
				0, 0, 0, 0, 1, 1, 1, 1, 1, 1,
				1, 1, 0, 0, 0, 0
			},
			{
				0, 1, 1, 1, 0, 0, 0, 1, 1, 0,
				0, 0, 1, 1, 1, 0
			},
			{
				0, 0, 1, 1, 1, 0, 0, 1, 1, 0,
				0, 1, 1, 1, 0, 0
			},
			{
				0, 1, 0, 1, 0, 1, 0, 1, 0, 1,
				0, 1, 0, 1, 0, 1
			},
			{
				0, 0, 0, 0, 1, 1, 1, 1, 0, 0,
				0, 0, 1, 1, 1, 1
			},
			{
				0, 1, 0, 1, 1, 0, 1, 0, 0, 1,
				0, 1, 1, 0, 1, 0
			},
			{
				0, 0, 1, 1, 0, 0, 1, 1, 1, 1,
				0, 0, 1, 1, 0, 0
			},
			{
				0, 0, 1, 1, 1, 1, 0, 0, 0, 0,
				1, 1, 1, 1, 0, 0
			},
			{
				0, 1, 0, 1, 0, 1, 0, 1, 1, 0,
				1, 0, 1, 0, 1, 0
			},
			{
				0, 1, 1, 0, 1, 0, 0, 1, 0, 1,
				1, 0, 1, 0, 0, 1
			},
			{
				0, 1, 0, 1, 1, 0, 1, 0, 1, 0,
				1, 0, 0, 1, 0, 1
			},
			{
				0, 1, 1, 1, 0, 0, 1, 1, 1, 1,
				0, 0, 1, 1, 1, 0
			},
			{
				0, 0, 0, 1, 0, 0, 1, 1, 1, 1,
				0, 0, 1, 0, 0, 0
			},
			{
				0, 0, 1, 1, 0, 0, 1, 0, 0, 1,
				0, 0, 1, 1, 0, 0
			},
			{
				0, 0, 1, 1, 1, 0, 1, 1, 1, 1,
				0, 1, 1, 1, 0, 0
			},
			{
				0, 1, 1, 0, 1, 0, 0, 1, 1, 0,
				0, 1, 0, 1, 1, 0
			},
			{
				0, 0, 1, 1, 1, 1, 0, 0, 1, 1,
				0, 0, 0, 0, 1, 1
			},
			{
				0, 1, 1, 0, 0, 1, 1, 0, 1, 0,
				0, 1, 1, 0, 0, 1
			},
			{
				0, 0, 0, 0, 0, 1, 1, 0, 0, 1,
				1, 0, 0, 0, 0, 0
			},
			{
				0, 1, 0, 0, 1, 1, 1, 0, 0, 1,
				0, 0, 0, 0, 0, 0
			},
			{
				0, 0, 1, 0, 0, 1, 1, 1, 0, 0,
				1, 0, 0, 0, 0, 0
			},
			{
				0, 0, 0, 0, 0, 0, 1, 0, 0, 1,
				1, 1, 0, 0, 1, 0
			},
			{
				0, 0, 0, 0, 0, 1, 0, 0, 1, 1,
				1, 0, 0, 1, 0, 0
			},
			{
				0, 1, 1, 0, 1, 1, 0, 0, 1, 0,
				0, 1, 0, 0, 1, 1
			},
			{
				0, 0, 1, 1, 0, 1, 1, 0, 1, 1,
				0, 0, 1, 0, 0, 1
			},
			{
				0, 1, 1, 0, 0, 0, 1, 1, 1, 0,
				0, 1, 1, 1, 0, 0
			},
			{
				0, 0, 1, 1, 1, 0, 0, 1, 1, 1,
				0, 0, 0, 1, 1, 0
			},
			{
				0, 1, 1, 0, 1, 1, 0, 0, 1, 1,
				0, 0, 1, 0, 0, 1
			},
			{
				0, 1, 1, 0, 0, 0, 1, 1, 0, 0,
				1, 1, 1, 0, 0, 1
			},
			{
				0, 1, 1, 1, 1, 1, 1, 0, 1, 0,
				0, 0, 0, 0, 0, 1
			},
			{
				0, 0, 0, 1, 1, 0, 0, 0, 1, 1,
				1, 0, 0, 1, 1, 1
			},
			{
				0, 0, 0, 0, 1, 1, 1, 1, 0, 0,
				1, 1, 0, 0, 1, 1
			},
			{
				0, 0, 1, 1, 0, 0, 1, 1, 1, 1,
				1, 1, 0, 0, 0, 0
			},
			{
				0, 0, 1, 0, 0, 0, 1, 0, 1, 1,
				1, 0, 1, 1, 1, 0
			},
			{
				0, 1, 0, 0, 0, 1, 0, 0, 0, 1,
				1, 1, 0, 1, 1, 1
			}
		},
		{
			{
				0, 0, 1, 1, 0, 0, 1, 1, 0, 2,
				2, 1, 2, 2, 2, 2
			},
			{
				0, 0, 0, 1, 0, 0, 1, 1, 2, 2,
				1, 1, 2, 2, 2, 1
			},
			{
				0, 0, 0, 0, 2, 0, 0, 1, 2, 2,
				1, 1, 2, 2, 1, 1
			},
			{
				0, 2, 2, 2, 0, 0, 2, 2, 0, 0,
				1, 1, 0, 1, 1, 1
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 1, 1,
				2, 2, 1, 1, 2, 2
			},
			{
				0, 0, 1, 1, 0, 0, 1, 1, 0, 0,
				2, 2, 0, 0, 2, 2
			},
			{
				0, 0, 2, 2, 0, 0, 2, 2, 1, 1,
				1, 1, 1, 1, 1, 1
			},
			{
				0, 0, 1, 1, 0, 0, 1, 1, 2, 2,
				1, 1, 2, 2, 1, 1
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 1, 1,
				1, 1, 2, 2, 2, 2
			},
			{
				0, 0, 0, 0, 1, 1, 1, 1, 1, 1,
				1, 1, 2, 2, 2, 2
			},
			{
				0, 0, 0, 0, 1, 1, 1, 1, 2, 2,
				2, 2, 2, 2, 2, 2
			},
			{
				0, 0, 1, 2, 0, 0, 1, 2, 0, 0,
				1, 2, 0, 0, 1, 2
			},
			{
				0, 1, 1, 2, 0, 1, 1, 2, 0, 1,
				1, 2, 0, 1, 1, 2
			},
			{
				0, 1, 2, 2, 0, 1, 2, 2, 0, 1,
				2, 2, 0, 1, 2, 2
			},
			{
				0, 0, 1, 1, 0, 1, 1, 2, 1, 1,
				2, 2, 1, 2, 2, 2
			},
			{
				0, 0, 1, 1, 2, 0, 0, 1, 2, 2,
				0, 0, 2, 2, 2, 0
			},
			{
				0, 0, 0, 1, 0, 0, 1, 1, 0, 1,
				1, 2, 1, 1, 2, 2
			},
			{
				0, 1, 1, 1, 0, 0, 1, 1, 2, 0,
				0, 1, 2, 2, 0, 0
			},
			{
				0, 0, 0, 0, 1, 1, 2, 2, 1, 1,
				2, 2, 1, 1, 2, 2
			},
			{
				0, 0, 2, 2, 0, 0, 2, 2, 0, 0,
				2, 2, 1, 1, 1, 1
			},
			{
				0, 1, 1, 1, 0, 1, 1, 1, 0, 2,
				2, 2, 0, 2, 2, 2
			},
			{
				0, 0, 0, 1, 0, 0, 0, 1, 2, 2,
				2, 1, 2, 2, 2, 1
			},
			{
				0, 0, 0, 0, 0, 0, 1, 1, 0, 1,
				2, 2, 0, 1, 2, 2
			},
			{
				0, 0, 0, 0, 1, 1, 0, 0, 2, 2,
				1, 0, 2, 2, 1, 0
			},
			{
				0, 1, 2, 2, 0, 1, 2, 2, 0, 0,
				1, 1, 0, 0, 0, 0
			},
			{
				0, 0, 1, 2, 0, 0, 1, 2, 1, 1,
				2, 2, 2, 2, 2, 2
			},
			{
				0, 1, 1, 0, 1, 2, 2, 1, 1, 2,
				2, 1, 0, 1, 1, 0
			},
			{
				0, 0, 0, 0, 0, 1, 1, 0, 1, 2,
				2, 1, 1, 2, 2, 1
			},
			{
				0, 0, 2, 2, 1, 1, 0, 2, 1, 1,
				0, 2, 0, 0, 2, 2
			},
			{
				0, 1, 1, 0, 0, 1, 1, 0, 2, 0,
				0, 2, 2, 2, 2, 2
			},
			{
				0, 0, 1, 1, 0, 1, 2, 2, 0, 1,
				2, 2, 0, 0, 1, 1
			},
			{
				0, 0, 0, 0, 2, 0, 0, 0, 2, 2,
				1, 1, 2, 2, 2, 1
			},
			{
				0, 0, 0, 0, 0, 0, 0, 2, 1, 1,
				2, 2, 1, 2, 2, 2
			},
			{
				0, 2, 2, 2, 0, 0, 2, 2, 0, 0,
				1, 2, 0, 0, 1, 1
			},
			{
				0, 0, 1, 1, 0, 0, 1, 2, 0, 0,
				2, 2, 0, 2, 2, 2
			},
			{
				0, 1, 2, 0, 0, 1, 2, 0, 0, 1,
				2, 0, 0, 1, 2, 0
			},
			{
				0, 0, 0, 0, 1, 1, 1, 1, 2, 2,
				2, 2, 0, 0, 0, 0
			},
			{
				0, 1, 2, 0, 1, 2, 0, 1, 2, 0,
				1, 2, 0, 1, 2, 0
			},
			{
				0, 1, 2, 0, 2, 0, 1, 2, 1, 2,
				0, 1, 0, 1, 2, 0
			},
			{
				0, 0, 1, 1, 2, 2, 0, 0, 1, 1,
				2, 2, 0, 0, 1, 1
			},
			{
				0, 0, 1, 1, 1, 1, 2, 2, 2, 2,
				0, 0, 0, 0, 1, 1
			},
			{
				0, 1, 0, 1, 0, 1, 0, 1, 2, 2,
				2, 2, 2, 2, 2, 2
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 2, 1,
				2, 1, 2, 1, 2, 1
			},
			{
				0, 0, 2, 2, 1, 1, 2, 2, 0, 0,
				2, 2, 1, 1, 2, 2
			},
			{
				0, 0, 2, 2, 0, 0, 1, 1, 0, 0,
				2, 2, 0, 0, 1, 1
			},
			{
				0, 2, 2, 0, 1, 2, 2, 1, 0, 2,
				2, 0, 1, 2, 2, 1
			},
			{
				0, 1, 0, 1, 2, 2, 2, 2, 2, 2,
				2, 2, 0, 1, 0, 1
			},
			{
				0, 0, 0, 0, 2, 1, 2, 1, 2, 1,
				2, 1, 2, 1, 2, 1
			},
			{
				0, 1, 0, 1, 0, 1, 0, 1, 0, 1,
				0, 1, 2, 2, 2, 2
			},
			{
				0, 2, 2, 2, 0, 1, 1, 1, 0, 2,
				2, 2, 0, 1, 1, 1
			},
			{
				0, 0, 0, 2, 1, 1, 1, 2, 0, 0,
				0, 2, 1, 1, 1, 2
			},
			{
				0, 0, 0, 0, 2, 1, 1, 2, 2, 1,
				1, 2, 2, 1, 1, 2
			},
			{
				0, 2, 2, 2, 0, 1, 1, 1, 0, 1,
				1, 1, 0, 2, 2, 2
			},
			{
				0, 0, 0, 2, 1, 1, 1, 2, 1, 1,
				1, 2, 0, 0, 0, 2
			},
			{
				0, 1, 1, 0, 0, 1, 1, 0, 0, 1,
				1, 0, 2, 2, 2, 2
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 2, 1,
				1, 2, 2, 1, 1, 2
			},
			{
				0, 1, 1, 0, 0, 1, 1, 0, 2, 2,
				2, 2, 2, 2, 2, 2
			},
			{
				0, 0, 2, 2, 0, 0, 1, 1, 0, 0,
				1, 1, 0, 0, 2, 2
			},
			{
				0, 0, 2, 2, 1, 1, 2, 2, 1, 1,
				2, 2, 0, 0, 2, 2
			},
			{
				0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 2, 1, 1, 2
			},
			{
				0, 0, 0, 2, 0, 0, 0, 1, 0, 0,
				0, 2, 0, 0, 0, 1
			},
			{
				0, 2, 2, 2, 1, 2, 2, 2, 0, 2,
				2, 2, 1, 2, 2, 2
			},
			{
				0, 1, 0, 1, 2, 2, 2, 2, 2, 2,
				2, 2, 2, 2, 2, 2
			},
			{
				0, 1, 1, 1, 2, 0, 1, 1, 2, 2,
				0, 1, 2, 2, 2, 0
			}
		}
	};

	private static int[] BC7_Weights2 = new int[4] { 0, 21, 43, 64 };

	private static int[] BC7_Weights3 = new int[8] { 0, 9, 18, 27, 37, 46, 55, 64 };

	private static int[] BC7_Weights4 = new int[16]
	{
		0, 4, 9, 13, 17, 21, 26, 30, 34, 38,
		43, 47, 51, 55, 60, 64
	};

	private static HDRColour BC1_Luminance = new HDRColour(0.29703665f, 1f, 0.10078278f, 1f);

	private static HDRColour BC1_LuminanceInv = new HDRColour(3.366588f, 1f, 9.92233f, 1f);

	private static float BC1_fEpsilon = 1f / 65536f;

	private static float[] BC1_pC3 = new float[3] { 1f, 0.5f, 0f };

	private static float[] BC1_pD3 = new float[3] { 0f, 0.5f, 1f };

	private static float[] BC1_pC4 = new float[4]
	{
		1f,
		2f / 3f,
		1f / 3f,
		0f
	};

	private static float[] BC1_pD4 = new float[4]
	{
		0f,
		1f / 3f,
		2f / 3f,
		1f
	};

	private static float[] BC3_pC6 = new float[6] { 1f, 0.8f, 0.6f, 0.4f, 0.2f, 0f };

	private static float[] BC3_pD6 = new float[6] { 0f, 0.2f, 0.4f, 0.6f, 0.8f, 1f };

	private static float[] BC3_pC8 = new float[8]
	{
		1f,
		3510f / 4095f,
		2925f / 4095f,
		0.5714286f,
		1755f / 4095f,
		0.2857143f,
		1f / 7f,
		0f
	};

	private static float[] BC3_pD8 = new float[8]
	{
		0f,
		1f / 7f,
		0.2857143f,
		1755f / 4095f,
		0.5714286f,
		2925f / 4095f,
		3510f / 4095f,
		1f
	};

	private static uint[] BC1_pSteps3 = new uint[3] { 0u, 2u, 1u };

	private static uint[] BC1_pSteps4 = new uint[4] { 0u, 2u, 3u, 1u };

	private static uint[] BC3_pSteps6 = new uint[6] { 0u, 2u, 3u, 4u, 5u, 1u };

	private static uint[] BC3_pSteps8 = new uint[8] { 0u, 2u, 3u, 4u, 5u, 6u, 7u, 1u };

	public static byte[] GetPixels(Texture texture, int mip, int arrslice = 0, uint rgbamask = uint.MaxValue, bool gammaCorrection = false)
	{
		DXGI_FORMAT dXGIFormat = GetDXGIFormat(texture.Format);
		ImageStruct imageStruct = GetImageStruct(texture, dXGIFormat);
		Image[] mipmapImages = GetMipmapImages(imageStruct, dXGIFormat);
		TexMetadata imageMetadata = GetImageMetadata(imageStruct, dXGIFormat);
		if (imageMetadata.dimension != TEX_DIMENSION.TEX_DIMENSION_TEXTURE2D)
		{
			throw new Exception("Can only GetPixels from Texture2D.");
		}
		int val = arrslice * imageStruct.MipMapLevels + mip;
		Image image = mipmapImages[Math.Min(Math.Max(val, 0), mipmapImages.Length - 1)];
		DXTex.ComputePitch(imageMetadata.format, image.width, image.height, out var _, out var _, 0u);
		_ = image.slicePitch;
		int width = image.width;
		int height = image.height;
		int slicePitch2 = image.slicePitch;
		byte[] array = new byte[slicePitch2];
		byte[] array2 = null;
		if (image.pixels + slicePitch2 > imageStruct.Data.Length)
		{
			throw new Exception("Mipmap not in texture!");
		}
		Buffer.BlockCopy(imageStruct.Data, image.pixels, array, 0, slicePitch2);
		bool flag = true;
		switch (dXGIFormat)
		{
		case DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM:
		case DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM_SRGB:
			array2 = DecompressDxt1(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM:
		case DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM_SRGB:
			array2 = DecompressDxt3(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM:
		case DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM_SRGB:
			array2 = DecompressDxt5(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_BC4_UNORM:
			array2 = DecompressBC4(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_BC5_UNORM:
			array2 = DecompressBC5(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_BC6H_UF16:
			array2 = DecompressBC6(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM:
		case DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM_SRGB:
			array2 = DecompressBC7(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_B5G5R5A1_UNORM:
			array2 = ConvertBGR5A1ToRGBA8(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_A8_UNORM:
			array2 = ConvertA8ToRGBA8(array, width, height);
			flag = false;
			break;
		case DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM:
		case DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM_SRGB:
			array2 = array;
			break;
		case DXGI_FORMAT.DXGI_FORMAT_R8_UNORM:
			array2 = ConvertR8ToRGBA8(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM:
		case DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM_SRGB:
			array2 = array;
			flag = false;
			break;
		case DXGI_FORMAT.DXGI_FORMAT_R8G8_UNORM:
			array2 = ConvertR8G8ToRGBA8(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_R10G10B10A2_UNORM:
			array2 = ConvertRGB10A2ToRGBA8(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_FLOAT:
		case DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_UNORM:
			array2 = ConvertRGBA16ToRGBA8(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_R16_FLOAT:
		case DXGI_FORMAT.DXGI_FORMAT_R16_UNORM:
			array2 = ConvertR16ToRGBA8(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_FLOAT:
			array2 = ConvertRGBA32FToRGBA8(array, width, height);
			break;
		case DXGI_FORMAT.DXGI_FORMAT_R11G11B10_FLOAT:
			array2 = ConvertR11G11B10FToRGBA8(array, width, height);
			break;
		}
		if (array2 != null)
		{
			int num = array2.Length / 4;
			if (flag)
			{
				for (int i = 0; i < num; i++)
				{
					int num2 = i * 4;
					byte b = array2[num2 + 2];
					array2[num2 + 2] = array2[num2];
					array2[num2] = b;
				}
			}
			if (gammaCorrection)
			{
				bool flag2 = false;
				switch (dXGIFormat)
				{
				case DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM_SRGB:
				case DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM_SRGB:
				case DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM_SRGB:
				case DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM_SRGB:
				case DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM_SRGB:
				case DXGI_FORMAT.DXGI_FORMAT_B8G8R8X8_UNORM_SRGB:
				case DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM_SRGB:
					flag2 = true;
					break;
				}
				if (flag2)
				{
					for (int j = 0; j < num; j++)
					{
						int i2 = j * 4;
						Colour colour = BufferUtil.ReadColour(array2, i2);
						Colour c = (Colour)((Vector4)colour).Pow(2.2f);
						c.A = colour.A;
						BufferUtil.WriteColour(array2, i2, ref c);
					}
				}
			}
			if (rgbamask != uint.MaxValue)
			{
				uint num3 = (rgbamask >> 24) & 0xFF;
				uint num4 = (rgbamask >> 16) & 0xFF;
				uint num5 = (rgbamask >> 8) & 0xFF;
				uint num6 = rgbamask & 0xFF;
				int num7 = 0;
				int num8 = 0;
				if (num3 != 0)
				{
					num7++;
					num8 = 2;
				}
				if (num4 != 0)
				{
					num7++;
					num8 = 1;
				}
				if (num5 != 0)
				{
					num7++;
					num8 = 0;
				}
				if (num6 != 0)
				{
					num7++;
					num8 = 3;
				}
				bool flag3 = num7 != 4;
				bool flag4 = num7 == 1;
				for (int k = 0; k < num; k++)
				{
					int num9 = k * 4;
					if (flag4)
					{
						array2[num9 + 2] = (array2[num9 + 1] = (array2[num9] = array2[num9 + num8]));
						array2[num9 + 3] = byte.MaxValue;
						continue;
					}
					array2[num9] = (byte)(array2[num9] & num3);
					array2[num9 + 1] = (byte)(array2[num9 + 1] & num4);
					array2[num9 + 2] = (byte)(array2[num9 + 2] & num5);
					array2[num9 + 3] = (flag3 ? byte.MaxValue : ((byte)(array2[num9 + 2] & num6)));
				}
			}
		}
		return array2;
	}

	public static byte[] GetDDSFile(Texture texture)
	{
		DXGI_FORMAT dXGIFormat = GetDXGIFormat(texture.Format);
		ImageStruct imageStruct = GetImageStruct(texture, dXGIFormat);
		Image[] mipmapImages = GetMipmapImages(imageStruct, dXGIFormat);
		TexMetadata imageMetadata = GetImageMetadata(imageStruct, dXGIFormat);
		MemoryStream memoryStream = new MemoryStream();
		BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
		int num = mipmapImages.Length;
		if (!DXTex._EncodeDDSHeader(imageMetadata, 0u, binaryWriter, out var _))
		{
			throw new Exception("Couldn't make DDS header");
		}
		switch (imageMetadata.dimension)
		{
		case TEX_DIMENSION.TEX_DIMENSION_TEXTURE1D:
		case TEX_DIMENSION.TEX_DIMENSION_TEXTURE2D:
		{
			int num7 = 0;
			for (int k = 0; k < imageMetadata.arraySize; k++)
			{
				int num8 = 0;
				while (num8 < imageMetadata.mipLevels)
				{
					if (num7 >= num)
					{
						throw new Exception("Tried to write mip out of range");
					}
					if (mipmapImages[num7].rowPitch <= 0)
					{
						throw new Exception("Invalid row pitch.");
					}
					if (mipmapImages[num7].slicePitch <= 0)
					{
						throw new Exception("Invalid slice pitch.");
					}
					DXTex.ComputePitch(imageMetadata.format, mipmapImages[num7].width, mipmapImages[num7].height, out var rowPitch3, out var slicePitch2, 0u);
					if (mipmapImages[num7].slicePitch == slicePitch2)
					{
						int num9 = slicePitch2;
						if (mipmapImages[num7].pixels + slicePitch2 > imageStruct.Data.Length)
						{
							num9 = imageStruct.Data.Length - mipmapImages[num7].pixels;
							_ = 0;
						}
						if (num9 > 0)
						{
							binaryWriter.Write(imageStruct.Data, mipmapImages[num7].pixels, num9);
						}
					}
					else
					{
						int rowPitch4 = mipmapImages[num7].rowPitch;
						if (rowPitch4 < rowPitch3)
						{
							throw new Exception("Input pitch isn't a full line of data");
						}
						int num10 = mipmapImages[num7].pixels;
						int num11 = DXTex.ComputeScanlines(imageMetadata.format, mipmapImages[num7].height);
						for (int l = 0; l < num11; l++)
						{
							binaryWriter.Write(imageStruct.Data, num10, rowPitch3);
							num10 += rowPitch4;
						}
					}
					num8++;
					num7++;
				}
			}
			break;
		}
		case TEX_DIMENSION.TEX_DIMENSION_TEXTURE3D:
		{
			if (imageMetadata.arraySize != 1)
			{
				throw new Exception("Texture3D must have arraySize == 1");
			}
			int num2 = imageMetadata.depth;
			int num3 = 0;
			for (int i = 0; i < imageMetadata.mipLevels; i++)
			{
				int num4 = 0;
				while (num4 < num2)
				{
					if (num3 >= num)
					{
						throw new Exception("Tried to write mip out of range");
					}
					if (mipmapImages[num3].rowPitch <= 0)
					{
						throw new Exception("Invalid row pitch.");
					}
					if (mipmapImages[num3].slicePitch <= 0)
					{
						throw new Exception("Invalid slice pitch.");
					}
					DXTex.ComputePitch(imageMetadata.format, mipmapImages[num3].width, mipmapImages[num3].height, out var rowPitch, out var slicePitch, 0u);
					if (mipmapImages[num3].slicePitch == slicePitch)
					{
						binaryWriter.Write(imageStruct.Data, mipmapImages[num3].pixels, slicePitch);
					}
					else
					{
						int rowPitch2 = mipmapImages[num3].rowPitch;
						if (rowPitch2 < rowPitch)
						{
							throw new Exception("Input pitch isn't a full line of data");
						}
						int num5 = mipmapImages[num3].pixels;
						int num6 = DXTex.ComputeScanlines(imageMetadata.format, mipmapImages[num3].height);
						for (int j = 0; j < num6; j++)
						{
							binaryWriter.Write(imageStruct.Data, num5, rowPitch);
							num5 += rowPitch2;
						}
					}
					num4++;
					num3++;
				}
				if (num2 > 1)
				{
					num2 >>= 1;
				}
			}
			break;
		}
		default:
			throw new Exception("Unsupported texture dimension");
		}
		byte[] buffer = memoryStream.GetBuffer();
		byte[] array = new byte[memoryStream.Length];
		Array.Copy(buffer, array, array.Length);
		return array;
	}

	public static Texture GetTexture(byte[] ddsfile)
	{
		MemoryStream memoryStream = new MemoryStream(ddsfile);
		BinaryReader binaryReader = new BinaryReader(memoryStream);
		DDS_HEADER header = default;
		DDS_HEADER_DXT10 header2 = default;
		bool useheader = false;
		if (!DXTex._ReadDDSHeader(binaryReader, out header, out header2, out useheader))
		{
			return null;
		}
		uint dwWidth = header.dwWidth;
		uint num = header.dwHeight;
		uint num2 = header.dwDepth;
		uint num3 = header.dwMipMapCount;
		if (num3 == 0)
		{
			num3 = 1u;
		}
		TEX_DIMENSION tEX_DIMENSION = (TEX_DIMENSION)0u;
		uint num4 = 1u;
		DXGI_FORMAT dXGI_FORMAT = DXGI_FORMAT.DXGI_FORMAT_UNKNOWN;
		bool flag = false;
		if (useheader)
		{
			num4 = header2.arraySize;
			dXGI_FORMAT = header2.dxgiFormat;
			tEX_DIMENSION = (TEX_DIMENSION)header2.resourceDimension;
			if (num4 == 0)
			{
				throw new Exception("ArraySize was 0! This isn't supported...");
			}
			if (dXGI_FORMAT - 111 <= DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_UINT)
			{
				throw new NotSupportedException($"{dXGI_FORMAT.ToString()} DXGI format is not supported");
			}
			if (DXTex.BitsPerPixel(dXGI_FORMAT) == 0)
			{
				throw new NotSupportedException($"{dXGI_FORMAT.ToString()} DXGI format is not supported");
			}
			switch (tEX_DIMENSION)
			{
			case TEX_DIMENSION.TEX_DIMENSION_TEXTURE1D:
				if ((header.dwFlags & DXTex.DDS_HEIGHT) != 0 && num != 1)
				{
					throw new NotSupportedException("1D texture's height wasn't 1!");
				}
				num = 1u;
				num2 = num4;
				break;
			case TEX_DIMENSION.TEX_DIMENSION_TEXTURE2D:
				if ((header2.miscFlag & 4) != 0)
				{
					num4 *= 6;
					flag = true;
				}
				num2 = num4;
				break;
			case TEX_DIMENSION.TEX_DIMENSION_TEXTURE3D:
				if ((header.dwFlags & DXTex.DDS_HEADER_FLAGS_VOLUME) == 0)
				{
					throw new ArgumentException("3D texture without volume flag!");
				}
				if (num4 > 1)
				{
					throw new ArgumentException("3D texture with ArraySize > 1!");
				}
				break;
			default:
				throw new ArgumentException("Unknown resource dimension!");
			}
		}
		else
		{
			dXGI_FORMAT = header.ddspf.GetDXGIFormat();
			if (dXGI_FORMAT == DXGI_FORMAT.DXGI_FORMAT_UNKNOWN)
			{
				throw new ArgumentException("Unknown DDS format.");
			}
			if ((header.dwFlags & DXTex.DDS_HEADER_FLAGS_VOLUME) != 0)
			{
				tEX_DIMENSION = TEX_DIMENSION.TEX_DIMENSION_TEXTURE3D;
			}
			else
			{
				if ((header.dwCaps2 & DXTex.DDS_CUBEMAP) != 0)
				{
					if ((header.dwCaps2 & DXTex.DDS_CUBEMAP_ALLFACES) != DXTex.DDS_CUBEMAP_ALLFACES)
					{
						throw new ArgumentException("Not all faces in cubemap exist!");
					}
					num4 = 6u;
					flag = true;
				}
				num2 = num4;
				tEX_DIMENSION = TEX_DIMENSION.TEX_DIMENSION_TEXTURE2D;
			}
			if (DXTex.BitsPerPixel(dXGI_FORMAT) == 0)
			{
				throw new Exception($"{dXGI_FORMAT.ToString()} DXGI format is not supported");
			}
		}
		long num5 = memoryStream.Length - memoryStream.Position;
		byte[] array = binaryReader.ReadBytes((int)num5);
		DXTex.ComputePitch(dXGI_FORMAT, (int)dwWidth, (int)num, out var _, out var slicePitch, 0u);
		long num6 = slicePitch / num;
		int num7 = (int)num;
		int num8 = (int)dwWidth;
		int num9 = 0;
		for (int i = 0; i < num3; i++)
		{
			DXTex.ComputePitch(dXGI_FORMAT, num8, num7, out var rowPitch2, out var slicePitch2, 0u);
			int num10 = DXTex.ComputeScanlines(dXGI_FORMAT, num7);
			_ = rowPitch2 * num10;
			num8 /= 2;
			num7 /= 2;
			num9 += slicePitch2;
		}
		num9 *= (int)num4;
		_ = array.Length;
		return new Texture
		{
			Width = (ushort)dwWidth,
			Height = (ushort)num,
			Depth = (ushort)num2,
			MipLevels = (byte)num3,
			Format = GetTextureFormat(dXGI_FORMAT),
			Stride = (ushort)num6,
			Data = array
		};
	}

	public static TextureFormat GetTextureFormat(DXGI_FORMAT f)
	{
		return f switch
		{
			DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM => TextureFormat.BC1, 
			DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM => TextureFormat.BC2, 
			DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM => TextureFormat.BC3, 
			DXGI_FORMAT.DXGI_FORMAT_BC4_UNORM => TextureFormat.BC4, 
			DXGI_FORMAT.DXGI_FORMAT_BC5_UNORM => TextureFormat.BC5, 
			DXGI_FORMAT.DXGI_FORMAT_BC6H_UF16 => TextureFormat.BC6H, 
			DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM => TextureFormat.BC7, 
			DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM_SRGB => TextureFormat.BC1SRGB, 
			DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM_SRGB => TextureFormat.BC2SRGB, 
			DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM_SRGB => TextureFormat.BC3SRGB, 
			DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM_SRGB => TextureFormat.BC7SRGB, 
			DXGI_FORMAT.DXGI_FORMAT_B5G5R5A1_UNORM => TextureFormat.A1R5G5B5, 
			DXGI_FORMAT.DXGI_FORMAT_A8_UNORM => TextureFormat.A8, 
			DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM => TextureFormat.A8B8G8R8, 
			DXGI_FORMAT.DXGI_FORMAT_R8_UNORM => TextureFormat.L8, 
			DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM => TextureFormat.A8R8G8B8, 
			DXGI_FORMAT.DXGI_FORMAT_B8G8R8X8_UNORM => TextureFormat.A8R8G8B8, 
			DXGI_FORMAT.DXGI_FORMAT_R8G8_UNORM => TextureFormat.R8G8U, 
			DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM_SRGB => TextureFormat.A8R8G8B8SRGB, 
			DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM_SRGB => TextureFormat.A8B8G8R8SRGB, 
			DXGI_FORMAT.DXGI_FORMAT_R11G11B10_FLOAT => TextureFormat.R11G11B10F, 
			DXGI_FORMAT.DXGI_FORMAT_R10G10B10A2_UNORM => TextureFormat.R10G10B10A2, 
			DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_FLOAT => TextureFormat.R16G16B16A16F, 
			DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_UNORM => TextureFormat.R16G16B16A16U, 
			DXGI_FORMAT.DXGI_FORMAT_R16_FLOAT => TextureFormat.R16F, 
			DXGI_FORMAT.DXGI_FORMAT_R16_UNORM => TextureFormat.R16U, 
			DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_FLOAT => TextureFormat.R32G32B32A32F, 
			DXGI_FORMAT.DXGI_FORMAT_R32_FLOAT => TextureFormat.R32F, 
			DXGI_FORMAT.DXGI_FORMAT_R32_UINT => TextureFormat.R32UI, 
			_ => TextureFormat.Unknown, 
		};
	}

	public static DXGI_FORMAT GetDXGIFormat(TextureFormat f)
	{
		return f switch
		{
			TextureFormat.BC1 => DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM, 
			TextureFormat.BC2 => DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM, 
			TextureFormat.BC3 => DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM, 
			TextureFormat.BC4 => DXGI_FORMAT.DXGI_FORMAT_BC4_UNORM, 
			TextureFormat.BC5 => DXGI_FORMAT.DXGI_FORMAT_BC5_UNORM, 
			TextureFormat.BC6H => DXGI_FORMAT.DXGI_FORMAT_BC6H_UF16, 
			TextureFormat.BC7 => DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM, 
			TextureFormat.BC1SRGB => DXGI_FORMAT.DXGI_FORMAT_BC1_UNORM_SRGB, 
			TextureFormat.BC2SRGB => DXGI_FORMAT.DXGI_FORMAT_BC2_UNORM_SRGB, 
			TextureFormat.BC3SRGB => DXGI_FORMAT.DXGI_FORMAT_BC3_UNORM_SRGB, 
			TextureFormat.BC7SRGB => DXGI_FORMAT.DXGI_FORMAT_BC7_UNORM_SRGB, 
			TextureFormat.A1R5G5B5 => DXGI_FORMAT.DXGI_FORMAT_B5G5R5A1_UNORM, 
			TextureFormat.A8 => DXGI_FORMAT.DXGI_FORMAT_A8_UNORM, 
			TextureFormat.A8B8G8R8 => DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM, 
			TextureFormat.L8 => DXGI_FORMAT.DXGI_FORMAT_R8_UNORM, 
			TextureFormat.A8R8G8B8 => DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM, 
			TextureFormat.R8G8U => DXGI_FORMAT.DXGI_FORMAT_R8G8_UNORM, 
			TextureFormat.A8B8G8R8SRGB => DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM_SRGB, 
			TextureFormat.A8R8G8B8SRGB => DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM_SRGB, 
			TextureFormat.R11G11B10F => DXGI_FORMAT.DXGI_FORMAT_R11G11B10_FLOAT, 
			TextureFormat.R10G10B10A2 => DXGI_FORMAT.DXGI_FORMAT_R10G10B10A2_UNORM, 
			TextureFormat.R16G16B16A16F => DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_FLOAT, 
			TextureFormat.R16G16B16A16U => DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_UNORM, 
			TextureFormat.R16F => DXGI_FORMAT.DXGI_FORMAT_R16_FLOAT, 
			TextureFormat.R16U => DXGI_FORMAT.DXGI_FORMAT_R16_UNORM, 
			TextureFormat.R32G32B32A32F => DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_FLOAT, 
			TextureFormat.R32F => DXGI_FORMAT.DXGI_FORMAT_R32_FLOAT, 
			TextureFormat.R32UI => DXGI_FORMAT.DXGI_FORMAT_R32_UINT, 
			_ => DXGI_FORMAT.DXGI_FORMAT_UNKNOWN, 
		};
	}

	private static ImageStruct GetImageStruct(Texture texture, DXGI_FORMAT format)
	{
		return new ImageStruct
		{
			Data = texture.Data,
			Width = texture.Width,
			Height = texture.Height,
			Depth = texture.Depth,
			MipMapLevels = texture.MipLevels,
			Format = (int)format
		};
	}

	private static Image[] GetMipmapImages(ImageStruct img, DXGI_FORMAT format)
	{
		Image[] array = new Image[img.MipMapLevels * img.Depth];
		int num = 0;
		int num2 = 1;
		int num3 = 0;
		for (int i = 0; i < img.Depth; i++)
		{
			for (int j = 0; j < img.MipMapLevels; j++)
			{
				int num4 = i * img.MipMapLevels + j;
				array[num4].width = img.Width / num2;
				array[num4].height = img.Height / num2;
				array[num4].format = format;
				array[num4].pixels = num + num3;
				DXTex.ComputePitch(array[num4].format, array[num4].width, array[num4].height, out array[num4].rowPitch, out array[num4].slicePitch, 0u);
				num3 += array[num4].slicePitch;
				num2 *= 2;
			}
			num2 = 1;
		}
		return array;
	}

	private static TexMetadata GetImageMetadata(ImageStruct img, DXGI_FORMAT format)
	{
		return new TexMetadata
		{
			width = img.Width,
			height = img.Height,
			depth = 1,
			arraySize = img.Depth,
			mipLevels = img.MipMapLevels,
			miscFlags = 0u,
			miscFlags2 = 0u,
			format = format,
			dimension = TEX_DIMENSION.TEX_DIMENSION_TEXTURE2D
		};
	}

	internal static byte[] DecompressDxt1(byte[] imageData, int width, int height)
	{
		using MemoryStream imageStream = new MemoryStream(imageData);
		return DecompressDxt1(imageStream, width, height);
	}

	internal static byte[] DecompressDxt1(Stream imageStream, int width, int height)
	{
		byte[] array = new byte[width * height * 4];
		using BinaryReader imageReader = new BinaryReader(imageStream);
		int num = (width + 3) / 4;
		int num2 = (height + 3) / 4;
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				DecompressDxt1Block(imageReader, j, i, num, width, height, array);
			}
		}
		return array;
	}

	private static void DecompressDxt1Block(BinaryReader imageReader, int x, int y, int blockCountX, int width, int height, byte[] imageData)
	{
		ushort num = imageReader.ReadUInt16();
		ushort num2 = imageReader.ReadUInt16();
		ConvertRgb565ToRgb888(num, out var r, out var g, out var b);
		ConvertRgb565ToRgb888(num2, out var r2, out var g2, out var b2);
		uint num3 = imageReader.ReadUInt32();
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				byte b3 = 0;
				byte b4 = 0;
				byte b5 = 0;
				byte b6 = byte.MaxValue;
				uint num4 = (num3 >> 2 * (4 * i + j)) & 3;
				if (num > num2)
				{
					switch (num4)
					{
					case 0u:
						b3 = r;
						b4 = g;
						b5 = b;
						break;
					case 1u:
						b3 = r2;
						b4 = g2;
						b5 = b2;
						break;
					case 2u:
						b3 = (byte)((2 * r + r2) / 3);
						b4 = (byte)((2 * g + g2) / 3);
						b5 = (byte)((2 * b + b2) / 3);
						break;
					case 3u:
						b3 = (byte)((r + 2 * r2) / 3);
						b4 = (byte)((g + 2 * g2) / 3);
						b5 = (byte)((b + 2 * b2) / 3);
						break;
					}
				}
				else
				{
					switch (num4)
					{
					case 0u:
						b3 = r;
						b4 = g;
						b5 = b;
						break;
					case 1u:
						b3 = r2;
						b4 = g2;
						b5 = b2;
						break;
					case 2u:
						b3 = (byte)((r + r2) / 2);
						b4 = (byte)((g + g2) / 2);
						b5 = (byte)((b + b2) / 2);
						break;
					case 3u:
						b3 = 0;
						b4 = 0;
						b5 = 0;
						b6 = 0;
						break;
					}
				}
				int num5 = (x << 2) + j;
				int num6 = (y << 2) + i;
				if (num5 < width && num6 < height)
				{
					int num7 = num6 * width + num5 << 2;
					imageData[num7] = b3;
					imageData[num7 + 1] = b4;
					imageData[num7 + 2] = b5;
					imageData[num7 + 3] = b6;
				}
			}
		}
	}

	internal static byte[] DecompressDxt3(byte[] imageData, int width, int height)
	{
		using MemoryStream imageStream = new MemoryStream(imageData);
		return DecompressDxt3(imageStream, width, height);
	}

	internal static byte[] DecompressDxt3(Stream imageStream, int width, int height)
	{
		byte[] array = new byte[width * height * 4];
		using BinaryReader imageReader = new BinaryReader(imageStream);
		int num = (width + 3) / 4;
		int num2 = (height + 3) / 4;
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				DecompressDxt3Block(imageReader, j, i, num, width, height, array);
			}
		}
		return array;
	}

	private static void DecompressDxt3Block(BinaryReader imageReader, int x, int y, int blockCountX, int width, int height, byte[] imageData)
	{
		byte b = imageReader.ReadByte();
		byte b2 = imageReader.ReadByte();
		byte b3 = imageReader.ReadByte();
		byte b4 = imageReader.ReadByte();
		byte b5 = imageReader.ReadByte();
		byte b6 = imageReader.ReadByte();
		byte b7 = imageReader.ReadByte();
		byte b8 = imageReader.ReadByte();
		ushort color = imageReader.ReadUInt16();
		ushort color2 = imageReader.ReadUInt16();
		ConvertRgb565ToRgb888(color, out var r, out var g, out var b9);
		ConvertRgb565ToRgb888(color2, out var r2, out var g2, out var b10);
		uint num = imageReader.ReadUInt32();
		int num2 = 0;
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				byte b11 = 0;
				byte b12 = 0;
				byte b13 = 0;
				byte b14 = 0;
				uint num3 = (num >> 2 * (4 * i + j)) & 3;
				switch (num2)
				{
				case 0:
					b14 = (byte)((b & 0xF) | ((b & 0xF) << 4));
					break;
				case 1:
					b14 = (byte)((b & 0xF0) | ((b & 0xF0) >> 4));
					break;
				case 2:
					b14 = (byte)((b2 & 0xF) | ((b2 & 0xF) << 4));
					break;
				case 3:
					b14 = (byte)((b2 & 0xF0) | ((b2 & 0xF0) >> 4));
					break;
				case 4:
					b14 = (byte)((b3 & 0xF) | ((b3 & 0xF) << 4));
					break;
				case 5:
					b14 = (byte)((b3 & 0xF0) | ((b3 & 0xF0) >> 4));
					break;
				case 6:
					b14 = (byte)((b4 & 0xF) | ((b4 & 0xF) << 4));
					break;
				case 7:
					b14 = (byte)((b4 & 0xF0) | ((b4 & 0xF0) >> 4));
					break;
				case 8:
					b14 = (byte)((b5 & 0xF) | ((b5 & 0xF) << 4));
					break;
				case 9:
					b14 = (byte)((b5 & 0xF0) | ((b5 & 0xF0) >> 4));
					break;
				case 10:
					b14 = (byte)((b6 & 0xF) | ((b6 & 0xF) << 4));
					break;
				case 11:
					b14 = (byte)((b6 & 0xF0) | ((b6 & 0xF0) >> 4));
					break;
				case 12:
					b14 = (byte)((b7 & 0xF) | ((b7 & 0xF) << 4));
					break;
				case 13:
					b14 = (byte)((b7 & 0xF0) | ((b7 & 0xF0) >> 4));
					break;
				case 14:
					b14 = (byte)((b8 & 0xF) | ((b8 & 0xF) << 4));
					break;
				case 15:
					b14 = (byte)((b8 & 0xF0) | ((b8 & 0xF0) >> 4));
					break;
				}
				num2++;
				switch (num3)
				{
				case 0u:
					b11 = r;
					b12 = g;
					b13 = b9;
					break;
				case 1u:
					b11 = r2;
					b12 = g2;
					b13 = b10;
					break;
				case 2u:
					b11 = (byte)((2 * r + r2) / 3);
					b12 = (byte)((2 * g + g2) / 3);
					b13 = (byte)((2 * b9 + b10) / 3);
					break;
				case 3u:
					b11 = (byte)((r + 2 * r2) / 3);
					b12 = (byte)((g + 2 * g2) / 3);
					b13 = (byte)((b9 + 2 * b10) / 3);
					break;
				}
				int num4 = (x << 2) + j;
				int num5 = (y << 2) + i;
				if (num4 < width && num5 < height)
				{
					int num6 = num5 * width + num4 << 2;
					imageData[num6] = b11;
					imageData[num6 + 1] = b12;
					imageData[num6 + 2] = b13;
					imageData[num6 + 3] = b14;
				}
			}
		}
	}

	internal static byte[] DecompressDxt5(byte[] imageData, int width, int height)
	{
		using MemoryStream imageStream = new MemoryStream(imageData);
		return DecompressDxt5(imageStream, width, height);
	}

	internal static byte[] DecompressDxt5(Stream imageStream, int width, int height)
	{
		byte[] array = new byte[width * height * 4];
		using BinaryReader imageReader = new BinaryReader(imageStream);
		int num = (width + 3) / 4;
		int num2 = (height + 3) / 4;
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				DecompressDxt5Block(imageReader, j, i, num, width, height, array);
			}
		}
		return array;
	}

	private static void DecompressDxt5Block(BinaryReader imageReader, int x, int y, int blockCountX, int width, int height, byte[] imageData)
	{
		byte b = imageReader.ReadByte();
		byte b2 = imageReader.ReadByte();
		ulong num = imageReader.ReadByte();
		num += (ulong)imageReader.ReadByte() << 8;
		num += (ulong)imageReader.ReadByte() << 16;
		num += (ulong)imageReader.ReadByte() << 24;
		num += (ulong)imageReader.ReadByte() << 32;
		num += (ulong)imageReader.ReadByte() << 40;
		ushort color = imageReader.ReadUInt16();
		ushort color2 = imageReader.ReadUInt16();
		ConvertRgb565ToRgb888(color, out var r, out var g, out var b3);
		ConvertRgb565ToRgb888(color2, out var r2, out var g2, out var b4);
		uint num2 = imageReader.ReadUInt32();
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				byte b5 = 0;
				byte b6 = 0;
				byte b7 = 0;
				byte b8 = byte.MaxValue;
				uint num3 = (num2 >> 2 * (4 * i + j)) & 3;
				uint num4 = (uint)((num >> 3 * (4 * i + j)) & 7);
				b8 = num4 switch
				{
					0u => b, 
					1u => b2, 
					_ => (b <= b2) ? (num4 switch
					{
						6u => (byte)0, 
						7u => byte.MaxValue, 
						_ => (byte)(((6 - num4) * b + (num4 - 1) * b2) / 5), 
					}) : ((byte)(((8 - num4) * b + (num4 - 1) * b2) / 7)), 
				};
				switch (num3)
				{
				case 0u:
					b5 = r;
					b6 = g;
					b7 = b3;
					break;
				case 1u:
					b5 = r2;
					b6 = g2;
					b7 = b4;
					break;
				case 2u:
					b5 = (byte)((2 * r + r2) / 3);
					b6 = (byte)((2 * g + g2) / 3);
					b7 = (byte)((2 * b3 + b4) / 3);
					break;
				case 3u:
					b5 = (byte)((r + 2 * r2) / 3);
					b6 = (byte)((g + 2 * g2) / 3);
					b7 = (byte)((b3 + 2 * b4) / 3);
					break;
				}
				int num5 = (x << 2) + j;
				int num6 = (y << 2) + i;
				if (num5 < width && num6 < height)
				{
					int num7 = num6 * width + num5 << 2;
					imageData[num7] = b5;
					imageData[num7 + 1] = b6;
					imageData[num7 + 2] = b7;
					imageData[num7 + 3] = b8;
				}
			}
		}
	}

	private static void ConvertRgb565ToRgb888(ushort color, out byte r, out byte g, out byte b)
	{
		int num = (color >> 11) * 255 + 16;
		r = (byte)((num / 32 + num) / 32);
		num = ((color & 0x7E0) >> 5) * 255 + 32;
		g = (byte)((num / 64 + num) / 64);
		num = (color & 0x1F) * 255 + 16;
		b = (byte)((num / 32 + num) / 32);
	}

	private static void ConvertBgra5551ToRgba8(ushort color, out byte r, out byte g, out byte b, out byte a)
	{
		int num = ((color >> 11) & 0x1F) * 255 + 16;
		r = (byte)((num / 32 + num) / 32);
		num = ((color >> 6) & 0x1F) * 255 + 32;
		g = (byte)((num / 32 + num) / 32);
		num = ((color >> 1) & 0x1F) * 255 + 16;
		b = (byte)((num / 32 + num) / 32);
		a = (byte)((color & 1) * 255);
	}

	internal static byte[] DecompressBC4(byte[] imageData, int width, int height)
	{
		using MemoryStream imageStream = new MemoryStream(imageData);
		return DecompressBC4(imageStream, width, height);
	}

	internal static byte[] DecompressBC4(Stream imageStream, int width, int height)
	{
		byte[] array = new byte[width * height * 4];
		using BinaryReader imageReader = new BinaryReader(imageStream);
		int num = (width + 3) / 4;
		int num2 = (height + 3) / 4;
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				DecompressBC4Block(imageReader, j, i, num, width, height, array);
			}
		}
		return array;
	}

	private static void DecompressBC4Block(BinaryReader imageReader, int x, int y, int blockCountX, int width, int height, byte[] imageData)
	{
		byte b = imageReader.ReadByte();
		byte b2 = imageReader.ReadByte();
		ulong num = imageReader.ReadByte();
		num += (ulong)imageReader.ReadByte() << 8;
		num += (ulong)imageReader.ReadByte() << 16;
		num += (ulong)imageReader.ReadByte() << 24;
		num += (ulong)imageReader.ReadByte() << 32;
		num += (ulong)imageReader.ReadByte() << 40;
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				byte b3 = byte.MaxValue;
				uint num2 = (uint)((num >> 3 * (4 * i + j)) & 7);
				b3 = num2 switch
				{
					0u => b, 
					1u => b2, 
					_ => (b <= b2) ? (num2 switch
					{
						6u => (byte)0, 
						7u => byte.MaxValue, 
						_ => (byte)(((6 - num2) * b + (num2 - 1) * b2) / 5), 
					}) : ((byte)(((8 - num2) * b + (num2 - 1) * b2) / 7)), 
				};
				int num3 = (x << 2) + j;
				int num4 = (y << 2) + i;
				if (num3 < width && num4 < height)
				{
					int num5 = num4 * width + num3 << 2;
					imageData[num5] = b3;
					imageData[num5 + 1] = 0;
					imageData[num5 + 2] = 0;
					imageData[num5 + 3] = byte.MaxValue;
				}
			}
		}
	}

	internal static byte[] DecompressBC5(byte[] imageData, int width, int height)
	{
		using MemoryStream imageStream = new MemoryStream(imageData);
		return DecompressBC5(imageStream, width, height);
	}

	internal static byte[] DecompressBC5(Stream imageStream, int width, int height)
	{
		byte[] array = new byte[width * height * 4];
		using BinaryReader imageReader = new BinaryReader(imageStream);
		int num = (width + 3) / 4;
		int num2 = (height + 3) / 4;
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				DecompressBC5Block(imageReader, j, i, num, width, height, array);
			}
		}
		return array;
	}

	private static void DecompressBC5Block(BinaryReader imageReader, int x, int y, int blockCountX, int width, int height, byte[] imageData)
	{
		byte b = imageReader.ReadByte();
		byte b2 = imageReader.ReadByte();
		ulong num = imageReader.ReadByte();
		num += (ulong)imageReader.ReadByte() << 8;
		num += (ulong)imageReader.ReadByte() << 16;
		num += (ulong)imageReader.ReadByte() << 24;
		num += (ulong)imageReader.ReadByte() << 32;
		num += (ulong)imageReader.ReadByte() << 40;
		imageReader.ReadByte();
		imageReader.ReadByte();
		ulong num2 = imageReader.ReadByte();
		num2 += (ulong)imageReader.ReadByte() << 8;
		num2 += (ulong)imageReader.ReadByte() << 16;
		num2 += (ulong)imageReader.ReadByte() << 24;
		num2 += (ulong)imageReader.ReadByte() << 32;
		num2 += (ulong)imageReader.ReadByte() << 40;
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				byte b3 = byte.MaxValue;
				uint num3 = (uint)((num >> 3 * (4 * i + j)) & 7);
				switch (num3)
				{
				case 0u:
					b3 = b;
					break;
				case 1u:
					b3 = b2;
					break;
				default:
					if (b > b2)
					{
						b3 = (byte)(((8 - num3) * b + (num3 - 1) * b2) / 7);
						break;
					}
					switch (num3)
					{
					case 6u:
						b3 = 0;
						break;
					case 7u:
						b3 = byte.MaxValue;
						break;
					default:
						b3 = (byte)(((6 - num3) * b + (num3 - 1) * b2) / 5);
						break;
					}
					break;
				}
				byte b4 = byte.MaxValue;
				uint num4 = (uint)((num2 >> 3 * (4 * i + j)) & 7);
				b3 = num4 switch
				{
					0u => b, 
					1u => b2, 
					_ => (b <= b2) ? (num4 switch
					{
						6u => (byte)0, 
						7u => byte.MaxValue, 
						_ => (byte)(((6 - num4) * b + (num4 - 1) * b2) / 5), 
					}) : ((byte)(((8 - num4) * b + (num4 - 1) * b2) / 7)), 
				};
				int num5 = (x << 2) + j;
				int num6 = (y << 2) + i;
				if (num5 < width && num6 < height)
				{
					int num7 = num6 * width + num5 << 2;
					imageData[num7] = b3;
					imageData[num7 + 1] = b4;
					imageData[num7 + 2] = 0;
					imageData[num7 + 3] = byte.MaxValue;
				}
			}
		}
	}

	internal static byte[] DecompressBC6(byte[] imageData, int width, int height)
	{
		using MemoryStream imageStream = new MemoryStream(imageData);
		return DecompressBC6(imageStream, width, height);
	}

	internal static byte[] DecompressBC6(Stream imageStream, int width, int height)
	{
		byte[] array = new byte[width * height * 4];
		using BinaryReader imageReader = new BinaryReader(imageStream);
		int num = (width + 3) / 4;
		int num2 = (height + 3) / 4;
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				DecompressBC6Block(imageReader, j, i, num, width, height, array);
			}
		}
		return array;
	}

	private static void DecompressBC6Block(BinaryReader imageReader, int x, int y, int blockCountX, int width, int height, byte[] imageData)
	{
	}

	internal static byte[] DecompressBC7(byte[] imageData, int width, int height)
	{
		using MemoryStream imageStream = new MemoryStream(imageData);
		return DecompressBC7(imageStream, width, height);
	}

	internal static byte[] DecompressBC7(Stream imageStream, int width, int height)
	{
		byte[] array = new byte[width * height * 4];
		using BinaryReader imageReader = new BinaryReader(imageStream);
		int num = (width + 3) / 4;
		int num2 = (height + 3) / 4;
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				DecompressBC7Block(imageReader, j, i, num, width, height, array);
			}
		}
		return array;
	}

	private static void DecompressBC7Block(BinaryReader imageReader, int x, int y, int blockCountX, int width, int height, byte[] imageData)
	{
		ulong b0 = imageReader.ReadUInt64();
		ulong b1 = imageReader.ReadUInt64();
		int bit = 0;
		while (bit < 128 && readBit(ref bit) == 0)
		{
		}
		byte b2 = (byte)(bit - 1);
		if (b2 >= 8)
		{
			return;
		}
		byte b3 = BC7_Partitions[b2];
		byte num = BC7_PartitionBits[b2];
		byte num2 = BC7_RotationBits[b2];
		byte num3 = BC7_IndexModeBits[b2];
		byte b4 = BC7_IndexPrec[b2];
		byte b5 = BC7_IndexPrec2[b2];
		LDRColour lDRColour = BC7_RGBAPrec[b2];
		LDRColour rgbaPrec = BC7_RGBAPrecWithP[b2];
		byte b6 = BC7_PBits[b2];
		byte b7 = (byte)(b3 + 1 << 1);
		int bit2 = b2 + 1;
		byte b8 = readBits(ref bit2, num);
		byte b9 = readBits(ref bit2, num2);
		byte b10 = readBits(ref bit2, num3);
		BC7_TempData1 bC7_TempData = default;
		uint value = 0u;
		BC7_TempData2 bC7_TempData2 = default;
		BC7_TempData2 bC7_TempData3 = default;
		for (int i = 0; i < b7; i++)
		{
			bC7_TempData.SetR(i, readBits(ref bit2, lDRColour.R));
		}
		for (int j = 0; j < b7; j++)
		{
			bC7_TempData.SetG(j, readBits(ref bit2, lDRColour.G));
		}
		for (int k = 0; k < b7; k++)
		{
			bC7_TempData.SetB(k, readBits(ref bit2, lDRColour.B));
		}
		for (int l = 0; l < b7; l++)
		{
			bC7_TempData.SetA(l, (lDRColour.A > 0) ? readBits(ref bit2, lDRColour.A) : byte.MaxValue);
		}
		for (int m = 0; m < b6; m++)
		{
			value |= (uint)readBit(ref bit2) << m;
		}
		if (b6 != 0)
		{
			for (int n = 0; n < b7; n++)
			{
				int bit3 = n * b6 / b7;
				uint num4 = (BitUtil.IsBitSet(value, bit3) ? 1u : 0u);
				for (int num5 = 0; num5 < 4; num5++)
				{
					if (lDRColour.Get(num5) != rgbaPrec.Get(num5))
					{
						uint num6 = (uint)(bC7_TempData.Get(n, num5) << 1) | num4;
						bC7_TempData.Set(n, num5, (byte)num6);
					}
				}
			}
		}
		for (int num7 = 0; num7 < b7; num7++)
		{
			LDRColour v = unquantize(bC7_TempData.Get(num7), rgbaPrec);
			bC7_TempData.Set(num7, v);
		}
		for (int num8 = 0; num8 < 16; num8++)
		{
			int num9 = (isFixUpOffset(b3, b8, num8) ? (b4 - 1) : b4);
			byte v2 = readBits(ref bit2, num9);
			bC7_TempData2.Set(num8, v2);
		}
		if (b5 != 0)
		{
			for (int num10 = 0; num10 < 16; num10++)
			{
				int num11 = ((num10 != 0) ? b5 : (b5 - 1));
				byte v3 = readBits(ref bit2, num11);
				bC7_TempData3.Set(num10, v3);
			}
		}
		for (int num12 = 0; num12 < 16; num12++)
		{
			int num13 = BC7_PartitionTable[b3, b8, num12] << 1;
			int i2 = num13 + 1;
			LDRColour c = bC7_TempData.Get(num13);
			LDRColour c2 = bC7_TempData.Get(i2);
			byte b11 = bC7_TempData2.Get(num12);
			byte b12 = bC7_TempData3.Get(num12);
			LDRColour lDRColour2;
			if (b5 != 0)
			{
				lDRColour2 = ((b10 != 0) ? interpolate(c, c2, b12, b11, b5, b4) : interpolate(c, c2, b11, b12, b4, b5));
			}
			else
			{
				lDRColour2 = interpolate(c, c2, b11, b11, b4, b4);
			}
			switch (b9)
			{
			case 1:
			{
				byte b13 = lDRColour2.R;
				lDRColour2.R = lDRColour2.A;
				lDRColour2.A = b13;
				break;
			}
			case 2:
			{
				byte b13 = lDRColour2.G;
				lDRColour2.G = lDRColour2.A;
				lDRColour2.A = b13;
				break;
			}
			case 3:
			{
				byte b13 = lDRColour2.B;
				lDRColour2.B = lDRColour2.A;
				lDRColour2.A = b13;
				break;
			}
			}
			int num14 = num12 % 4;
			int num15 = num12 / 4;
			int num16 = (x << 2) + num14;
			int num17 = ((y << 2) + num15) * width + num16 << 2;
			imageData[num17] = lDRColour2.R;
			imageData[num17 + 1] = lDRColour2.G;
			imageData[num17 + 2] = lDRColour2.B;
			imageData[num17 + 3] = lDRColour2.A;
		}
		static LDRColour interpolate(LDRColour lDRColour3, LDRColour lDRColour4, int wc, int wa, int wcprec, int waprec)
		{
			LDRColour result = default;
			int[] array = null;
			switch (wcprec)
			{
			case 2:
				array = BC7_Weights2;
				break;
			case 3:
				array = BC7_Weights3;
				break;
			case 4:
				array = BC7_Weights4;
				break;
			}
			if (array != null)
			{
				uint num18 = (uint)array[wc];
				uint num19 = 64 - num18;
				result.R = (byte)(lDRColour3.R * num19 + lDRColour4.R * num18 + 32 >> 6);
				result.G = (byte)(lDRColour3.G * num19 + lDRColour4.G * num18 + 32 >> 6);
				result.B = (byte)(lDRColour3.B * num19 + lDRColour4.B * num18 + 32 >> 6);
			}
			int[] array2 = null;
			switch (waprec)
			{
			case 2:
				array2 = BC7_Weights2;
				break;
			case 3:
				array2 = BC7_Weights3;
				break;
			case 4:
				array2 = BC7_Weights4;
				break;
			}
			if (array2 != null)
			{
				uint num20 = (uint)array2[wa];
				uint num21 = 64 - num20;
				result.A = (byte)(lDRColour3.A * num21 + lDRColour4.A * num20 + 32 >> 6);
			}
			return result;
		}
		static bool isFixUpOffset(int partitions, int shape, int offset)
		{
			for (int num18 = 0; num18 <= partitions; num18++)
			{
				if (offset == BC7_FixUp[partitions, shape, num18])
				{
					return true;
				}
			}
			return false;
		}
		byte readBit(ref int reference)
		{
			if (reference < 128)
			{
				byte result = ((reference < 64) ? ((byte)((b0 >> reference) & 1)) : ((byte)((b1 >> reference - 64) & 1)));
				reference++;
				return result;
			}
			return 0;
		}
		byte readBits(ref int reference, int num18)
		{
			if (num18 <= 0)
			{
				return 0;
			}
			if (num18 > 8)
			{
				return 0;
			}
			if (reference + num18 <= 128)
			{
				int num19 = reference - 64;
				uint num20 = (uint)((1 << num18) - 1);
				byte b14 = (byte)((reference > 63) ? 0 : ((b0 >> reference) & num20));
				byte b15 = (byte)((num19 > 63) ? 0 : (((num19 > 0) ? (b1 >> num19) : (b1 << -num19)) & num20));
				byte result = (byte)(b14 | b15);
				reference += num18;
				return result;
			}
			reference += num18;
			return 0;
		}
		static LDRColour unquantize(LDRColour lDRColour3, LDRColour lDRColour4)
		{
			return new LDRColour
			{
				R = unquantizeByte(lDRColour3.R, lDRColour4.R),
				G = unquantizeByte(lDRColour3.G, lDRColour4.G),
				B = unquantizeByte(lDRColour3.B, lDRColour4.B),
				A = ((lDRColour4.A > 0) ? unquantizeByte(lDRColour3.A, lDRColour4.A) : byte.MaxValue)
			};
		}
		static byte unquantizeByte(byte comp, int prec)
		{
			int num18 = comp << 8 - prec;
			return (byte)(num18 | (num18 >>> prec));
		}
	}

	private static byte[] ConvertA8ToRGBA8(byte[] imgdata, int w, int h)
	{
		byte[] array = new byte[w * h * 4];
		int num = array.Length - 3;
		for (int i = 0; i < imgdata.Length; i++)
		{
			byte b = imgdata[i];
			int num2 = i * 4;
			if (num2 < num)
			{
				array[num2] = b;
				array[num2 + 1] = b;
				array[num2 + 2] = b;
				array[num2 + 3] = byte.MaxValue;
			}
		}
		return array;
	}

	private static byte[] ConvertR8ToRGBA8(byte[] imgdata, int w, int h)
	{
		byte[] array = new byte[w * h * 4];
		int num = array.Length - 3;
		for (int i = 0; i < imgdata.Length; i++)
		{
			byte b = imgdata[i];
			int num2 = i * 4;
			if (num2 < num)
			{
				array[num2] = b;
				array[num2 + 1] = 0;
				array[num2 + 2] = 0;
				array[num2 + 3] = byte.MaxValue;
			}
		}
		return array;
	}

	private static byte[] ConvertR8G8ToRGBA8(byte[] imgdata, int w, int h)
	{
		byte[] array = new byte[w * h * 4];
		int num = array.Length - 3;
		for (int i = 0; i < imgdata.Length; i += 2)
		{
			byte b = imgdata[i];
			byte b2 = imgdata[i + 1];
			int num2 = i * 2;
			if (num2 < num)
			{
				array[num2] = b;
				array[num2 + 1] = b2;
				array[num2 + 2] = 0;
				array[num2 + 3] = byte.MaxValue;
			}
		}
		return array;
	}

	private static byte[] ConvertBGR5A1ToRGBA8(byte[] imgdata, int w, int h)
	{
		byte[] array = new byte[w * h * 4];
		int num = array.Length - 3;
		for (int i = 0; i < imgdata.Length; i += 2)
		{
			byte b = imgdata[i];
			ushort color = (ushort)(imgdata[i + 1] * 255 + b);
			int num2 = i * 2;
			if (num2 < num)
			{
				ConvertBgra5551ToRgba8(color, out array[num2], out array[num2 + 1], out array[num2 + 2], out array[num2 + 3]);
			}
		}
		return array;
	}

	private static byte[] ConvertRGB10A2ToRGBA8(byte[] imgdata, int w, int h)
	{
		byte[] array = new byte[w * h * 4];
		int num = array.Length - 3;
		for (int i = 0; i < imgdata.Length; i += 4)
		{
			byte b = imgdata[i];
			byte b2 = imgdata[i + 1];
			byte b3 = imgdata[i + 2];
			uint num2 = (uint)((imgdata[i + 3] << 24) + (b3 << 16) + (b2 << 8) + b);
			int num3 = i;
			if (num3 < num)
			{
				array[num3] = (byte)((float)(num2 & 0x3FF) / 1023f * 255f);
				array[num3 + 1] = (byte)((float)((num2 >> 10) & 0x3FF) / 1023f * 255f);
				array[num3 + 2] = (byte)((float)((num2 >> 20) & 0x3FF) / 1023f * 255f);
				array[num3 + 3] = (byte)((float)((num2 >> 30) & 3) / 3f * 255f);
			}
		}
		return array;
	}

	private static byte[] ConvertRGBA16ToRGBA8(byte[] imgdata, int w, int h)
	{
		byte[] array = new byte[w * h * 4];
		int num = array.Length - 3;
		for (int i = 0; i < imgdata.Length; i += 8)
		{
			int num2 = i / 2;
			if (num2 < num)
			{
				for (int j = 0; j < 4; j++)
				{
					int num3 = i + j * 2;
					byte b = imgdata[num3];
					ushort num4 = (ushort)((imgdata[num3 + 1] << 8) + b);
					array[num2 + j] = (byte)((float)(int)num4 / 65535f * 255f);
				}
			}
		}
		return array;
	}

	private static byte[] ConvertR16ToRGBA8(byte[] imgdata, int w, int h)
	{
		byte[] array = new byte[w * h * 4];
		int num = array.Length - 3;
		for (int i = 0; i < imgdata.Length; i += 2)
		{
			int num2 = i * 2;
			if (num2 < num)
			{
				byte b = imgdata[i];
				array[num2 + 2] = (array[num2 + 1] = (array[num2] = (byte)((float)(int)(ushort)((imgdata[i + 1] << 8) + b) / 65535f * 255f)));
				array[num2 + 3] = byte.MaxValue;
			}
		}
		return array;
	}

	private static byte[] ConvertRGBA32FToRGBA8(byte[] imgdata, int w, int h)
	{
		byte[] array = new byte[w * h * 4];
		int num = array.Length - 3;
		for (int i = 0; i < imgdata.Length; i += 16)
		{
			int num2 = i / 4;
			if (num2 < num)
			{
				for (int j = 0; j < 4; j++)
				{
					int i2 = i + j * 4;
					float val = BufferUtil.ReadSingle(imgdata, i2);
					array[num2 + j] = (byte)(Math.Min(val, 1f) * 255f);
				}
			}
		}
		return array;
	}

	private static byte[] ConvertR11G11B10FToRGBA8(byte[] imgdata, int w, int h)
	{
		byte[] array = new byte[w * h * 4];
		for (int i = 0; i < imgdata.Length; i += 4)
		{
			uint num = BufferUtil.ReadUint(imgdata, i);
			float num2 = (float)(num & 0x7FF) / 2047f;
			float num3 = (float)((num >> 11) & 0x7FF) / 2047f;
			float num4 = (float)((num >> 22) & 0x3FF) / 1023f;
			array[i] = (byte)(num2 * 255f);
			array[i + 1] = (byte)(num3 * 255f);
			array[i + 2] = (byte)(num4 * 255f);
			array[i + 3] = byte.MaxValue;
		}
		return array;
	}

	private static bool IsPowerOfTwo(uint n)
	{
		if (n == 0)
		{
			return false;
		}
		return (n & (n - 1)) == 0;
	}

	public static bool CanGenerateMips(Texture tex)
	{
		if (tex == null)
		{
			return false;
		}
		if (tex.MipLevels > 1)
		{
			return false;
		}
		if (!IsPowerOfTwo(tex.Width))
		{
			return false;
		}
		if (!IsPowerOfTwo(tex.Height))
		{
			return false;
		}
		return tex.Format switch
		{
			TextureFormat.A8 => true, 
			TextureFormat.L8 => true, 
			TextureFormat.A8B8G8R8 => true, 
			TextureFormat.A8R8G8B8 => true, 
			TextureFormat.A8B8G8R8SRGB => true, 
			TextureFormat.A8R8G8B8SRGB => true, 
			_ => false, 
		};
	}

	public static void GenerateMips(Texture tex)
	{
		if (tex == null)
		{
			return;
		}
		if (tex.MipLevels > 1)
		{
			throw new Exception("Couldn't generate mips: Texture already has mips!");
		}
		if (!IsPowerOfTwo(tex.Width))
		{
			throw new Exception("Couldn't generate mips: Texture width isn't a power of two!");
		}
		if (!IsPowerOfTwo(tex.Height))
		{
			throw new Exception("Couldn't generate mips: Texture height isn't a power of two!");
		}
		int num = 4;
		int num2 = 4;
		int num3 = 63;
		num = tex.Format switch
		{
			TextureFormat.A8 => 1, 
			TextureFormat.L8 => 1, 
			TextureFormat.A8B8G8R8 => 4, 
			TextureFormat.A8R8G8B8 => 4, 
			TextureFormat.A8B8G8R8SRGB => 4, 
			TextureFormat.A8R8G8B8SRGB => 4, 
			_ => throw new Exception($"Generating mips is not supported for {tex.Format} format."), 
		};
		ushort width = tex.Width;
		ushort height = tex.Height;
		byte[] data = tex.Data;
		List<byte[]> list = new List<byte[]> { data };
		byte[] array = data;
		uint num4 = width;
		uint num5 = height;
		uint num6 = (uint)data.Length;
		while (true)
		{
			int num7 = (int)num4 * num;
			num4 /= 2;
			num5 /= 2;
			if (num4 < num2 || num5 < num2)
			{
				break;
			}
			uint num8 = num4 * num5;
			uint num9 = num8 * (uint)num;
			byte[] array2 = new byte[num9];
			for (int i = 0; i < num8; i++)
			{
				int num10 = i * num;
				int num11 = i % (int)num4;
				int num12 = i / (int)num4;
				int num13 = num11 * num * 2 + num12 * num7 * 2;
				switch (num)
				{
				case 1:
				{
					byte b = array[num13];
					byte b2 = array[num13 + 1];
					byte b3 = array[num7 + num13];
					byte b4 = array[num7 + num13 + 1];
					array2[num10] = (byte)Math.Max(0, Math.Min(255, (b + b2 + b3 + b4) / 4));
					break;
				}
				case 4:
				{
					LDRColour lDRColour = BufferUtil.ReadStruct<LDRColour>(array, num13);
					LDRColour lDRColour2 = BufferUtil.ReadStruct<LDRColour>(array, num13 + 4);
					LDRColour lDRColour3 = BufferUtil.ReadStruct<LDRColour>(array, num7 + num13);
					LDRColour lDRColour4 = BufferUtil.ReadStruct<LDRColour>(array, num7 + num13 + 4);
					uint num14 = (uint)(lDRColour.A + lDRColour2.A + lDRColour3.A + lDRColour4.A);
					if (num14 >= 1020)
					{
						array2[num10] = (byte)(((lDRColour.R + lDRColour2.R + lDRColour3.R + lDRColour4.R) / 4) & 0xFF);
						array2[num10 + 1] = (byte)(((lDRColour.G + lDRColour2.G + lDRColour3.G + lDRColour4.G) / 4) & 0xFF);
						array2[num10 + 2] = (byte)(((lDRColour.B + lDRColour2.B + lDRColour3.B + lDRColour4.B) / 4) & 0xFF);
						array2[num10 + 3] = byte.MaxValue;
						break;
					}
					uint num15 = 0u;
					uint num16 = 0u;
					uint num17 = 0u;
					uint num18 = num14 / 4;
					uint num19 = 0u;
					if (lDRColour.A > num3)
					{
						num15 += lDRColour.R;
						num16 += lDRColour.G;
						num17 += lDRColour.B;
						num19++;
					}
					if (lDRColour2.A > num3)
					{
						num15 += lDRColour2.R;
						num16 += lDRColour2.G;
						num17 += lDRColour2.B;
						num19++;
					}
					if (lDRColour3.A > num3)
					{
						num15 += lDRColour3.R;
						num16 += lDRColour3.G;
						num17 += lDRColour3.B;
						num19++;
					}
					if (lDRColour4.A > num3)
					{
						num15 += lDRColour4.R;
						num16 += lDRColour4.G;
						num17 += lDRColour4.B;
						num19++;
					}
					switch (num19)
					{
					case 0u:
						num15 = (uint)(lDRColour.R + lDRColour2.R + lDRColour3.R + lDRColour4.R) / 4u;
						num16 = (uint)(lDRColour.G + lDRColour2.G + lDRColour3.G + lDRColour4.G) / 4u;
						num17 = (uint)(lDRColour.B + lDRColour2.B + lDRColour3.B + lDRColour4.B) / 4u;
						num18 = 0u;
						break;
					default:
						num15 /= num19;
						num16 /= num19;
						num17 /= num19;
						break;
					case 1u:
						break;
					}
					array2[num10] = (byte)(num15 & 0xFF);
					array2[num10 + 1] = (byte)(num16 & 0xFF);
					array2[num10 + 2] = (byte)(num17 & 0xFF);
					array2[num10 + 3] = (byte)(num18 & 0xFF);
					break;
				}
				}
			}
			list.Add(array2);
			num6 += num9;
			array = array2;
		}
		byte[] data2 = ConcatenateMips(list);
		tex.MipLevels = (byte)list.Count;
		tex.Data = data2;
	}

	private static BC1Block CompressBC1Block(HDRColour[] src, bool colourKey, float threshold)
	{
		uint num3;
		if (colourKey)
		{
			uint num = 0u;
			for (int i = 0; i < 16; i++)
			{
				if (src[i].A <= threshold)
				{
					num++;
				}
			}
			int num2;
			switch (num)
			{
			case 16u:
				return new BC1Block(0, ushort.MaxValue, uint.MaxValue);
			case 0u:
				num2 = 4;
				break;
			default:
				num2 = 3;
				break;
			}
			num3 = (uint)num2;
		}
		else
		{
			num3 = 4u;
		}
		BC1_TempData points = default;
		for (int j = 0; j < 16; j++)
		{
			HDRColour v = new HDRColour
			{
				R = (float)(int)(src[j].R * 31f + 0.5f) * (1f / 31f) * BC1_Luminance.R,
				G = (float)(int)(src[j].G * 63f + 0.5f) * (1f / 63f) * BC1_Luminance.G,
				B = (float)(int)(src[j].B * 31f + 0.5f) * (1f / 31f) * BC1_Luminance.B,
				A = 1f
			};
			points.Set(j, ref v);
		}
		BC1_OptimiseRGB(out var pX, out var pY, ref points, num3);
		HDRColour c = default;
		HDRColour c2 = default;
		c.R = pX.R * BC1_LuminanceInv.R;
		c.G = pX.G * BC1_LuminanceInv.G;
		c.B = pX.B * BC1_LuminanceInv.B;
		c.A = pX.A;
		c2.R = pY.R * BC1_LuminanceInv.R;
		c2.G = pY.G * BC1_LuminanceInv.G;
		c2.B = pY.B * BC1_LuminanceInv.B;
		c2.A = pY.A;
		ushort num4 = BC1_Encode565(ref c);
		ushort num5 = BC1_Encode565(ref c2);
		if (num3 == 4 && num4 == num5)
		{
			return new BC1Block(num4, num5, 0u);
		}
		BC1_Decode565(ref c, num4);
		BC1_Decode565(ref c2, num5);
		pX.R = c.R * BC1_Luminance.R;
		pX.G = c.G * BC1_Luminance.G;
		pX.B = c.B * BC1_Luminance.B;
		pY.R = c2.R * BC1_Luminance.R;
		pY.G = c2.G * BC1_Luminance.G;
		pY.B = c2.B * BC1_Luminance.B;
		BC1_TempData bC1_TempData = default;
		BC1Block result = default;
		if (num3 == 3 == num4 <= num5)
		{
			result.RGB0 = num4;
			result.RGB1 = num5;
			bC1_TempData.Set(0, ref pX);
			bC1_TempData.Set(1, ref pY);
		}
		else
		{
			result.RGB0 = num5;
			result.RGB1 = num4;
			bC1_TempData.Set(0, ref pY);
			bC1_TempData.Set(1, ref pX);
		}
		uint[] array = ((num3 != 3) ? BC1_pSteps4 : BC1_pSteps3);
		HDRColour hDRColour = default;
		HDRColour hDRColour2 = bC1_TempData.Get(0);
		HDRColour hDRColour3 = bC1_TempData.Get(1);
		hDRColour.R = hDRColour3.R - hDRColour2.R;
		hDRColour.G = hDRColour3.G - hDRColour2.G;
		hDRColour.B = hDRColour3.B - hDRColour2.B;
		hDRColour.A = 0f;
		float num6 = num3 - 1;
		float num7 = ((num4 != num5) ? (num6 / (hDRColour.R * hDRColour.R + hDRColour.G * hDRColour.G + hDRColour.B * hDRColour.B)) : 0f);
		hDRColour.R *= num7;
		hDRColour.G *= num7;
		hDRColour.B *= num7;
		uint num8 = 0u;
		for (int k = 0; k < 16; k++)
		{
			if (num3 == 3 && src[k].A <= threshold)
			{
				num8 = 0xC0000000u | (num8 >> 2);
				continue;
			}
			HDRColour hDRColour4 = new HDRColour
			{
				R = src[k].R * BC1_Luminance.R,
				G = src[k].G * BC1_Luminance.G,
				B = src[k].B * BC1_Luminance.B,
				A = 1f
			};
			float num9 = (hDRColour4.R - hDRColour2.R) * hDRColour.R + (hDRColour4.G - hDRColour2.G) * hDRColour.G + (hDRColour4.B - hDRColour2.B) * hDRColour.B;
			uint num10 = ((!(num9 <= 0f)) ? ((num9 >= num6) ? 1u : array[(uint)(num9 + 0.5f)]) : 0u);
			num8 = (num10 << 30) | (num8 >> 2);
		}
		result.Bitmap = num8;
		return result;
	}

	private static void BC1_OptimiseRGB(out HDRColour pX, out HDRColour pY, ref BC1_TempData points, uint steps)
	{
		float[] array = ((steps == 3) ? BC1_pC3 : BC1_pC4);
		float[] array2 = ((steps == 3) ? BC1_pD3 : BC1_pD4);
		HDRColour bC1_Luminance = BC1_Luminance;
		HDRColour hDRColour = new HDRColour(0f, 0f, 0f, 1f);
		for (int i = 0; i < 16; i++)
		{
			HDRColour hDRColour2 = points.Get(i);
			if (hDRColour2.R < bC1_Luminance.R)
			{
				bC1_Luminance.R = hDRColour2.R;
			}
			if (hDRColour2.G < bC1_Luminance.G)
			{
				bC1_Luminance.G = hDRColour2.G;
			}
			if (hDRColour2.B < bC1_Luminance.B)
			{
				bC1_Luminance.B = hDRColour2.B;
			}
			if (hDRColour2.R > hDRColour.R)
			{
				hDRColour.R = hDRColour2.R;
			}
			if (hDRColour2.G > hDRColour.G)
			{
				hDRColour.G = hDRColour2.G;
			}
			if (hDRColour2.B > hDRColour.B)
			{
				hDRColour.B = hDRColour2.B;
			}
		}
		HDRColour hDRColour3 = new HDRColour(hDRColour.R - bC1_Luminance.R, hDRColour.G - bC1_Luminance.G, hDRColour.B - bC1_Luminance.B, 0f);
		float num = hDRColour3.R * hDRColour3.R + hDRColour3.G * hDRColour3.G + hDRColour3.B * hDRColour3.B;
		if (num < 1.1754944E-38f)
		{
			pX = new HDRColour(bC1_Luminance.R, bC1_Luminance.G, bC1_Luminance.B, 1f);
			pY = new HDRColour(hDRColour.R, hDRColour.G, hDRColour.B, 1f);
			return;
		}
		float num2 = 1f / num;
		HDRColour hDRColour4 = new HDRColour(hDRColour3.R * num2, hDRColour3.G * num2, hDRColour3.B * num2, 0f);
		HDRColour hDRColour5 = new HDRColour((bC1_Luminance.R + hDRColour.R) * 0.5f, (bC1_Luminance.G + hDRColour.G) * 0.5f, (bC1_Luminance.B + hDRColour.B) * 0.5f, 0f);
		HDRColour hDRColour6 = default;
		for (int j = 0; j < 16; j++)
		{
			HDRColour hDRColour7 = points.Get(j);
			HDRColour hDRColour8 = new HDRColour
			{
				R = (hDRColour7.R - hDRColour5.R) * hDRColour4.R,
				G = (hDRColour7.G - hDRColour5.G) * hDRColour4.G,
				B = (hDRColour7.B - hDRColour5.B) * hDRColour4.B,
				A = 0f
			};
			float num3 = hDRColour8.R + hDRColour8.G + hDRColour8.B;
			hDRColour6.R += num3 * num3;
			num3 = hDRColour8.R + hDRColour8.G - hDRColour8.B;
			hDRColour6.G += num3 * num3;
			num3 = hDRColour8.R - hDRColour8.G + hDRColour8.B;
			hDRColour6.B += num3 * num3;
			num3 = hDRColour8.R - hDRColour8.G - hDRColour8.B;
			hDRColour6.A += num3 * num3;
		}
		float num4 = hDRColour6.R;
		int num5 = 0;
		for (int k = 1; k < 4; k++)
		{
			float num6 = hDRColour6.Get(k);
			if (num6 > num4)
			{
				num4 = num6;
				num5 = k;
			}
		}
		if ((num5 & 2) != 0)
		{
			float g = bC1_Luminance.G;
			bC1_Luminance.G = hDRColour.G;
			hDRColour.G = g;
		}
		if ((num5 & 1) != 0)
		{
			float b = bC1_Luminance.B;
			bC1_Luminance.B = hDRColour.B;
			hDRColour.B = b;
		}
		if (num < 1f / 4096f)
		{
			pX = new HDRColour(bC1_Luminance.R, bC1_Luminance.G, bC1_Luminance.B, 1f);
			pY = new HDRColour(hDRColour.R, hDRColour.G, hDRColour.B, 1f);
			return;
		}
		float num7 = steps - 1;
		for (int l = 0; l < 8; l++)
		{
			BC1_TempData bC1_TempData = default;
			for (int m = 0; m < steps; m++)
			{
				float num8 = array[m];
				float num9 = array2[m];
				HDRColour v = new HDRColour(bC1_Luminance.R * num8 + hDRColour.R * num9, bC1_Luminance.G * num8 + hDRColour.G * num9, bC1_Luminance.B * num8 + hDRColour.B * num9, 1f);
				bC1_TempData.Set(m, ref v);
			}
			hDRColour4.R = hDRColour.R - bC1_Luminance.R;
			hDRColour4.G = hDRColour.G - bC1_Luminance.G;
			hDRColour4.B = hDRColour.B - bC1_Luminance.B;
			float num10 = hDRColour4.R * hDRColour4.R + hDRColour4.G * hDRColour4.G + hDRColour4.B * hDRColour4.B;
			if (num10 < 1f / 4096f)
			{
				break;
			}
			float num11 = num7 / num10;
			hDRColour4.R *= num11;
			hDRColour4.G *= num11;
			hDRColour4.B *= num11;
			float num12 = 0f;
			float num13 = 0f;
			HDRColour hDRColour9 = default;
			HDRColour hDRColour10 = default;
			for (int n = 0; n < 16; n++)
			{
				HDRColour hDRColour11 = points.Get(n);
				float num14 = (hDRColour11.R - bC1_Luminance.R) * hDRColour4.R + (hDRColour11.G - bC1_Luminance.G) * hDRColour4.G + (hDRColour11.B - bC1_Luminance.B) * hDRColour4.B;
				uint num15 = ((!(num14 <= 0f)) ? ((!(num14 >= num7)) ? ((uint)(num14 + 0.5f)) : (steps - 1)) : 0u);
				HDRColour hDRColour12 = bC1_TempData.Get((int)num15);
				HDRColour hDRColour13 = new HDRColour
				{
					R = hDRColour12.R - hDRColour11.R,
					G = hDRColour12.G - hDRColour11.G,
					B = hDRColour12.B - hDRColour11.B,
					A = 0f
				};
				float num16 = array[num15] * 0.125f;
				float num17 = array2[num15] * 0.125f;
				num12 += num16 * array[num15];
				hDRColour9.R += num16 * hDRColour13.R;
				hDRColour9.G += num16 * hDRColour13.G;
				hDRColour9.B += num16 * hDRColour13.B;
				num13 += num17 * array2[num15];
				hDRColour10.R += num17 * hDRColour13.R;
				hDRColour10.G += num17 * hDRColour13.G;
				hDRColour10.B += num17 * hDRColour13.B;
			}
			if (num12 > 0f)
			{
				float num18 = -1f / num12;
				bC1_Luminance.R += hDRColour9.R * num18;
				bC1_Luminance.G += hDRColour9.G * num18;
				bC1_Luminance.B += hDRColour9.B * num18;
			}
			if (num13 > 0f)
			{
				float num19 = -1f / num13;
				hDRColour.R += hDRColour10.R * num19;
				hDRColour.G += hDRColour10.G * num19;
				hDRColour.B += hDRColour10.B * num19;
			}
			if (hDRColour9.R * hDRColour9.R < BC1_fEpsilon && hDRColour9.G * hDRColour9.G < BC1_fEpsilon && hDRColour9.B * hDRColour9.B < BC1_fEpsilon && hDRColour10.R * hDRColour10.R < BC1_fEpsilon && hDRColour10.G * hDRColour10.G < BC1_fEpsilon && hDRColour10.B * hDRColour10.B < BC1_fEpsilon)
			{
				break;
			}
		}
		pX = new HDRColour(bC1_Luminance.R, bC1_Luminance.G, bC1_Luminance.B, 1f);
		pY = new HDRColour(hDRColour.R, hDRColour.G, hDRColour.B, 1f);
	}

	private static void BC3_OptimiseAlpha(out float pX, out float pY, ref BC3_TempData points, uint steps)
	{
		float[] array = ((steps == 6) ? BC3_pC6 : BC3_pC8);
		float[] array2 = ((steps == 6) ? BC3_pD6 : BC3_pD8);
		float num = 1f;
		float num2 = ((0 != 0) ? (-1f) : 0f);
		float num3 = num;
		float num4 = num2;
		if (steps == 8)
		{
			for (int i = 0; i < 16; i++)
			{
				float num5 = points.Get(i);
				if (num5 < num3)
				{
					num3 = num5;
				}
				if (num5 > num4)
				{
					num4 = num5;
				}
			}
		}
		else
		{
			for (int j = 0; j < 16; j++)
			{
				float num6 = points.Get(j);
				if (num6 < num3 && num6 > num2)
				{
					num3 = num6;
				}
				if (num6 > num4 && num6 < num)
				{
					num4 = num6;
				}
			}
			if (num3 == num4)
			{
				num4 = num;
			}
		}
		float num7 = steps - 1;
		for (int k = 0; k < 8; k++)
		{
			if (num4 - num3 < 1f / 256f)
			{
				break;
			}
			float num8 = num7 / (num4 - num3);
			BC3_TempData bC3_TempData = default;
			for (int l = 0; l < steps; l++)
			{
				bC3_TempData.Set(l, array[l] * num3 + array2[l] * num4);
			}
			if (6 == steps)
			{
				bC3_TempData.Set(6, num2);
				bC3_TempData.Set(7, num);
			}
			float num9 = 0f;
			float num10 = 0f;
			float num11 = 0f;
			float num12 = 0f;
			for (int m = 0; m < 16; m++)
			{
				float num13 = points.Get(m);
				float num14 = (num13 - num3) * num8;
				uint num15;
				if (num14 <= 0f)
				{
					num15 = ((steps == 6 && num13 <= (num3 + num2) * 0.5f) ? 6u : 0u);
				}
				else if (num14 >= num7)
				{
					num15 = ((steps == 6 && num13 >= (num4 + num) * 0.5f) ? 7u : (steps - 1));
				}
				else
				{
					num15 = (uint)(num14 + 0.5f);
				}
				if (num15 < steps)
				{
					float num16 = bC3_TempData.Get((int)num15) - num13;
					num9 += array[num15] * num16;
					num11 += array[num15] * array[num15];
					num10 += array2[num15] * num16;
					num12 += array2[num15] * array2[num15];
				}
			}
			if (num11 > 0f)
			{
				num3 -= num9 / num11;
			}
			if (num12 > 0f)
			{
				num4 -= num10 / num12;
			}
			if (num3 > num4)
			{
				float num17 = num3;
				num3 = num4;
				num4 = num17;
			}
			if (num9 * num9 < 1f / 64f && num10 * num10 < 1f / 64f)
			{
				break;
			}
		}
		pX = (num3 < num2) ? num2 : ((num3 > num) ? num : num3);
		pY = (num4 < num2) ? num2 : ((num4 > num) ? num : num4);
	}

	private static ushort BC1_Encode565(ref HDRColour c)
	{
		HDRColour hDRColour = new HDRColour
		{
			R = ((c.R < 0f) ? 0f : ((c.R > 1f) ? 1f : c.R)),
			G = ((c.G < 0f) ? 0f : ((c.G > 1f) ? 1f : c.G)),
			B = ((c.B < 0f) ? 0f : ((c.B > 1f) ? 1f : c.B)),
			A = c.A
		};
		return (ushort)(((int)(hDRColour.R * 31f + 0.5f) << 11) | ((int)(hDRColour.G * 63f + 0.5f) << 5) | (int)(hDRColour.B * 31f + 0.5f));
	}

	private static void BC1_Decode565(ref HDRColour r, ushort c)
	{
		r.R = (float)((c >> 11) & 0x1F) * (1f / 31f);
		r.G = (float)((c >> 5) & 0x3F) * (1f / 63f);
		r.B = (float)(c & 0x1F) * (1f / 31f);
		r.A = 1f;
	}

	private static void BC1_HDRLerp(ref BC1_TempData step, int iOut, int ipC1, int ipC2, float s)
	{
		HDRColour hDRColour = step.Get(ipC1);
		HDRColour hDRColour2 = step.Get(ipC2);
		HDRColour v = new HDRColour
		{
			R = hDRColour.R + s * (hDRColour2.R - hDRColour.R),
			G = hDRColour.G + s * (hDRColour2.G - hDRColour.G),
			B = hDRColour.B + s * (hDRColour2.B - hDRColour.B),
			A = hDRColour.A + s * (hDRColour2.A - hDRColour.A)
		};
		step.Set(iOut, ref v);
	}

	private static BC3Block CompressBC3Block(HDRColour[] src)
	{
		BC3Block result = new BC3Block
		{
			BC1 = CompressBC1Block(src, colourKey: false, 0f)
		};
		BC3_TempData points = default;
		float num = src[0].A;
		float num2 = src[0].A;
		for (int i = 0; i < 16; i++)
		{
			float num3 = (float)(int)(src[i].A * 255f + 0.5f) * (1f / 255f);
			points.Set(i, num3);
			if (num3 < num)
			{
				num = num3;
			}
			else if (num3 > num2)
			{
				num2 = num3;
			}
		}
		if (num == 1f)
		{
			result.Alpha0 = byte.MaxValue;
			result.Alpha1 = byte.MaxValue;
			return result;
		}
		uint num4 = ((0f == num || 1f == num2) ? 6u : 8u);
		BC3_OptimiseAlpha(out var pX, out var pY, ref points, num4);
		byte b = (byte)(int)(pX * 255f + 0.5f);
		byte b2 = (byte)(int)(pY * 255f + 0.5f);
		pX = (float)(int)b * (1f / 255f);
		pY = (float)(int)b2 * (1f / 255f);
		if (num4 == 8 && b == b2)
		{
			result.Alpha0 = b;
			result.Alpha1 = b2;
			return result;
		}
		BC3_TempData bC3_TempData = default;
		uint[] array;
		if (6 == num4)
		{
			result.Alpha0 = b;
			result.Alpha1 = b2;
			bC3_TempData.Set(0, pX);
			bC3_TempData.Set(1, pY);
			for (int j = 1; j < 5; j++)
			{
				bC3_TempData.Set(j + 1, (pX * (float)(5L - (long)j) + pY * (float)j) * 0.2f);
			}
			bC3_TempData.Set(6, 0f);
			bC3_TempData.Set(7, 1f);
			array = BC3_pSteps6;
		}
		else
		{
			result.Alpha0 = b2;
			result.Alpha1 = b;
			bC3_TempData.Set(0, pY);
			bC3_TempData.Set(1, pX);
			for (int k = 1; k < 7; k++)
			{
				bC3_TempData.Set(k + 1, (pY * (float)(7L - (long)k) + pX * (float)k) * (1f / 7f));
			}
			array = BC3_pSteps8;
		}
		float num5 = num4 - 1;
		float num6 = bC3_TempData.Get(0);
		float num7 = bC3_TempData.Get(1);
		float num8 = ((num6 != num7) ? (num5 / (num7 - num6)) : 0f);
		for (int l = 0; l < 2; l++)
		{
			uint num9 = 0u;
			int num10 = l * 8;
			int num11 = num10 + 8;
			for (int m = num10; m < num11; m++)
			{
				float a = src[m].A;
				float num12 = (a - num6) * num8;
				uint num13;
				if (num12 <= 0f)
				{
					num13 = ((num4 == 6 && a <= num6 * 0.5f) ? 6u : 0u);
				}
				else
				{
					num13 = ((!(num12 >= num5)) ? array[(uint)(num12 + 0.5f)] : ((num4 != 6 || !(a >= (num7 + 1f) * 0.5f)) ? 1u : 7u));
				}
				num9 = (num13 << 21) | (num9 >> 3);
			}
			int num14 = l * 3;
			result.SetBitmap(num14, (byte)(num9 & 0xFF));
			result.SetBitmap(1 + num14, (byte)((num9 >> 8) & 0xFF));
			result.SetBitmap(2 + num14, (byte)((num9 >> 16) & 0xFF));
		}
		return result;
	}

	public static void ConvertRGBA8ToBC1(Texture tex)
	{
		if (tex == null)
		{
			return;
		}
		if (tex.Format != TextureFormat.A8B8G8R8)
		{
			throw new Exception("Only RGBA8 format supported for BC1 conversion!");
		}
		bool colourKey = true;
		float threshold = 0f;
		byte[] data = tex.Data;
		int mipLevels = tex.MipLevels;
		int num = tex.Width;
		int num2 = tex.Height;
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		List<byte[]> list = new List<byte[]>();
		HDRColour[] array = new HDRColour[16];
		for (int i = 0; i < mipLevels; i++)
		{
			int num6 = (num + 3) / 4;
			int num7 = (num2 + 3) / 4;
			int num8 = num6 * num7 * 8;
			byte[] array2 = new byte[num8];
			for (int j = 0; j < num7; j++)
			{
				for (int k = 0; k < num6; k++)
				{
					GetHDRBlockFromRGBA8(array, data, num4, k, j, num, num2);
					BC1Block s = CompressBC1Block(array, colourKey, threshold);
					int i2 = (k + j * num6) * 8;
					BufferUtil.WriteStruct(array2, i2, ref s);
				}
			}
			if (i == 0)
			{
				num3 = num8 / num2;
			}
			num4 += num * num2 * 4;
			num5 += num8;
			list.Add(array2);
			num /= 2;
			num2 /= 2;
			if (num < 4 || num2 < 4)
			{
				break;
			}
		}
		data = ConcatenateMips(list);
		tex.Format = TextureFormat.BC1;
		tex.MipLevels = (byte)list.Count;
		tex.Stride = (ushort)num3;
		tex.Data = data;
	}

	public static void ConvertRGBA8ToBC3(Texture tex)
	{
		if (tex == null)
		{
			return;
		}
		if (tex.Format != TextureFormat.A8B8G8R8)
		{
			throw new Exception("Only RGBA8 format supported for BC3 conversion!");
		}
		byte[] data = tex.Data;
		int mipLevels = tex.MipLevels;
		int num = tex.Width;
		int num2 = tex.Height;
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		List<byte[]> list = new List<byte[]>();
		HDRColour[] array = new HDRColour[16];
		for (int i = 0; i < mipLevels; i++)
		{
			int num6 = (num + 3) / 4;
			int num7 = (num2 + 3) / 4;
			int num8 = num6 * num7 * 16;
			byte[] array2 = new byte[num8];
			for (int j = 0; j < num7; j++)
			{
				for (int k = 0; k < num6; k++)
				{
					GetHDRBlockFromRGBA8(array, data, num4, k, j, num, num2);
					BC3Block s = CompressBC3Block(array);
					int i2 = (k + j * num6) * 16;
					BufferUtil.WriteStruct(array2, i2, ref s);
				}
			}
			if (i == 0)
			{
				num3 = num8 / num2;
			}
			num4 += num * num2 * 4;
			num5 += num8;
			list.Add(array2);
			num /= 2;
			num2 /= 2;
			if (num < 4 || num2 < 4)
			{
				break;
			}
		}
		data = ConcatenateMips(list);
		tex.Format = TextureFormat.BC3;
		tex.MipLevels = (byte)list.Count;
		tex.Stride = (ushort)num3;
		tex.Data = data;
	}

	private static void GetHDRBlockFromRGBA8(HDRColour[] block, byte[] data, int offset, int x, int y, int width, int height)
	{
		for (int i = 0; i < 16; i++)
		{
			int num = x * 4 + i % 4;
			int num2 = y * 4 + i / 4;
			if (num >= width)
			{
				num = width - 1;
			}
			if (num2 >= height)
			{
				num2 = height - 1;
			}
			int num3 = (num + num2 * width) * 4;
			LDRColour c = BufferUtil.ReadStruct<LDRColour>(data, offset + num3);
			block[i] = new HDRColour(ref c);
		}
	}

	private static byte[] ConcatenateMips(List<byte[]> mips)
	{
		int num = 0;
		foreach (byte[] mip in mips)
		{
			num += mip.Length;
		}
		byte[] array = new byte[num];
		int num2 = 0;
		foreach (byte[] mip2 in mips)
		{
			Buffer.BlockCopy(mip2, 0, array, num2, mip2.Length);
			num2 += mip2.Length;
		}
		return array;
	}
}
