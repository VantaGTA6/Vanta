using System.Collections.Generic;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class AudioPack(GameArchiveFileInfo info) : FilePack(info)
{
	public Dictionary<string, Audio> Audios = new Dictionary<string, Audio>();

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
}
