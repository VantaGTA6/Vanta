using System;
using System.Collections.Generic;

namespace Vanta.Core.Numerics;

public static class MathEval
{
	public struct Op
	{
		public OpType Type;

		public float ConstVal;

		public string InputName;

		public override string ToString()
		{
			if (Type == OpType.Constant)
			{
				return FloatUtil.ToString(ConstVal);
			}
			if (Type == OpType.Input)
			{
				return InputName;
			}
			return Type.ToString();
		}
	}

	public enum OpType
	{
		Constant,
		Input,
		Add,
		Subtract,
		Multiply,
		Divide,
		Modulo,
		Abs,
		Lerp,
		Clamp,
		Saturate,
		SmoothStep,
		SmoothStepInv,
		Pow,
		Exp,
		Log,
		Sin,
		Cos,
		Tan,
		ASin,
		ACos,
		ATan,
		ATan2,
		Sqrt,
		Cbrt,
		Min,
		Max,
		Round,
		Floor,
		Ceiling,
		Equal,
		Greater,
		GreaterEqual,
		Less,
		LessEqual,
		Sign,
		If
	}

	private static Dictionary<string, OpType> OpTypeLookup;

	public static float EvalFloat(string expr, Dictionary<string, float> inputs)
	{
		List<Op> ops = Parse(expr, out var error);
		if (error != null)
		{
			return 0f;
		}
		return EvalFloat(ops, inputs);
	}

	public static float EvalFloat(IEnumerable<Op> ops, Dictionary<string, float> inputs)
	{
		if (ops == null)
		{
			return 0f;
		}
		Stack<float> stack = new Stack<float>();
		return EvalFloat(ops, inputs, stack);
	}

	public static float EvalFloat(IEnumerable<Op> ops, Dictionary<string, float> inputs, Stack<float> stack)
	{
		float result3;
		foreach (Op op in ops)
		{
			float result2;
			float result;
			switch (op.Type)
			{
			case OpType.Constant:
				stack.Push(op.ConstVal);
				break;
			case OpType.Input:
				if (inputs != null)
				{
					inputs.TryGetValue(op.InputName, out var value);
					stack.Push(value);
				}
				else
				{
					stack.Push(0f);
				}
				break;
			case OpType.Add:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push(result3 + result2);
				break;
			case OpType.Subtract:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push(result3 - result2);
				break;
			case OpType.Multiply:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push(result3 * result2);
				break;
			case OpType.Divide:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push(result3 / result2);
				break;
			case OpType.Modulo:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push(result3 % result2);
				break;
			case OpType.Abs:
				stack.TryPop(out result3);
				stack.Push(MathF.Abs(result3));
				break;
			case OpType.Lerp:
				stack.TryPop(out result);
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push(FloatUtil.Lerp(result3, result2, result));
				break;
			case OpType.Clamp:
				stack.TryPop(out result);
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push(FloatUtil.Clamp(result3, result2, result));
				break;
			case OpType.Saturate:
				stack.TryPop(out result3);
				stack.Push(FloatUtil.Saturate(result3));
				break;
			case OpType.SmoothStep:
				stack.TryPop(out result3);
				stack.Push(FloatUtil.SmoothStep(result3));
				break;
			case OpType.SmoothStepInv:
				stack.TryPop(out result3);
				stack.Push(FloatUtil.SmoothStepInv(result3));
				break;
			case OpType.Pow:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push(MathF.Pow(result3, result2));
				break;
			case OpType.Exp:
				stack.TryPop(out result3);
				stack.Push(MathF.Exp(result3));
				break;
			case OpType.Log:
				stack.TryPop(out result3);
				stack.Push(MathF.Log(result3));
				break;
			case OpType.Sin:
				stack.TryPop(out result3);
				stack.Push(MathF.Sin(result3));
				break;
			case OpType.Cos:
				stack.TryPop(out result3);
				stack.Push(MathF.Cos(result3));
				break;
			case OpType.Tan:
				stack.TryPop(out result3);
				stack.Push(MathF.Tan(result3));
				break;
			case OpType.ASin:
				stack.TryPop(out result3);
				stack.Push(MathF.Asin(result3));
				break;
			case OpType.ACos:
				stack.TryPop(out result3);
				stack.Push(MathF.Acos(result3));
				break;
			case OpType.ATan:
				stack.TryPop(out result3);
				stack.Push(MathF.Atan(result3));
				break;
			case OpType.ATan2:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push(MathF.Atan2(result3, result2));
				break;
			case OpType.Sqrt:
				stack.TryPop(out result3);
				stack.Push(MathF.Sqrt(result3));
				break;
			case OpType.Cbrt:
				stack.TryPop(out result3);
				stack.Push(MathF.Cbrt(result3));
				break;
			case OpType.Min:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push(MathF.Min(result3, result2));
				break;
			case OpType.Max:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push(MathF.Max(result3, result2));
				break;
			case OpType.Round:
				stack.TryPop(out result3);
				stack.Push(MathF.Round(result3));
				break;
			case OpType.Floor:
				stack.TryPop(out result3);
				stack.Push(MathF.Floor(result3));
				break;
			case OpType.Ceiling:
				stack.TryPop(out result3);
				stack.Push(MathF.Ceiling(result3));
				break;
			case OpType.Equal:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push((result3 == result2) ? 1 : 0);
				break;
			case OpType.Greater:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push((result3 > result2) ? 1 : 0);
				break;
			case OpType.GreaterEqual:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push((result3 >= result2) ? 1 : 0);
				break;
			case OpType.Less:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push((result3 < result2) ? 1 : 0);
				break;
			case OpType.LessEqual:
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push((result3 <= result2) ? 1 : 0);
				break;
			case OpType.Sign:
				stack.TryPop(out result3);
				stack.Push((result3 < 0f) ? (-1) : ((result3 > 0f) ? 1 : 0));
				break;
			case OpType.If:
				stack.TryPop(out result);
				stack.TryPop(out result2);
				stack.TryPop(out result3);
				stack.Push((result != 0f) ? result2 : result);
				break;
			}
		}
		stack.TryPop(out result3);
		return result3;
	}

	private static int GetOpParamCount(OpType type)
	{
		return type switch
		{
			OpType.Constant => 0, 
			OpType.Input => 0, 
			OpType.Add => 2, 
			OpType.Subtract => 2, 
			OpType.Multiply => 2, 
			OpType.Divide => 2, 
			OpType.Modulo => 2, 
			OpType.Abs => 1, 
			OpType.Lerp => 3, 
			OpType.Clamp => 3, 
			OpType.Saturate => 1, 
			OpType.SmoothStep => 1, 
			OpType.SmoothStepInv => 1, 
			OpType.Pow => 2, 
			OpType.Exp => 1, 
			OpType.Log => 1, 
			OpType.Sin => 1, 
			OpType.Cos => 1, 
			OpType.Tan => 1, 
			OpType.ASin => 1, 
			OpType.ACos => 1, 
			OpType.ATan => 1, 
			OpType.ATan2 => 2, 
			OpType.Sqrt => 1, 
			OpType.Cbrt => 1, 
			OpType.Min => 2, 
			OpType.Max => 2, 
			OpType.Round => 1, 
			OpType.Floor => 1, 
			OpType.Ceiling => 1, 
			OpType.Equal => 2, 
			OpType.Greater => 2, 
			OpType.GreaterEqual => 2, 
			OpType.Less => 2, 
			OpType.LessEqual => 2, 
			OpType.Sign => 1, 
			OpType.If => 3, 
			_ => 0, 
		};
	}

	static MathEval()
	{
		OpTypeLookup = new Dictionary<string, OpType>();
		OpType[] values = Enum.GetValues<OpType>();
		for (int i = 0; i < values.Length; i++)
		{
			OpType value = values[i];
			string key = value.ToString().ToLowerInvariant();
			OpTypeLookup[key] = value;
		}
	}

	public static List<Op> Parse(string expr, out string error)
	{
		error = null;
		expr = expr?.Trim();
		if (!string.IsNullOrEmpty(expr) && expr[0] == '=')
		{
			expr = expr.Substring(1).Trim();
		}
		if (string.IsNullOrEmpty(expr))
		{
			error = "No expression provided";
			return null;
		}
		List<Op> result = new List<Op>();
		Parse(expr, result, out error);
		return result;
	}

	private static void Parse(string expr, List<Op> result, out string error)
	{
		error = null;
		char c = '\0';
		int num = -1;
		int num2 = 0;
		for (int i = 0; i < expr.Length; i++)
		{
			char c2 = expr[i];
			switch (c2)
			{
			case '(':
				num2++;
				break;
			case ')':
				num2--;
				break;
			case '+':
			case '-':
			{
				if (num2 != 0)
				{
					break;
				}
				int num3 = ((num >= 0) ? (num + 1) : 0);
				bool flag = false;
				for (int j = num3; j < i; j++)
				{
					if (!char.IsWhiteSpace(expr[j]))
					{
						flag = true;
						break;
					}
				}
				if (flag)
				{
					c = c2;
					num = i;
				}
				break;
			}
			case '%':
			case '*':
			case '/':
				if (num2 == 0 && num < 0)
				{
					c = c2;
					num = i;
				}
				break;
			}
		}
		if (num >= 0)
		{
			OpType opType = c switch
			{
				'+' => OpType.Add, 
				'-' => OpType.Subtract, 
				'*' => OpType.Multiply, 
				'/' => OpType.Divide, 
				'%' => OpType.Modulo, 
				_ => OpType.Constant, 
			};
			if (opType == OpType.Constant)
			{
				error = $"Invalid operation '{c}'";
				return;
			}
			string expr2 = expr.Substring(0, num).Trim();
			string expr3 = expr.Substring(num + 1).Trim();
			Parse(expr2, result, out error);
			if (error == null)
			{
				Parse(expr3, result, out error);
				if (error == null)
				{
					result.Add(new Op
					{
						Type = opType
					});
				}
			}
			return;
		}
		expr = expr.Trim();
		int num4 = expr.IndexOf('(');
		float f;
		if (num4 > 0)
		{
			string text = expr.Substring(0, num4).Trim().ToLowerInvariant();
			int num5 = 0;
			int num6 = num4 + 1;
			int num7 = 0;
			bool flag2 = false;
			for (int k = num4 + 1; k < expr.Length; k++)
			{
				char c3 = expr[k];
				bool flag3 = false;
				switch (c3)
				{
				case '(':
					num5++;
					break;
				case ')':
					num5--;
					if (num5 < 0)
					{
						flag3 = true;
						flag2 = true;
					}
					break;
				case ',':
					if (num5 == 0)
					{
						flag3 = true;
					}
					break;
				}
				if (flag3)
				{
					string expr4 = expr.Substring(num6, k - num6).Trim();
					num6 = k + 1;
					num7++;
					Parse(expr4, result, out error);
					if (error != null)
					{
						return;
					}
				}
				if (flag2)
				{
					break;
				}
			}
			OpTypeLookup.TryGetValue(text, out var value);
			if (value == OpType.Constant || value == OpType.Input)
			{
				error = "Invalid function '" + text + "'";
				return;
			}
			int opParamCount = GetOpParamCount(value);
			if (num7 != opParamCount)
			{
				error = $"Incorrect number of parameters for function '{text}': {opParamCount} required, found {num7}";
			}
			else
			{
				result.Add(new Op
				{
					Type = value
				});
			}
		}
		else if (expr.Length >= 2 && expr[0] == '(' && expr[expr.Length - 1] == ')')
		{
			Parse(expr.Substring(1, expr.Length - 2).Trim(), result, out error);
		}
		else if (FloatUtil.TryParse(expr.Replace(" ", "").Replace("\t", ""), out f))
		{
			result.Add(new Op
			{
				Type = OpType.Constant,
				ConstVal = f
			});
		}
		else if (!string.IsNullOrEmpty(expr))
		{
			result.Add(new Op
			{
				Type = OpType.Input,
				InputName = expr
			});
		}
		else
		{
			error = "Empty expression found!";
		}
	}
}
