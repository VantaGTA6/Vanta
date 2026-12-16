using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Vanta.Core.Engine;

namespace Vanta.Core.Utilities;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class BlockAnalyzer
{
	public GameArchiveEntry FileEntry { get; set; }

	public BlockAnalyzerItem[] Blocks { get; set; }

	public BlockAnalyzerGroup[] BlocksByType { get; set; }

	public int UnknownBlocksCount { get; set; }

	public BlockAnalyzer(BlockReader reader, GameArchiveEntry file)
	{
		BlockAnalyzer blockAnalyzer = this;
		FileEntry = file;
		_ = reader.Position;
		List<BlockAnalyzerItem> list = new List<BlockAnalyzerItem>();
		foreach (KeyValuePair<ulong, object> item2 in reader.BlockPool)
		{
			BlockAnalyzerItem blockAnalyzerItem = new BlockAnalyzerItem
			{
				Position = item2.Key,
				Block = (item2.Value as BlockBase),
				Array = (item2.Value as Array),
				String = (item2.Value as string)
			};
			try
			{
				if (blockAnalyzerItem.Block != null)
				{
					blockAnalyzerItem.Length = blockAnalyzerItem.Block.BlockLength;
				}
				else if (blockAnalyzerItem.Array != null)
				{
					int num = Marshal.SizeOf(blockAnalyzerItem.Array.GetType().GetElementType());
					blockAnalyzerItem.Length = (ulong)(blockAnalyzerItem.Array.Length * num);
				}
				else if (blockAnalyzerItem.String != null)
				{
					blockAnalyzerItem.Length = (ulong)(blockAnalyzerItem.String.Length + 1);
				}
			}
			catch
			{
			}
			reader.Position = blockAnalyzerItem.Position;
			blockAnalyzerItem.Offset = (ulong)reader.GetDataOffset();
			list.Add(blockAnalyzerItem);
		}
		list.Sort((BlockAnalyzerItem a, BlockAnalyzerItem b) => a.Position.CompareTo(b.Position));
		List<BlockAnalyzerItem> dlist2 = new List<BlockAnalyzerItem>();
		ulong pos = 0uL;
		UnknownBlocksCount = 0;
		foreach (BlockAnalyzerItem item3 in list)
		{
			if (item3.Offset > pos && pos % 16 != 0L)
			{
				pos += 16 - pos % 16;
			}
			if (item3.Offset > pos)
			{
				ulong len = item3.Offset - pos;
				addUnknownBlock(len);
				pos = item3.Offset;
			}
			dlist2.Add(item3);
			if (item3.Offset == pos)
			{
				pos = item3.Offset + item3.Length;
				continue;
			}
			item3.Overlapping = true;
			pos = Math.Max(pos, item3.Offset + item3.Length);
		}
		if (pos % 16 != 0L)
		{
			pos += 16 - pos % 16;
		}
		long num2 = (long)reader.Data.Length - (long)pos;
		if (num2 > 0)
		{
			addUnknownBlock((ulong)num2);
		}
		Blocks = dlist2.ToArray();
		Dictionary<object, List<BlockAnalyzerItem>> dictionary = new Dictionary<object, List<BlockAnalyzerItem>>();
		object obj2 = new object();
		BlockAnalyzerItem[] blocks = Blocks;
		foreach (BlockAnalyzerItem blockAnalyzerItem2 in blocks)
		{
			object key = obj2;
			if (blockAnalyzerItem2.Block != null)
			{
				key = blockAnalyzerItem2.Block.GetType();
			}
			else if (blockAnalyzerItem2.Array != null)
			{
				key = blockAnalyzerItem2.Array.GetType();
			}
			else if (blockAnalyzerItem2.String != null)
			{
				key = typeof(string);
			}
			if (!dictionary.TryGetValue(key, out var value))
			{
				value = (dictionary[key] = new List<BlockAnalyzerItem>());
			}
			value.Add(blockAnalyzerItem2);
		}
		List<BlockAnalyzerGroup> list3 = new List<BlockAnalyzerGroup>();
		foreach (KeyValuePair<object, List<BlockAnalyzerItem>> item4 in dictionary)
		{
			list3.Add(new BlockAnalyzerGroup(item4.Key, item4.Value.ToArray()));
		}
		BlocksByType = list3.ToArray();
		void addUnknownBlock(ulong num4)
		{
			byte[] array = null;
			if ((int)(pos + num4) <= reader.Data.Length)
			{
				array = new byte[num4];
				Buffer.BlockCopy(reader.Data, (int)pos, array, 0, (int)num4);
			}
			BlockAnalyzerItem item = new BlockAnalyzerItem
			{
				Position = pos,
				Offset = pos,
				Length = num4,
				Data = array
			};
			dlist2.Add(item);
			UnknownBlocksCount++;
		}
	}
}
