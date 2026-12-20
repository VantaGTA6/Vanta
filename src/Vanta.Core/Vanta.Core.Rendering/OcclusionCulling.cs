using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using SharpDX.Direct3D11;
using Format = SharpDX.DXGI.Format;
using SampleDescription = SharpDX.DXGI.SampleDescription;
using Device = SharpDX.Direct3D11.Device;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

/// <summary>
/// Screen-space occlusion culling from the previous frames' depth.
/// <para>GPU: after the deferred HiZ pass, mip 0 of the HiZ pyramid (view-space Z, written by the shipped
/// DeferredHiZLinPS) is reduced to a small grid that keeps the FARTHEST depth of each cell. The shipped
/// coarser HiZ mips keep the nearest depth (they serve SSR), which is not conservative for occlusion, so
/// they are not used. The grid is copied to a ring of staging textures and read two frames later, so the
/// CPU never waits for the GPU.</para>
/// <para>CPU: <see cref="Snapshot.IsOccluded"/> projects an entity's world AABB with the camera of the
/// frame the grid came from. The entity is hidden only when its nearest point is behind the farthest
/// depth of every grid cell its screen rectangle touches (plus a margin). Entities crossing the near
/// plane, leaving the old screen or touching sky are always kept.</para>
/// </summary>
public sealed class OcclusionCulling : IDisposable
{
	public static Setting Enabled = Settings.Register("Render.OcclusionCulling", SettingType.Bool, true,
		"Hide objects fully behind nearer geometry, using the previous frames' depth (HiZ).");

	/// <summary>Debug: keep testing but never hide anything, so the counter shows what would be culled.</summary>
	public static Setting DebugCountOnly = Settings.Register("Render.OcclusionCullingCountOnly", SettingType.Bool, false,
		"Debug: count occluded objects without hiding them.");

	/// <summary>Grid width in cells; the height follows the aspect ratio.</summary>
	public const int GridWidth = 160;

	private const int Ring = 4;

	/// <summary>Grids dropped because the GPU had not finished them when they were due.</summary>
	public static int DroppedReadbacks;

	private static int occludedThisFrame, testedThisFrame;

	/// <summary>Objects culled by occlusion during the last completed scene update.</summary>
	public static int LastOccludedCount { get; private set; }

	/// <summary>Objects tested against an occlusion grid during the last completed scene update.</summary>
	public static int LastTestedCount { get; private set; }

	/// <summary>Why the last capture did or did not produce a grid (diagnostics).</summary>
	public static string CaptureState { get; private set; } = "not run";

	/// <summary>Called once per scene update by the renderer sync.</summary>
	internal static void NewFrame()
	{
		LastOccludedCount = Interlocked.Exchange(ref occludedThisFrame, 0);
		LastTestedCount = Interlocked.Exchange(ref testedThisFrame, 0);
	}

	internal static void CountTested() => Interlocked.Increment(ref testedThisFrame);

	private static readonly Lazy<byte[]> ReduceBytecode = new(() => VantaTwoLayerShader.CompileSource("""
		Texture2D<float> ViewZ : register(t0);
		cbuffer C : register(b0) { uint2 SrcSize; uint2 DstSize; };
		float Main(float4 p : SV_Position) : SV_Target
		{
			uint2 o = (uint2)p.xy;
			uint2 a = o * SrcSize / DstSize;
			uint2 b = min(((o + 1) * SrcSize + DstSize - 1) / DstSize, SrcSize);
			float farthest = 0.0;
			[loop] for (uint y = a.y; y < b.y; y++)
				[loop] for (uint x = a.x; x < b.x; x++)
					farthest = min(farthest, ViewZ.Load(int3(x, y, 0)));
			return farthest;
		}
		""", "OcclusionReduce", "ps_5_0"));

	private readonly Device device;
	private PixelShader reduceShader;
	private SharpDX.Direct3D11.Buffer constants;
	private Texture2D grid;
	private RenderTargetView gridRtv;
	private readonly Texture2D[] staging = new Texture2D[Ring];
	private readonly Pending[] pending = new Pending[Ring];
	private int gridW, gridH, srcW, srcH, next;
	private bool failed;

	private struct Pending
	{
		public bool Valid;
		public SceneView View;
		public SceneViewProjectionParams Params;
		public long Frame;
	}

	public OcclusionCulling(Device device)
	{
		this.device = device;
	}

	/// <summary>Reduces HiZ mip 0 of the main screen view, queues the readback and publishes an older
	/// grid to the scene view. Call right after the deferred HiZ pass; changes render targets.</summary>
	internal void Capture(Renderer renderer, DeviceContext context, RenderableSceneView view, ShaderResourceView viewZ, int width, int height)
	{
		var sceneView = view.Item;
		var streamed = view.Projections.Find(p => p.Level is StreamingLevelBase && !p.IsSubProjection);
		string skip = failed ? "failed" : sceneView == null ? "no scene view" : !Enabled.GetBool() ? "disabled"
			: viewZ == null || width < 8 || height < 8 ? "no depth"
			: device.FeatureLevel < SharpDX.Direct3D.FeatureLevel.Level_11_0 ? "feature level"
			: streamed == null ? "no streaming level" : null;
		if (skip != null)
		{
			CaptureState = skip;
			if (sceneView != null)
				sceneView.Occlusion = null;
			return;
		}
		try
		{
			EnsureResources(width, height);
			if (reduceShader == null)
				return;

			// Publish the oldest finished grid before writing a new one into its slot.
			int slot = next;
			next = (next + 1) % Ring;
			if (pending[slot].Valid)
				Publish(context, slot);

			context.OutputMerger.SetRenderTargets(gridRtv);
			context.Rasterizer.SetViewport(0, 0, gridW, gridH);
			renderer.SetShaderState(context, in ShaderState.SolidNoBlendNoDepth, force: true);
			var quad = renderer.RenderShapes.FullscreenQuad;
			context.VertexShader.Set(renderer.CommonShaders.EmptyVS.Shader);
			context.InputAssembler.InputLayout = renderer.CommonShaders.EmptyVS.GetInputLayout(device, quad.VertexLayout);
			context.PixelShader.Set(reduceShader);
			context.PixelShader.SetConstantBuffer(0, constants);
			context.PixelShader.SetShaderResource(0, viewZ);
			quad.Render(context);
			context.PixelShader.SetShaderResource(0, null);
			context.OutputMerger.SetRenderTargets((RenderTargetView)null);
			context.CopyResource(grid, staging[slot]);
			pending[slot] = new Pending { Valid = true, View = sceneView, Params = streamed.Params, Frame = renderer.CurrentFrame };
		}
		catch (SharpDX.SharpDXException ex)
		{
			failed = true;
			sceneView.Occlusion = null;
			Engine.Console.Write("Occlusion", $"Occlusion culling disabled: {ex.Message}");
		}
	}

	private void Publish(DeviceContext context, int slot)
	{
		var p = pending[slot];
		pending[slot].Valid = false;
		// Never stall the render thread on the readback: if the GPU has not finished this grid yet,
		// drop it and keep the previous snapshot.
		SharpDX.DataBox map;
		try
		{
			map = context.MapSubresource(staging[slot], 0, MapMode.Read, SharpDX.Direct3D11.MapFlags.DoNotWait);
		}
		catch (SharpDX.SharpDXException ex) when (ex.ResultCode == SharpDX.DXGI.ResultCode.WasStillDrawing)
		{
			DroppedReadbacks++;
			return;
		}
		var depth = new float[gridW * gridH];
		try
		{
			for (int y = 0; y < gridH; y++)
				Marshal.Copy(map.DataPointer + y * map.RowPitch, depth, y * gridW, gridW);
		}
		finally
		{
			context.UnmapSubresource(staging[slot], 0);
		}
		Volatile.Write(ref p.View.Occlusion, new Snapshot(depth, gridW, gridH, p.Params, p.Frame));
		CaptureState = "ok";
	}

	private void EnsureResources(int width, int height)
	{
		if (reduceShader == null)
		{
			var code = ReduceBytecode.Value;
			if (code == null)
			{
				failed = true;
				return;
			}
			reduceShader = new PixelShader(device, code);
			constants = new SharpDX.Direct3D11.Buffer(device, 16, ResourceUsage.Dynamic, BindFlags.ConstantBuffer, CpuAccessFlags.Write, ResourceOptionFlags.None, 0);
		}
		if (grid != null && width == srcW && height == srcH)
			return;
		DisposeTargets();
		srcW = width;
		srcH = height;
		gridW = Math.Min(GridWidth, width);
		gridH = Math.Max(1, (int)MathF.Round(gridW * (float)height / width));
		var desc = new Texture2DDescription
		{
			Width = gridW, Height = gridH, ArraySize = 1, MipLevels = 1, Format = Format.R32_Float,
			SampleDescription = new SampleDescription(1, 0), BindFlags = BindFlags.RenderTarget, Usage = ResourceUsage.Default
		};
		grid = new Texture2D(device, desc);
		gridRtv = new RenderTargetView(device, grid);
		desc.BindFlags = BindFlags.None;
		desc.Usage = ResourceUsage.Staging;
		desc.CpuAccessFlags = CpuAccessFlags.Read;
		for (int i = 0; i < Ring; i++)
		{
			staging[i] = new Texture2D(device, desc);
			pending[i] = default;
		}
		var box = device.ImmediateContext.MapSubresource(constants, 0, MapMode.WriteDiscard, SharpDX.Direct3D11.MapFlags.None);
		Marshal.Copy(new[] { srcW, srcH, gridW, gridH }, 0, box.DataPointer, 4);
		device.ImmediateContext.UnmapSubresource(constants, 0);
	}

	private void DisposeTargets()
	{
		gridRtv?.Dispose();
		grid?.Dispose();
		gridRtv = null;
		grid = null;
		for (int i = 0; i < Ring; i++)
		{
			staging[i]?.Dispose();
			staging[i] = null;
			pending[i] = default;
		}
	}

	public void Dispose()
	{
		DisposeTargets();
		reduceShader?.Dispose();
		constants?.Dispose();
		reduceShader = null;
		constants = null;
	}

	/// <summary>Counts an entity rejected by <see cref="Snapshot.IsOccluded"/> (thread-safe).</summary>
	internal static void CountOccluded() => Interlocked.Increment(ref occludedThisFrame);

	/// <summary>Farthest view-space depth per screen cell from an earlier frame, plus that frame's camera.</summary>
	public sealed class Snapshot
	{
		/// <summary>Do not trust a grid when the camera has jumped further than this since it was captured.</summary>
		public const float MaxCameraTravel = 30f;

		private const float NearLimit = 0.5f;

		private readonly float[][] levels;
		private readonly int[] levelW, levelH;
		private readonly Matrix4x4 view, viewProj;
		public readonly Vector3 Position;
		public readonly long Frame;

		public int Width => levelW[0];
		public int Height => levelH[0];

		/// <param name="viewZ">Row-major grid of the farthest view-space Z per cell (&lt;= 0, -inf for sky).</param>
		public Snapshot(float[] viewZ, int width, int height, in SceneViewProjectionParams camera, long frame)
		{
			view = camera.ViewMatrix;
			viewProj = camera.ViewProjMatrix;
			Position = camera.Position;
			Frame = frame;
			// Store distances (positive, +inf for sky) and a max-pyramid so large rectangles test a few cells.
			int levelsCount = 1;
			for (int w = width, h = height; w > 2 || h > 2; w = (w + 1) / 2, h = (h + 1) / 2)
				levelsCount++;
			levels = new float[levelsCount][];
			levelW = new int[levelsCount];
			levelH = new int[levelsCount];
			var top = new float[width * height];
			for (int i = 0; i < top.Length; i++)
				top[i] = float.IsFinite(viewZ[i]) ? -viewZ[i] : float.PositiveInfinity;
			levels[0] = top;
			levelW[0] = width;
			levelH[0] = height;
			for (int l = 1; l < levelsCount; l++)
			{
				int pw = levelW[l - 1], ph = levelH[l - 1];
				int w = (pw + 1) / 2, h = (ph + 1) / 2;
				var prev = levels[l - 1];
				var cur = new float[w * h];
				for (int y = 0; y < h; y++)
					for (int x = 0; x < w; x++)
					{
						int x0 = x * 2, y0 = y * 2, x1 = Math.Min(x0 + 1, pw - 1), y1 = Math.Min(y0 + 1, ph - 1);
						cur[y * w + x] = MathF.Max(MathF.Max(prev[y0 * pw + x0], prev[y0 * pw + x1]),
							MathF.Max(prev[y1 * pw + x0], prev[y1 * pw + x1]));
					}
				levels[l] = cur;
				levelW[l] = w;
				levelH[l] = h;
			}
		}

		/// <summary>True when the camera-relative box (relative to <see cref="Position"/>) is certainly hidden.</summary>
		public bool IsOccluded(Vector3 min, Vector3 max)
		{
			float nearest = float.PositiveInfinity;
			float x0 = float.PositiveInfinity, y0 = float.PositiveInfinity, x1 = float.NegativeInfinity, y1 = float.NegativeInfinity;
			for (int i = 0; i < 8; i++)
			{
				var corner = new Vector3((i & 1) != 0 ? max.X : min.X, (i & 2) != 0 ? max.Y : min.Y, (i & 4) != 0 ? max.Z : min.Z);
				float distance = -Vector3.Transform(corner, view).Z;
				if (!(distance > NearLimit))
					return false; // Touches or crosses the near plane: keep.
				nearest = MathF.Min(nearest, distance);
				var clip = Vector4.Transform(new Vector4(corner, 1f), viewProj);
				if (!(clip.W > 1e-4f))
					return false;
				float nx = clip.X / clip.W, ny = clip.Y / clip.W;
				x0 = MathF.Min(x0, nx); x1 = MathF.Max(x1, nx);
				y0 = MathF.Min(y0, ny); y1 = MathF.Max(y1, ny);
			}
			if (x1 < -1f || x0 > 1f || y1 < -1f || y0 > 1f)
				return false; // Outside the captured screen: no information.
			int w = levelW[0], h = levelH[0];
			// NDC -> cells, grown by one cell for the stale camera and the rasterizer's coverage rules.
			int cx0 = Math.Clamp((int)MathF.Floor((Math.Max(x0, -1f) + 1f) * 0.5f * w) - 1, 0, w - 1);
			int cx1 = Math.Clamp((int)MathF.Floor((Math.Min(x1, 1f) + 1f) * 0.5f * w) + 1, 0, w - 1);
			int cy0 = Math.Clamp((int)MathF.Floor((1f - Math.Min(y1, 1f)) * 0.5f * h) - 1, 0, h - 1);
			int cy1 = Math.Clamp((int)MathF.Floor((1f - Math.Max(y0, -1f)) * 0.5f * h) + 1, 0, h - 1);
			// Pick the level where the rectangle spans at most 4 cells per axis.
			int level = 0;
			while (level + 1 < levels.Length && (cx1 - cx0 >= 4 || cy1 - cy0 >= 4))
			{
				cx0 >>= 1; cx1 >>= 1; cy0 >>= 1; cy1 >>= 1;
				level++;
			}
			var cells = levels[level];
			int lw = levelW[level];
			float farthest = 0f;
			for (int y = cy0; y <= cy1; y++)
				for (int x = cx0; x <= cx1; x++)
					farthest = MathF.Max(farthest, cells[y * lw + x]);
			// Margin: 1 m plus 1% for depth quantisation and the LOD the occluder was drawn with.
			return nearest > farthest * 1.01f + 1f;
		}
	}
}
