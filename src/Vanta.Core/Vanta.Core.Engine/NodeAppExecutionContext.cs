using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public unsafe struct NodeAppExecutionContext(NodeApp app, NodeAppValue* inputs, NodeAppValue* outputs)
{
	public NodeAppOp[] Ops = app.Operations;

	public NodeAppOutputDef[] OutputDefs = app.OutputDefs;

	public unsafe NodeAppValue* Inputs = inputs;

	public unsafe NodeAppValue* Outputs = outputs;

	public unsafe Vector4* Registers = default;

	private NodeAppOpInput[] OpInputs = null;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe void Execute()
	{
		if (Ops == null)
		{
			return;
		}
		int num = Ops.Length;
		Vector4* registers = stackalloc Vector4[num];
		Registers = registers;
		int num2 = Ops.Length;
		for (int i = 0; i < num2; i++)
		{
			ref NodeAppOp reference = ref Ops[i];
			int outputRegister = reference.OutputRegister;
			OpInputs = reference.Inputs;
			switch (reference.Type)
			{
			case NodeAppOpType.Vec2:
				SetRegister(outputRegister, new Vector2(GetFloat(0), GetFloat(1)));
				break;
			case NodeAppOpType.Vec3:
				SetRegister(outputRegister, new Vector3(GetFloat(0), GetFloat(1), GetFloat(2)));
				break;
			case NodeAppOpType.Vec4:
				SetRegister(outputRegister, new Vector4(GetFloat(0), GetFloat(1), GetFloat(2), GetFloat(3)));
				break;
			case NodeAppOpType.X:
				SetRegister(outputRegister, GetVectorX(0));
				break;
			case NodeAppOpType.Y:
				SetRegister(outputRegister, GetVectorY(0));
				break;
			case NodeAppOpType.Z:
				SetRegister(outputRegister, GetVectorZ(0));
				break;
			case NodeAppOpType.W:
				SetRegister(outputRegister, GetVectorW(0));
				break;
			case NodeAppOpType.XY:
				SetRegister(outputRegister, GetVector2(0));
				break;
			case NodeAppOpType.XYZ:
				SetRegister(outputRegister, GetVector3(0));
				break;
			case NodeAppOpType.Add:
				switch (reference.OutputType)
				{
				case BaseFieldType.Float:
					SetRegister(outputRegister, GetFloat(0) + GetFloat(1));
					break;
				case BaseFieldType.Vector2:
					SetRegister(outputRegister, Vector2.Add(GetVector2(0), GetVector2(1)));
					break;
				case BaseFieldType.Vector3:
					SetRegister(outputRegister, Vector3.Add(GetVector3(0), GetVector3(1)));
					break;
				case BaseFieldType.Vector4:
					SetRegister(outputRegister, Vector4.Add(GetVector4(0), GetVector4(1)));
					break;
				case BaseFieldType.Integer:
					SetRegister(outputRegister, GetInteger(0) + GetInteger(1));
					break;
				default:
					SetRegister(outputRegister, Vector4.Zero);
					break;
				}
				break;
			case NodeAppOpType.Subtract:
				switch (reference.OutputType)
				{
				case BaseFieldType.Float:
					SetRegister(outputRegister, GetFloat(0) - GetFloat(1));
					break;
				case BaseFieldType.Vector2:
					SetRegister(outputRegister, Vector2.Subtract(GetVector2(0), GetVector2(1)));
					break;
				case BaseFieldType.Vector3:
					SetRegister(outputRegister, Vector3.Subtract(GetVector3(0), GetVector3(1)));
					break;
				case BaseFieldType.Vector4:
					SetRegister(outputRegister, Vector4.Subtract(GetVector4(0), GetVector4(1)));
					break;
				case BaseFieldType.Integer:
					SetRegister(outputRegister, GetInteger(0) - GetInteger(1));
					break;
				default:
					SetRegister(outputRegister, Vector4.Zero);
					break;
				}
				break;
			case NodeAppOpType.Multiply:
				switch (reference.OutputType)
				{
				case BaseFieldType.Float:
					SetRegister(outputRegister, GetFloat(0) * GetFloat(1));
					break;
				case BaseFieldType.Vector2:
					SetRegister(outputRegister, Vector2.Multiply(GetVector2(0), GetVector2(1)));
					break;
				case BaseFieldType.Vector3:
					SetRegister(outputRegister, Vector3.Multiply(GetVector3(0), GetVector3(1)));
					break;
				case BaseFieldType.Vector4:
					SetRegister(outputRegister, Vector4.Multiply(GetVector4(0), GetVector4(1)));
					break;
				case BaseFieldType.Integer:
					SetRegister(outputRegister, GetInteger(0) * GetInteger(1));
					break;
				default:
					SetRegister(outputRegister, Vector4.Zero);
					break;
				}
				break;
			case NodeAppOpType.Divide:
				switch (reference.OutputType)
				{
				case BaseFieldType.Float:
					SetRegister(outputRegister, GetFloat(0) / GetFloat(1));
					break;
				case BaseFieldType.Vector2:
					SetRegister(outputRegister, Vector2.Divide(GetVector2(0), GetVector2(1)));
					break;
				case BaseFieldType.Vector3:
					SetRegister(outputRegister, Vector3.Divide(GetVector3(0), GetVector3(1)));
					break;
				case BaseFieldType.Vector4:
					SetRegister(outputRegister, Vector4.Divide(GetVector4(0), GetVector4(1)));
					break;
				case BaseFieldType.Integer:
					SetRegister(outputRegister, GetInteger(0) / GetInteger(1));
					break;
				default:
					SetRegister(outputRegister, Vector4.Zero);
					break;
				}
				break;
			case NodeAppOpType.MultiplyAdd:
				switch (reference.OutputType)
				{
				case BaseFieldType.Float:
					SetRegister(outputRegister, GetFloat(0) * GetFloat(1) + GetFloat(2));
					break;
				case BaseFieldType.Vector2:
					SetRegister(outputRegister, Vector2.Add(Vector2.Multiply(GetVector2(0), GetVector2(1)), GetVector2(2)));
					break;
				case BaseFieldType.Vector3:
					SetRegister(outputRegister, Vector3.Add(Vector3.Multiply(GetVector3(0), GetVector3(1)), GetVector3(2)));
					break;
				case BaseFieldType.Vector4:
					SetRegister(outputRegister, Vector4.Add(Vector4.Multiply(GetVector4(0), GetVector4(1)), GetVector4(2)));
					break;
				case BaseFieldType.Integer:
					SetRegister(outputRegister, GetInteger(0) * GetInteger(1) + GetInteger(2));
					break;
				default:
					SetRegister(outputRegister, Vector4.Zero);
					break;
				}
				break;
			case NodeAppOpType.Abs:
				switch (reference.OutputType)
				{
				case BaseFieldType.Float:
					SetRegister(outputRegister, MathF.Abs(GetFloat(0)));
					break;
				case BaseFieldType.Vector2:
					SetRegister(outputRegister, Vector2.Abs(GetVector2(0)));
					break;
				case BaseFieldType.Vector3:
					SetRegister(outputRegister, Vector3.Abs(GetVector3(0)));
					break;
				case BaseFieldType.Vector4:
					SetRegister(outputRegister, Vector4.Abs(GetVector4(0)));
					break;
				case BaseFieldType.Integer:
					SetRegister(outputRegister, Math.Abs(GetInteger(0)));
					break;
				default:
					SetRegister(outputRegister, Vector4.Zero);
					break;
				}
				break;
			case NodeAppOpType.Lerp:
				switch (reference.OutputType)
				{
				case BaseFieldType.Float:
					SetRegister(outputRegister, FloatUtil.Lerp(GetFloat(0), GetFloat(1), GetFloat(2)));
					break;
				case BaseFieldType.Vector2:
					SetRegister(outputRegister, Vector2.Lerp(GetVector2(0), GetVector2(1), GetFloat(2)));
					break;
				case BaseFieldType.Vector3:
					SetRegister(outputRegister, Vector3.Lerp(GetVector3(0), GetVector3(1), GetFloat(2)));
					break;
				case BaseFieldType.Vector4:
					SetRegister(outputRegister, Vector4.Lerp(GetVector4(0), GetVector4(1), GetFloat(2)));
					break;
				case BaseFieldType.Integer:
					SetRegister(outputRegister, FloatUtil.Lerp(GetInteger(0), GetInteger(1), GetFloat(2)));
					break;
				default:
					SetRegister(outputRegister, Vector4.Zero);
					break;
				}
				break;
			case NodeAppOpType.Clamp:
				switch (reference.OutputType)
				{
				case BaseFieldType.Float:
					SetRegister(outputRegister, FloatUtil.Clamp(GetFloat(0), GetFloat(1), GetFloat(2)));
					break;
				case BaseFieldType.Vector2:
					SetRegister(outputRegister, Vector2.Clamp(GetVector2(0), GetVector2(1), GetVector2(2)));
					break;
				case BaseFieldType.Vector3:
					SetRegister(outputRegister, Vector3.Clamp(GetVector3(0), GetVector3(1), GetVector3(2)));
					break;
				case BaseFieldType.Vector4:
					SetRegister(outputRegister, Vector4.Clamp(GetVector4(0), GetVector4(1), GetVector4(2)));
					break;
				case BaseFieldType.Integer:
					SetRegister(outputRegister, FloatUtil.Clamp(GetInteger(0), GetInteger(1), GetInteger(2)));
					break;
				default:
					SetRegister(outputRegister, Vector4.Zero);
					break;
				}
				break;
			case NodeAppOpType.Saturate:
				switch (reference.OutputType)
				{
				case BaseFieldType.Float:
					SetRegister(outputRegister, FloatUtil.Saturate(GetFloat(0)));
					break;
				case BaseFieldType.Vector2:
					SetRegister(outputRegister, GetVector2(0).Saturate());
					break;
				case BaseFieldType.Vector3:
					SetRegister(outputRegister, GetVector3(0).Saturate());
					break;
				case BaseFieldType.Vector4:
					SetRegister(outputRegister, GetVector4(0).Saturate());
					break;
				default:
					SetRegister(outputRegister, Vector4.Zero);
					break;
				}
				break;
			case NodeAppOpType.Normalize:
				switch (reference.OutputType)
				{
				case BaseFieldType.Vector2:
					SetRegister(outputRegister, GetVector2(0).GetSafeNormal(default(Vector2)));
					break;
				case BaseFieldType.Vector3:
					SetRegister(outputRegister, GetVector3(0).GetSafeNormal(default(Vector3)));
					break;
				case BaseFieldType.Vector4:
					SetRegister(outputRegister, GetVector4(0).GetSafeNormal(default(Vector4)));
					break;
				default:
					SetRegister(outputRegister, Vector4.Zero);
					break;
				}
				break;
			case NodeAppOpType.SmoothStep:
				switch (reference.OutputType)
				{
				case BaseFieldType.Float:
					SetRegister(outputRegister, FloatUtil.SmoothStep(GetFloat(0)));
					break;
				case BaseFieldType.Vector2:
					SetRegister(outputRegister, GetVector2(0).SmoothStep());
					break;
				case BaseFieldType.Vector3:
					SetRegister(outputRegister, GetVector3(0).SmoothStep());
					break;
				case BaseFieldType.Vector4:
					SetRegister(outputRegister, GetVector4(0).SmoothStep());
					break;
				default:
					SetRegister(outputRegister, Vector4.Zero);
					break;
				}
				break;
			case NodeAppOpType.SmoothStepInv:
				switch (reference.OutputType)
				{
				case BaseFieldType.Float:
					SetRegister(outputRegister, FloatUtil.SmoothStepInv(GetFloat(0)));
					break;
				case BaseFieldType.Vector2:
					SetRegister(outputRegister, GetVector2(0).SmoothStepInv());
					break;
				case BaseFieldType.Vector3:
					SetRegister(outputRegister, GetVector3(0).SmoothStepInv());
					break;
				case BaseFieldType.Vector4:
					SetRegister(outputRegister, GetVector4(0).SmoothStepInv());
					break;
				default:
					SetRegister(outputRegister, Vector4.Zero);
					break;
				}
				break;
			case NodeAppOpType.Dot:
				switch (reference.GetInputType(0))
				{
				case BaseFieldType.Vector2:
					SetRegister(outputRegister, Vector2.Dot(GetVector2(0), GetVector2(1)));
					break;
				case BaseFieldType.Vector3:
					SetRegister(outputRegister, Vector3.Dot(GetVector3(0), GetVector3(1)));
					break;
				case BaseFieldType.Vector4:
					SetRegister(outputRegister, Vector4.Dot(GetVector4(0), GetVector4(1)));
					break;
				default:
					SetRegister(outputRegister, Vector4.Zero);
					break;
				}
				break;
			case NodeAppOpType.Cross:
				SetRegister(outputRegister, Vector3.Cross(GetVector3(0), GetVector3(1)));
				break;
			case NodeAppOpType.Noise:
				SetRegister(outputRegister, Noise.IQNoise2DALU(GetVector2(0)));
				break;
			case NodeAppOpType.TiledNoise:
				SetRegister(outputRegister, Noise.IQNoise2DALUTiled2(GetVector2(0), GetFloat(1), GetVector2(2)));
				break;
			}
		}
		NodeAppOutputDef[] outputDefs = OutputDefs;
		if (outputDefs != null && outputDefs.Length != 0)
		{
			for (int j = 0; j < outputDefs.Length; j++)
			{
				Outputs[j].Vec4 = Registers[outputDefs[j].Register];
			}
		}
		else
		{
			Outputs->Vec4 = Registers[num2 - 1];
		}
		Registers = null;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe void SetRegister(int i, float f)
	{
		*(float*)(Registers + i) = f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe void SetRegister(int i, in Vector2 v)
	{
		*(Vector2*)(Registers + i) = v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe void SetRegister(int i, in Vector3 v)
	{
		*(Vector3*)(Registers + i) = v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe void SetRegister(int i, in Vector4 v)
	{
		Registers[i] = v;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe void SetRegister(int i, int n)
	{
		*(int*)(Registers + i) = n;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe void SetRegister(int i, bool b)
	{
		((sbyte*)Registers)[(nint)i * (nint)sizeof(Vector4)] = (b ? ((sbyte)1) : ((sbyte)0));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe float GetFloat(int i)
	{
		ref NodeAppOpInput reference = ref OpInputs[i];
		return reference.Source switch
		{
			NodeAppOpInputSource.Input => Inputs[reference.Index].Float, 
			NodeAppOpInputSource.Constant => reference.Const.Float, 
			_ => Registers[reference.Index].X, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe float GetVectorX(int i)
	{
		ref NodeAppOpInput reference = ref OpInputs[i];
		return reference.Source switch
		{
			NodeAppOpInputSource.Input => Inputs[reference.Index].X, 
			NodeAppOpInputSource.Constant => reference.Const.X, 
			_ => Registers[reference.Index].X, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe float GetVectorY(int i)
	{
		ref NodeAppOpInput reference = ref OpInputs[i];
		return reference.Source switch
		{
			NodeAppOpInputSource.Input => Inputs[reference.Index].Y, 
			NodeAppOpInputSource.Constant => reference.Const.Y, 
			_ => Registers[reference.Index].Y, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe float GetVectorZ(int i)
	{
		ref NodeAppOpInput reference = ref OpInputs[i];
		return reference.Source switch
		{
			NodeAppOpInputSource.Input => Inputs[reference.Index].Z, 
			NodeAppOpInputSource.Constant => reference.Const.Z, 
			_ => Registers[reference.Index].Z, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe float GetVectorW(int i)
	{
		ref NodeAppOpInput reference = ref OpInputs[i];
		return reference.Source switch
		{
			NodeAppOpInputSource.Input => Inputs[reference.Index].W, 
			NodeAppOpInputSource.Constant => reference.Const.W, 
			_ => Registers[reference.Index].W, 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe Vector2 GetVector2(int i)
	{
		ref NodeAppOpInput reference = ref OpInputs[i];
		return reference.Source switch
		{
			NodeAppOpInputSource.Input => Inputs[reference.Index].Vec2, 
			NodeAppOpInputSource.Constant => reference.Const.Vec2, 
			_ => Registers[reference.Index].XY(), 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe Vector3 GetVector3(int i)
	{
		ref NodeAppOpInput reference = ref OpInputs[i];
		return reference.Source switch
		{
			NodeAppOpInputSource.Input => Inputs[reference.Index].Vec3, 
			NodeAppOpInputSource.Constant => reference.Const.Vec3, 
			_ => Registers[reference.Index].XYZ(), 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe Vector4 GetVector4(int i)
	{
		ref NodeAppOpInput reference = ref OpInputs[i];
		return reference.Source switch
		{
			NodeAppOpInputSource.Input => Inputs[reference.Index].Vec4, 
			NodeAppOpInputSource.Constant => reference.Const.Vec4, 
			_ => Registers[reference.Index], 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe int GetInteger(int i)
	{
		ref NodeAppOpInput reference = ref OpInputs[i];
		return reference.Source switch
		{
			NodeAppOpInputSource.Input => Inputs[reference.Index].Int, 
			NodeAppOpInputSource.Constant => reference.Const.Int, 
			_ => *(int*)(Registers + reference.Index), 
		};
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private unsafe bool GetBoolean(int i)
	{
		ref NodeAppOpInput reference = ref OpInputs[i];
		return reference.Source switch
		{
			NodeAppOpInputSource.Input => Inputs[reference.Index].Bool, 
			NodeAppOpInputSource.Constant => reference.Const.Bool, 
			_ => ((bool*)Registers)[(nint)reference.Index * (nint)sizeof(Vector4)], 
		};
	}
}
