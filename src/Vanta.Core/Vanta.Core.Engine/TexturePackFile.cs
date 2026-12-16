using System.Collections.Generic;
using System.Text;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class TexturePackFile : TexturePack
{
	public TexturePackFile()
		: base(null)
	{
	}

	public TexturePackFile(GameArchiveFileInfo info)
		: base(info)
	{
	}

	public TexturePackFile(GameArchiveFileInfo info, byte[] data)
		: base(info)
	{
		Load(data);
	}

	public TexturePackFile(TexturePack pack)
	{
		Textures = new Dictionary<string, Texture>();
		Dictionary<string, Texture> dictionary = pack?.Textures;
		if (dictionary == null)
		{
			return;
		}
		foreach (KeyValuePair<string, Texture> item in dictionary)
		{
			Textures[item.Key] = item.Value;
		}
	}

	public override void Load(byte[] data)
	{
		if (data.Length < 12)
		{
			return;
		}
		BufferReader bufferReader = new BufferReader
		{
			Data = data
		};
		uint num = bufferReader.ReadUInt32();
		uint num2 = bufferReader.ReadUInt32();
		if (num != 1347704899 || num2 != 0)
		{
			return;
		}
		int num3 = bufferReader.ReadInt32();
		Textures = new Dictionary<string, Texture>();
		for (int i = 0; i < num3; i++)
		{
			Texture texture = new Texture();
			texture.Name = bufferReader.ReadStringNullTerminated();
			texture.Sampler = new TextureSampler
			{
				Value = bufferReader.ReadUInt32()
			};
			texture.Format = (TextureFormat)bufferReader.ReadUInt32();
			texture.Width = bufferReader.ReadUInt16();
			texture.Height = bufferReader.ReadUInt16();
			texture.Depth = bufferReader.ReadUInt16();
			texture.Stride = bufferReader.ReadUInt16();
			texture.IsCube = bufferReader.ReadByte() != 0;
			texture.AutoGenMips = bufferReader.ReadByte() != 0;
			texture.ImmediateLoad = bufferReader.ReadByte() != 0;
			texture.MipLevels = bufferReader.ReadByte();
			int num4 = bufferReader.ReadInt32();
			if (num4 > 0)
			{
				texture.Data = bufferReader.ReadBytes(num4);
			}
			Textures[texture.Name] = texture;
		}
	}

	public override byte[] Save()
	{
		if (Textures == null)
		{
			Textures = new Dictionary<string, Texture>();
		}
		int num = 12;
		foreach (KeyValuePair<string, Texture> texture2 in Textures)
		{
			num += Encoding.UTF8.GetByteCount(texture2.Key) + 1;
			num += 24;
			num += (texture2.Value?.Data?.Length).GetValueOrDefault();
		}
		byte[] array = new byte[num];
		BufferWriter bufferWriter = new BufferWriter
		{
			Data = array
		};
		bufferWriter.WriteUInt32(1347704899u);
		bufferWriter.WriteUInt32(0u);
		bufferWriter.WriteInt32(Textures.Count);
		foreach (KeyValuePair<string, Texture> texture3 in Textures)
		{
			Texture texture = texture3.Value ?? new Texture();
			bufferWriter.WriteStringNullTerminated(texture3.Key);
			bufferWriter.WriteUInt32(texture.Sampler.Value);
			bufferWriter.WriteUInt32((uint)texture.Format);
			bufferWriter.WriteUInt16(texture.Width);
			bufferWriter.WriteUInt16(texture.Height);
			bufferWriter.WriteUInt16(texture.Depth);
			bufferWriter.WriteUInt16(texture.Stride);
			bufferWriter.WriteByte(texture.IsCube ? ((byte)1) : ((byte)0));
			bufferWriter.WriteByte(texture.AutoGenMips ? ((byte)1) : ((byte)0));
			bufferWriter.WriteByte(texture.ImmediateLoad ? ((byte)1) : ((byte)0));
			bufferWriter.WriteByte(texture.MipLevels);
			bufferWriter.WriteInt32(texture.Data?.Length ?? 0);
			bufferWriter.WriteBytes(texture.Data);
		}
		return array;
	}
}
