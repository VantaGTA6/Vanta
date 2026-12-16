using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace Vanta.Core.Utilities;

public static class SearchUtil
{
	public static byte[] HashSearch(Stream stream, byte[] hash, int length = 32, long block = 1048576L, long align = 16L)
	{
		return HashSearch(stream, new List<byte[]> { hash }, length, block, align)[0];
	}

	public static byte[][] HashSearch(Stream stream, IList<byte[]> hashes, int length = 32, long block = 1048576L, long align = 16L)
	{
		byte[][] result = new byte[hashes.Count][];
		Parallel.For(0L, stream.Length / block, (long k) =>
		{
			SHA1 sHA = SHA1.Create();
			byte[] array = new byte[length];
			for (long num = 0L; num < block / align; num++)
			{
				long num2 = k * block + num * align;
				if (num2 < stream.Length)
				{
					lock (stream)
					{
						stream.Position = num2;
						stream.ReadExactly(array, 0, length);
					}
					byte[] array2 = sHA.ComputeHash(array);
					for (int i = 0; i < hashes.Count; i++)
					{
						if (array2.SequenceEqual(hashes[i]))
						{
							result[i] = (byte[])array.Clone();
						}
					}
				}
			}
			sHA.Dispose();
		});
		return result;
	}

	public static byte[] HashSearch(byte[] data, int[] offsets, int length, byte[] hash)
	{
		foreach (int num in offsets)
		{
			if (HashMatch(data, num, length, hash))
			{
				byte[] array = new byte[32];
				Buffer.BlockCopy(data, num, array, 0, length);
				return array;
			}
		}
		return null;
	}

	public static bool HashMatch(byte[] data, int offset, int length, byte[] hash)
	{
		if (hash == null)
		{
			return false;
		}
		if (data == null)
		{
			return false;
		}
		if (data.Length < offset + length)
		{
			return false;
		}
		byte[] array = new byte[length];
		Buffer.BlockCopy(data, offset, array, 0, length);
		SHA1 sHA = SHA1.Create();
		byte[] array2 = sHA.ComputeHash(array);
		sHA.Dispose();
		return array2.SequenceEqual(hash);
	}
}
