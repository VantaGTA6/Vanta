using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Shaders;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Xunit;
using Xunit.Abstractions;
using Device = SharpDX.Direct3D11.Device;
using Buffer = SharpDX.Direct3D11.Buffer;
using Mat = System.Numerics.Matrix4x4;

namespace Vanta.Games.GTA6.Integration.Tests.Rendering;

/// <summary>
/// Pins what the shipped (bytecode-only) HiZ shaders store, because occlusion culling reuses mip 0:
/// mip 0 = right-handed view-space Z (negative distance, sky = -infinity) from the reversed-Z
/// G-buffer depth, and each coarser mip keeps the NEAREST of its 2x2 children (largest Z), which
/// suits SSR tracing but is not conservative for occlusion. OcclusionCulling therefore builds its
/// own farthest-depth reduction from mip 0.
/// </summary>
public class HiZPyramidSemanticsTests
{
	private readonly ITestOutputHelper output;

	public HiZPyramidSemanticsTests(ITestOutputHelper output) => this.output = output;

	internal static float[] RunPyramid(float[,] deviceDepth, int samples, out float[] mip1, out float[] mip2)
	{
		int size = deviceDepth.GetLength(0);
		using var device = new Device(DriverType.Warp);
		var ctx = device.ImmediateContext;
		var vsCode = CoreShaders.GetCode<ShaderCodeVS>("DeferredSSRMainVS").Bytecode;
		using var vs = new VertexShader(device, vsCode);
		using var layout = new InputLayout(device, vsCode, new[] { new InputElement("POSITION", 0, Format.R32G32B32A32_Float, 0, 0) });
		using var quad = Buffer.Create(device, BindFlags.VertexBuffer, new float[] { -1, -1, 0, 1, -1, 3, 0, 1, 3, -1, 0, 1 });
		using var raster = new RasterizerState(device, new RasterizerStateDescription { CullMode = CullMode.None, FillMode = FillMode.Solid, IsDepthClipEnabled = true });
		var desc = new Texture2DDescription
		{
			Width = size, Height = size, ArraySize = 1, MipLevels = 1, Format = Format.R32_Float,
			SampleDescription = new SampleDescription(samples, 0),
			BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource, Usage = ResourceUsage.Default
		};
		using var depth = new Texture2D(device, desc);
		using var depthRtv = new RenderTargetView(device, depth);
		using var depthSrv = new ShaderResourceView(device, depth);
		desc.SampleDescription = new SampleDescription(1, 0);
		desc.MipLevels = 3;
		using var hiz = new Texture2D(device, desc);

		// Fill the G-buffer depth from a constant buffer table (one value per pixel).
		var table = new float[size * size * 4];
		for (int y = 0; y < size; y++)
			for (int x = 0; x < size; x++)
				table[(y * size + x) * 4] = deviceDepth[y, x];
		using var tableBuffer = Buffer.Create(device, BindFlags.ConstantBuffer, table);
		string fill = $$"""
			cbuffer T : register(b0) { float4 V[{{size * size}}]; };
			float Main(float4 p : SV_Position) : SV_Target { return V[(uint)p.y * {{size}} + (uint)p.x].x; }
			""";
		var compile = typeof(VantaTwoLayerShader).GetMethod("CompileSource", BindingFlags.Static | BindingFlags.NonPublic);
		using var fillPs = new PixelShader(device, (byte[])compile.Invoke(null, new object[] { fill, "HiZFill", "ps_5_0" }));
		using var lin = new PixelShader(device, CoreShaders.GetCode<ShaderCodePS>("DeferredHiZLinPS").Bytecode);
		using var mip = new PixelShader(device, CoreShaders.GetCode<ShaderCodePS>("DeferredHiZMipPS").Bytecode);

		// Reversed infinite projection, near = 1: device depth = 1 / view distance.
		var proj = new Mat(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, -1, 0, 0, 1, 0);
		Assert.True(Mat.Invert(proj, out var inv));
		var h = new float[20];
		new[] { inv.M11, inv.M12, inv.M13, inv.M14, inv.M21, inv.M22, inv.M23, inv.M24, inv.M31, inv.M32, inv.M33, inv.M34, inv.M41, inv.M42, inv.M43, inv.M44 }.CopyTo(h, 0);
		h[16] = BitConverter.UInt32BitsToSingle((uint)samples);
		h[18] = h[19] = 1f / size;
		using var hc = Buffer.Create(device, BindFlags.ConstantBuffer, h);

		ctx.Rasterizer.State = raster;
		ctx.InputAssembler.InputLayout = layout;
		ctx.InputAssembler.PrimitiveTopology = PrimitiveTopology.TriangleList;
		ctx.InputAssembler.SetVertexBuffers(0, new VertexBufferBinding(quad, 16, 0));
		ctx.VertexShader.Set(vs);
		ctx.Rasterizer.SetViewport(0, 0, size, size);
		ctx.PixelShader.Set(fillPs);
		ctx.PixelShader.SetConstantBuffer(0, tableBuffer);
		ctx.OutputMerger.SetRenderTargets(depthRtv);
		ctx.Draw(3, 0);
		ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
		for (int i = 0; i < 3; i++)
		{
			using var rt = new RenderTargetView(device, hiz, new RenderTargetViewDescription
			{
				Format = Format.R32_Float, Dimension = RenderTargetViewDimension.Texture2D,
				Texture2D = new RenderTargetViewDescription.Texture2DResource { MipSlice = i }
			});
			using var prior = i == 0 ? null : new ShaderResourceView(device, hiz, new ShaderResourceViewDescription
			{
				Format = Format.R32_Float, Dimension = ShaderResourceViewDimension.Texture2D,
				Texture2D = new ShaderResourceViewDescription.Texture2DResource { MostDetailedMip = i - 1, MipLevels = 1 }
			});
			ctx.Rasterizer.SetViewport(0, 0, size >> i, size >> i);
			ctx.OutputMerger.SetRenderTargets(rt);
			ctx.PixelShader.Set(i == 0 ? lin : mip);
			ctx.PixelShader.SetConstantBuffer(0, hc);
			ctx.PixelShader.SetShaderResource(0, i == 0 ? depthSrv : prior);
			ctx.Draw(3, 0);
			ctx.PixelShader.SetShaderResource(0, null);
			ctx.OutputMerger.SetRenderTargets((RenderTargetView)null);
		}
		float[] Read(int level)
		{
			int w = size >> level;
			var sd = new Texture2DDescription
			{
				Width = w, Height = w, ArraySize = 1, MipLevels = 1, Format = Format.R32_Float,
				SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Staging, CpuAccessFlags = CpuAccessFlags.Read
			};
			using var staging = new Texture2D(device, sd);
			ctx.CopySubresourceRegion(hiz, level, null, staging, 0);
			var map = ctx.MapSubresource(staging, 0, MapMode.Read, SharpDX.Direct3D11.MapFlags.None);
			var values = new float[w * w];
			for (int y = 0; y < w; y++)
				Marshal.Copy(map.DataPointer + y * map.RowPitch, values, y * w, w);
			ctx.UnmapSubresource(staging, 0);
			return values;
		}
		mip1 = Read(1);
		mip2 = Read(2);
		return Read(0);
	}

	[Theory]
	[InlineData(1)]
	[InlineData(4)]
	public void Mip0IsViewZAndMipsKeepTheNearestChild(int samples)
	{
		// 4x4 device depth: 2x2 blocks mixing distances 2, 4, 8 m and one sky pixel (depth 0).
		var d = new float[4, 4]
		{
			{ 0.5f, 0.25f, 0.5f, 0.5f },
			{ 0.125f, 0.5f, 0.5f, 0.5f },
			{ 0.25f, 0.25f, 0.5f, 0f },
			{ 0.25f, 0.25f, 0.125f, 0.5f },
		};
		var mip0 = RunPyramid(d, samples, out var mip1, out var mip2);
		output.WriteLine($"mip0 {string.Join(",", mip0)}");
		output.WriteLine($"mip1 {string.Join(",", mip1)}");
		output.WriteLine($"mip2 {string.Join(",", mip2)}");
		Assert.Equal(-2f, mip0[0], 3);
		Assert.Equal(-4f, mip0[1], 3);
		Assert.Equal(-8f, mip0[4], 3);
		Assert.True(float.IsNegativeInfinity(mip0[11]), $"sky must be -inf, got {mip0[11]}");
		Assert.Equal(new[] { -2f, -2f, -4f, -2f }, mip1);
	}
}
