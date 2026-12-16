using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class EntityAnimTrackDef : MetaNode
{
	public bool Local;

	public Vector3 Offset;

	public Vector3 Velocity;

	public MathEvalNode EvalX;

	public MathEvalNode EvalY;

	public MathEvalNode EvalZ;

	public void Read(MetaNodeReader reader)
	{
		Local = reader.ReadBool("@Local");
		Offset = reader.ReadVector3("Offset", default(Vector3));
		Velocity = reader.ReadVector3("Velocity", default(Vector3));
		EvalX = reader.ReadNode<MathEvalNode>("EvalX");
		EvalY = reader.ReadNode<MathEvalNode>("EvalY");
		EvalZ = reader.ReadNode<MathEvalNode>("EvalZ");
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteBool("@Local", Local);
		writer.WriteVector3("Offset", in Offset);
		writer.WriteVector3("Velocity", in Velocity);
		writer.WriteNode("EvalX", EvalX);
		writer.WriteNode("EvalY", EvalY);
		writer.WriteNode("EvalZ", EvalZ);
	}
}
