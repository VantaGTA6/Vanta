using System.ComponentModel;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class DataBagPack : FilePack
{
	public DataBag2 Bag { get; set; }

	public DataBagPack()
		: base(null)
	{
	}

	public DataBagPack(GameArchiveFileInfo info)
		: base(info)
	{
	}

	public static DataBagPack FromXml(GameArchiveFileInfo info, string xml, DataSchema schema = null)
	{
		DataBag2 dataBag = DataBag2.FromXml(xml, schema);
		if (dataBag == null)
		{
			return null;
		}
		return new DataBagPack(info)
		{
			Bag = dataBag
		};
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
