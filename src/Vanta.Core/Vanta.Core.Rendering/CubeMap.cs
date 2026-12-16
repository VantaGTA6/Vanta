using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering.DirectX;
using SharpDX.DXGI;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class CubeMap
{
	public SharpDX.Direct3D11.Device Device;

	public long VramUsage;

	public uint CubeFaceFlags;

	public SamplerState PrimarySampler;

	public GpuCubeTexture PrimaryCube;

	public Viewport PrimaryViewport;

	public Format PrimaryFormat;

	public int PrimarySize;

	public static readonly Vector3[] CubemapFwd = new Vector3[6]
	{
		Vector3.UnitX,
		-Vector3.UnitX,
		Vector3.UnitY,
		-Vector3.UnitY,
		Vector3.UnitZ,
		-Vector3.UnitZ
	};

	public static readonly Vector3[] CubemapUp = new Vector3[6]
	{
		Vector3.UnitY,
		Vector3.UnitY,
		-Vector3.UnitZ,
		Vector3.UnitZ,
		Vector3.UnitY,
		Vector3.UnitY
	};

	public bool AllFacesCompleted => CubeFaceFlags == 63;

	public static long EstimateVramUsage(int size, Format format)
	{
		return 0 + GpuCubeTexture.EstimateVramUsage(size, format);
	}

	public CubeMap(SharpDX.Direct3D11.Device device, int size, Format format)
	{
		Device = device;
		PrimarySize = size;
		PrimaryFormat = format;
		CreateBuffers();
	}

	public void Dispose()
	{
		DisposeBuffers();
	}

	public virtual void CreateBuffers()
	{
		DisposeBuffers();
		ColourF colourF = new ColourF(0f, 0f, 0f, 0f);
		Comparison comparisonFunc = Comparison.Always;
		PrimarySampler = DXUtility.CreateSamplerState(Device, TextureAddressMode.Clamp, colourF, comparisonFunc, Filter.MinMagMipLinear, 0, float.MaxValue, 0f, 0f);
		PrimaryViewport = new Viewport(0f, 0f, PrimarySize, PrimarySize, 0f, 1f);
		PrimaryCube = new GpuCubeTexture(Device, PrimarySize, PrimaryFormat);
		VramUsage += PrimaryCube.VramUsage;
	}

	public virtual void DisposeBuffers()
	{
		if (PrimarySampler != null)
		{
			PrimarySampler.Dispose();
			PrimarySampler = null;
		}
		if (PrimaryCube != null)
		{
			PrimaryCube.Dispose();
			PrimaryCube = null;
		}
		CubeFaceFlags = 0u;
		VramUsage = 0L;
	}

	public virtual void Clear(DeviceContext context)
	{
		PrimaryCube.Clear(context, new ColourF(0f, 0f, 0f, 0f));
		CubeFaceFlags = 0u;
	}

	public virtual void BeginFrame()
	{
		CubeFaceFlags = 0u;
	}

	public virtual void CubeMapFaceCompleted(Renderer renderer, DeviceContext context, RenderableSceneView face)
	{
		TryCompleteFace(renderer, context, face);
	}

	protected bool TryCompleteFace(Renderer renderer, DeviceContext context, RenderableSceneView face)
	{
		// A missing source must not erase the last valid face or count towards a complete capture.
		var source = face?.GetSceneColourSRV();
		if (source == null || PrimaryCube == null || (uint)face.Params.Cascade >= 6u)
			return false;
		int cascade = face.Params.Cascade;
		PrimaryCube.SetRenderTarget(context, cascade);
		context.Rasterizer.SetViewport(PrimaryViewport);
		renderer.CopyDirect(context, source);
		context.PixelShader.SetShaderResource(0, null);
		context.OutputMerger.SetRenderTargets((RenderTargetView)null);
		CubeFaceFlags |= (uint)(1 << cascade);
		return true;
	}
}
