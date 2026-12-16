using System;
using System.Collections.Generic;

namespace Vanta.Core.Engine;

public class EntityBatchGridCell : List<int>
{
	public byte[] InstData;

	public void Build(byte[] idata, int isize)
	{
		InstData = new byte[Count * isize];
		for (int i = 0; i < Count; i++)
		{
			Buffer.BlockCopy(idata, base[i] * isize, InstData, i * isize, isize);
		}
	}

	public void UpdateInstance(byte[] idata, int isize, int i)
	{
		Buffer.BlockCopy(idata, base[i] * isize, InstData, i * isize, isize);
	}
}
