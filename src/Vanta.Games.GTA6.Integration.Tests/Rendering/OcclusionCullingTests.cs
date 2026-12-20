using System;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using Xunit;
using Device = SharpDX.Direct3D11.Device;
using Buffer = SharpDX.Direct3D11.Buffer;

namespace Vanta.Games.GTA6.Integration.Tests.Rendering;

public class OcclusionCullingTests
{
	private static OcclusionCulling.Snapshot Wall(float distance, int w = 16, int h = 9, Func<int, int, bool> sky = null)
	{
		var z = new float[w * h];
		for (int y = 0; y < h; y++)
			for (int x = 0; x < w; x++)
				z[y * w + x] = sky?.Invoke(x, y) == true ? float.NegativeInfinity : -distance;
		var camera = new SceneViewProjectionParams
		{
			ViewMatrix = Matrix4x4.Identity, // looking down -Z
			ProjMatrix = Matrix4x4.CreatePerspectiveFieldOfView(1.2f, 16f / 9f, 0.5f, 5000f),
		};
		camera.ViewProjMatrix = camera.ViewMatrix * camera.ProjMatrix;
		return new OcclusionCulling.Snapshot(z, w, h, camera, 1);
	}

	private static (Vector3, Vector3) Box(Vector3 center, float half) => (center - new Vector3(half), center + new Vector3(half));

	[Fact]
	public void BoxBehindAWallIsOccluded()
	{
		var (min, max) = Box(new Vector3(0, 0, -40), 2);
		Assert.True(Wall(10).IsOccluded(min, max));
	}

	[Fact]
	public void BoxInFrontOfOrJustBehindTheWallIsKept()
	{
		var wall = Wall(10);
		var (a0, a1) = Box(new Vector3(0, 0, -5), 1);
		Assert.False(wall.IsOccluded(a0, a1));
		// Inside the 1 m + 1% margin.
		var (b0, b1) = Box(new Vector3(0, 0, -11.5f), 0.5f);
		Assert.False(wall.IsOccluded(b0, b1));
	}

	[Fact]
	public void SkyInTheRectangleKeepsTheBox()
	{
		var wall = Wall(10, sky: (x, y) => x == 8 && y == 4);
		var (min, max) = Box(new Vector3(0, 0, -40), 2);
		Assert.False(wall.IsOccluded(min, max));
		// A box far to the left of the hole is still hidden.
		var (l0, l1) = Box(new Vector3(-40, 0, -60), 2);
		Assert.True(wall.IsOccluded(l0, l1));
	}

	[Fact]
	public void NearPlaneAndOffscreenBoxesAreKept()
	{
		var wall = Wall(10);
		var (n0, n1) = Box(new Vector3(0, 0, -0.2f), 1);
		Assert.False(wall.IsOccluded(n0, n1));
		var (b0, b1) = Box(new Vector3(0, 0, 40), 2); // behind the camera
		Assert.False(wall.IsOccluded(b0, b1));
		var (o0, o1) = Box(new Vector3(500, 0, -40), 2); // outside the old screen
		Assert.False(wall.IsOccluded(o0, o1));
	}

	[Fact]
	public void LargeBoxUsesCoarseLevelsAndStaysConservative()
	{
		// Wall at 10 m except one far cell in the corner: a box covering the whole screen must be kept.
		var wall = Wall(10, w: 160, h: 90, sky: (x, y) => x == 159 && y == 89);
		var (min, max) = Box(new Vector3(0, 0, -200), 150);
		Assert.False(wall.IsOccluded(min, max));
		var solid = Wall(10, w: 160, h: 90);
		Assert.True(solid.IsOccluded(min, max));
	}

	[Fact]
	public void GpuReductionKeepsTheFarthestDepthPerCell()
	{
		var field = typeof(OcclusionCulling).GetField("ReduceBytecode", BindingFlags.Static | BindingFlags.NonPublic);
		byte[] code = ((Lazy<byte[]>)field.GetValue(null)).Value;
		Assert.NotNull(code);
		const int src = 10, dst = 3; // uneven blocks: 4,3,3 or 3,4,3 pixels
		using var device = new Device(DriverType.Warp);
		var ctx = device.ImmediateContext;
		var values = new float[src * src];
		for (int i = 0; i < values.Length; i++)
			values[i] = -(1 + i % 7);
		values[9 * src + 9] = float.NegativeInfinity; // sky in the last cell
		var desc = new Texture2DDescription
		{
			Width = src, Height = src, ArraySize = 1, MipLevels = 1, Format = Format.R32_Float,
			SampleDescription = new SampleDescription(1, 0), BindFlags = BindFlags.ShaderResource, Usage = ResourceUsage.Immutable
		};
		var handle = GCHandle.Alloc(values, GCHandleType.Pinned);
		Texture2D input;
		try { input = new Texture2D(device, desc, new SharpDX.DataRectangle(handle.AddrOfPinnedObject(), src * 4)); }
		finally { handle.Free(); }
		using var _ = input;
		using var srv = new ShaderResourceView(device, input);
		desc.Width = desc.Height = dst;
		desc.BindFlags = BindFlags.RenderTarget;
		desc.Usage = ResourceUsage.Default;
		using var output = new Texture2D(device, desc);
		using var rtv = new RenderTargetView(device, output);
		using var cb = Buffer.Create(device, BindFlags.ConstantBuffer, new[] { src, src, dst, dst });
		var vsCode = CoreShaders.GetCode<ShaderCodeVS>("DeferredSSRMainVS").Bytecode;
		using var vs = new VertexShader(device, vsCode);
		using var layout = new InputLayout(device, vsCode, new[] { new InputElement("POSITION", 0, Format.R32G32B32A32_Float, 0, 0) });
		using var quad = Buffer.Create(device, BindFlags.VertexBuffer, new float[] { -1, -1, 0, 1, -1, 3, 0, 1, 3, -1, 0, 1 });
		using var ps = new PixelShader(device, code);
		ctx.InputAssembler.InputLayout = layout;
		ctx.InputAssembler.PrimitiveTopology = PrimitiveTopology.TriangleList;
		ctx.InputAssembler.SetVertexBuffers(0, new VertexBufferBinding(quad, 16, 0));
		ctx.VertexShader.Set(vs);
		ctx.PixelShader.Set(ps);
		ctx.PixelShader.SetConstantBuffer(0, cb);
		ctx.PixelShader.SetShaderResource(0, srv);
		ctx.Rasterizer.SetViewport(0, 0, dst, dst);
		ctx.OutputMerger.SetRenderTargets(rtv);
		ctx.Draw(3, 0);
		desc.BindFlags = BindFlags.None;
		desc.Usage = ResourceUsage.Staging;
		desc.CpuAccessFlags = CpuAccessFlags.Read;
		using var staging = new Texture2D(device, desc);
		ctx.CopyResource(output, staging);
		var map = ctx.MapSubresource(staging, 0, MapMode.Read, SharpDX.Direct3D11.MapFlags.None);
		var result = new float[dst * dst];
		for (int y = 0; y < dst; y++)
			Marshal.Copy(map.DataPointer + y * map.RowPitch, result, y * dst, dst);
		ctx.UnmapSubresource(staging, 0);
		for (int oy = 0; oy < dst; oy++)
			for (int ox = 0; ox < dst; ox++)
			{
				int ax = ox * src / dst, bx = Math.Min(((ox + 1) * src + dst - 1) / dst, src);
				int ay = oy * src / dst, by = Math.Min(((oy + 1) * src + dst - 1) / dst, src);
				float expected = 0;
				for (int y = ay; y < by; y++)
					for (int x = ax; x < bx; x++)
						expected = MathF.Min(expected, values[y * src + x]);
				Assert.Equal(expected, result[oy * dst + ox]);
			}
		Assert.True(float.IsNegativeInfinity(result[dst * dst - 1]));
	}
}
