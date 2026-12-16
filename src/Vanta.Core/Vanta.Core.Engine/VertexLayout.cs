using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public struct VertexLayout : MetaNode, IEquatable<VertexLayout>
{
	public ulong Formats;

	public ulong Semantics;

	private static char[] FormatCodes = new char[16]
	{
		'0', '1', '2', '3', '4', '5', '6', '7', '8', '9',
		'A', 'B', 'C', 'D', 'E', 'F'
	};

	private static char[] SemanticCodes = new char[8] { 'P', 'W', 'I', 'N', 'C', 'T', 'X', 'Y' };

	private static string[] SemanticNames = new string[8] { "POSITION", "BLENDWEIGHTS", "BLENDINDICES", "NORMAL", "COLOR", "TEXCOORD", "TANGENT", "BINORMAL" };

	public bool IsEmpty => Formats == 0;

	public bool IsValid => Formats != 0;

	public bool NonInterleaved
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get
		{
			return BitUtil.IsBitSet(Semantics, 3);
		}
		set
		{
			Semantics = BitUtil.UpdateBit(Semantics, 3, value);
		}
	}

	public int ElementCount
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get
		{
			int num = 0;
			for (int i = 0; i < 16 && ((Formats >> i * 4) & 0xF) != 0L; i++)
			{
				num++;
			}
			return num;
		}
	}

	public int Stride
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get
		{
			int num = 0;
			for (int i = 0; i < 16; i++)
			{
				VertexElementFormat vertexElementFormat = (VertexElementFormat)((Formats >> i * 4) & 0xF);
				if (vertexElementFormat == VertexElementFormat.None)
				{
					break;
				}
				num += VertexElementFormats.GetSizeInBytes(vertexElementFormat);
			}
			return num;
		}
	}

	public VertexElement[] Elements
	{
		get
		{
			if (IsEmpty)
			{
				return null;
			}
			int elementCount = ElementCount;
			VertexElement[] array = new VertexElement[elementCount];
			int num = -1;
			int num2 = 0;
			int num3 = 0;
			bool nonInterleaved = NonInterleaved;
			for (int i = 0; i < elementCount; i++)
			{
				int num4 = i * 4;
				int num5 = (int)((Semantics >> num4) & 7);
				num2 = ((num5 == num) ? (num2 + 1) : 0);
				num = num5;
				VertexElementFormat vertexElementFormat = (VertexElementFormat)((Formats >> num4) & 0xF);
				array[i] = new VertexElement(vertexElementFormat, SemanticNames[num5], num2, (!nonInterleaved) ? num3 : 0, nonInterleaved ? i : 0);
				num3 += VertexElementFormats.GetSizeInBytes(vertexElementFormat);
			}
			return array;
		}
	}

	public string FormatsString
	{
		get
		{
			int elementCount = ElementCount;
			char[] array = new char[elementCount];
			for (int i = 0; i < elementCount; i++)
			{
				array[i] = FormatCodes[(Formats >> i * 4) & 0xF];
			}
			return new string(array);
		}
		set
		{
			Formats = 0uL;
			int length = value.Length;
			for (int i = 0; i < length && i < 16; i++)
			{
				int num = i * 4;
				int formatIndex = GetFormatIndex(value[i]);
				Formats += ((ulong)formatIndex & 0xFuL) << num;
			}
		}
	}

	public string SemanticsString
	{
		get
		{
			int elementCount = ElementCount;
			char[] array = new char[elementCount];
			for (int i = 0; i < elementCount; i++)
			{
				array[i] = SemanticCodes[(Semantics >> i * 4) & 7];
			}
			return new string(array);
		}
		set
		{
			Semantics = 0uL;
			int length = value.Length;
			for (int i = 0; i < length && i < 16; i++)
			{
				int num = i * 4;
				int semanticIndex = GetSemanticIndex(value[i]);
				Semantics += ((ulong)semanticIndex & 7uL) << num;
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int GetFormatIndex(char code)
	{
		return code switch
		{
			'0' => 0, 
			'1' => 1, 
			'2' => 2, 
			'3' => 3, 
			'4' => 4, 
			'5' => 5, 
			'6' => 6, 
			'7' => 7, 
			'8' => 8, 
			'9' => 9, 
			'A' => 10, 
			'B' => 11, 
			'C' => 12, 
			'D' => 13, 
			'E' => 14, 
			'F' => 15, 
			_ => 0, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int GetSemanticIndex(string name)
	{
		return name switch
		{
			"POSITION" => 0, 
			"BLENDWEIGHTS" => 1, 
			"BLENDINDICES" => 2, 
			"NORMAL" => 3, 
			"COLOR" => 4, 
			"TEXCOORD" => 5, 
			"TANGENT" => 6, 
			"BINORMAL" => 7, 
			_ => 0, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int GetSemanticIndex(char code)
	{
		return code switch
		{
			'P' => 0, 
			'W' => 1, 
			'I' => 2, 
			'N' => 3, 
			'C' => 4, 
			'T' => 5, 
			'X' => 6, 
			'Y' => 7, 
			_ => 0, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private VertexElementFormat GetDefaultSemanticFormat(char code)
	{
		return code switch
		{
			'P' => VertexElementFormat.Float4, 
			'W' => VertexElementFormat.Colour, 
			'I' => VertexElementFormat.Colour, 
			'N' => VertexElementFormat.Float3, 
			'C' => VertexElementFormat.Colour, 
			'T' => VertexElementFormat.Float2, 
			'X' => VertexElementFormat.Float4, 
			'Y' => VertexElementFormat.Float3, 
			_ => VertexElementFormat.None, 
		};
	}

	public VertexLayout()
	{
		Formats = 0uL;
		Semantics = 0uL;
	}

	public VertexLayout(ulong types, ulong semantics)
	{
		Formats = types;
		Semantics = semantics;
	}

	public VertexLayout(VertexElement[] elements)
	{
		Formats = 0uL;
		Semantics = 0uL;
		for (int i = 0; i < elements.Length && i < 16; i++)
		{
			int num = i * 4;
			VertexElement vertexElement = elements[i];
			int semanticIndex = GetSemanticIndex(vertexElement.SemanticName);
			VertexElementFormat format = vertexElement.Format;
			Formats += ((ulong)format & 0xFuL) << num;
			Semantics += ((ulong)semanticIndex & 7uL) << num;
		}
	}

	public VertexLayout(string semantics)
	{
		Formats = 0uL;
		Semantics = 0uL;
		int length = semantics.Length;
		for (int i = 0; i < length && i < 16; i++)
		{
			int num = i * 4;
			char code = semantics[i];
			int semanticIndex = GetSemanticIndex(code);
			VertexElementFormat defaultSemanticFormat = GetDefaultSemanticFormat(code);
			Formats += ((ulong)defaultSemanticFormat & 0xFuL) << num;
			Semantics += ((ulong)semanticIndex & 7uL) << num;
		}
	}

	public VertexLayout(string semantics, string formats)
	{
		Formats = 0uL;
		Semantics = 0uL;
		int num = Math.Min(semantics.Length, formats.Length);
		for (int i = 0; i < num && i < 16; i++)
		{
			int num2 = i * 4;
			int semanticIndex = GetSemanticIndex(semantics[i]);
			int formatIndex = GetFormatIndex(formats[i]);
			Formats += ((ulong)formatIndex & 0xFuL) << num2;
			Semantics += ((ulong)semanticIndex & 7uL) << num2;
		}
	}

	public void Read(MetaNodeReader reader)
	{
		SemanticsString = reader.ReadString("Semantics");
		FormatsString = reader.ReadString("Formats");
		if (reader.ReadBool("NonInterleaved"))
		{
			NonInterleaved = true;
		}
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("Semantics", SemanticsString);
		writer.WriteString("Formats", FormatsString);
		if (NonInterleaved)
		{
			writer.WriteBool("NonInterleaved", v: true);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int GetPositionOffset()
	{
		int num = 0;
		for (int i = 0; i < 16; i++)
		{
			int num2 = i * 4;
			if (((Semantics >> num2) & 7) == 0L)
			{
				return num;
			}
			ulong num3 = (Formats >> num2) & 0xF;
			num += VertexElementFormats.GetSizeInBytes((VertexElementFormat)num3);
		}
		return num;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int GetPositionStride()
	{
		for (int i = 0; i < 16; i++)
		{
			int num = i * 4;
			if (((Semantics >> num) & 7) == 0L)
			{
				return VertexElementFormats.GetSizeInBytes((VertexElementFormat)((Formats >> num) & 0xF));
			}
		}
		return 12;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public VertexElementFormat GetPositionFormat()
	{
		for (int i = 0; i < 16; i++)
		{
			int num = i * 4;
			if (((Semantics >> num) & 7) == 0L)
			{
				return (VertexElementFormat)((Formats >> num) & 0xF);
			}
		}
		return VertexElementFormat.Float3;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int GetElementOffset(int e)
	{
		int num = 0;
		for (int i = 0; i < 16; i++)
		{
			int num2 = i * 4;
			if (i == e)
			{
				return num;
			}
			ulong num3 = (Formats >> num2) & 0xF;
			num += VertexElementFormats.GetSizeInBytes((VertexElementFormat)num3);
		}
		return num;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int GetElementStride(int e)
	{
		if (e < 16)
		{
			int num = e * 4;
			return VertexElementFormats.GetSizeInBytes((VertexElementFormat)((Formats >> num) & 0xF));
		}
		return 12;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public VertexElementFormat GetElementFormat(int e)
	{
		if (e < 16)
		{
			int num = e * 4;
			return (VertexElementFormat)((Formats >> num) & 0xF);
		}
		return VertexElementFormat.Float3;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public char GetElementSemantic(int e)
	{
		if (e < 16)
		{
			int num = e * 4;
			int num2 = (int)((Semantics >> num) & 7);
			return SemanticCodes[num2];
		}
		return 'P';
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ref VertexLayout other)
	{
		if (other.Formats == Formats)
		{
			return other.Semantics == Semantics;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(VertexLayout other)
	{
		if (other.Formats == Formats)
		{
			return other.Semantics == Semantics;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override int GetHashCode()
	{
		return HashCode.Combine(Formats, Semantics);
	}

	public override string ToString()
	{
		if (IsEmpty)
		{
			return "EMPTY";
		}
		return SemanticsString;
	}
}
