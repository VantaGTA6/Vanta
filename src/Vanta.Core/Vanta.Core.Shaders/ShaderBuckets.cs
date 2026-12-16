using System.Runtime.CompilerServices;
using Vanta.Core.Engine;

namespace Vanta.Core.Shaders;

public static class ShaderBuckets
{
	public static readonly ShaderBucket[] MainBuckets;

	public static readonly ShaderBucket[] ShadowBuckets;

	public static readonly ShaderBucket[] OverlayBuckets;

	public static readonly bool[] MainFlags;

	public static readonly bool[] ShadowFlags;

	public static readonly bool[] OverlayFlags;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ShaderBucket[] GetBuckets(SceneViewType viewType)
	{
		return viewType switch
		{
			SceneViewType.ShadowMap => ShadowBuckets, 
			SceneViewType.Overlay => OverlayBuckets, 
			_ => MainBuckets, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool[] GetFlags(SceneViewType viewType)
	{
		return viewType switch
		{
			SceneViewType.ShadowMap => ShadowFlags, 
			SceneViewType.Overlay => OverlayFlags, 
			_ => MainFlags, 
		};
	}

	static ShaderBuckets()
	{
		MainBuckets = new ShaderBucket[14]
		{
			ShaderBucket.Solid,
			ShaderBucket.Decal1,
			ShaderBucket.Decal2,
			ShaderBucket.Alpha1,
			ShaderBucket.Alpha2,
			ShaderBucket.Lighting,
			ShaderBucket.Galactic1,
			ShaderBucket.Galactic2,
			ShaderBucket.Galactic3,
			ShaderBucket.Atmosphere,
			ShaderBucket.CloudAndFog,
			ShaderBucket.Translucency,
			ShaderBucket.CloudAndFog2,
			ShaderBucket.LensFlares
		};
		ShadowBuckets = new ShaderBucket[4]
		{
			ShaderBucket.Solid,
			ShaderBucket.Alpha1,
			ShaderBucket.Alpha2,
			ShaderBucket.Translucency
		};
		OverlayBuckets = new ShaderBucket[4]
		{
			ShaderBucket.Overlay0,
			ShaderBucket.Overlay1,
			ShaderBucket.Overlay2,
			ShaderBucket.Overlay3
		};
		MainFlags = new bool[18];
		ShadowFlags = new bool[18];
		OverlayFlags = new bool[18];
		ShaderBucket[] mainBuckets = MainBuckets;
		foreach (ShaderBucket shaderBucket in mainBuckets)
		{
			MainFlags[(uint)shaderBucket] = true;
		}
		mainBuckets = ShadowBuckets;
		foreach (ShaderBucket shaderBucket2 in mainBuckets)
		{
			ShadowFlags[(uint)shaderBucket2] = true;
		}
		mainBuckets = OverlayBuckets;
		foreach (ShaderBucket shaderBucket3 in mainBuckets)
		{
			OverlayFlags[(uint)shaderBucket3] = true;
		}
	}
}
