using System;
using SharpDX.DXGI;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.Mathematics.Interop;

namespace Vanta.Core.Rendering.DirectX;

public static class DXUtility
{
	public static SharpDX.Direct3D11.Buffer CreateBuffer(SharpDX.Direct3D11.Device device, int size, ResourceUsage usage, BindFlags bindFlags, CpuAccessFlags cpuAccessFlags, ResourceOptionFlags miscFlags, int structByteStride)
	{
		return new SharpDX.Direct3D11.Buffer(device, new BufferDescription
		{
			SizeInBytes = size,
			Usage = usage,
			BindFlags = bindFlags,
			CpuAccessFlags = cpuAccessFlags,
			OptionFlags = miscFlags,
			StructureByteStride = structByteStride
		});
	}

	public static Texture2D CreateTexture2D(SharpDX.Direct3D11.Device device, int width, int height, int mipLevels, int arraySize, Format format, int sampleCount, int sampleQuality, ResourceUsage usage, BindFlags bindFlags, CpuAccessFlags cpuAccessFlags, ResourceOptionFlags miscFlags)
	{
		return new Texture2D(device, new Texture2DDescription
		{
			Width = width,
			Height = height,
			MipLevels = mipLevels,
			ArraySize = arraySize,
			Format = format,
			SampleDescription = new SampleDescription(sampleCount, sampleQuality),
			Usage = usage,
			BindFlags = bindFlags,
			CpuAccessFlags = cpuAccessFlags,
			OptionFlags = miscFlags
		});
	}

	public static SamplerState CreateSamplerState(SharpDX.Direct3D11.Device device, TextureAddressMode addressU, TextureAddressMode addressV, TextureAddressMode addressW, RawColor4 border, Comparison comparisonFunc, Filter filter, int maxAnisotropy, float maxLOD, float minLOD, float mipLODBias)
	{
		return new SamplerState(device, new SamplerStateDescription
		{
			AddressU = addressU,
			AddressV = addressV,
			AddressW = addressW,
			BorderColor = border,
			ComparisonFunction = comparisonFunc,
			Filter = filter,
			MaximumAnisotropy = maxAnisotropy,
			MaximumLod = maxLOD,
			MinimumLod = minLOD,
			MipLodBias = mipLODBias
		});
	}

	public static SamplerState CreateSamplerState(SharpDX.Direct3D11.Device device, TextureAddressMode address, RawColor4 border, Comparison comparisonFunc, Filter filter, int maxAnisotropy, float maxLOD, float minLOD, float mipLODBias)
	{
		return CreateSamplerState(device, address, address, address, border, comparisonFunc, filter, maxAnisotropy, maxLOD, minLOD, mipLODBias);
	}

	public static ShaderResourceView CreateShaderResourceView(SharpDX.Direct3D11.Device device, SharpDX.Direct3D11.Resource resource, Format format, ShaderResourceViewDimension viewDimension, int mipLevels, int mostDetailedMip, int arraySize, int firstArraySlice)
	{
		ShaderResourceViewDescription description = new ShaderResourceViewDescription
		{
			Format = format,
			Dimension = viewDimension
		};
		switch (viewDimension)
		{
		case ShaderResourceViewDimension.Buffer:
			description.Buffer.ElementOffset = mipLevels;
			description.Buffer.ElementWidth = ElementSize(format);
			description.Buffer.ElementCount = arraySize;
			description.Buffer.FirstElement = firstArraySlice;
			break;
		case ShaderResourceViewDimension.Texture2D:
			description.Texture2D.MipLevels = mipLevels;
			description.Texture2D.MostDetailedMip = mostDetailedMip;
			break;
		case ShaderResourceViewDimension.Texture2DArray:
			description.Texture2DArray.MipLevels = mipLevels;
			description.Texture2DArray.MostDetailedMip = mostDetailedMip;
			description.Texture2DArray.ArraySize = arraySize;
			description.Texture2DArray.FirstArraySlice = firstArraySlice;
			break;
		case ShaderResourceViewDimension.TextureCube:
			description.TextureCube.MipLevels = mipLevels;
			description.TextureCube.MostDetailedMip = mostDetailedMip;
			break;
		case ShaderResourceViewDimension.Texture3D:
			description.Texture3D.MipLevels = mipLevels;
			description.Texture3D.MostDetailedMip = mostDetailedMip;
			break;
		default:
			throw new Exception();
		case ShaderResourceViewDimension.Texture2DMultisampled:
		case ShaderResourceViewDimension.Texture2DMultisampledArray:
			break;
		}
		return new ShaderResourceView(device, resource, description);
	}

	public static UnorderedAccessView CreateUnorderedAccessView(SharpDX.Direct3D11.Device device, SharpDX.Direct3D11.Resource resource, Format format, UnorderedAccessViewDimension viewDimension, int firstElement, int numElements, UnorderedAccessViewBufferFlags flags, int mipSlice)
	{
		UnorderedAccessViewDescription description = new UnorderedAccessViewDescription
		{
			Format = format,
			Dimension = viewDimension
		};
		switch (viewDimension)
		{
		case UnorderedAccessViewDimension.Texture1D:
			description.Texture1D.MipSlice = mipSlice;
			break;
		case UnorderedAccessViewDimension.Texture1DArray:
			description.Texture1DArray.MipSlice = mipSlice;
			description.Texture1DArray.ArraySize = numElements;
			description.Texture1DArray.FirstArraySlice = firstElement;
			break;
		case UnorderedAccessViewDimension.Texture2D:
			description.Texture2D.MipSlice = mipSlice;
			break;
		case UnorderedAccessViewDimension.Texture2DArray:
			description.Texture2DArray.MipSlice = mipSlice;
			description.Texture2DArray.ArraySize = numElements;
			description.Texture2DArray.FirstArraySlice = firstElement;
			break;
		case UnorderedAccessViewDimension.Texture3D:
			description.Texture3D.MipSlice = mipSlice;
			description.Texture3D.WSize = numElements;
			description.Texture3D.FirstWSlice = firstElement;
			break;
		case UnorderedAccessViewDimension.Buffer:
			description.Buffer.ElementCount = numElements;
			description.Buffer.FirstElement = firstElement;
			description.Buffer.Flags = flags;
			break;
		default:
			return null;
		}
		return new UnorderedAccessView(device, resource, description);
	}

	public static RenderTargetView CreateRenderTargetView(SharpDX.Direct3D11.Device device, SharpDX.Direct3D11.Resource renderTarget, Format format, RenderTargetViewDimension viewDimension, int mipSlice, int arraySize, int firstArraySlice)
	{
		RenderTargetViewDescription description = new RenderTargetViewDescription
		{
			Format = format,
			Dimension = viewDimension
		};
		switch (viewDimension)
		{
		case RenderTargetViewDimension.Buffer:
		{
			description.Buffer.ElementOffset = mipSlice;
			description.Buffer.ElementWidth = arraySize * ElementSize(format);
			ref RenderTargetViewDescription.BufferResource buffer = ref description.Buffer;
			ElementSize(format);
			buffer.FirstElement = 0;
			description.Buffer.ElementCount = arraySize;
			break;
		}
		case RenderTargetViewDimension.Texture2D:
			description.Texture2D.MipSlice = mipSlice;
			break;
		case RenderTargetViewDimension.Texture2DArray:
			description.Texture2DArray.MipSlice = mipSlice;
			description.Texture2DArray.ArraySize = arraySize;
			description.Texture2DArray.FirstArraySlice = firstArraySlice;
			break;
		case RenderTargetViewDimension.Texture2DMultisampledArray:
			description.Texture2DMSArray.ArraySize = arraySize;
			description.Texture2DMSArray.FirstArraySlice = firstArraySlice;
			break;
		case RenderTargetViewDimension.Texture3D:
			description.Texture3D.MipSlice = mipSlice;
			description.Texture3D.DepthSliceCount = arraySize;
			description.Texture3D.FirstDepthSlice = firstArraySlice;
			break;
		}
		return new RenderTargetView(device, renderTarget, description);
	}

	public static DepthStencilView CreateDepthStencilView(SharpDX.Direct3D11.Device device, Texture2D depthStencil, Format format, DepthStencilViewDimension viewDimension)
	{
		return new DepthStencilView(device, depthStencil, new DepthStencilViewDescription
		{
			Format = format,
			Flags = DepthStencilViewFlags.None,
			Dimension = viewDimension,
			Texture2D = 
			{
				MipSlice = 0
			}
		});
	}

	public static DepthStencilView CreateDepthStencilView(SharpDX.Direct3D11.Device device, Texture2D depthStencil, Format format, int arraySlice)
	{
		return new DepthStencilView(device, depthStencil, new DepthStencilViewDescription
		{
			Format = format,
			Flags = DepthStencilViewFlags.None,
			Dimension = DepthStencilViewDimension.Texture2DArray,
			Texture2DArray = 
			{
				ArraySize = 1,
				FirstArraySlice = arraySlice,
				MipSlice = 0
			}
		});
	}

	public static DepthStencilState CreateDepthStencilState(SharpDX.Direct3D11.Device device, bool depthEnable, DepthWriteMask writeMask, Comparison func, bool stencilEnable, byte stencilReadMask, byte stencilWriteMask, DepthStencilOperationDescription frontFace, DepthStencilOperationDescription backFace)
	{
		DepthStencilStateDescription description = default;
		description.IsDepthEnabled = depthEnable;
		description.DepthWriteMask = writeMask;
		description.DepthComparison = func;
		description.IsStencilEnabled = stencilEnable;
		description.StencilReadMask = stencilReadMask;
		description.StencilWriteMask = stencilWriteMask;
		description.FrontFace = frontFace;
		description.BackFace = backFace;
		return new DepthStencilState(device, description);
	}

	public static DepthStencilState CreateDepthStencilState(SharpDX.Direct3D11.Device device, bool depthEnable, DepthWriteMask writeMask)
	{
		DepthStencilOperationDescription frontFace = default;
		DepthStencilOperationDescription backFace = default;
		bool flag = false;
		byte stencilReadMask = 0;
		byte stencilWriteMask = 0;
		if (flag)
		{
			stencilReadMask = byte.MaxValue;
			stencilWriteMask = byte.MaxValue;
			frontFace.FailOperation = StencilOperation.Keep;
			frontFace.DepthFailOperation = StencilOperation.Increment;
			frontFace.PassOperation = StencilOperation.Keep;
			frontFace.Comparison = Comparison.Always;
			backFace.FailOperation = StencilOperation.Keep;
			backFace.DepthFailOperation = StencilOperation.Decrement;
			backFace.PassOperation = StencilOperation.Keep;
			backFace.Comparison = Comparison.Always;
		}
		return CreateDepthStencilState(device, depthEnable, writeMask, Comparison.LessEqual, flag, stencilReadMask, stencilWriteMask, frontFace, backFace);
	}

	public static RasterizerState CreateRasterizerState(SharpDX.Direct3D11.Device device, FillMode fillMode, CullMode cullMode, bool depthClipEnable, bool scissorEnable, bool multisampleEnable, int depthBias, float depthBiasClamp, float slopeScaledDepthBias)
	{
		return new RasterizerState(device, new RasterizerStateDescription
		{
			FillMode = fillMode,
			CullMode = cullMode,
			IsFrontCounterClockwise = false,
			DepthBias = depthBias,
			DepthBiasClamp = depthBiasClamp,
			SlopeScaledDepthBias = slopeScaledDepthBias,
			IsDepthClipEnabled = depthClipEnable,
			IsScissorEnabled = scissorEnable,
			IsMultisampleEnabled = multisampleEnable,
			IsAntialiasedLineEnabled = false
		});
	}

	public static RasterizerState CreateRasterizerState(SharpDX.Direct3D11.Device device, FillMode fillMode, CullMode cullMode, bool depthClipEnable, bool scissorEnable, bool multisampleEnable)
	{
		return CreateRasterizerState(device, fillMode, cullMode, depthClipEnable, scissorEnable, multisampleEnable, 0, 0f, 0f);
	}

	public static RasterizerState CreateRasterizerState(SharpDX.Direct3D11.Device device, FillMode fillMode, CullMode cullMode, bool depthClipEnable, bool multisampleEnable)
	{
		return CreateRasterizerState(device, fillMode, cullMode, depthClipEnable, scissorEnable: false, multisampleEnable);
	}

	public static RasterizerState CreateRasterizerState(SharpDX.Direct3D11.Device device, bool depthClipEnable, bool multisampleEnable)
	{
		return CreateRasterizerState(device, FillMode.Solid, CullMode.Back, depthClipEnable, scissorEnable: false, multisampleEnable);
	}

	public static BlendState CreateBlendState(SharpDX.Direct3D11.Device device, bool blendEnable, BlendOperation op, BlendOption src, BlendOption dst, BlendOperation opAlpha, BlendOption srcAlpha, BlendOption dstAlpha, ColorWriteMaskFlags writeMask)
	{
		BlendStateDescription description = default;
		description.RenderTarget[0].IsBlendEnabled = blendEnable;
		description.RenderTarget[0].BlendOperation = op;
		description.RenderTarget[0].SourceBlend = src;
		description.RenderTarget[0].DestinationBlend = dst;
		description.RenderTarget[0].AlphaBlendOperation = opAlpha;
		description.RenderTarget[0].SourceAlphaBlend = srcAlpha;
		description.RenderTarget[0].DestinationAlphaBlend = dstAlpha;
		description.RenderTarget[0].RenderTargetWriteMask = writeMask;
		return new BlendState(device, description);
	}

	public static int ElementSize(Format format)
	{
		switch (format)
		{
		case Format.R32G32B32A32_Typeless:
		case Format.R32G32B32A32_Float:
		case Format.R32G32B32A32_UInt:
		case Format.R32G32B32A32_SInt:
			return 16;
		case Format.R32G32B32_Typeless:
		case Format.R32G32B32_Float:
		case Format.R32G32B32_UInt:
		case Format.R32G32B32_SInt:
			return 12;
		case Format.R16G16B16A16_Typeless:
		case Format.R16G16B16A16_Float:
		case Format.R16G16B16A16_UNorm:
		case Format.R16G16B16A16_UInt:
		case Format.R16G16B16A16_SNorm:
		case Format.R16G16B16A16_SInt:
		case Format.R32G32_Typeless:
		case Format.R32G32_Float:
		case Format.R32G32_UInt:
		case Format.R32G32_SInt:
		case Format.R32G8X24_Typeless:
		case Format.D32_Float_S8X24_UInt:
		case Format.R32_Float_X8X24_Typeless:
		case Format.X32_Typeless_G8X24_UInt:
			return 8;
		case Format.R10G10B10A2_Typeless:
		case Format.R10G10B10A2_UNorm:
		case Format.R10G10B10A2_UInt:
		case Format.R11G11B10_Float:
		case Format.R8G8B8A8_Typeless:
		case Format.R8G8B8A8_UNorm:
		case Format.R8G8B8A8_UNorm_SRgb:
		case Format.R8G8B8A8_UInt:
		case Format.R8G8B8A8_SNorm:
		case Format.R8G8B8A8_SInt:
		case Format.R16G16_Typeless:
		case Format.R16G16_Float:
		case Format.R16G16_UNorm:
		case Format.R16G16_UInt:
		case Format.R16G16_SNorm:
		case Format.R16G16_SInt:
		case Format.R32_Typeless:
		case Format.D32_Float:
		case Format.R32_Float:
		case Format.R32_UInt:
		case Format.R32_SInt:
		case Format.R24G8_Typeless:
		case Format.D24_UNorm_S8_UInt:
		case Format.R24_UNorm_X8_Typeless:
		case Format.X24_Typeless_G8_UInt:
		case Format.B8G8R8A8_UNorm:
		case Format.B8G8R8X8_UNorm:
			return 4;
		case Format.R8G8_Typeless:
		case Format.R8G8_UNorm:
		case Format.R8G8_UInt:
		case Format.R8G8_SNorm:
		case Format.R8G8_SInt:
		case Format.R16_Typeless:
		case Format.R16_Float:
		case Format.D16_UNorm:
		case Format.R16_UNorm:
		case Format.R16_UInt:
		case Format.R16_SNorm:
		case Format.R16_SInt:
		case Format.B5G6R5_UNorm:
		case Format.B5G5R5A1_UNorm:
			return 2;
		case Format.R8_Typeless:
		case Format.R8_UNorm:
		case Format.R8_UInt:
		case Format.R8_SNorm:
		case Format.R8_SInt:
		case Format.A8_UNorm:
			return 1;
		case Format.BC2_Typeless:
		case Format.BC2_UNorm:
		case Format.BC2_UNorm_SRgb:
		case Format.BC3_Typeless:
		case Format.BC3_UNorm:
		case Format.BC3_UNorm_SRgb:
		case Format.BC5_Typeless:
		case Format.BC5_UNorm:
		case Format.BC5_SNorm:
			return 16;
		case Format.R1_UNorm:
		case Format.BC1_Typeless:
		case Format.BC1_UNorm:
		case Format.BC1_UNorm_SRgb:
		case Format.BC4_Typeless:
		case Format.BC4_UNorm:
		case Format.BC4_SNorm:
			return 8;
		case Format.R9G9B9E5_Sharedexp:
			return 4;
		case Format.R8G8_B8G8_UNorm:
		case Format.G8R8_G8B8_UNorm:
			return 4;
		default:
			return 0;
		}
	}
}
