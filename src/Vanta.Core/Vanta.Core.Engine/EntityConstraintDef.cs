using Vanta.Core.Physics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public struct EntityConstraintDef : MetaNode
{
	public string Name;

	public string Target1;

	public string Target2;

	public Constraint Constraint;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		Target1 = reader.ReadString("@Target1");
		Target2 = reader.ReadString("@Target2");
		Constraint = new Constraint();
		Constraint.Read(reader);
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteString("@Target1", Target1);
		writer.WriteString("@Target2", Target2);
		Constraint?.Write(writer);
	}
}
