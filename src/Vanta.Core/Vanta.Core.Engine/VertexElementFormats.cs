using SharpDX.DXGI;

namespace Vanta.Core.Engine;

public static class VertexElementFormats
{
	public static int GetSizeInBytes(VertexElementFormat f)
	{
		return f switch
		{
			VertexElementFormat.None => 0, 
			VertexElementFormat.Float => 4, 
			VertexElementFormat.Float2 => 8, 
			VertexElementFormat.Float3 => 12, 
			VertexElementFormat.Float4 => 16, 
			VertexElementFormat.Colour => 4, 
			VertexElementFormat.UByte4 => 4, 
			VertexElementFormat.Half2 => 4, 
			VertexElementFormat.Half4 => 8, 
			VertexElementFormat.Dec3N => 4, 
			VertexElementFormat.Short4N => 8, 
			VertexElementFormat.UShort2 => 4, 
			VertexElementFormat.Short2N => 4, 
			_ => 0, 
		};
	}

	public static int GetComponentCount(VertexElementFormat f)
	{
		return f switch
		{
			VertexElementFormat.None => 0, 
			VertexElementFormat.Float => 1, 
			VertexElementFormat.Float2 => 2, 
			VertexElementFormat.Float3 => 3, 
			VertexElementFormat.Float4 => 4, 
			VertexElementFormat.Colour => 4, 
			VertexElementFormat.UByte4 => 4, 
			VertexElementFormat.Half2 => 2, 
			VertexElementFormat.Half4 => 4, 
			VertexElementFormat.Dec3N => 3, 
			VertexElementFormat.Short4N => 4, 
			VertexElementFormat.UShort2 => 2, 
			VertexElementFormat.Short2N => 2, 
			_ => 0, 
		};
	}

	public static Format GetDXGIFormat(VertexElementFormat f)
	{
		return f switch
		{
			VertexElementFormat.Float => Format.R32_Float, 
			VertexElementFormat.Float2 => Format.R32G32_Float, 
			VertexElementFormat.Float3 => Format.R32G32B32_Float, 
			VertexElementFormat.Float4 => Format.R32G32B32A32_Float, 
			VertexElementFormat.Colour => Format.R8G8B8A8_UNorm, 
			VertexElementFormat.UByte4 => Format.R8G8B8A8_UNorm, 
			VertexElementFormat.Half2 => Format.R16G16_Float, 
			VertexElementFormat.Half4 => Format.R16G16B16A16_Float, 
			VertexElementFormat.Dec3N => Format.R10G10B10A2_UNorm, 
			VertexElementFormat.Short4N => Format.R16G16B16A16_SNorm, 
			VertexElementFormat.UShort2 => Format.R16G16_UInt, 
			VertexElementFormat.Short2N => Format.R16G16_SNorm, 
			_ => Format.Unknown, 
		};
	}
}
