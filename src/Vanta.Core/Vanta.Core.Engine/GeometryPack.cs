using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class GeometryPack : FilePack
{
	public Geometry[] Geometries;

	public Geometry Geometry;

	public Geometry[] AllGeometries
	{
		get
		{
			Geometry[] array = Geometries;
			if (array == null)
			{
				if (Geometry == null)
				{
					return null;
				}
				array = new Geometry[1] { Geometry };
			}
			return array;
		}
	}

	public override void Load(byte[] data)
	{
		XmlMetaNodeReader.Read(data, this);
	}

	public override byte[] Save()
	{
		return XmlMetaNodeWriter.GetBytes("Vanta_Geometry", this);
	}

	public override void Read(MetaNodeReader reader)
	{
		Geometries = reader.ReadNodeArray<Geometry>("Geometries");
		if (Geometries == null)
		{
			Geometry = new Geometry();
			Geometry.Read(reader);
		}
	}

	public override void Write(MetaNodeWriter writer)
	{
		writer.WriteNodeArray("Geometries", Geometries);
		if (Geometries == null)
		{
			Geometry?.Write(writer);
		}
	}
}
