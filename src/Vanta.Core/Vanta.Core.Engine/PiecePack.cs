using System.Collections.Generic;
using System.ComponentModel;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class PiecePack : FilePack
{
	public Piece Piece { get; set; }

	public bool NamedDrawableDictionary { get; set; }

	public Dictionary<JenkHash, Piece> Pieces { get; set; }

	public PiecePack()
		: base(null)
	{
	}

	public PiecePack(GameArchiveFileInfo info)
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
}
