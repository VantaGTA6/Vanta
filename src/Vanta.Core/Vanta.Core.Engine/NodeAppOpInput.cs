using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public struct NodeAppOpInput
{
	public BaseFieldType Type;

	public NodeAppOpInputSource Source;

	public NodeAppValue Const;

	public int Index;

	public string GetCode(NodeApp a)
	{
		switch (Source)
		{
		case NodeAppOpInputSource.Register:
		{
			string text = ((Index < (a.Operations?.Length ?? 0)) ? a.Operations[Index].Name : null);
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
			return $"R{Index}";
		}
		case NodeAppOpInputSource.Constant:
			return Type switch
			{
				BaseFieldType.Vector2 => "(" + FloatUtil.GetVector2String(Const.Vec2) + ")", 
				BaseFieldType.Vector3 => "(" + FloatUtil.GetVector3String(Const.Vec3) + ")", 
				BaseFieldType.Vector4 => "(" + FloatUtil.GetVector4String(Const.Vec4) + ")", 
				BaseFieldType.Integer => Const.Int.ToString(), 
				BaseFieldType.Boolean => Const.Bool.ToString(), 
				_ => FloatUtil.ToString(Const.Float), 
			};
		case NodeAppOpInputSource.Input:
			if (Index < (a.InputDefs?.Length ?? 0))
			{
				return a.InputDefs[Index].Name;
			}
			return $"INPUT{Index}";
		default:
			return "0";
		}
	}

	public void ParseCode(string code, NodeApp.CodeParserContext context, BaseFieldType typeHint, out string name)
	{
		name = string.Empty;
		if (string.IsNullOrEmpty(code))
		{
			return;
		}
		int num = code.IndexOf(':');
		if (num >= 0)
		{
			name = code.Substring(0, num);
			code = code.Substring(num + 1);
		}
		if (code[0] == '(')
		{
			Source = NodeAppOpInputSource.Constant;
			int num2 = code.Length - 1;
			if (code[num2] == ')')
			{
				num2--;
			}
			if (num2 > 0)
			{
				string[] array = code.Substring(1, num2).Split(',');
				float[] array2 = new float[array.Length];
				for (int i = 0; i < array2.Length; i++)
				{
					array2[i] = FloatUtil.Parse(array[i]);
				}
				switch (array2.Length)
				{
				case 2:
					Type = BaseFieldType.Vector2;
					Const.Vec2 = new Vector2(array2[0], array2[1]);
					break;
				case 3:
					Type = BaseFieldType.Vector3;
					Const.Vec3 = new Vector3(array2[0], array2[1], array2[2]);
					break;
				case 4:
					Type = BaseFieldType.Vector4;
					Const.Vec4 = new Vector4(array2[0], array2[1], array2[2], array2[3]);
					break;
				default:
					Type = BaseFieldType.Float;
					Const.Float = array2[0];
					break;
				}
			}
			return;
		}
		if (typeHint == BaseFieldType.Integer && int.TryParse(code, out var result))
		{
			Source = NodeAppOpInputSource.Constant;
			Type = BaseFieldType.Integer;
			Const.Int = result;
			return;
		}
		if (FloatUtil.TryParse(code, out var f))
		{
			Source = NodeAppOpInputSource.Constant;
			Type = BaseFieldType.Float;
			Const.Float = f;
			return;
		}
		if (bool.TryParse(code, out var result2))
		{
			Source = NodeAppOpInputSource.Constant;
			Type = BaseFieldType.Boolean;
			Const.Bool = result2;
			return;
		}
		int inputIndex = context.GetInputIndex(code);
		if (inputIndex >= 0)
		{
			Source = NodeAppOpInputSource.Input;
			Index = inputIndex;
			Type = context.GetInputType(inputIndex);
			return;
		}
		int opIndex = context.GetOpIndex(code);
		if (opIndex >= 0)
		{
			Source = NodeAppOpInputSource.Register;
			Index = opIndex;
			Type = context.GetOpOutputType(opIndex);
		}
	}

	public static string GetDefaultString(BaseFieldType type)
	{
		return type switch
		{
			BaseFieldType.Float => "0", 
			BaseFieldType.Vector2 => "0, 0", 
			BaseFieldType.Vector3 => "0, 0, 0", 
			BaseFieldType.Vector4 => "0, 0, 0, 0", 
			BaseFieldType.Integer => "0", 
			BaseFieldType.Boolean => "False", 
			_ => "", 
		};
	}

	public string GetConstString()
	{
		if (Source != NodeAppOpInputSource.Constant)
		{
			return null;
		}
		return Type switch
		{
			BaseFieldType.Float => FloatUtil.ToString(Const.Float), 
			BaseFieldType.Vector2 => FloatUtil.GetVector2String(Const.Vec2), 
			BaseFieldType.Vector3 => FloatUtil.GetVector3String(Const.Vec3), 
			BaseFieldType.Vector4 => FloatUtil.GetVector4String(Const.Vec4), 
			BaseFieldType.Integer => Const.Int.ToString(), 
			BaseFieldType.Boolean => Const.Bool.ToString(), 
			_ => null, 
		};
	}

	public void SetConstString(string val)
	{
		if (Source == NodeAppOpInputSource.Constant)
		{
			switch (Type)
			{
			case BaseFieldType.Float:
				Const.Float = FloatUtil.Parse(val);
				break;
			case BaseFieldType.Vector2:
				Const.Vec2 = FloatUtil.ParseVector2String(val);
				break;
			case BaseFieldType.Vector3:
				Const.Vec3 = FloatUtil.ParseVector3String(val);
				break;
			case BaseFieldType.Vector4:
				Const.Vec4 = FloatUtil.ParseVector4String(val);
				break;
			case BaseFieldType.Integer:
				int.TryParse(val, out Const.Int);
				break;
			case BaseFieldType.Boolean:
				bool.TryParse(val, out Const.Bool);
				break;
			}
		}
	}

	public override string ToString()
	{
		return Source switch
		{
			NodeAppOpInputSource.Register => $"R{Index}", 
			NodeAppOpInputSource.Constant => GetConstString(), 
			NodeAppOpInputSource.Input => $"INPUT{Index}", 
			_ => base.ToString(), 
		};
	}
}
