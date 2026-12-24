using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.UI;

public class UIFont
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
	public struct TEXTMETRIC
	{
		public int tmHeight;

		public int tmAscent;

		public int tmDescent;

		public int tmInternalLeading;

		public int tmExternalLeading;

		public int tmAveCharWidth;

		public int tmMaxCharWidth;

		public int tmWeight;

		public int tmOverhang;

		public int tmDigitizedAspectX;

		public int tmDigitizedAspectY;

		public char tmFirstChar;

		public char tmLastChar;

		public char tmDefaultChar;

		public char tmBreakChar;

		public byte tmItalic;

		public byte tmUnderlined;

		public byte tmStruckOut;

		public byte tmPitchAndFamily;

		public byte tmCharSet;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
	public struct GLYPHMETRICS
	{
		public int gmBlackBoxX;

		public int gmBlackBoxY;

		[MarshalAs(UnmanagedType.Struct)]
		public POINT gmptGlyphOrigin;

		public short gmCellIncX;

		public short gmCellIncY;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
	public struct POINT
	{
		public int x;

		public int y;

		public Vector2 Vector => new Vector2(x, y);

		public override string ToString()
		{
			return $"POINT: {Vector}";
		}
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
	public struct POINTFX
	{
		[MarshalAs(UnmanagedType.Struct)]
		public FIXED x;

		[MarshalAs(UnmanagedType.Struct)]
		public FIXED y;

		public Vector2 Vector => new Vector2(x.Float, y.Float);

		public override string ToString()
		{
			return $"POINTFX: {Vector}";
		}
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
	public struct FIXED
	{
		public ushort fract;

		public short value;

		public float Float => (float)value + (float)(int)fract * (1f / 65535f);

		public override string ToString()
		{
			return $"FIXED: {Float}";
		}
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
	public struct MAT2
	{
		[MarshalAs(UnmanagedType.Struct)]
		public FIXED eM11;

		[MarshalAs(UnmanagedType.Struct)]
		public FIXED eM12;

		[MarshalAs(UnmanagedType.Struct)]
		public FIXED eM21;

		[MarshalAs(UnmanagedType.Struct)]
		public FIXED eM22;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
	public struct TTPOLYGONHEADER
	{
		public int cb;

		public int dwType;

		[MarshalAs(UnmanagedType.Struct)]
		public POINTFX pfxStart;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
	public struct TTPOLYCURVEHEADER
	{
		public short wType;

		public short cpfx;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
	public struct KERNINGPAIR
	{
		public ushort First;

		public ushort Second;

		public int KernAmount;

		public uint Key => (uint)((First << 16) + Second);

		public override string ToString()
		{
			return $"{(char)First} {(char)Second} {KernAmount}";
		}
	}

	public struct UnicodeRange
	{
		public ushort Low;

		public ushort High;

		public ushort Count;

		public override string ToString()
		{
			return $"{Low} - {High}   ({Count})";
		}
	}

	public struct Glyph
	{
		public ushort Index;

		public char Char;

		public GLYPHMETRICS Metrics;

		public int Width;

		public int Height;

		public int PosX;

		public int PosY;

		public int SizeX;

		public int SizeY;

		public Vector2 PosUV;

		public Vector2 SizeUV;

		public Vector2 Origin;

		public uint DataSize;

		public uint DataOffset;

		public int PolygonIndex;

		public int PolygonCount;

		public override string ToString()
		{
			return $"{Char}   ({Width}x{Height}, {DataSize} bytes)";
		}
	}

	private struct GlyphPolygon
	{
		public int LineIndex;

		public int LineCount;
	}

	private struct GlyphLine
	{
		public Vector2 P1;

		public Vector2 P2;
	}

	public struct TextLayoutResult
	{
		public int CharCount;

		public int LineCount;

		public Vector2 BoxMin;

		public Vector2 BoxMax;

		public bool AutoEllipsisActive;
	}

	public string Family;

	public float Size;

	public bool Bold;

	public bool Italic;

	public byte[] FileData;

	public int LogicalPixelsY;

	public int DotsPerInch = 72;

	public int LineHeight;

	public int Weight;

	public TEXTMETRIC TextMetrics;

	public UnicodeRange[] UnicodeRanges;

	public int UnicodeCharCount;

	public Dictionary<uint, int> KerningPairs;

	public Glyph[] Glyphs;

	public int[] GlyphIndices;

	public byte[] SourceData;

	public bool SourceMono;

	public bool SourceCurves;

	public int DistanceFieldSpread;

	public int TextureSize;

	public Texture Texture;

	public static Setting FullUnicodeSetting = Settings.Register("UI.Fonts.FullUnicode", SettingType.Bool, false, requireRestart: true);

	public static Setting DefaultFontTinySetting = Settings.Register("UI.Fonts.DefaultTiny", SettingType.String, "Segoe UI", requireRestart: true);

	public static Setting DefaultFontSmallSetting = Settings.Register("UI.Fonts.DefaultSmall", SettingType.String, "Segoe UI", requireRestart: true);

	public static Setting DefaultFontMediumSetting = Settings.Register("UI.Fonts.DefaultMedium", SettingType.String, "Segoe UI", requireRestart: true);

	public static Setting DefaultFontLargeSetting = Settings.Register("UI.Fonts.DefaultLarge", SettingType.String, "Segoe UI", requireRestart: true);

	public static Setting DefaultFontSizeTinySetting = Settings.Register("UI.Fonts.DefaultSizeTiny", SettingType.Float, 5f, requireRestart: true);

	public static Setting DefaultFontSizeSmallSetting = Settings.Register("UI.Fonts.DefaultSizeSmall", SettingType.Float, 10f, requireRestart: true);

	public static Setting DefaultFontSizeMediumSetting = Settings.Register("UI.Fonts.DefaultSizeMedium", SettingType.Float, 16f, requireRestart: true);

	public static Setting DefaultFontSizeLargeSetting = Settings.Register("UI.Fonts.DefaultSizeLarge", SettingType.Float, 24f, requireRestart: true);

	public static UIFont TinyFont = new UIFont(DefaultFontTinySetting.GetString(), DefaultFontSizeTinySetting.GetFloat());

	public static UIFont SmallFont = new UIFont(DefaultFontSmallSetting.GetString(), DefaultFontSizeSmallSetting.GetFloat());

	public static UIFont MediumFont = new UIFont(DefaultFontMediumSetting.GetString(), DefaultFontSizeMediumSetting.GetFloat());

	public static UIFont LargeFont = new UIFont(DefaultFontLargeSetting.GetString(), DefaultFontSizeLargeSetting.GetFloat());

	public int RequiredHeight => TextMetrics.tmDescent + TextMetrics.tmAscent;

	public string FullName => $"{Family} {Size}pt{(Bold ? " bold" : "")}{(Italic ? " italic" : "")}";

	public string SourceStr
	{
		get
		{
			if (FileData != null)
			{
				return "custom";
			}
			return "system";
		}
	}

	public string CacheFileName => $"Vanta.Fonts.{Family.Replace(" ", "")}{Size}{(Bold ? " b" : "")}{(Italic ? " i" : "")}.cxf";

	public UIFont(string family, float size, bool bold = false, bool italic = false, byte[] fileData = null)
	{
		Family = family;
		Size = size;
		Bold = bold;
		Italic = italic;
		FileData = fileData;
		Init();
	}

	private void Init()
	{
		if (LoadCXF())
		{
			return;
		}
		nint num = CreateCompatibleDC(0);
		if (num == 0)
		{
			throw new Exception("Couldn't create compatible DC for loading fonts.");
		}
		LogicalPixelsY = GetDeviceCaps(num, 90);
		LineHeight = -(int)Math.Round((double)(Size * (float)LogicalPixelsY) / (double)DotsPerInch);
		Weight = (Bold ? 700 : 400);
		SourceMono = true;
		SourceCurves = true;
		DistanceFieldSpread = (int)Math.Round((float)LineHeight / -8f);
		nint num2 = LoadFont(num);
		bool flag = false;
		if (num2 != 0)
		{
			nint hgdiobj = SelectObject(num, num2);
			if (GetTextMetrics(num, out TextMetrics) && LoadUnicodeRanges(num) && LoadKerningPairs(num))
			{
				flag = LoadGlyphs(num);
			}
			SelectObject(num, hgdiobj);
			DeleteObject(num2);
		}
		if (!DeleteDC(num))
		{
			throw new Exception("Couldn't delete compatible DC for loading fonts.");
		}
		if (!flag)
		{
			throw new Exception("Couldn't load " + SourceStr + " font " + FullName);
		}
		LayoutGlyphs();
		if (SourceCurves)
		{
			ProcessGlyphCurves();
		}
		else
		{
			ProcessGlyphBitmaps();
		}
		SourceData = null;
		SaveCXF();
	}

	private bool LoadCXF()
	{
		byte[] array = StartupUtil.LoadData(CacheFileName);
		if (array == null)
		{
			return false;
		}
		using (MemoryStream input = new MemoryStream(array))
		{
			DataReader dataReader = new DataReader(input);
			if (dataReader.ReadUInt32() != 3472883713u)
			{
				return false;
			}
			LogicalPixelsY = dataReader.ReadInt32();
			LineHeight = dataReader.ReadInt32();
			Weight = dataReader.ReadInt32();
			TextMetrics = dataReader.ReadStruct<TEXTMETRIC>();
			UnicodeRanges = dataReader.ReadStructArray<UnicodeRange>();
			UnicodeCharCount = dataReader.ReadInt32();
			int num = dataReader.ReadInt32();
			KerningPairs = new Dictionary<uint, int>();
			for (int i = 0; i < num; i++)
			{
				uint key = dataReader.ReadUInt32();
				int value = dataReader.ReadInt32();
				KerningPairs[key] = value;
			}
			Glyphs = dataReader.ReadStructArray<Glyph>();
			GlyphIndices = dataReader.ReadStructArray<int>();
			SourceMono = dataReader.ReadBoolean();
			SourceCurves = dataReader.ReadBoolean();
			DistanceFieldSpread = dataReader.ReadInt32();
			TextureSize = dataReader.ReadInt32();
			byte[] data = dataReader.ReadBytes(TextureSize * TextureSize);
			CreateTexture(data);
		}
		return true;
	}

	private void SaveCXF()
	{
		using MemoryStream memoryStream = new MemoryStream();
		DataWriter dataWriter = new DataWriter(memoryStream);
		dataWriter.Write(3472883713u);
		dataWriter.Write(LogicalPixelsY);
		dataWriter.Write(LineHeight);
		dataWriter.Write(Weight);
		dataWriter.WriteStruct(TextMetrics);
		dataWriter.WriteStructArray(UnicodeRanges);
		dataWriter.Write(UnicodeCharCount);
		dataWriter.Write(KerningPairs.Count);
		foreach (KeyValuePair<uint, int> kerningPair in KerningPairs)
		{
			dataWriter.Write(kerningPair.Key);
			dataWriter.Write(kerningPair.Value);
		}
		dataWriter.WriteStructArray(Glyphs);
		dataWriter.WriteStructArray(GlyphIndices);
		dataWriter.Write(SourceMono);
		dataWriter.Write(SourceCurves);
		dataWriter.Write(DistanceFieldSpread);
		dataWriter.Write(TextureSize);
		dataWriter.Write(Texture.Data);
		byte[] array = new byte[memoryStream.Length];
		memoryStream.Position = 0L;
		memoryStream.Read(array, 0, array.Length);
		StartupUtil.SaveData(CacheFileName, array);
	}

	private nint LoadFont(nint hdc)
	{
		if (FileData == null)
		{
			uint fdwOutputPrecision = 0u;
			uint fdwQuality = 0u;
			return CreateFont(LineHeight, 0, 0, 0, Weight, Italic ? 1u : 0u, 0u, 0u, 0u, fdwOutputPrecision, 0u, fdwQuality, 0u, Family);
		}
		return IntPtr.Zero;
	}

	private bool LoadUnicodeRanges(nint hdc)
	{
		uint fontUnicodeRanges = GetFontUnicodeRanges(hdc, IntPtr.Zero);
		nint num = Marshal.AllocHGlobal((int)fontUnicodeRanges);
		uint fontUnicodeRanges2 = GetFontUnicodeRanges(hdc, num);
		int num2 = Marshal.ReadInt32(num, 12);
		UnicodeCharCount = 0;
		UnicodeRanges = new UnicodeRange[num2];
		for (int i = 0; i < num2; i++)
		{
			ref UnicodeRange reference = ref UnicodeRanges[i];
			reference.Low = (ushort)Marshal.ReadInt16(num, 16 + i * 4);
			reference.Count = (ushort)Marshal.ReadInt16(num, 18 + i * 4);
			reference.High = (ushort)(reference.Low + reference.Count - 1);
			UnicodeCharCount += reference.Count;
		}
		Marshal.FreeHGlobal(num);
		return fontUnicodeRanges2 == fontUnicodeRanges;
	}

	private bool LoadKerningPairs(nint hdc)
	{
		uint kerningPairs = GetKerningPairs(hdc, 0u, null);
		KERNINGPAIR[] array = new KERNINGPAIR[kerningPairs];
		uint kerningPairs2 = GetKerningPairs(hdc, kerningPairs, array);
		KerningPairs = new Dictionary<uint, int>();
		for (int i = 0; i < kerningPairs; i++)
		{
			ref KERNINGPAIR reference = ref array[i];
			if (reference.KernAmount != 0)
			{
				KerningPairs[reference.Key] = reference.KernAmount;
			}
		}
		return kerningPairs2 == kerningPairs;
	}

	private bool LoadGlyphs(nint hdc)
	{
		bool result = true;
		int num = (FullUnicodeSetting.GetBool() ? 65535 : 1279);
		uint uFormat = (SourceCurves ? 2u : (SourceMono ? 1u : 6u));
		MAT2 lpmat = new MAT2
		{
			eM11 = 
			{
				value = 1
			},
			eM22 = 
			{
				value = 1
			}
		};
		uint num2 = 0u;
		List<Glyph> list = new List<Glyph>();
		UnicodeRange[] unicodeRanges = UnicodeRanges;
		for (int i = 0; i < unicodeRanges.Length; i++)
		{
			UnicodeRange unicodeRange = unicodeRanges[i];
			if (unicodeRange.Low > num)
			{
				continue;
			}
			for (ushort num3 = unicodeRange.Low; num3 <= unicodeRange.High; num3++)
			{
				Glyph item = default;
				uint glyphOutline = GetGlyphOutline(hdc, num3, uFormat, out item.Metrics, 0u, 0, ref lpmat);
				item.Index = num3;
				item.Char = (char)num3;
				item.Width = item.Metrics.gmBlackBoxX;
				item.Height = item.Metrics.gmBlackBoxY;
				item.Origin = item.Metrics.gmptGlyphOrigin.Vector * new Vector2(-1f, 1f);
				item.DataSize = glyphOutline;
				item.DataOffset = num2;
				list.Add(item);
				num2 += glyphOutline;
				if (num3 >= num)
				{
					break;
				}
			}
		}
		Glyphs = list.ToArray();
		GlyphIndices = new int[65536];
		Array.Fill(GlyphIndices, -1);
		nint num4 = Marshal.AllocHGlobal((int)num2);
		for (int j = 0; j < Glyphs.Length; j++)
		{
			ref Glyph reference = ref Glyphs[j];
			ushort index = reference.Index;
			GlyphIndices[index] = j;
			if (reference.DataSize != 0)
			{
				nint lpvBuffer = num4 + (nint)reference.DataOffset;
				if (GetGlyphOutline(hdc, index, uFormat, out var _, reference.DataSize, lpvBuffer, ref lpmat) != reference.DataSize)
				{
					result = false;
					break;
				}
			}
		}
		SourceData = new byte[num2];
		Marshal.Copy(num4, SourceData, 0, (int)num2);
		Marshal.FreeHGlobal(num4);
		return result;
	}

	private void LayoutGlyphs()
	{
		int num = Glyphs.Length;
		List<int> list = new List<int>(num);
		for (int i = 0; i < num; i++)
		{
			list.Add(i);
		}
		list.Sort((int a, int b) => Glyphs[b].Height.CompareTo(Glyphs[a].Height));
		int num2 = DistanceFieldSpread * 2;
		int num3 = num2 + 1;
		int num4 = 512;
		bool flag;
		do
		{
			flag = true;
			int num5 = 0;
			int num6 = 1;
			int num7 = 1;
			for (int num8 = 0; num8 < num; num8++)
			{
				ref Glyph reference = ref Glyphs[list[num8]];
				int num9 = reference.Width + num3;
				int num10 = reference.Height + num3;
				if (num6 + num9 > num4)
				{
					num7 += num5;
					num6 = 1;
					num5 = 0;
				}
				if (num10 > num5)
				{
					num5 = num10;
					if (num7 + num5 > num4)
					{
						num4 *= 2;
						flag = false;
						break;
					}
				}
				reference.PosX = num6;
				reference.PosY = num7;
				reference.SizeX = reference.Width + num2;
				reference.SizeY = reference.Height + num2;
				num6 += num9;
			}
		}
		while (!flag);
		float num11 = 1f / (float)num4;
		for (int num12 = 0; num12 < num; num12++)
		{
			ref Glyph reference2 = ref Glyphs[num12];
			reference2.PosUV = new Vector2(num11 * (float)reference2.PosX, num11 * (float)reference2.PosY);
			reference2.SizeUV = new Vector2(num11 * (float)reference2.SizeX, num11 * (float)reference2.SizeY);
		}
		TextureSize = num4;
	}

	private void ProcessGlyphBitmaps()
	{
		int textureSize = TextureSize;
		int num = textureSize * textureSize;
		byte[] array = new byte[num];
		int distanceFieldSpread = DistanceFieldSpread;
		for (int i = 0; i < Glyphs.Length; i++)
		{
			ref Glyph reference = ref Glyphs[i];
			if (reference.DataSize == 0)
			{
				continue;
			}
			int num2 = reference.PosX + distanceFieldSpread;
			int num3 = reference.PosY + distanceFieldSpread;
			int width = reference.Width;
			int height = reference.Height;
			int dataOffset = (int)reference.DataOffset;
			int num4 = (SourceMono ? 32 : 4);
			int num5 = ((!SourceMono) ? 1 : 8);
			int num6 = (width + (num4 - width % num4) % num4) / num5;
			for (int j = 0; j < height; j++)
			{
				int num7 = (num3 + j) * textureSize + num2;
				int num8 = dataOffset + j * num6;
				for (int k = 0; k < width; k++)
				{
					int num9 = num7 + k;
					int num10 = num8 + (SourceMono ? (k / 8) : k);
					byte b = SourceData[num10];
					byte b2 = (SourceMono ? ((byte)(((b >> 7 - k % 8) & 1) * 255)) : ((byte)((float)(int)b / 64f * 255f)));
					array[num9] = b2;
				}
			}
		}
		byte[] array2 = new byte[num];
		int num11 = textureSize - 1;
		float num12 = (float)distanceFieldSpread + 1f;
		Vector2I[][] array3 = new Vector2I[distanceFieldSpread][];
		float[][] array4 = new float[distanceFieldSpread][];
		for (int l = 0; l < distanceFieldSpread; l++)
		{
			int num13 = l + 1;
			int num14 = num13 * 8;
			Vector2I[] array5 = new Vector2I[num14];
			float[] array6 = new float[num14];
			array3[l] = array5;
			array4[l] = array6;
			int num15 = -num13;
			int num16 = num15;
			int num17 = num15;
			for (int m = 0; m < num14; m++)
			{
				array5[m] = new Vector2I(num16, num17);
				array6[m] = array5[m].ToVector2().Length();
				if (num17 == num15)
				{
					if (num16 < num13)
					{
						num16++;
					}
					else
					{
						num17++;
					}
				}
				else if (num16 == num13)
				{
					if (num17 < num13)
					{
						num17++;
					}
					else
					{
						num16--;
					}
				}
				else if (num17 == num13)
				{
					if (num16 > num15)
					{
						num16--;
					}
					else
					{
						num17--;
					}
				}
				else if (num16 == num15 && num17 > num15)
				{
					num17--;
				}
			}
		}
		for (int n = 0; n < num; n++)
		{
			byte b3 = array[n];
			int num18 = n % textureSize;
			int num19 = n / textureSize;
			float num20 = num12;
			for (int num21 = 0; num21 < distanceFieldSpread; num21++)
			{
				Vector2I[] array7 = array3[num21];
				float[] array8 = array4[num21];
				if (num20 <= (float)(num21 + 1))
				{
					break;
				}
				for (int num22 = 0; num22 < array7.Length; num22++)
				{
					float num23 = array8[num22];
					if (num23 > num20)
					{
						continue;
					}
					ref Vector2I reference2 = ref array7[num22];
					int num24 = num18 + reference2.X;
					if (num24 < 0 || num24 > num11)
					{
						continue;
					}
					int num25 = num19 + reference2.Y;
					if (num25 >= 0 && num25 <= num11)
					{
						int num26 = num25 * textureSize + num24;
						if (array[num26] != b3)
						{
							num20 = num23;
						}
					}
				}
			}
			if (num20 <= (float)distanceFieldSpread)
			{
				float num27 = FloatUtil.Saturate((((b3 != 0) ? num20 : (0f - num20)) + (float)distanceFieldSpread) / (float)(distanceFieldSpread * 2));
				array2[n] = (byte)(num27 * 255f);
			}
			else
			{
				array2[n] = (byte)((b3 != 0) ? byte.MaxValue : 0);
			}
		}
		CreateTexture(array2);
	}

	private void ProcessGlyphCurves()
	{
		int structSize = BufferUtil.GetStructSize<TTPOLYGONHEADER>();
		int structSize2 = BufferUtil.GetStructSize<TTPOLYCURVEHEADER>();
		int structSize3 = BufferUtil.GetStructSize<POINTFX>();
		List<GlyphPolygon> polygons = new List<GlyphPolygon>();
		List<GlyphLine> lines = new List<GlyphLine>();
		for (int i = 0; i < Glyphs.Length; i++)
		{
			ref Glyph reference = ref Glyphs[i];
			if (reference.DataSize == 0)
			{
				continue;
			}
			reference.PolygonIndex = polygons.Count;
			reference.PolygonCount = 0;
			int num = (int)reference.DataOffset;
			int num2 = num + (int)reference.DataSize;
			while (num < num2)
			{
				TTPOLYGONHEADER tTPOLYGONHEADER = BufferUtil.ReadStruct<TTPOLYGONHEADER>(SourceData, num);
				int num3 = num + tTPOLYGONHEADER.cb;
				num += structSize;
				_ = tTPOLYGONHEADER.dwType;
				_ = 24;
				GlyphPolygon item = new GlyphPolygon
				{
					LineIndex = lines.Count
				};
				Vector2 vector = tTPOLYGONHEADER.pfxStart.Vector;
				Vector2 vector2 = vector;
				while (num < num3)
				{
					TTPOLYCURVEHEADER tTPOLYCURVEHEADER = BufferUtil.ReadStruct<TTPOLYCURVEHEADER>(SourceData, num);
					num += structSize2;
					switch (tTPOLYCURVEHEADER.wType)
					{
					case 1:
					{
						for (int l = 0; l < tTPOLYCURVEHEADER.cpfx; l++)
						{
							POINTFX pOINTFX = BufferUtil.ReadStruct<POINTFX>(SourceData, num);
							num += structSize3;
							Vector2 vector6 = pOINTFX.Vector;
							if (vector6 != vector2)
							{
								lines.Add(new GlyphLine
								{
									P1 = vector2,
									P2 = vector6
								});
								item.LineCount++;
								vector2 = vector6;
							}
						}
						break;
					}
					case 2:
					{
						int num4 = tTPOLYCURVEHEADER.cpfx - 2;
						for (int j = 0; j <= num4; j++)
						{
							Vector2 vector3 = BufferUtil.ReadStruct<POINTFX>(SourceData, num).Vector;
							Vector2 vector4 = BufferUtil.ReadStruct<POINTFX>(SourceData, num + structSize3).Vector;
							num += structSize3;
							float num5 = 1f;
							Vector2 a = vector2;
							Vector2 b = vector3;
							Vector2 c = ((j < num4) ? ((vector3 + vector4) * 0.5f) : vector4);
							int num6 = Math.Max((int)(((b - a).Length() + (c - b).Length()) * num5), 1);
							for (int k = 1; k <= num6; k++)
							{
								Vector2 vector5 = FloatUtil.QuadraticBezier((float)k / (float)num6, in a, in b, in c);
								if (vector5 != vector2)
								{
									lines.Add(new GlyphLine
									{
										P1 = vector2,
										P2 = vector5
									});
									item.LineCount++;
									vector2 = vector5;
								}
							}
						}
						num += structSize3;
						break;
					}
					}
				}
				if (vector != vector2)
				{
					lines.Add(new GlyphLine
					{
						P1 = vector2,
						P2 = vector
					});
					item.LineCount++;
				}
				polygons.Add(item);
				reference.PolygonCount++;
			}
		}
		int size = TextureSize;
		int num7 = size * size;
		byte[] data = new byte[num7];
		int pad1 = DistanceFieldSpread;
		int pad2 = pad1 * 2;
		float maxd = (float)pad2 + 1f;
		Parallel.For(0, Glyphs.Length, (int num8) =>
		{
			ref Glyph reference2 = ref Glyphs[num8];
			if (reference2.DataSize != 0 && reference2.PolygonCount > 0)
			{
				int polygonCount = reference2.PolygonCount;
				int polygonIndex = reference2.PolygonIndex;
				int posX = reference2.PosX;
				int posY = reference2.PosY;
				int x = reference2.Metrics.gmptGlyphOrigin.x;
				int y = reference2.Metrics.gmptGlyphOrigin.y;
				int num9 = reference2.Width + pad2;
				int num10 = reference2.Height + pad2;
				for (int m = 0; m < num10; m++)
				{
					int num11 = y - m - 1 + pad1;
					int num12 = m + posY;
					for (int n = 0; n < num9; n++)
					{
						int num13 = n + x - pad1;
						int num14 = n + posX;
						Vector2 s = new Vector2((float)num13 + 0.5f, (float)num11 + 0.5f);
						int num15 = num12 * size + num14;
						float num16 = maxd;
						int num17 = 0;
						for (int num18 = 0; num18 < polygonCount; num18++)
						{
							GlyphPolygon glyphPolygon = polygons[polygonIndex + num18];
							int lineCount = glyphPolygon.LineCount;
							int lineIndex = glyphPolygon.LineIndex;
							for (int num19 = 0; num19 < lineCount; num19++)
							{
								GlyphLine glyphLine = lines[lineIndex + num19];
								num16 = Math.Min(num16, LineMath.DistanceFieldTest(in s, in glyphLine.P1, in glyphLine.P2, out var winding));
								num17 += winding;
							}
						}
						num16 = ((num17 != 0) ? num16 : (0f - num16));
						float num20 = FloatUtil.Saturate((num16 + (float)pad1) / (float)pad2);
						data[num15] = (byte)(num20 * 255f);
					}
				}
			}
		});
		CreateTexture(data);
	}

	private void CreateTexture(byte[] data)
	{
		ushort num = (ushort)TextureSize;
		Texture texture = new Texture();
		texture.Sampler = TextureSampler.LinearClamp;
		texture.Format = TextureFormat.A8;
		texture.Width = num;
		texture.Height = num;
		texture.Stride = num;
		texture.MipLevels = 1;
		texture.Data = data;
		texture.Name = FullName;
		// Never waits in the queue behind the map: without it every text disappears.
		texture.ImmediateLoad = true;
		Texture = texture;
	}

	private int GetGlyphIndex(int ci)
	{
		if (ci < 0)
		{
			return -1;
		}
		if (ci >= GlyphIndices.Length)
		{
			ci = TextMetrics.tmDefaultChar;
			if (ci >= GlyphIndices.Length)
			{
				return -1;
			}
		}
		int num = GlyphIndices[ci];
		if (num < 0)
		{
			return -1;
		}
		if (num >= Glyphs.Length)
		{
			return -1;
		}
		return num;
	}

	public int GetBaselineOffset(UIFont relativeTo)
	{
		return relativeTo.TextMetrics.tmAscent - TextMetrics.tmAscent;
	}

	public Mesh GetText3D(string text, Colour colour, float shadow, Vector2? maxsize = null, Matrix3x4? xform = null, float scale = 1f, Vector2? textThresh = null, UITextAlign? textAlign = null)
	{
		if (string.IsNullOrEmpty(text))
		{
			return null;
		}
		UIChar[] array = new UIChar[text.Length];
		UITextAlign align = (textAlign.HasValue ? textAlign.Value : (maxsize.HasValue ? UITextAlign.Center : UITextAlign.Left));
		Vector2 maxsize2 = (maxsize.HasValue ? maxsize.Value : Vector2.Zero);
		bool hasValue = maxsize.HasValue;
		bool canoverflow = !maxsize.HasValue;
		bool autoellipsis = false;
		TextLayoutResult textLayoutResult = LayoutChars(text, array, align, maxsize2, hasValue, canoverflow, autoellipsis);
		float num = scale * 0.01f;
		Vector2 thresh = (textThresh.HasValue ? textThresh.Value : new Vector2(0.45f, 0.55f));
		Vector2 textThresh2 = new Vector2(0.25f, 0.45f);
		Vector2 value = new Vector2(1f, -1f) * num;
		Colour colour2 = new Colour(0f, 0f, 0f, FloatUtil.Saturate(shadow));
		float z = -0.01f;
		int num2 = textLayoutResult.CharCount;
		int num3 = num2 * 4;
		Text3DVertex[] array2 = new Text3DVertex[num3];
		for (int i = 0; i < num2; i++)
		{
			ref UIChar reference = ref array[i];
			int num4 = i * 4;
			Vector2 posXY = reference.PosXY;
			Vector2 vector = reference.PosXY + new Vector2(0f, reference.SizeXY.Y);
			Vector2 vector2 = reference.PosXY + new Vector2(reference.SizeXY.X, 0f);
			Vector2 vector3 = reference.PosXY + reference.SizeXY;
			Vector2 posUV = reference.PosUV;
			Vector2 texcoord = reference.PosUV + new Vector2(0f, reference.SizeUV.Y);
			Vector2 texcoord2 = reference.PosUV + new Vector2(reference.SizeUV.X, 0f);
			Vector2 texcoord3 = reference.PosUV + reference.SizeUV;
			array2[num4] = new Text3DVertex(new Vector4(posXY * num, 0f, 1f), Vector3.UnitZ, colour, posUV, thresh);
			array2[num4 + 1] = new Text3DVertex(new Vector4(vector * num, 0f, 1f), Vector3.UnitZ, colour, texcoord, thresh);
			array2[num4 + 2] = new Text3DVertex(new Vector4(vector2 * num, 0f, 1f), Vector3.UnitZ, colour, texcoord2, thresh);
			array2[num4 + 3] = new Text3DVertex(new Vector4(vector3 * num, 0f, 1f), Vector3.UnitZ, colour, texcoord3, thresh);
		}
		for (int j = 0; j < num3; j++)
		{
			ref Text3DVertex reference2 = ref array2[j];
			reference2.Position.Y = 0f - reference2.Position.Y;
		}
		if (shadow > 0f)
		{
			int num5 = num3 * 2;
			Text3DVertex[] array3 = new Text3DVertex[num5];
			Array.Copy(array2, 0, array3, 0, num3);
			Array.Copy(array2, 0, array3, num3, num3);
			for (int k = 0; k < num3; k++)
			{
				ref Text3DVertex reference3 = ref array3[k];
				reference3.Position += new Vector4(value, z, 0f);
				reference3.Colour = colour2;
				reference3.TextThresh = textThresh2;
			}
			num2 *= 2;
			num3 = num5;
			array2 = array3;
		}
		if (xform.HasValue)
		{
			for (int l = 0; l < num3; l++)
			{
				ref Text3DVertex reference4 = ref array2[l];
				Vector3 v = reference4.Position.XYZ();
				float w = reference4.Position.W;
				Vector3 v2 = reference4.Normal;
				reference4.Position = new Vector4(xform.Value.Transform(in v), w);
				reference4.Normal = xform.Value.RotateNormal(in v2);
			}
		}
		ushort[] array4 = new ushort[num2 * 6];
		for (int m = 0; m < num2; m++)
		{
			int num6 = m * 4;
			int num7 = m * 6;
			array4[num7] = (ushort)num6;
			array4[num7 + 1] = (ushort)(num6 + 1);
			array4[num7 + 2] = (ushort)(num6 + 2);
			array4[num7 + 3] = (ushort)(num6 + 2);
			array4[num7 + 4] = (ushort)(num6 + 1);
			array4[num7 + 5] = (ushort)(num6 + 3);
		}
		Mesh mesh = new Mesh();
		mesh.Name = text;
		mesh.SetCoreShader<Text3DShader>(ShaderBucket.Alpha1);
		mesh.VertexLayout = new VertexLayout("PNCTT");
		mesh.VertexStride = mesh.VertexLayout.Stride;
		mesh.VertexData = BufferUtil.GetByteArray(array2);
		mesh.VertexCount = num3;
		mesh.Indices = array4;
		mesh.Textures = new Texture[1] { Texture };
		mesh.UpdateBounds();
		DataBag2 dataBag = mesh.Shader.CreateShaderInputs();
		dataBag.SetFloat4(635567533u, new Vector4(1f, 1f, 1f, 1f));
		dataBag.SetFloat4(3077061428u, new Vector4(0f, 0f, 1f, 0f));
		dataBag.SetFloat4(1859009067u, new Vector4(1f, 0f, 0.8f, 0f));
		mesh.ShaderInputs = dataBag;
		return mesh;
	}

	public TextLayoutResult LayoutChars(string t, UIChar[] output, UITextAlign align, Vector2 maxsize, bool usewrapping, bool canoverflow, bool autoellipsis, UICharLayoutInfo[] outinfo = null)
	{
		TextLayoutResult result = default;
		if (string.IsNullOrEmpty(t))
		{
			return result;
		}
		if (GlyphIndices == null)
		{
			return result;
		}
		if (Glyphs == null)
		{
			return result;
		}
		int num = output?.Length ?? t.Length;
		int distanceFieldSpread = DistanceFieldSpread;
		Vector2 posOffset = new Vector2(-distanceFieldSpread);
		Vector2 p = new Vector2(0f, TextMetrics.tmAscent);
		Vector2 vector = p;
		Vector2 vector2 = p;
		int n = 0;
		int lastci = 0;
		int num2 = 0;
		int num3 = 0;
		float x = 0f;
		int linen = 0;
		int linewc = 0;
		int lineidx = 0;
		int dotgi = Math.Max(0, GetGlyphIndex(46));
		short dotw = Glyphs[dotgi].Metrics.gmCellIncX;
		int num4 = dotw * 3;
		int ellipi = 0;
		int ellipn = 0;
		float ellipx = 0f;
		float ellipy = p.Y;
		int elliplinen = 0;
		int num5 = TextMetrics.tmDescent + TextMetrics.tmHeight;
		for (int i = 0; i < t.Length; i++)
		{
			if (outinfo != null)
			{
				ref UICharLayoutInfo reference = ref outinfo[i];
				reference.OffsetX = p.X;
				reference.LineIndex = lineidx;
				reference.BufferIndex = n;
			}
			if ((!canoverflow && p.Y + (float)TextMetrics.tmDescent > maxsize.Y) || i >= num)
			{
				break;
			}
			char c = t[i];
			if (c == '\n')
			{
				newLine();
				continue;
			}
			int num6 = c;
			int glyphIndex = GetGlyphIndex(num6);
			if (char.IsWhiteSpace(c))
			{
				if (num3 != n)
				{
					linewc++;
				}
				num2 = i;
				num3 = n;
				x = p.X;
				lastci = num6;
				int num7 = 1;
				if (glyphIndex >= 0)
				{
					num7 = Glyphs[glyphIndex].Metrics.gmCellIncX;
				}
				else if (c == '\t')
				{
					int glyphIndex2 = GetGlyphIndex(32);
					if (glyphIndex2 >= 0)
					{
						num7 = Glyphs[glyphIndex2].Metrics.gmCellIncX * 4;
					}
				}
				p.X += num7;
				if (outinfo != null)
				{
					ref UICharLayoutInfo reference2 = ref outinfo[i];
					reference2.CellIncrement = num7;
					reference2.WhiteSpace = true;
				}
			}
			else
			{
				if (glyphIndex < 0)
				{
					continue;
				}
				ref Glyph reference3 = ref Glyphs[glyphIndex];
				if (p.X > 0f)
				{
					uint key = (uint)((lastci << 16) + num6);
					if (KerningPairs.TryGetValue(key, out var value))
					{
						p.X += value;
					}
				}
				emitChar(i, ref reference3);
				p += new Vector2(reference3.Metrics.gmCellIncX, reference3.Metrics.gmCellIncY);
				n++;
				lastci = num6;
				if (p.X > maxsize.X)
				{
					if (usewrapping)
					{
						if (autoellipsis && p.Y + (float)num5 > maxsize.Y)
						{
							addEllipsis();
							break;
						}
						if (linewc > 0)
						{
							i = num2;
							n = num3;
							p.X = x;
						}
						else
						{
							i--;
							n--;
							p -= new Vector2(reference3.Metrics.gmCellIncX, reference3.Metrics.gmCellIncY);
						}
						vector = Vector2.Min(vector, p);
						vector2 = Vector2.Max(vector2, p);
						newLine();
						continue;
					}
					if (autoellipsis && !canoverflow)
					{
						addEllipsis();
						break;
					}
				}
				else if (autoellipsis && p.X + (float)num4 <= maxsize.X)
				{
					ellipi = i;
					ellipn = n;
					ellipx = p.X;
					ellipy = p.Y;
					elliplinen = linen;
				}
				vector = Vector2.Min(vector, p);
				vector2 = Vector2.Max(vector2, p);
			}
		}
		alignLine();
		result.CharCount = n;
		result.LineCount = lineidx + 1;
		result.BoxMin = vector - new Vector2(0f, TextMetrics.tmAscent);
		result.BoxMax = vector2 + new Vector2(0f, TextMetrics.tmDescent);
		return result;
		void addEllipsis()
		{
			int num8 = ellipi;
			n = ellipn;
			p.X = ellipx;
			p.Y = ellipy;
			linen = elliplinen;
			ref Glyph g = ref Glyphs[dotgi];
			emitChar(num8, ref g);
			p.X += dotw;
			num8++;
			n++;
			emitChar(num8, ref g);
			p.X += dotw;
			num8++;
			n++;
			emitChar(num8, ref g);
			p.X += dotw;
			num8++;
			n++;
			result.AutoEllipsisActive = true;
		}
		void alignLine()
		{
			if (output != null && align != UITextAlign.Left)
			{
				int num8 = 0;
				float num9 = maxsize.X - p.X;
				if (align == UITextAlign.Right)
				{
					num8 = (int)num9;
				}
				if (align == UITextAlign.Center)
				{
					num8 = (int)(num9 * 0.5f);
				}
				if (num8 != 0)
				{
					for (int j = linen; j < n; j++)
					{
						output[j].PosXY.X += num8;
					}
				}
			}
		}
		void emitChar(int num8, ref Glyph g)
		{
			if (output != null)
			{
				ref UIChar reference4 = ref output[n];
				reference4.PosXY = p + posOffset - g.Origin;
				reference4.SizeXY = new Vector2(g.SizeX, g.SizeY);
				reference4.PosUV = g.PosUV;
				reference4.SizeUV = g.SizeUV;
			}
			if (outinfo != null)
			{
				ref UICharLayoutInfo reference5 = ref outinfo[num8];
				reference5.OffsetX = p.X;
				reference5.CellIncrement = g.Metrics.gmCellIncX;
				reference5.WasOutput = true;
			}
		}
		void newLine()
		{
			alignLine();
			p.X = 0f;
			p.Y += TextMetrics.tmHeight;
			linen = n;
			linewc = 0;
			lineidx++;
			lastci = 0;
		}
	}

	public Vector2 MeasureText(string t, UITextAlign align, Vector2 maxsize, bool usewrapping, bool canoverflow, bool autoellipsis)
	{
		TextLayoutResult textLayoutResult = LayoutChars(t, null, align, maxsize, usewrapping, canoverflow, autoellipsis);
		return textLayoutResult.BoxMax - textLayoutResult.BoxMin;
	}

	public Vector2 MeasureText(string t)
	{
		TextLayoutResult textLayoutResult = LayoutChars(t, null, UITextAlign.Left, Vector2.Zero, usewrapping: false, canoverflow: true, autoellipsis: false);
		return textLayoutResult.BoxMax - textLayoutResult.BoxMin;
	}

	[DllImport("gdi32.dll", CharSet = CharSet.Auto)]
	private static extern nint CreateCompatibleDC([In] nint hdc);

	[DllImport("gdi32.dll", CharSet = CharSet.Auto)]
	private static extern bool DeleteDC([In] nint hdc);

	[DllImport("gdi32.dll", CharSet = CharSet.Auto)]
	private static extern int GetDeviceCaps(nint hdc, int nIndex);

	[DllImport("gdi32.dll", CharSet = CharSet.Auto)]
	private static extern nint CreateFont(int nHeight, int nWidth, int nEscapement, int nOrientation, int fnWeight, uint fdwItalic, uint fdwUnderline, uint fdwStrikeOut, uint fdwCharSet, uint fdwOutputPrecision, uint fdwClipPrecision, uint fdwQuality, uint fdwPitchAndFamily, string lpszFace);

	[DllImport("gdi32.dll", CharSet = CharSet.Auto)]
	private static extern nint SelectObject([In] nint hdc, [In] nint hgdiobj);

	[DllImport("gdi32.dll", CharSet = CharSet.Auto)]
	private static extern bool DeleteObject([In] nint hObject);

	[DllImport("gdi32.dll", CharSet = CharSet.Auto)]
	private static extern bool GetTextMetrics(nint hdc, out TEXTMETRIC lptm);

	[DllImport("gdi32.dll", CharSet = CharSet.Auto)]
	private static extern uint GetFontUnicodeRanges(nint hdc, nint lpgs);

	[DllImport("gdi32.dll", CharSet = CharSet.Auto)]
	private static extern uint GetKerningPairs(nint hdc, uint nNumPairs, [Out] KERNINGPAIR[] lpkrnpair);

	[DllImport("gdi32.dll", CharSet = CharSet.Auto)]
	private static extern uint GetGlyphOutline(nint hdc, uint uChar, uint uFormat, out GLYPHMETRICS lpgm, uint cbBuffer, nint lpvBuffer, ref MAT2 lpmat2);
}
