using System;
using Vanta.Core.Rendering;

namespace Vanta.Core.Engine;

/// <summary>Smaller copies of textures, for what is only seen small: their own lower mips, without decoding anything.</summary>
public static class TextureReduction
{
	/// <summary>
	/// The texture from the first mip not larger than <paramref name="size"/> pixels on; the same texture when it is no
	/// larger, has no such mip or is not a plain 2D one.
	/// </summary>
	public static Texture Reduce(Texture texture, int size)
	{
		if (texture?.Data == null || texture.IsCube || texture.Depth > 1 || Math.Max(texture.Width, texture.Height) <= size) return texture;
		if (TextureUploadLayout.TryCreate(texture, texture.Data, out _, out _) is not { } layout) return texture;
		int skip = 0;
		while (skip < layout.Mips.Length - 1 && Math.Max(texture.Width >> skip, texture.Height >> skip) > size) skip++;
		int width = texture.Width >> skip, height = texture.Height >> skip;
		// compressed blocks: the first mip must be made of whole ones
		if (skip == 0 || width < 4 || height < 4 || width % 4 != 0 || height % 4 != 0) return texture;
		int from = 0;
		for (int mip = 0; mip < skip; mip++) from += layout.Mips[mip].SlicePitch;
		return new Texture
		{
			Name = texture.Name,
			Format = texture.Format,
			Sampler = texture.Sampler,
			Width = (ushort)width,
			Height = (ushort)height,
			Depth = texture.Depth,
			Stride = (ushort)layout.Mips[skip].RowPitch,
			MipLevels = (byte)(texture.MipLevels - skip),
			Data = texture.Data[from..],
		};
	}
}
