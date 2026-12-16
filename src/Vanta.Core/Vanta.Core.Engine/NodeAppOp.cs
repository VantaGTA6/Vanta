using System;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Engine;

public struct NodeAppOp
{
	public string Name;

	public NodeAppOpType Type;

	public NodeAppOpInput[] Inputs;

	public BaseFieldType OutputType;

	public int OutputRegister;

	public string GetCode(NodeApp a)
	{
		string text = (string.IsNullOrEmpty(Name) ? $"R{OutputRegister}" : Name);
		NodeAppOpInput[] inputs = Inputs;
		switch (Type)
		{
		case NodeAppOpType.Add:
			return $"{text} = {input(0)} + {input(1)}";
		case NodeAppOpType.Subtract:
			return $"{text} = {input(0)} - {input(1)}";
		case NodeAppOpType.Multiply:
			return $"{text} = {input(0)} * {input(1)}";
		case NodeAppOpType.Divide:
			return $"{text} = {input(0)} / {input(1)}";
		case NodeAppOpType.MultiplyAdd:
			return $"{text} = {input(0)} * {input(1)} + {input(2)}";
		default:
		{
			NodeAppOpDef opDef = NodeAppOpDefs.GetOpDef(Type);
			if (opDef.Type == NodeAppOpType.None)
			{
				return text + " = 0";
			}
			string text2 = $"{text} = {Type}";
			NodeAppParamDef[] inputs2 = opDef.Inputs;
			int num = inputs2?.Length ?? 0;
			for (int i = 0; i < num; i++)
			{
				text2 = ((!opDef.UseParamNames) ? (text2 + " " + input(i)) : (text2 + " " + inputs2[i].Name + ":" + input(i)));
			}
			return text2;
		}
		}
		string input(int index)
		{
			if (index >= (inputs?.Length ?? 0))
			{
				return "0";
			}
			return inputs[index].GetCode(a);
		}
	}

	public void ParseCode(string code, NodeApp.CodeParserContext context)
	{
		context.BeginParseOp(code);
		string opToken = context.GetOpToken();
		if (Enum.TryParse<NodeAppOpType>(opToken, out var result))
		{
			Type = result;
			NodeAppOpDef opDef = NodeAppOpDefs.GetOpDef(Type);
			if (opDef.Type == NodeAppOpType.None)
			{
				context.Error(code, "Unknown operation \"" + opToken + "\"");
			}
			else
			{
				OutputType = opDef.Output.Type;
				bool useParamNames = opDef.UseParamNames;
				int num = opDef.Inputs?.Length ?? 0;
				if (num > 0)
				{
					Inputs = new NodeAppOpInput[num];
					for (int i = 0; i < num; i++)
					{
						Inputs[i] = context.GetOpInput(useParamNames);
					}
				}
			}
		}
		else
		{
			string opToken2 = context.GetOpToken();
			string opToken3 = context.GetOpToken();
			string opToken4 = context.GetOpToken();
			string opToken5 = context.GetOpToken();
			switch (opToken2)
			{
			case "+":
				Type = NodeAppOpType.Add;
				Inputs = new NodeAppOpInput[2]
				{
					context.GetOpInputFromToken(opToken),
					context.GetOpInputFromToken(opToken3)
				};
				break;
			case "-":
				Type = NodeAppOpType.Subtract;
				Inputs = new NodeAppOpInput[2]
				{
					context.GetOpInputFromToken(opToken),
					context.GetOpInputFromToken(opToken3)
				};
				break;
			case "*":
				if (opToken4 == "+")
				{
					Type = NodeAppOpType.MultiplyAdd;
					Inputs = new NodeAppOpInput[3]
					{
						context.GetOpInputFromToken(opToken),
						context.GetOpInputFromToken(opToken3),
						context.GetOpInputFromToken(opToken5)
					};
				}
				else
				{
					Type = NodeAppOpType.Multiply;
					Inputs = new NodeAppOpInput[2]
					{
						context.GetOpInputFromToken(opToken),
						context.GetOpInputFromToken(opToken3)
					};
				}
				break;
			case "/":
				Type = NodeAppOpType.Divide;
				Inputs = new NodeAppOpInput[2]
				{
					context.GetOpInputFromToken(opToken),
					context.GetOpInputFromToken(opToken3)
				};
				break;
			default:
				context.Error(code, "Unknown math operator \"" + opToken2 + "\"");
				break;
			}
		}
		if (OutputType == BaseFieldType.None)
		{
			OutputType = context.GetOpOutputType(Inputs);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public BaseFieldType GetInputType(int index)
	{
		if (Inputs == null || Inputs.Length <= index)
		{
			return BaseFieldType.None;
		}
		return Inputs[index].Type;
	}

	public override string ToString()
	{
		return Name ?? Type.ToString();
	}
}
