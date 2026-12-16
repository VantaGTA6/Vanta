using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Shaders;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class RenderStates
{
	public RasterizerState RSSolid;

	public RasterizerState RSWireframe;

	public RasterizerState RSSolidScissor;

	public RasterizerState RSSolidDblSided;

	public RasterizerState RSSolidClockwise;

	public RasterizerState RSWireframeDblSided;

	public BlendState BSPremultAlpha;

	public BlendState BSPremultAlphaBlend;

	public BlendState BSDisabled;

	public BlendState BSDefault;

	public BlendState BSAlpha;

	public BlendState BSAlphaCoverage;

	public BlendState BSAdd;

	public DepthStencilState DSEnabled;

	public DepthStencilState DSDisableAll;

	public DepthStencilState DSDisableComp;

	public DepthStencilState DSDisableWrite;

	public DepthStencilState DSDisableWriteRev;

	public SamplerState SSClampPoint;

	public SamplerState SSClampLinear;

	public SamplerState SSClampAnisotropic;

	public SamplerState SSWrapPoint;

	public SamplerState SSWrapLinear;

	public SamplerState SSWrapAnisotropic;

	public RenderStates(Device device)
	{
		RasterizerStateDescription description = new RasterizerStateDescription
		{
			CullMode = CullMode.Back,
			DepthBias = 0,
			DepthBiasClamp = 0f,
			FillMode = FillMode.Solid,
			IsAntialiasedLineEnabled = true,
			IsDepthClipEnabled = true,
			IsFrontCounterClockwise = true,
			IsMultisampleEnabled = true,
			IsScissorEnabled = false,
			SlopeScaledDepthBias = 0f
		};
		RSSolid = new RasterizerState(device, description);
		description.IsScissorEnabled = true;
		RSSolidScissor = new RasterizerState(device, description);
		description.IsScissorEnabled = false;
		description.FillMode = FillMode.Wireframe;
		RSWireframe = new RasterizerState(device, description);
		description.CullMode = CullMode.None;
		RSWireframeDblSided = new RasterizerState(device, description);
		description.FillMode = FillMode.Solid;
		RSSolidDblSided = new RasterizerState(device, description);
		description.CullMode = CullMode.Back;
		description.IsFrontCounterClockwise = false;
		RSSolidClockwise = new RasterizerState(device, description);
		BlendStateDescription description2 = new BlendStateDescription
		{
			AlphaToCoverageEnable = false,
			IndependentBlendEnable = false
		};
		description2.RenderTarget[0].AlphaBlendOperation = BlendOperation.Add;
		description2.RenderTarget[0].BlendOperation = BlendOperation.Add;
		description2.RenderTarget[0].DestinationAlphaBlend = BlendOption.InverseSourceAlpha;
		description2.RenderTarget[0].DestinationBlend = BlendOption.InverseSourceAlpha;
		description2.RenderTarget[0].IsBlendEnabled = true;
		description2.RenderTarget[0].RenderTargetWriteMask = ColorWriteMaskFlags.All;
		description2.RenderTarget[0].SourceAlphaBlend = BlendOption.One;
		description2.RenderTarget[0].SourceBlend = BlendOption.SourceAlpha;
		description2.RenderTarget[1] = description2.RenderTarget[0];
		description2.RenderTarget[2] = description2.RenderTarget[0];
		description2.RenderTarget[3] = description2.RenderTarget[0];
		BSDefault = new BlendState(device, description2);
		description2.AlphaToCoverageEnable = true;
		BSAlpha = new BlendState(device, description2);
		description2.AlphaToCoverageEnable = false;
		description2.RenderTarget[0].DestinationBlend = BlendOption.One;
		description2.RenderTarget[0].DestinationAlphaBlend = BlendOption.One;
		description2.RenderTarget[1] = description2.RenderTarget[0];
		description2.RenderTarget[2] = description2.RenderTarget[0];
		description2.RenderTarget[3] = description2.RenderTarget[0];
		BSAdd = new BlendState(device, description2);
		description2.RenderTarget[0].SourceBlend = BlendOption.One;
		description2.RenderTarget[0].DestinationBlend = BlendOption.InverseSourceAlpha;
		description2.RenderTarget[0].SourceAlphaBlend = BlendOption.Zero;
		description2.RenderTarget[0].DestinationAlphaBlend = BlendOption.One;
		description2.RenderTarget[1] = description2.RenderTarget[0];
		description2.RenderTarget[2] = description2.RenderTarget[0];
		description2.RenderTarget[3] = description2.RenderTarget[0];
		BSPremultAlpha = new BlendState(device, description2);
		description2.RenderTarget[0].SourceAlphaBlend = BlendOption.One;
		description2.RenderTarget[0].DestinationAlphaBlend = BlendOption.InverseSourceAlpha;
		description2.RenderTarget[1] = description2.RenderTarget[0];
		description2.RenderTarget[2] = description2.RenderTarget[0];
		description2.RenderTarget[3] = description2.RenderTarget[0];
		BSPremultAlphaBlend = new BlendState(device, description2);
		description2.RenderTarget[0].SourceBlend = BlendOption.One;
		description2.RenderTarget[0].DestinationBlend = BlendOption.Zero;
		description2.RenderTarget[0].SourceAlphaBlend = BlendOption.One;
		description2.RenderTarget[0].DestinationAlphaBlend = BlendOption.Zero;
		description2.RenderTarget[0].IsBlendEnabled = false;
		description2.RenderTarget[1] = description2.RenderTarget[0];
		description2.RenderTarget[2] = description2.RenderTarget[0];
		description2.RenderTarget[3] = description2.RenderTarget[0];
		BSDisabled = new BlendState(device, description2);
		description2.AlphaToCoverageEnable = true;
		BSAlphaCoverage = new BlendState(device, description2);
		DepthStencilStateDescription description3 = new DepthStencilStateDescription
		{
			BackFace = new DepthStencilOperationDescription
			{
				Comparison = Comparison.GreaterEqual,
				DepthFailOperation = StencilOperation.Zero,
				FailOperation = StencilOperation.Zero,
				PassOperation = StencilOperation.Zero
			},
			DepthComparison = Comparison.GreaterEqual,
			DepthWriteMask = DepthWriteMask.All,
			FrontFace = new DepthStencilOperationDescription
			{
				Comparison = Comparison.GreaterEqual,
				DepthFailOperation = StencilOperation.Zero,
				FailOperation = StencilOperation.Zero,
				PassOperation = StencilOperation.Zero
			},
			IsDepthEnabled = true,
			IsStencilEnabled = false,
			StencilReadMask = 0,
			StencilWriteMask = 0
		};
		DSEnabled = new DepthStencilState(device, description3);
		description3.DepthWriteMask = DepthWriteMask.Zero;
		DSDisableWrite = new DepthStencilState(device, description3);
		description3.DepthComparison = Comparison.LessEqual;
		DSDisableWriteRev = new DepthStencilState(device, description3);
		description3.DepthComparison = Comparison.Always;
		description3.DepthWriteMask = DepthWriteMask.All;
		DSDisableComp = new DepthStencilState(device, description3);
		description3.DepthWriteMask = DepthWriteMask.Zero;
		description3.IsDepthEnabled = false;
		DSDisableAll = new DepthStencilState(device, description3);
		ColourF colourF = new ColourF(0f, 0f, 0f, 0f);
		Comparison comparisonFunc = Comparison.Always;
		SSWrapPoint = DXUtility.CreateSamplerState(device, TextureAddressMode.Wrap, colourF, comparisonFunc, Filter.MinMagMipPoint, 0, 1f, 1f, 0f);
		SSClampPoint = DXUtility.CreateSamplerState(device, TextureAddressMode.Clamp, colourF, comparisonFunc, Filter.MinMagMipPoint, 0, 1f, 1f, 0f);
		SSWrapLinear = DXUtility.CreateSamplerState(device, TextureAddressMode.Wrap, colourF, comparisonFunc, Filter.MinMagMipLinear, 0, float.MaxValue, 0f, 0f);
		SSClampLinear = DXUtility.CreateSamplerState(device, TextureAddressMode.Clamp, colourF, comparisonFunc, Filter.MinMagMipLinear, 0, float.MaxValue, 0f, 0f);
		SSWrapAnisotropic = DXUtility.CreateSamplerState(device, TextureAddressMode.Wrap, colourF, comparisonFunc, Filter.Anisotropic, 8, float.MaxValue, 0f, 0f);
		SSClampAnisotropic = DXUtility.CreateSamplerState(device, TextureAddressMode.Clamp, colourF, comparisonFunc, Filter.Anisotropic, 8, float.MaxValue, 0f, 0f);
	}

	public void Dispose()
	{
		SSWrapPoint.Dispose();
		SSClampPoint.Dispose();
		SSWrapLinear.Dispose();
		SSClampLinear.Dispose();
		SSWrapAnisotropic.Dispose();
		SSClampAnisotropic.Dispose();
		DSDisableWriteRev.Dispose();
		DSDisableWrite.Dispose();
		DSDisableComp.Dispose();
		DSDisableAll.Dispose();
		DSEnabled.Dispose();
		BSPremultAlpha.Dispose();
		BSPremultAlphaBlend.Dispose();
		BSDisabled.Dispose();
		BSDefault.Dispose();
		BSAlpha.Dispose();
		BSAlphaCoverage.Dispose();
		BSAdd.Dispose();
		RSSolid.Dispose();
		RSWireframe.Dispose();
		RSSolidScissor.Dispose();
		RSSolidDblSided.Dispose();
		RSSolidClockwise.Dispose();
		RSWireframeDblSided.Dispose();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public RasterizerState GetRS(ShaderState.Raster rs)
	{
		return rs switch
		{
			ShaderState.Raster.SolidCW => RSSolidClockwise, 
			ShaderState.Raster.SolidDS => RSSolidDblSided, 
			ShaderState.Raster.SolidScissor => RSSolidScissor, 
			ShaderState.Raster.Wireframe => RSWireframe, 
			ShaderState.Raster.WireframeDS => RSWireframeDblSided, 
			_ => RSSolid, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public BlendState GetBS(ShaderState.Blend bs)
	{
		return bs switch
		{
			ShaderState.Blend.Alpha => BSAlpha, 
			ShaderState.Blend.AlphaCoverage => BSAlphaCoverage,
			ShaderState.Blend.Add => BSAdd, 
			ShaderState.Blend.PremultAlpha => BSPremultAlpha, 
			ShaderState.Blend.PremultAlphaBlend => BSPremultAlphaBlend, 
			ShaderState.Blend.Disabled => BSDisabled, 
			_ => BSDefault, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public DepthStencilState GetDS(ShaderState.Depth ds)
	{
		return ds switch
		{
			ShaderState.Depth.DisableAll => DSDisableAll, 
			ShaderState.Depth.DisableComp => DSDisableComp, 
			ShaderState.Depth.DisableWrite => DSDisableWrite, 
			ShaderState.Depth.DisableWriteRev => DSDisableWriteRev, 
			_ => DSEnabled, 
		};
	}
}
