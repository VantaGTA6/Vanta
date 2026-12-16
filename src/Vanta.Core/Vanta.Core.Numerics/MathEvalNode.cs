using System.Collections.Generic;
using Vanta.Core.Utilities;

namespace Vanta.Core.Numerics;

public class MathEvalNode : MetaNode
{
	public string Expression;

	public string Error;

	public MathEval.Op[] Ops;

	public Stack<float> Stack = new Stack<float>();

	public void Read(MetaNodeReader reader)
	{
		Expression = reader.ReadString("@Expression");
		Ops = MathEval.Parse(Expression, out Error)?.ToArray();
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Expression", Expression);
	}

	public float EvalFloat(Dictionary<string, float> inputs)
	{
		Stack.Clear();
		return MathEval.EvalFloat(Ops, inputs, Stack);
	}
}
