using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class EntityAnimDef : MetaNode
{
	public float Duration;

	public bool Loop;

	public EntityAnimTrackDef Position;

	public EntityAnimTrackDef Rotation;

	public void Read(MetaNodeReader reader)
	{
		Duration = reader.ReadSingle("@Duration");
		Loop = reader.ReadBool("@Loop");
		Position = reader.ReadNode<EntityAnimTrackDef>("Position");
		Rotation = reader.ReadNode<EntityAnimTrackDef>("Rotation");
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteSingle("@Duration", Duration);
		writer.WriteBool("@Loop", Loop);
		writer.WriteNode("Position", Position);
		writer.WriteNode("Rotation", Rotation);
	}
}
