using System.ComponentModel;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class PieceLod : MetaNode
{
	public Model[] Models { get; set; }

	public float LodDist { get; set; }

	public virtual void Read(MetaNodeReader reader)
	{
		LodDist = reader.ReadSingle("LodDist");
		Models = reader.ReadNodeArray<Model>("Models");
	}

	public virtual void Write(MetaNodeWriter writer)
	{
		writer.WriteSingle("LodDist", LodDist);
		writer.WriteNodeArray("Models", Models);
	}

	public override string ToString()
	{
		return $"{Models?.Length ?? 0} models, LodDist: {LodDist}";
	}
}
