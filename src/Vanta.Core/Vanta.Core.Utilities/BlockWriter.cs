using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Vanta.Core.Utilities;

public class BlockWriter : BufferWriter
{
	public class PtrRef
	{
		public object Object;

		public byte[] Data;

		public ulong Pos;

		public ulong EmbedOffset;
	}

	protected class BuilderBlock
	{
		public object Block;

		public ulong Length;

		public ulong Position;

		public bool IsRoot;

		public uint Align;

		public BuilderBlock(object block, ulong length)
		{
			Block = block;
			Length = length;
		}

		public override string ToString()
		{
			return $"{Position} - {Length} - {Block?.ToString()}";
		}
	}

	protected class BuilderBlockSet
	{
		public BuilderBlock RootBlock;

		public LinkedList<BuilderBlock> BlockList = new LinkedList<BuilderBlock>();

		public Dictionary<BuilderBlock, LinkedListNode<BuilderBlock>> BlockDict = new Dictionary<BuilderBlock, LinkedListNode<BuilderBlock>>();

		public int Count => BlockList.Count;

		public BuilderBlockSet(List<BuilderBlock> blocks)
		{
			List<BuilderBlock> list = new List<BuilderBlock>();
			for (int i = 0; i < blocks.Count; i++)
			{
				BuilderBlock builderBlock = blocks[i];
				if (builderBlock.IsRoot)
				{
					RootBlock = builderBlock;
				}
				else
				{
					list.Add(builderBlock);
				}
			}
			list.Sort((BuilderBlock a, BuilderBlock b) => b.Length.CompareTo(a.Length));
			foreach (BuilderBlock item in list)
			{
				LinkedListNode<BuilderBlock> value = BlockList.AddLast(item);
				BlockDict[item] = value;
			}
		}

		public BuilderBlock FindBestBlock(ulong position, ulong maxSize)
		{
			LinkedListNode<BuilderBlock> linkedListNode;
			for (linkedListNode = BlockList.First; linkedListNode != null; linkedListNode = linkedListNode.Next)
			{
				BuilderBlock value = linkedListNode.Value;
				ulong num = value.Length;
				uint align = value.Align;
				if (align != 0)
				{
					ulong num2 = (align - position % align) % align;
					num += num2;
				}
				if (num <= maxSize)
				{
					break;
				}
			}
			return linkedListNode?.Value;
		}

		public BuilderBlock TakeBestBlock(ulong position, ulong maxSize)
		{
			BuilderBlock builderBlock = FindBestBlock(position, maxSize);
			if (builderBlock != null && BlockDict.TryGetValue(builderBlock, out var value))
			{
				BlockList.Remove(value);
				BlockDict.Remove(builderBlock);
			}
			return builderBlock;
		}
	}

	protected class BuilderPageSet
	{
		public uint[] PageCounts;

		public uint[] PageSizes;

		public ulong EndPosition;

		public ulong EndSize;

		public uint EndShift;

		public uint BaseSize;

		public uint PageCount
		{
			get
			{
				if (PageCounts == null)
				{
					return 0u;
				}
				uint num = 0u;
				for (int i = 0; i < PageCounts.Length; i++)
				{
					num += PageCounts[i];
				}
				return num;
			}
		}

		public uint TotalSize
		{
			get
			{
				if (PageSizes == null)
				{
					return 0u;
				}
				if (PageCounts == null)
				{
					return 0u;
				}
				if (PageCounts.Length != PageCounts.Length)
				{
					return 0u;
				}
				uint num = 0u;
				for (int i = 0; i < PageCounts.Length; i++)
				{
					num += PageCounts[i] * PageSizes[i];
				}
				return num;
			}
		}

		public BuilderPageSet(uint[] pageCounts, uint baseSize, ulong endPosition, ulong endSize, uint endShift)
		{
			PageCounts = pageCounts;
			if (pageCounts != null)
			{
				PageSizes = new uint[pageCounts.Length];
				for (int i = 0; i < pageCounts.Length; i++)
				{
					int num = pageCounts.Length - 1 - i;
					PageSizes[i] = baseSize << num;
				}
			}
			EndPosition = endPosition;
			EndSize = endSize;
			EndShift = endShift;
			BaseSize = baseSize;
			_ = TotalSize;
		}
	}

	public List<object> BlockList = new List<object>();

	public Dictionary<object, byte[]> BlockDataDict = new Dictionary<object, byte[]>();

	public Dictionary<object, PtrRef> BlockRefs = new Dictionary<object, PtrRef>();

	public List<PtrRef> PointerRefs = new List<PtrRef>();

	public void AddPointerRef(object o, byte[] data, ulong pos, ulong emboff = 0uL)
	{
		if (o != null)
		{
			PtrRef item = new PtrRef
			{
				Object = o,
				Data = data,
				Pos = pos,
				EmbedOffset = emboff
			};
			PointerRefs.Add(item);
		}
	}

	public void AddPointerRef(object o, ulong emboff = 0uL)
	{
		AddPointerRef(o, Data, Position, emboff);
	}

	public bool AddBlock(object block, byte[] data)
	{
		if (BlockDataDict.ContainsKey(block))
		{
			return false;
		}
		BlockDataDict[block] = data;
		BlockList.Add(block);
		return true;
	}

	public void AddBlockRef(object o, object block, ulong emboff)
	{
		if (!BlockRefs.ContainsKey(o))
		{
			PtrRef ptrRef = new PtrRef();
			ptrRef.Object = block;
			ptrRef.EmbedOffset = emboff;
			BlockRefs[o] = ptrRef;
		}
	}

	public byte[] WriteArray<T>(T[] arr) where T : unmanaged
	{
		if (arr == null)
		{
			return null;
		}
		byte[] array = new byte[arr.Length * Marshal.SizeOf<T>()];
		BufferUtil.WriteArray(array, 0, arr);
		AddBlock(arr, array);
		return array;
	}

	protected virtual BuilderPageSet BuildPages(List<BuilderBlock> blocks, int numPageSizes, int pageSizeRange, uint baseSizeStart)
	{
		if (blocks.Count == 0)
		{
			return new BuilderPageSet(null, 0u, 0uL, 0uL, 0u);
		}
		uint num = baseSizeStart * 16;
		uint num2 = (uint)(1 << numPageSizes - 1);
		uint num3 = num * 8;
		int num4 = 15;
		int num5 = 32;
		ulong num6 = 0uL;
		ulong num7 = num;
		ulong num8 = 0uL;
		foreach (BuilderBlock block in blocks)
		{
			ulong length = block.Length;
			num8 += length;
			if (num6 < length)
			{
				num6 = length;
			}
		}
		while (num7 < num6)
		{
			num7 *= 2;
		}
		ulong val = num7 >> pageSizeRange;
		uint num9 = 1u;
		int num10 = 0;
		while (blocks.Count != 0)
		{
			BuilderBlockSet builderBlockSet = new BuilderBlockSet(blocks);
			BuilderBlock rootBlock = builderBlockSet.RootBlock;
			ulong num11 = 0uL;
			ulong num12 = num7;
			ulong num13 = 0uL;
			ulong num14 = num7;
			ulong num15 = num8;
			uint num16 = 1u;
			uint[] array = new uint[numPageSizes];
			int num17 = 0;
			ulong num18 = Math.Max(num3 * num9, val);
			ulong num19 = Math.Max(baseSizeStart * num9, Math.Min(num18, num7) >> 3);
			uint num20 = 0u;
			uint num21 = baseSizeStart;
			while (num21 < num19)
			{
				num20++;
				num21 *= 2;
				if (num20 >= num4)
				{
					break;
				}
			}
			uint num22 = num21 * num2;
			for (ulong num23 = num7; num23 < num22; num23 *= 2)
			{
				num17++;
			}
			array[num17] = 1u;
			while (true)
			{
				BuilderBlock builderBlock = ((rootBlock != null && num11 == 0) ? rootBlock : builderBlockSet.TakeBestBlock(num11, num14));
				ulong num24 = builderBlock?.Length ?? 0;
				if (builderBlock != null)
				{
					ulong num25 = num11;
					uint align = builderBlock.Align;
					if (align != 0)
					{
						ulong num26 = (align - num11 % align) % align;
						num11 += num26;
					}
					builderBlock.Position = num11;
					num11 += num24;
					ulong num27 = num11 - num25;
					num14 -= num27;
					num15 -= num24;
					continue;
				}
				if (builderBlockSet.Count <= 0)
				{
					break;
				}
				num13 += num12;
				num11 = num13;
				num24 = builderBlockSet.FindBestBlock(num11, 9223372036854775807uL)?.Length ?? 0;
				while (num24 <= num12 >> 1 && num12 > num19 && num17 < numPageSizes - 1 && (num12 > num18 || num15 < num12 - num19))
				{
					num12 >>= 1;
					num17++;
				}
				num14 = num12;
				array[num17]++;
				num16++;
			}
			ulong num28 = num13 + num12;
			if (ValidatePaging(array, num20, num16, num11, num28))
			{
				return new BuilderPageSet(array, baseSizeStart << (int)num20, num11, num28, num20);
			}
			num7 *= 2;
			num9 *= 2;
			num10++;
			if (num10 >= num5)
			{
				throw new Exception("Error building pages, too many iterations!");
			}
		}
		return null;
	}

	protected virtual bool ValidatePaging(uint[] pageCounts, uint baseShift, uint pageCount, ulong currentPosition, ulong currentTotalSize)
	{
		return true;
	}

	protected void BuildPointers(Dictionary<object, BuilderBlock> blocks)
	{
		foreach (PtrRef pointerRef in PointerRefs)
		{
			if (pointerRef.Data != null && pointerRef.Object != null)
			{
				object key = pointerRef.Object;
				ulong num = pointerRef.EmbedOffset;
				if (BlockRefs.TryGetValue(pointerRef.Object, out var value))
				{
					key = value.Object;
					num = value.EmbedOffset + num;
				}
				if (blocks.TryGetValue(key, out var value2))
				{
					ulong pointer = GetPointer(value2);
					BufferUtil.WriteUlong(pointerRef.Data, (int)pointerRef.Pos, pointer + num);
				}
			}
		}
	}

	protected virtual ulong GetPointer(BuilderBlock block)
	{
		if (block == null)
		{
			return 0uL;
		}
		if (block.Block == null)
		{
			return 0uL;
		}
		return block.Position;
	}

	protected void BuildData(List<BuilderBlock> blocks, byte[] data, uint offset)
	{
		foreach (BuilderBlock block in blocks)
		{
			if (BlockDataDict.TryGetValue(block.Block, out var value) && value != null)
			{
				Buffer.BlockCopy(value, 0, data, (int)(block.Position + offset), value.Length);
			}
		}
	}
}
