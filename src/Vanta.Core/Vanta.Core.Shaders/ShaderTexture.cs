using System.Runtime.CompilerServices;
using Vanta.Core.Rendering;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class ShaderTexture
{
	public string Name;

	public ShaderResourceView ShaderResourceView;

	public SamplerState SamplerState;

	public ShaderTexture()
	{
	}

	public ShaderTexture(string name)
	{
		Name = name;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public ShaderTextureStatus Update(RenderableTexture t)
	{
		// A shared shader must never carry a previous mesh's resource or sampler.
		ShaderResourceView = null;
		SamplerState = null;
		if (t == null)
		{
			return ShaderTextureStatus.Missing;
		}
		if (!t.IsLoaded)
		{
			return ShaderTextureStatus.NotLoaded;
		}
		// The cache's IsLoaded is not proof of a successful Texture2D/SRV creation.
		if (t.ShaderResourceView == null)
		{
			return t.SourceView != null && !t.SourceView.RenderCompleted
				? ShaderTextureStatus.NotLoaded : ShaderTextureStatus.Missing;
		}
		ShaderResourceView = t.ShaderResourceView;
		SamplerState = t.Sampler;
		return ShaderTextureStatus.Loaded;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Update(ShaderResourceView srv, SamplerState ss = null)
	{
		ShaderResourceView = srv;
		SamplerState = ss;
	}
}
