namespace Vanta.Core.Shaders;

public struct ShaderState
{
	public enum Raster : byte
	{
		Solid,
		SolidCW,
		SolidDS,
		SolidScissor,
		Wireframe,
		WireframeDS
	}

	public enum Blend : byte
	{
		Default,
		Alpha,
		Add,
		PremultAlpha,
		PremultAlphaBlend,
		Disabled,
		AlphaCoverage
	}

	public enum Depth : byte
	{
		Enabled,
		DisableAll,
		DisableComp,
		DisableWrite,
		DisableWriteRev
	}

	public Raster RasterState;

	public Blend BlendState;

	public Depth DepthState;

	public uint PackedVal;

	public static ShaderState Solid = new ShaderState(Raster.Solid, Blend.Default, Depth.Enabled);

	public static ShaderState SolidB = new ShaderState(Raster.SolidCW, Blend.Default, Depth.Enabled);

	public static ShaderState Decal = new ShaderState(Raster.Solid, Blend.Default, Depth.DisableWrite);

	public static ShaderState DecalB = new ShaderState(Raster.SolidCW, Blend.Default, Depth.DisableWrite);

	public static ShaderState Alpha = new ShaderState(Raster.SolidDS, Blend.Alpha, Depth.Enabled);

	public static ShaderState AlphaB = new ShaderState(Raster.SolidCW, Blend.Alpha, Depth.Enabled);

	public static ShaderState AlphaF = new ShaderState(Raster.Solid, Blend.Alpha, Depth.Enabled);

	public static ShaderState Cutout = new ShaderState(Raster.SolidDS, Blend.AlphaCoverage, Depth.Enabled);

	public static ShaderState Lighting = new ShaderState(Raster.Solid, Blend.Add, Depth.Enabled);

	public static ShaderState Galactic = new ShaderState(Raster.SolidDS, Blend.PremultAlpha, Depth.DisableWrite);

	public static ShaderState Atmosphere = new ShaderState(Raster.Solid, Blend.Default, Depth.Enabled);

	public static ShaderState CloudAndFog = new ShaderState(Raster.SolidDS, Blend.Default, Depth.DisableAll);

	public static ShaderState Translucency = new ShaderState(Raster.Solid, Blend.Default, Depth.Enabled);

	public static ShaderState LensFlares = new ShaderState(Raster.SolidDS, Blend.Add, Depth.DisableAll);

	public static ShaderState Overlay = new ShaderState(Raster.Solid, Blend.PremultAlphaBlend, Depth.Enabled);

	public static ShaderState OverlayDS = new ShaderState(Raster.SolidDS, Blend.PremultAlphaBlend, Depth.Enabled);

	public static ShaderState SolidNoDepth = new ShaderState(Raster.Solid, Blend.Default, Depth.DisableAll);

	public static ShaderState SolidAddNoDepth = new ShaderState(Raster.Solid, Blend.Add, Depth.DisableAll);

	public static ShaderState SolidNoBlendNoDepth = new ShaderState(Raster.Solid, Blend.Disabled, Depth.DisableAll);

	public static ShaderState SolidPremultAlphaNoDepth = new ShaderState(Raster.Solid, Blend.PremultAlpha, Depth.DisableAll);

	public static ShaderState SolidDSNoBlend = new ShaderState(Raster.SolidDS, Blend.Disabled, Depth.Enabled);

	public static ShaderState SolidDSNoBlendNoDepth = new ShaderState(Raster.SolidDS, Blend.Disabled, Depth.DisableAll);

	public ShaderState(Raster raster, Blend blend, Depth depth)
	{
		PackedVal = 0u;
		RasterState = raster;
		BlendState = blend;
		DepthState = depth;
		UpdatePackedVal();
	}

	public void UpdatePackedVal()
	{
		PackedVal = (uint)((int)RasterState + (int)((uint)BlendState << 8)) + ((uint)DepthState << 16);
	}

	// Preserve the historic fallback for every unmarked material.
	public ShaderState ForSampleCount(int samples, bool previewCutoutDepth)
	{
		if (BlendState != Blend.AlphaCoverage || samples > 1) return this;
		return new ShaderState(RasterState, Blend.Default,
			previewCutoutDepth && DepthState == Depth.Enabled ? Depth.Enabled : Depth.DisableWrite);
	}

	public static ShaderState FromShaderBucket(ShaderBucket b)
	{
		return b switch
		{
			ShaderBucket.Decal1 => Decal, 
			ShaderBucket.Decal2 => Decal, 
			ShaderBucket.Alpha1 => Alpha, 
			ShaderBucket.Alpha2 => Alpha, 
			ShaderBucket.Lighting => Lighting, 
			ShaderBucket.Galactic1 => Galactic, 
			ShaderBucket.Galactic2 => Galactic, 
			ShaderBucket.Galactic3 => Galactic, 
			ShaderBucket.Atmosphere => Atmosphere, 
			ShaderBucket.CloudAndFog => CloudAndFog, 
			ShaderBucket.Translucency => Translucency, 
			ShaderBucket.CloudAndFog2 => CloudAndFog, 
			ShaderBucket.LensFlares => LensFlares, 
			_ => Solid, 
		};
	}

	public static ShaderState FromOverlayShaderBucket(ShaderBucket b)
	{
		return b switch
		{
			ShaderBucket.Overlay0 => Overlay, 
			ShaderBucket.Overlay1 => OverlayDS, 
			ShaderBucket.Overlay2 => OverlayDS, 
			ShaderBucket.Overlay3 => Overlay, 
			_ => OverlayDS, 
		};
	}

	public override string ToString()
	{
		return $"Raster:{RasterState}, Blend:{BlendState}, Depth:{DepthState}";
	}
}
