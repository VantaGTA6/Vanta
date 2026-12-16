using System;
using Vanta.Core.Utilities;

namespace Vanta.Core.Formats.Nif;

public class BSPositionData : NiExtraData
{
	public uint numData;

	public Half[] data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numData = r.ReadUInt32();
		data = new Half[numData];
		ushort[] array = r.ReadUshorts(numData);
		for (int i = 0; i < numData; i++)
		{
			data[i] = BufferUtil.GetUshortHalf(array[i]);
		}
	}
}
