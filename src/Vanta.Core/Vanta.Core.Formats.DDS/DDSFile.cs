using System;
using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Core.Formats.DDS;

public class DDSFile : TexturePack
{
	public Texture DDSTexture { get; set; }

	public DDSFile()
	{
	}

	public DDSFile(GameArchiveFileInfo info)
		: base(info)
	{
	}

	public DDSFile(GameArchiveFileInfo info, byte[] data)
		: base(info)
	{
		Load(data);
	}

	public DDSFile(string path, byte[] data)
	{
		FilePath = path;
		Load(data);
	}

	public override void Load(byte[] data)
	{
		try
		{
			Texture texture = DDSIO.GetTexture(data);
			texture.Name = FileInfo?.Name ?? FilePath ?? "DDS File";
			texture.Sampler = TextureSampler.AnisotropicWrap;
			texture.FilePack = this;
			Textures = new Dictionary<string, Texture> { 
			{
				texture.Name.ToLowerInvariant(),
				texture
			} };
			DDSTexture = texture;
		}
		catch (Exception loadException)
		{
			LoadException = loadException;
		}
	}

	public override byte[] Save()
	{
		if (DDSTexture == null)
		{
			DDSTexture = GetDefaultTexture();
			if (DDSTexture == null)
			{
				return null;
			}
		}
		try
		{
			return DDSIO.GetDDSFile(DDSTexture);
		}
		catch (Exception saveException)
		{
			SaveException = saveException;
		}
		return null;
	}
}
