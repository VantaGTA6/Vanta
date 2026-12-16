using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class NodeApp : MetaNode
{
	public class CodeParserContext
	{
		public NodeApp App;

		public List<NodeAppInputDef> Inputs = new List<NodeAppInputDef>();

		public List<NodeAppOutputDef> Outputs = new List<NodeAppOutputDef>();

		public List<NodeAppOp> Ops = new List<NodeAppOp>();

		public Dictionary<string, int> Vars = new Dictionary<string, int>();

		public List<string> Errors = new List<string>();

		public string CurOpCode;

		public int CurOpLen;

		public int CurOpI;

		public void Error(string code, string msg)
		{
			Errors.Add(code + "\n" + msg);
		}

		public int GetOpIndex(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return -1;
			}
			if (Vars.TryGetValue(name, out var value))
			{
				return value;
			}
			if (name.StartsWith('R') && int.TryParse(name.Substring(1), out value))
			{
				return value;
			}
			return -1;
		}

		public int GetInputIndex(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return -1;
			}
			for (int i = 0; i < Inputs.Count; i++)
			{
				if (Inputs[i].Name == name)
				{
					return i;
				}
			}
			return -1;
		}

		public BaseFieldType GetInputType(int index)
		{
			if (index < 0 || index >= Inputs.Count)
			{
				return BaseFieldType.None;
			}
			return Inputs[index].Type;
		}

		public BaseFieldType GetOpOutputType(int index)
		{
			if (index < 0 || index >= Ops.Count)
			{
				return BaseFieldType.None;
			}
			return Ops[index].OutputType;
		}

		public void BeginParseOp(string code)
		{
			CurOpCode = code;
			CurOpLen = code?.Length ?? 0;
			CurOpI = 0;
		}

		public string GetOpToken(bool trimName = false)
		{
			while (CurOpI < CurOpLen && char.IsWhiteSpace(CurOpCode[CurOpI]))
			{
				CurOpI++;
			}
			if (CurOpI >= CurOpLen)
			{
				return string.Empty;
			}
			if (trimName)
			{
				int num = CurOpCode.IndexOf(':', CurOpI);
				if (num > 0)
				{
					CurOpI = num + 1;
					if (CurOpI >= CurOpLen)
					{
						return string.Empty;
					}
				}
			}
			int curOpI = CurOpI;
			if (CurOpCode[curOpI] == '(')
			{
				int num2 = CurOpCode.IndexOf(')', curOpI);
				if (num2 < curOpI)
				{
					CurOpI = CurOpLen;
					return CurOpCode.Substring(curOpI);
				}
				CurOpI = num2 + 1;
				return CurOpCode.Substring(curOpI, CurOpI - curOpI);
			}
			while (CurOpI < CurOpLen && !char.IsWhiteSpace(CurOpCode[CurOpI]))
			{
				CurOpI++;
			}
			return CurOpCode.Substring(curOpI, CurOpI - curOpI);
		}

		public NodeAppOpInput GetOpInputFromToken(string token, BaseFieldType typeHint = BaseFieldType.None)
		{
			NodeAppOpInput result = default;
			result.ParseCode(token, this, typeHint, out var _);
			return result;
		}

		public NodeAppOpInput GetOpInput(bool trimName = false, BaseFieldType typeHint = BaseFieldType.None)
		{
			string opToken = GetOpToken(trimName);
			return GetOpInputFromToken(opToken, typeHint);
		}

		public BaseFieldType GetOpOutputType(NodeAppOpInput[] inputs)
		{
			if (inputs != null && inputs.Length != 0)
			{
				return inputs[0].Type;
			}
			return BaseFieldType.None;
		}
	}

	public string Name;

	public NodeAppOp[] Operations;

	public NodeAppInputDef[] InputDefs;

	public NodeAppOutputDef[] OutputDefs;

	public string SourceCode;

	public string GraphCode;

	public string[] Errors;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe void Execute(NodeAppValue[] inputs, NodeAppValue[] outputs)
	{
		fixed (NodeAppValue* inputs2 = &inputs[0])
		{
			fixed (NodeAppValue* outputs2 = &outputs[0])
			{
				new NodeAppExecutionContext(this, inputs2, outputs2).Execute();
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe void Execute(NodeAppValue* inputs, NodeAppValue* outputs)
	{
		new NodeAppExecutionContext(this, inputs, outputs).Execute();
	}

	public string GetCode()
	{
		StringBuilder stringBuilder = new StringBuilder();
		NodeAppInputDef[] inputDefs = InputDefs;
		if (inputDefs != null && inputDefs.Length != 0)
		{
			NodeAppInputDef[] array = inputDefs;
			for (int i = 0; i < array.Length; i++)
			{
				NodeAppInputDef nodeAppInputDef = array[i];
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder3 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(7, 2, stringBuilder2);
				handler.AppendLiteral("Input ");
				handler.AppendFormatted(nodeAppInputDef.Type);
				handler.AppendLiteral(" ");
				handler.AppendFormatted(nodeAppInputDef.Name);
				stringBuilder3.AppendLine(ref handler);
			}
		}
		NodeAppOp[] operations = Operations;
		int num = operations?.Length ?? 0;
		for (int j = 0; j < num; j++)
		{
			stringBuilder.AppendLine(operations[j].GetCode(this));
		}
		NodeAppOutputDef[] outputDefs = OutputDefs;
		if (outputDefs != null && outputDefs.Length != 0)
		{
			NodeAppOutputDef[] array2 = outputDefs;
			for (int i = 0; i < array2.Length; i++)
			{
				NodeAppOutputDef nodeAppOutputDef = array2[i];
				int register = nodeAppOutputDef.Register;
				string value = ((register >= 0 && register < num) ? operations[register].Name : null);
				if (string.IsNullOrEmpty(value))
				{
					value = $"R{register}";
				}
				stringBuilder.AppendLine($"Output {nodeAppOutputDef.Type} {value} {nodeAppOutputDef.Name}".Trim());
			}
		}
		else
		{
			int num2 = Math.Max(0, num - 1);
			BaseFieldType value2 = ((num > 0) ? operations[num2].OutputType : BaseFieldType.Vector4);
			string value3 = ((num > 0) ? operations[num2].Name : null);
			if (string.IsNullOrEmpty(value3))
			{
				value3 = $"R{num2}";
			}
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(8, 2, stringBuilder2);
			handler.AppendLiteral("Output ");
			handler.AppendFormatted(value2);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(value3);
			stringBuilder4.AppendLine(ref handler);
		}
		return stringBuilder.ToString();
	}

	public void ParseCode(string code)
	{
		SourceCode = code;
		if (string.IsNullOrEmpty(code))
		{
			InputDefs = null;
			OutputDefs = null;
			Operations = null;
			return;
		}
		StringSplitOptions options = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;
		string[] array = code.Split('\n', options);
		CodeParserContext codeParserContext = new CodeParserContext
		{
			App = this
		};
		string[] array2 = array;
		foreach (string text in array2)
		{
			if (string.IsNullOrEmpty(text) || text.StartsWith("//"))
			{
				continue;
			}
			if (text.StartsWith("Input"))
			{
				string[] array3 = text.Split(' ', options);
				Enum.TryParse<BaseFieldType>((array3.Length > 1) ? array3[1] : null, out var result);
				string name = ((array3.Length > 2) ? array3[2] : null);
				codeParserContext.Inputs.Add(new NodeAppInputDef
				{
					Name = name,
					Type = result
				});
				continue;
			}
			if (text.StartsWith("Output"))
			{
				string[] array4 = text.Split(' ', options);
				Enum.TryParse<BaseFieldType>((array4.Length > 1) ? array4[1] : null, out var result2);
				string name2 = ((array4.Length > 2) ? array4[2] : null);
				string name3 = ((array4.Length > 3) ? array4[3] : null);
				int opIndex = codeParserContext.GetOpIndex(name2);
				if (result2 == BaseFieldType.None)
				{
					result2 = codeParserContext.GetOpOutputType(opIndex);
				}
				codeParserContext.Outputs.Add(new NodeAppOutputDef
				{
					Name = name3,
					Type = result2,
					Register = opIndex
				});
				continue;
			}
			string[] array5 = text.Split('=', options);
			string text2 = ((array5.Length != 0) ? array5[0] : null);
			string text3 = ((array5.Length > 1) ? array5[1] : null);
			if (string.IsNullOrEmpty(text2))
			{
				codeParserContext.Error(text, "Name is required");
				continue;
			}
			if (string.IsNullOrEmpty(text3))
			{
				codeParserContext.Error(text, "Expression is required");
				continue;
			}
			if (codeParserContext.Vars.ContainsKey(text2))
			{
				codeParserContext.Error(text, "Name already defined");
				continue;
			}
			int count = codeParserContext.Ops.Count;
			NodeAppOp item = new NodeAppOp
			{
				Name = ((text2 != $"R{count}") ? text2 : null),
				OutputRegister = count
			};
			item.ParseCode(text3, codeParserContext);
			codeParserContext.Ops.Add(item);
			codeParserContext.Vars[text2] = count;
		}
		InputDefs = ((codeParserContext.Inputs.Count > 0) ? codeParserContext.Inputs.ToArray() : null);
		OutputDefs = ((codeParserContext.Outputs.Count > 0) ? codeParserContext.Outputs.ToArray() : null);
		Operations = ((codeParserContext.Ops.Count > 0) ? codeParserContext.Ops.ToArray() : null);
		Errors = ((codeParserContext.Errors.Count > 0) ? codeParserContext.Errors.ToArray() : null);
	}

	public string GetInputName(int i)
	{
		if (InputDefs == null)
		{
			return null;
		}
		if (InputDefs.Length <= i)
		{
			return null;
		}
		return InputDefs[i].Name;
	}

	public bool Validate()
	{
		NodeAppOp[] operations = Operations;
		if (operations == null)
		{
			return false;
		}
		if (operations.Length == 0)
		{
			return false;
		}
		string[] errors = Errors;
		if (errors != null && errors.Length != 0)
		{
			return false;
		}
		return true;
	}

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("Name");
		GraphCode = reader.ReadString("GraphCode")?.Trim();
		SourceCode = reader.ReadString("SourceCode")?.Trim();
		ParseCode(SourceCode);
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("Name", Name);
		writer.WriteString("SourceCode", (SourceCode ?? GetCode()) + "\r\n");
		if (!string.IsNullOrEmpty(GraphCode))
		{
			writer.WriteString("GraphCode", GraphCode + "\r\n");
		}
	}
}
