using System.Linq;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using SharpDX;
using SharpDX.DXGI;
using SharpDX.Diagnostics;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering.DirectX;

public class DXManager
{
	private VantaCore Core;

	private DXForm Form;

	private SharpDX.Direct3D11.Device Device;

	private DeviceContext Context;

	private SwapChain SwapChain;

	private Texture2D BackBuffer;

	private Texture2D DepthBuffer;

	private RenderTargetView TargetView;

	private DepthStencilView DepthView;

	private volatile bool Running;

	private volatile bool Resizing;

	private Thread RenderThread;

	private object SyncRoot = new object();

	private Size BeginSize;

	private Viewport Viewport;

	private bool AutoStartLoop;

	private bool UseDebugDevice;

	private bool EnableObjectTracking;
	private FrameGpuTiming PendingGpuTiming;
	private VantaDiagnostics.Request PendingGpuRequest;
	private VantaDiagnostics.FrameStats PendingGpuStats;
	private long GpuReadStarted;
	private object forwardAudit;
	private int drawAuditIndex;
	private readonly System.Collections.Generic.List<object> drawAuditRows=new();
	private static readonly Lazy<byte[]> MsReadBytecode=new(()=>Vanta.Core.Shaders.VantaTwoLayerShader.CompileSource("""
Texture2DMS<float4> Source : register(t0);
RWStructuredBuffer<float4> Output : register(u0);
[numthreads(8,8,1)] void Main(uint3 p:SV_DispatchThreadID) {
 uint w,h,n;Source.GetDimensions(w,h,n);
 if(p.x>=w||p.y>=h)return;
 for(uint i=0;i<n;i++)Output[(p.y*w+p.x)*n+i]=Source.Load(p.xy,i);
}
""","ForwardAuditMS","cs_5_0"));
	private byte[] ReadAuditTexture(DeviceContext ctx,Texture2D source,bool depth)
	{
		var desc=source.Description;
		if(desc.SampleDescription.Count>1)
		{
			var copyDesc=desc;copyDesc.BindFlags=BindFlags.ShaderResource;copyDesc.OptionFlags=ResourceOptionFlags.None;
			if(depth)copyDesc.Format=Format.R32_Typeless;
			using var copy=new Texture2D(Device,copyDesc);
			ctx.CopyResource(source,copy);
			using var srv=new ShaderResourceView(Device,copy,new ShaderResourceViewDescription{Format=depth?Format.R32_Float:desc.Format,Dimension=ShaderResourceViewDimension.Texture2DMultisampled});
			int count=desc.Width*desc.Height*desc.SampleDescription.Count;
			var output=new GpuDBuffer<System.Numerics.Vector4>(Device,count);
			using var stage=new SharpDX.Direct3D11.Buffer(Device,new BufferDescription{SizeInBytes=count*16,Usage=ResourceUsage.Staging,CpuAccessFlags=CpuAccessFlags.Read});
			using var cs=new ComputeShader(Device,MsReadBytecode.Value);
			using var prevShader=ctx.ComputeShader.Get();
			using var prevSrv=ctx.ComputeShader.GetShaderResources(0,1)[0];
			using var prevUav=ctx.ComputeShader.GetUnorderedAccessViews(0,1)[0];
			try{
				ctx.ComputeShader.Set(cs);ctx.ComputeShader.SetShaderResource(0,srv);ctx.ComputeShader.SetUnorderedAccessView(0,output.UAV);
				ctx.Dispatch((desc.Width+7)/8,(desc.Height+7)/8,1);
				ctx.ComputeShader.SetUnorderedAccessView(0,null);ctx.ComputeShader.SetShaderResource(0,null);
				ctx.CopyResource(output.Buffer,stage);
				var map=ctx.MapSubresource(stage,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
				try{
					var data=new byte[count*16];Marshal.Copy(map.DataPointer,data,0,data.Length);return data;
				}finally{ctx.UnmapSubresource(stage,0);}
			}finally{
				ctx.ComputeShader.Set(prevShader);ctx.ComputeShader.SetShaderResource(0,prevSrv);ctx.ComputeShader.SetUnorderedAccessView(0,prevUav);
				output.Dispose();
			}
		}
		int bpp=desc.Format==Format.R32G32B32A32_Float?16:4;
		desc.Usage=ResourceUsage.Staging;desc.BindFlags=BindFlags.None;desc.CpuAccessFlags=CpuAccessFlags.Read;desc.OptionFlags=ResourceOptionFlags.None;
		using var staging=new Texture2D(Device,desc);ctx.CopyResource(source,staging);
		var mapped=ctx.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
		try{
			byte[] data=new byte[desc.Width*desc.Height*bpp];
			for(int y=0;y<desc.Height;y++)Marshal.Copy(mapped.DataPointer+y*mapped.RowPitch,data,y*desc.Width*bpp,desc.Width*bpp);
			return data;
		}finally{ctx.UnmapSubresource(staging,0);}
	}
	internal bool DrawAuditEnabled => VantaDiagnostics.PreviewMemberAudit && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_DRAW_SURFACES"));
	private object SaveDrawSurface(DeviceContext ctx,Texture2D tex,bool depth,string stem)
	{
		if(tex==null)return null;
		var desc=tex.Description;byte[] data=ReadAuditTexture(ctx,tex,depth);
		using(var file=System.IO.File.Create(stem+".gz"))
		using(var gz=new System.IO.Compression.GZipStream(file,System.IO.Compression.CompressionLevel.Fastest))gz.Write(data,0,data.Length);
		return new {File=System.IO.Path.GetFileName(stem)+".gz",desc.Width,desc.Height,Format=desc.Format.ToString(),Samples=desc.SampleDescription.Count,Quality=desc.SampleDescription.Quality,
			Hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)),Bytes=data.Length};
	}
	internal void CaptureDrawAudit(DeviceContext ctx,long frame,string mesh,string bucket,string phase,string state,bool clip)
	{
		if(!DrawAuditEnabled)return;
		var dir=Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_DRAW_SURFACES");System.IO.Directory.CreateDirectory(dir);
		var views=ctx.OutputMerger.GetRenderTargets(1,out var depthView);
		using var dsv=depthView;using var rtv=views[0];
		using var colorResource=rtv?.Resource;using var depthResource=dsv?.Resource;
		using var color=colorResource?.QueryInterface<Texture2D>();using var depth=depthResource?.QueryInterface<Texture2D>();
		using var blend=ctx.OutputMerger.GetBlendState(out var factor,out int sampleMask);
		using var ds=ctx.OutputMerger.GetDepthStencilState(out int stencil);
		var b=blend?.Description;var t=b?.RenderTarget[0];var d=ds?.Description;
		string stem=System.IO.Path.Combine(dir,$"{frame}-{drawAuditIndex++:D3}");
		var c=SaveDrawSurface(ctx,color,false,stem+"-color");var z=SaveDrawSurface(ctx,depth,true,stem+"-depth");
		object resolved=null;
		if(color!=null && color.Description.SampleDescription.Count>1 &&
		   Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_DRAW_RESOLVE")=="1")
		{
			var desc=color.Description;
			using var copy=new Texture2D(Device,desc);
			ctx.CopyResource(color,copy);
			desc.SampleDescription=new SampleDescription(1,0);
			desc.BindFlags=BindFlags.None;desc.OptionFlags=ResourceOptionFlags.None;
			using var dst=new Texture2D(Device,desc);
			ctx.ResolveSubresource(copy,0,dst,0,desc.Format);
			resolved=SaveDrawSurface(ctx,dst,false,stem+"-resolved");
		}
		drawAuditRows.Add(new {Frame=frame,Mesh=mesh,Bucket=bucket,Phase=phase,State=state,Clip=clip,Color=c,Depth=z,Resolved=resolved,
			Blend=new{A2C=b.HasValue?(bool?)b.Value.AlphaToCoverageEnable:null,Enabled=t.HasValue?(bool?)t.Value.IsBlendEnabled:null,Src=t?.SourceBlend.ToString(),Dst=t?.DestinationBlend.ToString(),
			Op=t?.BlendOperation.ToString(),SrcAlpha=t?.SourceAlphaBlend.ToString(),DstAlpha=t?.DestinationAlphaBlend.ToString(),AlphaOp=t?.AlphaBlendOperation.ToString(),Write=t?.RenderTargetWriteMask.ToString(),SampleMask=sampleMask},
			DepthState=new{Enabled=d.HasValue?(bool?)d.Value.IsDepthEnabled:null,Write=d?.DepthWriteMask.ToString(),Comparison=d?.DepthComparison.ToString()}});
	}
	internal void CaptureForwardDrawFinal(DeviceContext ctx,GpuTexture primary,long frame)
	{
		if(!DrawAuditEnabled)return;
		var dir=Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_DRAW_SURFACES");
		System.IO.Directory.CreateDirectory(dir);
		string stem=System.IO.Path.Combine(dir,$"{frame}-final");
		var color=primary?.TextureMS??primary?.Texture??BackBuffer;
		var depth=primary?.DepthMS??primary?.Depth??DepthBuffer;
		var scene=Core.SceneMan.MainScene;var light=scene?.DefaultDirectionalLight?.Params;
		forwardAudit=new {Frame=frame,HDR=primary!=null,Color=SaveDrawSurface(ctx,color,false,stem+"-color"),Depth=SaveDrawSurface(ctx,depth,true,stem+"-depth"),
			LightDirection=light.HasValue?VantaDiagnostics.Coordinates(light.Value.Direction):null,LightColor=light.HasValue?VantaDiagnostics.Coordinates(light.Value.Colour1):null,Draws=drawAuditRows.ToArray(),IBL=VantaDiagnostics.EnvironmentMapEnabled,Post=Renderer.EnablePostProcessing.GetBool()};
	}

	internal void CaptureForwardAudit(DeviceContext ctx,GpuTexture primary,long frame)
	{
		var dir=Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_FORWARD_SURFACES");
		if(string.IsNullOrEmpty(dir))return;
		var depth=primary?.Depth??DepthBuffer;
		var color=primary?.Texture??BackBuffer;
		if(depth?.Description.SampleDescription.Count!=1 || color?.Description.SampleDescription.Count!=1)
			throw new InvalidOperationException("Forward audit requires single sample surfaces.");
		System.IO.Directory.CreateDirectory(dir);
		byte[] Read(Texture2D source,int bpp)
		{
			var desc=source.Description;
			desc.Usage=ResourceUsage.Staging;desc.BindFlags=BindFlags.None;desc.CpuAccessFlags=CpuAccessFlags.Read;desc.OptionFlags=ResourceOptionFlags.None;
			using var stage=new Texture2D(Device,desc);
			ctx.CopyResource(source,stage);
			var map=ctx.MapSubresource(stage,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
			try{
				byte[] data=new byte[desc.Width*desc.Height*bpp];
				for(int y=0;y<desc.Height;y++)Marshal.Copy(map.DataPointer+y*map.RowPitch,data,y*desc.Width*bpp,desc.Width*bpp);
				return data;
			}finally{ctx.UnmapSubresource(stage,0);}
		}
		var d=Read(depth,4);var c=Read(color,primary==null?4:16);
		string stem=System.IO.Path.Combine(dir,frame.ToString(System.Globalization.CultureInfo.InvariantCulture));
		System.IO.File.WriteAllBytes(stem+".depth",d);System.IO.File.WriteAllBytes(stem+".color",c);
		var scene=Core.SceneMan.MainScene;
		var light=scene?.DefaultDirectionalLight?.Params;
		forwardAudit=new {Frame=frame,Width=depth.Description.Width,Height=depth.Description.Height,
			ColorWidth=color.Description.Width,ColorHeight=color.Description.Height,
			ColorFormat=color.Description.Format.ToString(),DepthFormat=depth.Description.Format.ToString(),
			HDR=primary!=null,Stem=frame.ToString(System.Globalization.CultureInfo.InvariantCulture),
			DepthHash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(d)),
			ColorHash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(c)),
			LightDirection=light.HasValue?VantaDiagnostics.Coordinates(light.Value.Direction):null,
			LightColor=light.HasValue?VantaDiagnostics.Coordinates(light.Value.Colour1):null};
	}


	public static Setting InactiveSleepTime = Settings.Register("Render.InactiveSleepTime", SettingType.Int, 50);

	public static Setting MultiSampleCount = Settings.Register("Render.MultiSampleCount", SettingType.Int, 4, requireRestart: true);

	public static Setting MultiSampleQuality = Settings.Register("Render.MultiSampleQuality", SettingType.Int, 0, requireRestart: true);

	public Colour ClearColour = Colour.Black;

	public bool Init(VantaCore core, bool autostart = true)
	{
		Core = core;
		Form = core.Form;
		AutoStartLoop = autostart;
		try
		{
			CreateDevice();
			CreateBuffers();
			VantaDiagnostics.AdapterInfoProvider = AdapterInfo;
			VantaDiagnostics.GpuCacheStatsProvider = () =>
			{
				var cache = Core.Renderer.RenderableCache;
				return new
				{
					Budget = cache.BudgetDescription,
					Lookups = cache.AllLookups.Select(l => new
					{
						Kind = l.GetType().GenericTypeArguments.LastOrDefault()?.Name,
						UseBytes = Interlocked.Read(ref l.CacheUse), LimitBytes = l.CacheLimit,
						Loaded = l.CurrentLoadedCount, Queued = l.QueueLength,
						l.EvictedItems, l.EvictedBytes, l.StaleLoadsSkipped, l.RejectedByBudget, l.OverBudgetLoads
					}).ToArray()
				};
			};
			VantaDiagnostics.GpuUploadQueueProvider = () =>
			{
				int queued = 0;
				foreach (var lookup in Core.Renderer.RenderableCache.AllLookups)
					queued += lookup.QueueLength;
				return queued;
			};
			Form.DXFormLoaded += Form_Loaded;
			Form.DXFormClosing += Form_FormClosing;
			Form.DXFormResized += Form_Resized;
			Form.DXFormResizeBegin += Form_ResizeBegin;
			Form.DXFormResizeEnd += Form_ResizeEnd;
			if (autostart)
			{
				Core.InitScene(Device);
			}
			return true;
		}
		catch (Exception ex)
		{
			Form.ShowErrorMessage("Unable to initialise DirectX11.", ex);
			return false;
		}
	}

	private void CreateDevice()
	{
		Size outputSize = Form.OutputSize;
		SwapChainDescription swapChainDescription = new SwapChainDescription
		{
			BufferCount = 2,
			Flags = SwapChainFlags.None,
			IsWindowed = true,
			ModeDescription = new ModeDescription(outputSize.Width, outputSize.Height, new Rational(0, 0), Format.R8G8B8A8_UNorm),
			OutputHandle = Form.OutputHandle,
			SampleDescription = new SampleDescription(MultiSampleCount.GetInt(), MultiSampleQuality.GetInt()),
			SwapEffect = SwapEffect.Discard,
			Usage = Usage.RenderTargetOutput
		};
		FeatureLevel[] featureLevels = new FeatureLevel[3]
		{
			FeatureLevel.Level_11_0,
			FeatureLevel.Level_10_1,
			FeatureLevel.Level_10_0
		};
		DeviceCreationFlags flags = DeviceCreationFlags.None;
		if (UseDebugDevice)
		{
			flags = DeviceCreationFlags.Debug;
		}
		if (EnableObjectTracking)
		{
			Configuration.EnableObjectTracking = true;
		}
		SharpDX.Direct3D11.Device device = null;
		SwapChain swapChain = null;
		Exception ex = null;
		bool flag = false;
		try
		{
			SharpDX.Direct3D11.Device.CreateWithSwapChain(DriverType.Hardware, flags, featureLevels, swapChainDescription, out device, out swapChain);
			flag = true;
		}
		catch (Exception ex2)
		{
			ex = ex2;
		}
		if (!flag)
		{
			MultiSampleCount.Set(1);
			MultiSampleQuality.Set(0);
			swapChainDescription.SampleDescription = new SampleDescription(1, 0);
			try
			{
				SharpDX.Direct3D11.Device.CreateWithSwapChain(DriverType.Hardware, flags, featureLevels, swapChainDescription, out device, out swapChain);
				flag = true;
			}
			catch (Exception ex3)
			{
				ex = ex3;
			}
		}
		if (!flag)
		{
			string text = "Error initialising the graphics device.\nPlease ensure your system meets the minimum requirements and that your graphics drivers are up to date.\nMake sure you're not using an embedded GPU.";
			if (ex != null)
			{
				text = text + "\n\nException info: " + ex.ToString();
			}
			throw new Exception(text);
		}
		Device = device;
		Context = device.ImmediateContext;
		SwapChain = swapChain;
	}

	private void CreateBuffers()
	{
		DisposeBuffers();
		BackBuffer = SharpDX.Direct3D11.Resource.FromSwapChain<Texture2D>(SwapChain, 0);
		TargetView = new RenderTargetView(Device, BackBuffer);
		DepthBuffer = new Texture2D(Device, new Texture2DDescription
		{
			Format = Format.D32_Float,
			ArraySize = 1,
			MipLevels = 1,
			Width = BackBuffer.Description.Width,
			Height = BackBuffer.Description.Height,
			SampleDescription = new SampleDescription(MultiSampleCount.GetInt(), 0),
			Usage = ResourceUsage.Default,
			BindFlags = BindFlags.DepthStencil,
			CpuAccessFlags = CpuAccessFlags.None,
			OptionFlags = ResourceOptionFlags.None
		});
		DepthView = new DepthStencilView(Device, DepthBuffer);
		Viewport.Width = BackBuffer.Description.Width;
		Viewport.Height = BackBuffer.Description.Height;
		Viewport.MinDepth = 0f;
		Viewport.MaxDepth = 1f;
		Viewport.X = 0f;
		Viewport.Y = 0f;
	}

	private void DisposeBuffers()
	{
		if (TargetView != null)
		{
			TargetView.Dispose();
		}
		if (BackBuffer != null)
		{
			BackBuffer.Dispose();
		}
		if (DepthView != null)
		{
			DepthView.Dispose();
		}
		if (DepthBuffer != null)
		{
			DepthBuffer.Dispose();
		}
		TargetView = null;
		BackBuffer = null;
		DepthView = null;
		DepthBuffer = null;
	}

	private void DisposeDevice()
	{
		PendingGpuRequest?.Fail(new InvalidOperationException("The graphics device closed before the GPU sample completed."));
		ClearGpuFrameStats();
		if (SwapChain != null)
		{
			SwapChain.Dispose();
		}
		if (Context != null)
		{
			Context.Dispose();
		}
		if (Device != null)
		{
			Device.Dispose();
		}
		SwapChain = null;
		Context = null;
		Device = null;
	}

	private void Cleanup()
	{
		Monitor.Enter(SyncRoot);
		if (!Running)
		{
			Monitor.Exit(SyncRoot);
			return;
		}
		Running = false;
		Core.CleanupScene();
		DisposeBuffers();
		DisposeDevice();
		if (EnableObjectTracking)
		{
			List<ObjectReference> list = ObjectTracker.FindActiveObjects();
			if (list != null && list != null && list.Count > 0)
			{
				string text = ObjectTracker.ReportActiveObjects();
				Form.ShowErrorMessage("Objects still live on graphics device!\n" + text);
			}
		}
		Monitor.Exit(SyncRoot);
	}

	private void Resize()
	{
		if (!Resizing)
		{
			Monitor.Enter(SyncRoot);
			Size outputSize = Form.OutputSize;
			int width = outputSize.Width;
			int height = outputSize.Height;
			if (TargetView != null)
			{
				TargetView.Dispose();
			}
			if (BackBuffer != null)
			{
				BackBuffer.Dispose();
			}
			SwapChain.ResizeBuffers(1, width, height, Format.Unknown, SwapChainFlags.AllowModeSwitch);
			CreateBuffers();
			Monitor.Exit(SyncRoot);
			Core.BuffersResized(width, height);
		}
	}

	private void Form_Loaded(object sender, EventArgs e)
	{
		if (AutoStartLoop)
		{
			StartRenderLoop();
		}
	}

	private void Form_FormClosing(object sender, EventArgs e)
	{
		Cleanup();
	}

	private void Form_Resized(object sender, EventArgs e)
	{
		Resize();
	}

	private void Form_ResizeBegin(object sender, EventArgs e)
	{
		BeginSize = Form.OutputSize;
		Resizing = true;
	}

	private void Form_ResizeEnd(object sender, EventArgs e)
	{
		Resizing = false;
		if (Form.OutputSize != BeginSize)
		{
			Resize();
		}
	}

	public void Start()
	{
		Core.InitScene(Device);
		StartRenderLoop();
	}

	private void StartRenderLoop()
	{
		if (RenderThread == null)
		{
			Running = true;
			RenderThread = new Thread(RenderLoop);
			RenderThread.Name = "Vanta Render Thread";
			RenderThread.Priority = ThreadPriority.Highest;
			RenderThread.Start();
		}
	}

	private void RenderLoop()
	{
		while (Running)
		{
			while (Resizing)
			{
				try
				{
					SwapChain.Present(1, PresentFlags.None);
				}
				catch
				{
				}
				Thread.Sleep(10);
			}
			while (Form.IsMinimized)
			{
				Thread.Sleep(10);
				if (Form.IsDisposed)
				{
					return;
				}
			}
			if (!Form.IsActive)
			{
				Core.InputMan?.SetMouseCursorVisible(visible: true);
				if (InactiveSleepTime.GetInt() > 0)
				{
					Thread.Sleep(InactiveSleepTime.GetInt());
				}
				DeviceContext context = Context;
				if (context == null || context.IsDisposed)
				{
					break;
				}
			}
			if (Form.IsDisposed)
			{
				Cleanup();
				break;
			}
			if (!Monitor.TryEnter(SyncRoot, 1000))
			{
				Thread.Sleep(1000);
				continue;
			}
			if (!Running)
			{
				Monitor.Exit(SyncRoot);
				break;
			}
			CompleteGpuFrameStats();
			var auditCapture = (Renderer.DiagnosticStaticFrameAudit || VantaDiagnostics.PreviewMemberAudit) ? VantaDiagnostics.Take("capture") : null;
			long auditPreviousFrame = Core.Renderer.CurrentFrame;
			Core.Renderer.CollectStaticFrameAudit = auditCapture != null;
			forwardAudit=null;drawAuditRows.Clear();drawAuditIndex=0;
			var frameStats = PendingGpuTiming == null ? VantaDiagnostics.Take("frame_stats") : null;
			if (frameStats == null)
			{
				Core.RenderScene(Context);
			}
			else if (Core.PauseRendering)
			{
				frameStats.Fail(new InvalidOperationException("Rendering is paused."));
			}
			else
			{
				var renderer = Core.Renderer;
				long previousFrame = renderer.CurrentFrame;
				var timing = frameStats.IncludeGpu ? FrameGpuTiming.TryStart(Device, Context) : null;
				long started = System.Diagnostics.Stopwatch.GetTimestamp();
				renderer.BeginFrameStats();
				try
				{
					Core.RenderScene(Context);
					var stats = renderer.EndFrameStats(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
					timing?.Stop(Context);
					if (stats.FrameNumber == previousFrame)
						frameStats.Fail(new InvalidOperationException("No render frame was produced."));
					else if (timing == null)
						frameStats.Complete(stats);
					else
					{
						PendingGpuTiming = timing;
						PendingGpuRequest = frameStats;
						PendingGpuStats = stats;
						GpuReadStarted = System.Diagnostics.Stopwatch.GetTimestamp();
						timing = null;
					}
				}
				catch (Exception ex)
				{
					renderer.EndFrameStats(0);
					frameStats.Fail(ex);
					throw;
				}
				finally
				{
					timing?.Dispose();
				}
			}
			if (((Renderer.DiagnosticStaticFrameAudit || VantaDiagnostics.PreviewMemberAudit) ? auditCapture : VantaDiagnostics.Take("capture")) is { } capture)
			{
				try
				{
					if (auditCapture != null && Core.Renderer.CurrentFrame == auditPreviousFrame)
						throw new InvalidOperationException("No audited render frame was produced.");
					var frame=CaptureBackBuffer();
					if(VantaDiagnostics.PreviewMemberAudit)
					{
						using var proc=System.Diagnostics.Process.GetCurrentProcess();
						using var dx=Device.QueryInterface<SharpDX.DXGI.Device>();
						using var adapter=dx.Adapter;
						using var a3=adapter.QueryInterface<SharpDX.DXGI.Adapter3>();
						var local=a3.QueryVideoMemoryInfo(0,SharpDX.DXGI.MemorySegmentGroup.Local);
						var nonlocal=a3.QueryVideoMemoryInfo(0,SharpDX.DXGI.MemorySegmentGroup.NonLocal);
						var cache=Core.Renderer.RenderableCache;
						frame=frame with { PreviewAudit=new {Frame=Core.Renderer.CurrentFrame,
							State=VantaDiagnostics.PreviewMemberState(Core.SceneMan.MainScene),
							Draws=Core.Renderer.StaticFrameDraws.ToArray(),
							Cache=cache.AllLookups.Select(x=>new{x.CacheUse,x.CurrentLoadedCount,x.CurrentCacheCount,x.QueueLength}).ToArray(),
							Private=proc.PrivateMemorySize64,Working=proc.WorkingSet64,Managed=GC.GetTotalMemory(false),
							Local=local.CurrentUsage,NonLocal=nonlocal.CurrentUsage,
							HDR=Renderer.EnableHDRRendering.GetBool(),ForwardSurface=forwardAudit,
							Time=Core.SceneMan.MainScene?.TimeOfDay } };
					}
					capture.Complete(frame);
				}
				catch (Exception ex) { capture.Fail(ex); }
				finally { Core.Renderer.CollectStaticFrameAudit = false; }
			}
			try
			{
				SwapChain.Present(1, PresentFlags.None);
			}
			catch (Exception ex)
			{
				Form.ShowErrorMessage("Error presenting swap chain!", ex);
				Running = false;
			}
			Monitor.Exit(SyncRoot);
		}
	}

	private void CompleteGpuFrameStats()
	{
		if (PendingGpuTiming == null)
			return;

		double? milliseconds = null;
		try
		{
			if (!PendingGpuTiming.TryRead(Context, out milliseconds)
				&& System.Diagnostics.Stopwatch.GetElapsedTime(GpuReadStarted) < TimeSpan.FromSeconds(2))
				return;
		}
		catch (SharpDXException)
		{
			// The GPU sample can fail independently of the CPU and draw counters.
		}

		PendingGpuRequest.Complete(PendingGpuStats with { GpuRenderMilliseconds = milliseconds });
		ClearGpuFrameStats();
	}

	private void ClearGpuFrameStats()
	{
		PendingGpuTiming?.Dispose();
		PendingGpuTiming = null;
		PendingGpuRequest = null;
		PendingGpuStats = null;
	}

	private sealed class FrameGpuTiming : IDisposable
	{
		private Query disjoint;
		private Query begin;
		private Query end;

		public static FrameGpuTiming TryStart(SharpDX.Direct3D11.Device device, DeviceContext context)
		{
			var timing = new FrameGpuTiming();
			try
			{
				timing.disjoint = new Query(device, new QueryDescription { Type = QueryType.TimestampDisjoint });
				timing.begin = new Query(device, new QueryDescription { Type = QueryType.Timestamp });
				timing.end = new Query(device, new QueryDescription { Type = QueryType.Timestamp });
				context.Begin(timing.disjoint);
				context.End(timing.begin);
				return timing;
			}
			catch (SharpDXException)
			{
				timing.Dispose();
				return null;
			}
		}

		public void Stop(DeviceContext context)
		{
			context.End(end);
			context.End(disjoint);
		}

		public bool TryRead(DeviceContext context, out double? milliseconds)
		{
			milliseconds = null;
			const AsynchronousFlags readWithoutFlush = AsynchronousFlags.DoNotFlush;
			if (!context.GetData(disjoint, readWithoutFlush, out QueryDataTimestampDisjoint clock))
				return false;
			if (clock.Disjoint || clock.Frequency == 0)
				return true;
			if (!context.GetData(begin, readWithoutFlush, out ulong first)
				|| !context.GetData(end, readWithoutFlush, out ulong last))
				return false;
			if (last >= first)
				milliseconds = (last - first) * 1000.0 / clock.Frequency;
			return true;
		}

		public void Dispose()
		{
			disjoint?.Dispose();
			begin?.Dispose();
			end?.Dispose();
		}
	}

	private int diagnosticCsmSequence;

	private void CaptureDiagnosticCsm()
	{
		string directory = Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_CSM_DIR");
		if (string.IsNullOrWhiteSpace(directory) || !Array.Exists(Environment.GetCommandLineArgs(), a => a == "--diagnostics")) return;
		if (!string.IsNullOrEmpty(VantaDiagnostics.DeferredDebugSelection.Buffer)) return;
		CSMShadowmap csm = null;
		foreach (var view in Core.Renderer.RenderViews)
			if (view.Type == SceneViewType.Screen && view.DefaultCSMShadowmap is CSMShadowmap shadow) { csm = shadow; break; }
		if (csm?.DepthTexture == null) return;
		var desc = csm.DepthTexture.Description;
		if (desc.Format != Format.R32_Typeless || desc.SampleDescription.Count != 1)
			throw new NotSupportedException("Unexpected CSM atlas format.");
		desc.BindFlags = BindFlags.None;
		desc.OptionFlags = ResourceOptionFlags.None;
		desc.Usage = ResourceUsage.Staging;
		desc.CpuAccessFlags = CpuAccessFlags.Read;
		using var staging = new Texture2D(Device, desc);
		Context.CopyResource(csm.DepthTexture, staging);
		var data = Context.MapSubresource(staging, 0, MapMode.Read, SharpDX.Direct3D11.MapFlags.None);
		byte[] bytes = new byte[checked(desc.Width * desc.Height * 4)];
		try {
			for (int y = 0; y < desc.Height; y++) Marshal.Copy(data.DataPointer + y * data.RowPitch, bytes, y * desc.Width * 4, desc.Width * 4);
		} finally { Context.UnmapSubresource(staging, 0); }
		System.IO.Directory.CreateDirectory(directory);
		var path = System.IO.Path.Combine(directory, $"atlas-{++diagnosticCsmSequence:D4}");
		System.IO.File.WriteAllBytes(path + ".f32", bytes);
		if (Core.Renderer.CollectStaticFrameAudit)
		{
			var scene = Core.Renderer.RenderViews.Find(v => v.Type == SceneViewType.Screen)?.Item?.Scene;
			var draws = Core.Renderer.StaticFrameDraws.ToArray();
			Array.Sort(draws, StringComparer.Ordinal);
			System.IO.File.WriteAllText(path + ".draws", string.Join("\n", draws));
			System.IO.File.WriteAllText(path + ".state", System.Text.Json.JsonSerializer.Serialize(new {
				Frame = Core.Renderer.CurrentFrame, TimeOfDay = scene?.TimeOfDay, Count = draws.Length
			}));
		}
		var meta = new {
			desc.Width, desc.Height, Format = desc.Format.ToString(),
			Origin = csm.View.SceneOrigin, Camera = csm.View.SceneCamPos, Light = csm.View.LightDirection,
			Cascades = csm.View.RenderCascades, Bias = csm.View.RenderVars.Bias,
			Blur = csm.View.RenderVars.BlurBetweenCascades, MaxDistance = csm.View.RenderVars.ShadowMaxDistance
		};
		System.IO.File.WriteAllText(path + ".json", System.Text.Json.JsonSerializer.Serialize(meta,
			new System.Text.Json.JsonSerializerOptions { IncludeFields = true, WriteIndented = true }));
	}

	private SharpDX.DXGI.Adapter3 videoMemoryAdapter;
	private bool videoMemoryQueryUnavailable;

	/// <summary>Process VRAM use reported by DXGI for the local (dedicated) segment, or null where unsupported.</summary>
	internal long? QueryLocalVideoMemoryUsage() => QueryVideoMemory()?.CurrentUsage;

	/// <summary>OS VRAM budget for this process on the local segment, or null where unsupported.</summary>
	internal long? QueryLocalVideoMemoryBudget() => QueryVideoMemory()?.Budget;

	private SharpDX.DXGI.QueryVideoMemoryInformation? QueryVideoMemory()
	{
		if (videoMemoryQueryUnavailable || Device == null)
			return null;
		try
		{
			if (videoMemoryAdapter == null)
			{
				using var dxgiDevice = Device.QueryInterface<SharpDX.DXGI.Device>();
				using var adapter = dxgiDevice.Adapter;
				videoMemoryAdapter = adapter.QueryInterface<SharpDX.DXGI.Adapter3>();
			}
			var info = videoMemoryAdapter.QueryVideoMemoryInfo(0, SharpDX.DXGI.MemorySegmentGroup.Local);
			return info;
		}
		catch (SharpDXException)
		{
			videoMemoryQueryUnavailable = true;
			return null;
		}
	}

	/// <summary>Adapter description and dedicated VRAM, for benchmark reports.</summary>
	internal (string Name, long DedicatedBytes)? AdapterInfo()
	{
		try
		{
			if (Device == null) return null;
			using var dxgiDevice = Device.QueryInterface<SharpDX.DXGI.Device>();
			using var adapter = dxgiDevice.Adapter;
			var d = adapter.Description;
			return (d.Description?.TrimEnd('\0'), (long)d.DedicatedVideoMemory);
		}
		catch (SharpDXException) { return null; }
	}

	private VantaDiagnostics.Frame CaptureBackBuffer()
	{
		CaptureDiagnosticCsm();
		var description = BackBuffer.Description;
		if (description.Format != Format.R8G8B8A8_UNorm)
			throw new NotSupportedException($"Unexpected back buffer format: {description.Format}.");

		int samples = description.SampleDescription.Count;
		description.SampleDescription = new SampleDescription(1, 0);
		description.BindFlags = BindFlags.None;
		description.OptionFlags = ResourceOptionFlags.None;
		description.Usage = ResourceUsage.Default;
		using var resolved = samples > 1 ? new Texture2D(Device, description) : null;
		if (resolved != null)
			Context.ResolveSubresource(BackBuffer, 0, resolved, 0, description.Format);

		description.Usage = ResourceUsage.Staging;
		description.CpuAccessFlags = CpuAccessFlags.Read;
		using var staging = new Texture2D(Device, description);
		Context.CopyResource(resolved ?? BackBuffer, staging);
		var data = Context.MapSubresource(staging, 0, MapMode.Read, SharpDX.Direct3D11.MapFlags.None);
		try
		{
			int stride = description.Width * 4;
			var pixels = new byte[checked(stride * description.Height)];
			for (int y = 0; y < description.Height; y++)
				Marshal.Copy(data.DataPointer + y * data.RowPitch, pixels, y * stride, stride);
			return new VantaDiagnostics.Frame(description.Width, description.Height, pixels,
				samples, Core.Renderer.DeferredSampleCount, Core.Renderer.ActiveDeferredDebugSample,
				Core.Renderer.ScreenSpaceReflectionsApplied, Core.Renderer.OceanRenderables, Core.Renderer.HiddenOceanRenderables);
		}
		finally
		{
			Context.UnmapSubresource(staging, 0);
		}
	}

	public bool IsFormOpen()
	{
		if (Core.FormOpen)
		{
			return !Form.IsDisposed;
		}
		return false;
	}

	public void ClearRenderTarget(DeviceContext ctx)
	{
		ctx.ClearRenderTargetView(TargetView, ClearColour);
		ctx.ClearDepthStencilView(DepthView, DepthStencilClearFlags.Depth, 0f, 0);
	}

	public void ClearDepth(DeviceContext ctx)
	{
		ctx.ClearDepthStencilView(DepthView, DepthStencilClearFlags.Depth, 0f, 0);
	}

	public void SetDefaultRenderTarget(DeviceContext ctx)
	{
		ctx.OutputMerger.SetRenderTargets(DepthView, TargetView);
		ctx.Rasterizer.SetViewport(Viewport);
	}

	public static string[] GetAvailableAdapters()
	{
		using Factory1 factory = new Factory1();
		Adapter1[] adapters = factory.Adapters1;
		if (adapters == null)
		{
			return null;
		}
		if (adapters.Length == 0)
		{
			return null;
		}
		List<string> list = new List<string>();
		foreach (Adapter1 adapter in adapters)
		{
			if (adapter != null && (adapter.Description1.Flags & AdapterFlags.Software) == 0)
			{
				list.Add(adapter.Description1.Description);
				adapter.Dispose();
			}
		}
		return list.ToArray();
	}
}
