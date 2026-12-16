using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public class NoisePermutation : Texture
{
	public static NoisePermutation Create(int seed)
	{
		int num = 65536;
		byte[] array = new byte[262144];
		byte[] array2 = new byte[131072];
		new Random(seed).NextBytes(array2);
		for (int i = 0; i < num; i++)
		{
			int num2 = i * 4;
			array[num2] = array2[i * 2];
			array[num2 + 2] = array2[i * 2 + 1];
		}
		for (int j = 0; j < 256; j++)
		{
			for (int k = 0; k < 256; k++)
			{
				int num3 = (k - 37) & 0xFF;
				int num4 = (j - 17) & 0xFF;
				int num5 = (k + j * 256) * 4;
				int num6 = (num3 + num4 * 256) * 4;
				array[num5 + 1] = array[num6];
				array[num5 + 3] = array[num6 + 2];
			}
		}
		return new NoisePermutation
		{
			Format = TextureFormat.A8B8G8R8,
			Sampler = TextureSampler.LinearWrap,
			Width = 256,
			Height = 256,
			Depth = 1,
			Stride = 4,
			MipLevels = 1,
			Data = array,
			Name = "Vanta Noise Permutation",
			ImmediateLoad = true
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector4 Sample(in Vector2 uv)
	{
		byte[] data = Data;
		Vector2 vector = uv.Floor();
		Vector2 vector2 = uv - vector;
		Vector2 vector3 = Vector2.One - vector2;
		int num = (int)vector.X & 0xFF;
		int num2 = (int)vector.Y & 0xFF;
		int num3 = (num + 1) & 0xFF;
		int num4 = (num2 + 1) & 0xFF;
		int num5 = (num + num2 * 256) * 4;
		int num6 = (num + num4 * 256) * 4;
		int num7 = (num3 + num2 * 256) * 4;
		int num8 = (num3 + num4 * 256) * 4;
		Vector4 vector4 = new Vector4((int)data[num5], (int)data[num5 + 1], (int)data[num5 + 2], (int)data[num5 + 3]) / 255f;
		Vector4 vector5 = new Vector4((int)data[num6], (int)data[num6 + 1], (int)data[num6 + 2], (int)data[num6 + 3]) / 255f;
		Vector4 vector6 = new Vector4((int)data[num7], (int)data[num7 + 1], (int)data[num7 + 2], (int)data[num7 + 3]) / 255f;
		Vector4 vector7 = new Vector4((int)data[num8], (int)data[num8 + 1], (int)data[num8 + 2], (int)data[num8 + 3]) / 255f;
		Vector4 vector8 = vector4 * vector3.X + vector6 * vector2.X;
		Vector4 vector9 = vector5 * vector3.X + vector7 * vector2.X;
		return vector8 * vector3.Y + vector9 * vector2.Y;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector2 SampleRG(in Vector2 uv)
	{
		byte[] data = Data;
		Vector2 vector = uv.Floor();
		Vector2 vector2 = uv - vector;
		Vector2 vector3 = Vector2.One - vector2;
		int num = (int)vector.X & 0xFF;
		int num2 = (int)vector.Y & 0xFF;
		int num3 = (num + 1) & 0xFF;
		int num4 = (num2 + 1) & 0xFF;
		int num5 = (num + num2 * 256) * 4;
		int num6 = (num + num4 * 256) * 4;
		int num7 = (num3 + num2 * 256) * 4;
		int num8 = (num3 + num4 * 256) * 4;
		Vector2 vector4 = new Vector2((int)data[num5], (int)data[num5 + 1]) / 255f;
		Vector2 vector5 = new Vector2((int)data[num6], (int)data[num6 + 1]) / 255f;
		Vector2 vector6 = new Vector2((int)data[num7], (int)data[num7 + 1]) / 255f;
		Vector2 vector7 = new Vector2((int)data[num8], (int)data[num8 + 1]) / 255f;
		Vector2 vector8 = vector4 * vector3.X + vector6 * vector2.X;
		Vector2 vector9 = vector5 * vector3.X + vector7 * vector2.X;
		return vector8 * vector3.Y + vector9 * vector2.Y;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public Vector2 SampleRG(double u, double v)
	{
		byte[] data = Data;
		double num = Math.Floor(u);
		double num2 = Math.Floor(v);
		Vector2 vector = new Vector2((float)num, (float)num2);
		Vector2 vector2 = new Vector2((float)(u - num), (float)(v - num2));
		Vector2 vector3 = Vector2.One - vector2;
		int num3 = (int)vector.X & 0xFF;
		int num4 = (int)vector.Y & 0xFF;
		int num5 = (num3 + 1) & 0xFF;
		int num6 = (num4 + 1) & 0xFF;
		int num7 = (num3 + num4 * 256) * 4;
		int num8 = (num3 + num6 * 256) * 4;
		int num9 = (num5 + num4 * 256) * 4;
		int num10 = (num5 + num6 * 256) * 4;
		Vector2 vector4 = new Vector2((int)data[num7], (int)data[num7 + 1]) / 255f;
		Vector2 vector5 = new Vector2((int)data[num8], (int)data[num8 + 1]) / 255f;
		Vector2 vector6 = new Vector2((int)data[num9], (int)data[num9 + 1]) / 255f;
		Vector2 vector7 = new Vector2((int)data[num10], (int)data[num10 + 1]) / 255f;
		Vector2 vector8 = vector4 * vector3.X + vector6 * vector2.X;
		Vector2 vector9 = vector5 * vector3.X + vector7 * vector2.X;
		return vector8 * vector3.Y + vector9 * vector2.Y;
	}
}
