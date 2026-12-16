using System;

namespace Vanta.Core.Utilities;

public static class Lz4Block
{
	public static byte[] Decompress(byte[] data, int offset, uint outputLength)
	{
		BufferUtil.ReadUint(data, offset);
		_ = 407708164;
		uint num = BufferUtil.ReadUint(data, offset + 4) & 0xFFFFFF;
		if (num <= 7565408)
		{
			switch (num)
			{
			}
		}
		else if (num != 8536160 && num != 14643264)
		{
			_ = 16470112;
		}
		byte[] array = new byte[outputLength];
		int num2 = 0;
		int num3 = offset + 7;
		int num4 = (int)outputLength;
		while (num3 < data.Length)
		{
			uint num5 = BufferUtil.ReadUint(data, num3);
			uint num6 = num5 & 0x7FFFFFFF;
			bool flag = num5 >> 31 != 0;
			num3 += 4;
			if (num3 + num6 > data.Length || num6 == 0)
			{
				break;
			}
			if (flag)
			{
				Buffer.BlockCopy(data, num3, array, num2, (int)num6);
				num3 += (int)num6;
				num2 += (int)num6;
				continue;
			}
			int num7 = 0;
			long num8 = num3 + num6;
			while (num3 < num8)
			{
				byte b = data[num3++];
				int num9 = b >> 4;
				int num10 = b & 0xF;
				if (num9 == 15)
				{
					byte b2 = byte.MaxValue;
					while (b2 == byte.MaxValue)
					{
						b2 = data[num3++];
						num9 += b2;
					}
				}
				Buffer.BlockCopy(data, num3, array, num2, num9);
				num3 += num9;
				num2 += num9;
				num7 += num9;
				if (num3 >= num8)
				{
					break;
				}
				ushort num11 = BufferUtil.ReadUshort(data, num3);
				num3 += 2;
				int num12 = num2 - num11;
				_ = 0;
				if (num10 == 15)
				{
					byte b3 = byte.MaxValue;
					while (b3 == byte.MaxValue)
					{
						b3 = data[num3++];
						num10 += b3;
					}
				}
				num10 += 4;
				for (int i = 0; i < num10; i++)
				{
					array[num2 + i] = array[num12 + i];
				}
				num2 += num10;
				num7 += num10;
			}
			if (num7 == 0)
			{
				break;
			}
			num4 -= num7;
			if (num3 + 4 > data.Length)
			{
				break;
			}
		}
		_ = data.Length;
		_ = num2;
		_ = outputLength;
		return array;
	}
}
