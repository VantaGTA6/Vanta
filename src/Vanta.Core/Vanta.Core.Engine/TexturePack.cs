using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class TexturePack : FilePack
{
	public Dictionary<string, Texture> Textures { get; set; }

	// Optional read-only source layers, loaded independently of the rendering texture.
	public int ViewerSliceCount { get; set; }
	public System.Func<int, Texture> LoadViewerSlice { get; set; }

	public TexturePack()
		: base(null)
	{
	}

	public TexturePack(GameArchiveFileInfo info)
		: base(info)
	{
	}

	public override void Load(byte[] data)
	{
	}

	public override byte[] Save()
	{
		return null;
	}

	public override void Read(MetaNodeReader reader)
	{
	}

	public override void Write(MetaNodeWriter writer)
	{
	}

	public virtual void BuildFromTextureList(List<Texture> textures)
	{
		BuildDict(textures);
	}

	public void BuildDict(IEnumerable<Texture> textures)
	{
		Dictionary<string, Texture> dictionary = new Dictionary<string, Texture>();
		if (textures != null)
		{
			foreach (Texture texture in textures)
			{
				if (texture != null)
				{
					texture.Pack = this;
					if (texture.Name != null)
					{
						dictionary[texture.Name] = texture;
					}
				}
			}
		}
		Textures = dictionary;
	}

	public Texture GetDefaultTexture()
	{
		return Textures?.FirstOrDefault().Value;
	}
}
