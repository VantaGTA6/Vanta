using System;
using Vanta.Core.Engine;
using SharpDX;
using SharpDX.DXGI;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class RenderableTexture : Renderable<Texture>
{
	public Texture2D Texture2D;

	public ShaderResourceView ShaderResourceView;

	public SamplerState Sampler;

	public RenderableSceneView SourceView;

	public string UploadError { get; private set; }

	public override void Init(Texture t)
	{
		Item = t;
		if (t?.Data != null)
		{
			DataSize = t.Data.Length;
		}
	}

	public unsafe override void Load(SharpDX.Direct3D11.Device d)
	{
		UploadError = null;
		// SourceView resources are managed by the scene renderer, not this uploader.
		if (SourceView == null)
			Unload();
		var payload = Item?.Data;
		var layout = TextureUploadLayout.TryCreate(Item, payload, out string validationState, out string detail);
		if (layout == null)
		{
			UploadError = validationState + ": " + detail;
			return;
		}
		Format format = TextureFormats.GetDXGIFormat(Item.Format);
		BindFlags bindFlags = BindFlags.ShaderResource;
		ResourceOptionFlags options = Item.IsCube ? ResourceOptionFlags.TextureCube : ResourceOptionFlags.None;
		if (Item.AutoGenMips)
		{
			bindFlags |= BindFlags.RenderTarget;
			options |= ResourceOptionFlags.GenerateMipMaps;
		}
		int offset = 0;
		var boxes = new DataBox[layout.Slices * layout.Mips.Length];
		fixed (byte* ptr = payload)
		{
			// Validation proves each box is complete and there is exactly one box per
			// subresource, in D3D's mip-major order within each array slice.
			int index = 0;
			for (int slice = 0; slice < layout.Slices; slice++)
			{
				foreach (var mip in layout.Mips)
				{
					boxes[index++] = new DataBox((nint)ptr + offset, mip.RowPitch, mip.SlicePitch);
					offset += mip.SlicePitch;
				}
			}
			var description = new Texture2DDescription
			{
				ArraySize = layout.Slices,
				BindFlags = bindFlags,
				CpuAccessFlags = CpuAccessFlags.None,
				Format = format,
				Height = Item.Height,
				MipLevels = layout.Mips.Length,
				OptionFlags = options,
				SampleDescription = new SampleDescription(1, 0),
				Usage = ResourceUsage.Default,
				Width = Item.Width
			};
			try
			{
				Texture2D = new Texture2D(d, description, boxes);
				ShaderResourceView = new ShaderResourceView(d, Texture2D);
			}
			catch (Exception ex)
			{
				UploadError = $"{ex.GetType().Name}: {ex.Message}";
				ShaderResourceView?.Dispose();
				ShaderResourceView = null;
				Texture2D?.Dispose();
				Texture2D = null;
			}
		}
	}

	public override void Unload()
	{
		if (SourceView == null)
		{
			if (ShaderResourceView != null)
			{
				ShaderResourceView.Dispose();
				ShaderResourceView = null;
			}
			if (Texture2D != null)
			{
				Texture2D.Dispose();
				Texture2D = null;
			}
		}
	}
}
