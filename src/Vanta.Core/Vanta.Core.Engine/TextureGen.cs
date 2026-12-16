using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class TextureGen : MetaNode
{
	public NodeApp Generator = new NodeApp();

	public ushort Width;

	public ushort Height;

	public ushort Count;

	public bool GenerateMips;

	public TextureSamplerPreset Sampler;

	public TextureGenOutputDef[] OutputDefs;

	private static ParallelOptions GenParallelOptions = new ParallelOptions
	{
		MaxDegreeOfParallelism = Math.Max(4, Environment.ProcessorCount - 2)
	};

	public static string NewEmptyCode = "Input Vector2 UV\r\nR0 = Vec4 0 0 0 1\r\nOutput Vector4 R0 Texture";

	public static string NewTestCode = "Input Vector2 UV\r\nR0 = TiledNoise UV:UV Tile:5 Seed:(83, 217)\r\nR1 = TiledNoise UV:UV Tile:11 Seed:(294, 193)\r\nR2 = TiledNoise UV:UV Tile:7 Seed:(127, 497)\r\nR3 = R2 * 0.5 + 0.25\r\nR4 = Vec2 R0 R1\r\nR5 = R4 * (0.7, 0.7) + UV\r\nR6 = TiledNoise UV:R5 Tile:13 Seed:(234, 129)\r\nR7 = Abs R6\r\nR8 = R7 * 0.5\r\nR9 = Vec2 R1 R0\r\nR10 = R9 * (-0.05, -0.05) + UV\r\nR11 = TiledNoise UV:R10 Tile:19 Seed:(345, 142)\r\nR12 = Abs R11\r\nR13 = R12 * 0.25\r\nR14 = TiledNoise UV:UV Tile:37 Seed:(67, 354)\r\nR15 = Abs R14\r\nR16 = R15 * 0.125\r\nR17 = TiledNoise UV:UV Tile:53 Seed:(289, 64)\r\nR18 = R17 * 0.5 + 0.25\r\nR19 = R18 * 0.0625\r\nR20 = TiledNoise UV:UV Tile:71 Seed:(391, 230)\r\nR21 = Abs R20\r\nR22 = R21 * 0.03125\r\nR23 = TiledNoise UV:UV Tile:97 Seed:(654, 390)\r\nR24 = Abs R23\r\nR25 = R24 * 0.03125\r\nR26 = R3 + R8\r\nR27 = R26 + R13\r\nR28 = R27 + R16\r\nR29 = R28 + R19\r\nR30 = R29 + R22\r\nR31 = R30 + R25\r\nR32 = Vec4 R31 R31 R31 1\r\nR33 = Vec4 R27 R28 R29 1\r\nOutput Vector4 R32 Density\r\nOutput Vector4 R33 Test";

	public string Name => Generator.Name;

	public TextureGen(string name = "New Texture", ushort width = 512, ushort height = 512, ushort count = 1, bool genMips = true, TextureSamplerPreset sampler = TextureSamplerPreset.AnisotropicWrap, TextureGenOutputType outputType = TextureGenOutputType.RGBA8, string code = null)
	{
		Width = width;
		Height = height;
		Count = count;
		GenerateMips = genMips;
		Sampler = sampler;
		Generator.Name = name;
		Generator.ParseCode(code ?? NewEmptyCode);
		InitOutputDefs(outputType);
	}

	public TextureGen(MetaNodeReader reader)
	{
		Read(reader);
	}

	private void InitOutputDefs(TextureGenOutputType outputType)
	{
		ushort count = Count;
		NodeAppOutputDef[] array = Generator?.OutputDefs;
		int num = array?.Length ?? 0;
		TextureGenOutputDef[] array2 = new TextureGenOutputDef[count];
		for (int i = 0; i < count; i++)
		{
			ref TextureGenOutputDef reference = ref array2[i];
			reference.Name = ((i < num) ? array[i].Name : $"Texture{i}");
			reference.Type = outputType;
		}
		OutputDefs = array2;
	}

	public void Read(MetaNodeReader reader)
	{
		Width = reader.ReadUInt16("Width", 512);
		Height = reader.ReadUInt16("Height", 512);
		Count = reader.ReadUInt16("Count", 1);
		GenerateMips = reader.ReadBool("GenerateMips", def: true);
		Sampler = reader.ReadEnum("Sampler", TextureSamplerPreset.AnisotropicWrap);
		OutputDefs = reader.ReadNodeArray<TextureGenOutputDef>("Outputs");
		Generator.Read(reader);
	}

	public void Write(MetaNodeWriter writer)
	{
		Generator.Write(writer);
		writer.WriteUInt16("Width", Width);
		writer.WriteUInt16("Height", Height);
		writer.WriteUInt16("Count", Count);
		writer.WriteBool("GenerateMips", GenerateMips);
		writer.WriteEnum("Sampler", in Sampler);
		writer.WriteNodeArray("Outputs", OutputDefs);
	}

	public void SetWidth(ushort width)
	{
		lock (Generator)
		{
			Width = width;
		}
	}

	public void SetHeight(ushort height)
	{
		lock (Generator)
		{
			Height = height;
		}
	}

	public void SetOutputCount(ushort count)
	{
		lock (Generator)
		{
			Count = count;
			if (count == 0)
			{
				OutputDefs = null;
				Generator.OutputDefs = null;
				return;
			}
			TextureGenOutputDef[] array = new TextureGenOutputDef[count];
			NodeAppOutputDef[] array2 = new NodeAppOutputDef[count];
			int num = OutputDefs?.Length ?? 0;
			int num2 = Generator.OutputDefs?.Length ?? 0;
			for (int i = 0; i < count; i++)
			{
				array[i] = ((i < num) ? OutputDefs[i] : new TextureGenOutputDef
				{
					Name = $"Texture{i}",
					Type = TextureGenOutputType.RGBA8
				});
				array2[i] = ((i < num2) ? Generator.OutputDefs[i] : new NodeAppOutputDef
				{
					Name = $"Texture{i}",
					Type = BaseFieldType.Vector4,
					Register = (Generator.Operations?.Length ?? 1) - 1
				});
			}
			OutputDefs = array;
			Generator.OutputDefs = array2;
		}
	}

	public void SetOutputType(int index, TextureGenOutputType outputType)
	{
		lock (Generator)
		{
			if (index < OutputDefs?.Length)
			{
				OutputDefs[index].Type = outputType;
			}
		}
	}

	public void SetOutputName(int index, string name)
	{
		lock (Generator)
		{
			if (index < OutputDefs?.Length)
			{
				OutputDefs[index].Name = name;
			}
			if (index < Generator?.OutputDefs?.Length)
			{
				Generator.OutputDefs[index].Name = name;
			}
		}
	}

	public void SetGenerateMips(bool genMips)
	{
		lock (Generator)
		{
			GenerateMips = genMips;
		}
	}

	public void SetSampler(TextureSamplerPreset sampler)
	{
		lock (Generator)
		{
			Sampler = sampler;
		}
	}

	public Texture[] Generate()
	{
		lock (Generator)
		{
			if (!Generator.Validate())
			{
				return null;
			}
			ushort width = Width;
			ushort height = Height;
			int num = width * height;
			if (num == 0)
			{
				return null;
			}
			Vector2 uvf = Vector2.One / new Vector2((int)width, (int)height);
			TextureGenOutputDef[] outDefs = OutputDefs;
			if (outDefs == null)
			{
				return null;
			}
			if (outDefs.Length == 0)
			{
				return null;
			}
			int num2 = Math.Min(Count, outDefs.Length);
			if (num2 == 0)
			{
				return null;
			}
			byte[][] pixelData = new byte[num2][];
			for (int i = 0; i < num2; i++)
			{
				int num3 = num * GetBytesPerPixel(outDefs[i].Type);
				pixelData[i] = new byte[num3];
			}
			if (GenParallelBypass(Math.Max(width, height)))
			{
				for (int j = 0; j < height; j++)
				{
					for (int k = 0; k < width; k++)
					{
						GeneratePixel(new Vector2(k, j) * uvf, pixelData, j * width + k, outDefs);
					}
				}
			}
			else if (width <= height)
			{
				Parallel.For(0, height, GenParallelOptions, (int y) =>
				{
					for (int l = 0; l < width; l++)
					{
						GeneratePixel(new Vector2(l, y) * uvf, pixelData, y * width + l, outDefs);
					}
				});
			}
			else
			{
				Parallel.For(0, width, GenParallelOptions, (int x) =>
				{
					for (int l = 0; l < height; l++)
					{
						GeneratePixel(new Vector2(x, l) * uvf, pixelData, l * width + x, outDefs);
					}
				});
			}
			Texture[] array = new Texture[num2];
			for (int num4 = 0; num4 < num2; num4++)
			{
				string name = ((num2 > 1) ? (Name + " : " + outDefs[num4].Name) : Name);
				TextureGenOutputType type = outDefs[num4].Type;
				byte[] array2 = pixelData[num4];
				TextureFormat textureFormat = GetTextureFormat(type);
				if (type == TextureGenOutputType.NormalMap)
				{
					array2 = Texture.CreateNormalmapData(array2, width, height, TextureFormat.R32F, hToA: false, hToB: true);
				}
				Texture texture = Texture.Create(name, width, height, textureFormat, array2, GenerateMips, Sampler);
				array[num4] = texture;
			}
			return array;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe void GeneratePixel(in Vector2 uv, byte[][] pixelData, int pixelIndex, TextureGenOutputDef[] outDefs)
	{
		NodeAppValue* inputs = stackalloc NodeAppValue[1]
		{
			new NodeAppValue
			{
				Type = BaseFieldType.Vector4,
				Vec4 = new Vector4(uv, 0f, 0f)
			}
		};
		int num = outDefs.Length;
		NodeAppValue* ptr = stackalloc NodeAppValue[num];
		for (int i = 0; i < num; i++)
		{
			ptr[i] = new NodeAppValue
			{
				Type = BaseFieldType.Vector4,
				Vec4 = Vector4.Zero
			};
		}
		new NodeAppExecutionContext(Generator, inputs, ptr).Execute();
		for (int j = 0; j < num; j++)
		{
			ref Vector4 reference = ref ptr[j].Vec4;
			ref TextureGenOutputDef reference2 = ref outDefs[j];
			byte[] array = pixelData[j];
			int num2 = pixelIndex * GetBytesPerPixel(reference2.Type);
			switch (reference2.Type)
			{
			default:
				array[num2] = Colour.ToByte(reference.X);
				break;
			case TextureGenOutputType.RGBA8:
				array[num2] = Colour.ToByte(reference.X);
				array[num2 + 1] = Colour.ToByte(reference.Y);
				array[num2 + 2] = Colour.ToByte(reference.Z);
				array[num2 + 3] = Colour.ToByte(reference.W);
				break;
			case TextureGenOutputType.Float:
			case TextureGenOutputType.NormalMap:
				BufferUtil.WriteSingle(array, num2, reference.X);
				break;
			case TextureGenOutputType.Float4:
				BufferUtil.WriteVector4(array, num2, ref reference);
				break;
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static int GetBytesPerPixel(TextureGenOutputType outputType)
	{
		return outputType switch
		{
			TextureGenOutputType.RGBA8 => 4, 
			TextureGenOutputType.Float => 4, 
			TextureGenOutputType.Float4 => 16, 
			TextureGenOutputType.NormalMap => 4, 
			_ => 1, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static TextureFormat GetTextureFormat(TextureGenOutputType outputType)
	{
		return outputType switch
		{
			TextureGenOutputType.RGBA8 => TextureFormat.A8B8G8R8, 
			TextureGenOutputType.Float => TextureFormat.R32F, 
			TextureGenOutputType.Float4 => TextureFormat.R32G32B32A32F, 
			TextureGenOutputType.NormalMap => TextureFormat.A8B8G8R8, 
			_ => TextureFormat.L8, 
		};
	}

	private static bool GenParallelBypass(int taskCount)
	{
		if (taskCount > 4)
		{
			return Environment.ProcessorCount <= 2;
		}
		return true;
	}

	public static TextureGen CreateTest()
	{
		return new TextureGen("Test TextureGen", 512, 512, 2, genMips: true, TextureSamplerPreset.AnisotropicWrap, TextureGenOutputType.RGBA8, NewTestCode);
	}
}
