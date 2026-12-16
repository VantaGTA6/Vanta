using System.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public struct EntityComponentDef : MetaNode
{
	public string Name;

	public string Parent;

	public string Template;

	public bool IsTemplate;

	public bool IsBone;

	public Vector3 Position;

	public Vector3 Rotation;

	public PieceDef Piece;

	public Light Light;

	public EntityClothDef Cloth;

	public EntityParticleDef Particle;

	public EntityConstraintDef[] Constraints;

	public EntityVehicleWheelDef VehicleWheel;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		Parent = reader.ReadString("@Parent");
		Template = reader.ReadString("@Template");
		IsTemplate = reader.ReadBool("@IsTemplate");
		IsBone = reader.ReadBool("@IsBone");
		Position = reader.ReadVector3("Position", default(Vector3));
		Rotation = reader.ReadVector3("Rotation", default(Vector3));
		Piece = reader.ReadNode<PieceDef>("Piece");
		Light = reader.ReadNode<Light>("Light");
		Cloth = reader.ReadNode<EntityClothDef>("Cloth");
		Particle = reader.ReadNode<EntityParticleDef>("Particle");
		Constraints = reader.ReadNodeArray<EntityConstraintDef>("Constraints");
		VehicleWheel = reader.ReadNode<EntityVehicleWheelDef>("VehicleWheel");
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteString("@Parent", Parent);
		writer.WriteString("@Template", Template);
		writer.WriteBool("@IsTemplate", IsTemplate);
		writer.WriteBool("@IsBone", IsBone);
		writer.WriteVector3("Position", in Position);
		writer.WriteVector3("Rotation", in Rotation);
		writer.WriteNode("Piece", Piece);
		writer.WriteNode("Light", Light);
		writer.WriteNode("Cloth", Cloth);
		writer.WriteNode("Particle", Particle);
		writer.WriteNodeArray("Constraints", Constraints);
		writer.WriteNode("VehicleWheel", VehicleWheel);
	}

	public override string ToString()
	{
		return Name ?? base.ToString();
	}
}
