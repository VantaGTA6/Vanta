using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public struct ContentArrayParam : MetaNode
{
	public string Name;

	public string Type;

	public Vector4 Spacing;

	public Vector4 Offset;

	public Vector4 Min;

	public Vector4 Max;

	public MathEvalNode EvalX;

	public MathEvalNode EvalY;

	public MathEvalNode EvalZ;

	public MathEvalNode EvalW;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		Type = reader.ReadString("@Type");
		Spacing = reader.ReadVector4("Spacing", default(Vector4));
		Offset = reader.ReadVector4("Offset", default(Vector4));
		Min = reader.ReadVector4("Min", default(Vector4));
		Max = reader.ReadVector4("Max", default(Vector4));
		EvalX = reader.ReadNode<MathEvalNode>("EvalX");
		EvalY = reader.ReadNode<MathEvalNode>("EvalY");
		EvalZ = reader.ReadNode<MathEvalNode>("EvalZ");
		EvalW = reader.ReadNode<MathEvalNode>("EvalW");
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteString("@Type", Type);
		writer.WriteVector4("Spacing", in Spacing);
		writer.WriteVector4("Offset", in Offset);
		writer.WriteVector4("Min", in Min);
		writer.WriteVector4("Max", in Max);
		writer.WriteNode("EvalX", EvalX);
		writer.WriteNode("EvalY", EvalY);
		writer.WriteNode("EvalZ", EvalZ);
		writer.WriteNode("EvalW", EvalW);
	}

	public static Dictionary<string, Vector4> Instantiate(ContentArrayParam[] paramArray, in Vector3 arrayVec)
	{
		if (paramArray == null)
		{
			return null;
		}
		Dictionary<string, float> dictionary = new Dictionary<string, float>();
		dictionary["x"] = arrayVec.X;
		dictionary["y"] = arrayVec.Y;
		dictionary["z"] = arrayVec.Z;
		Dictionary<string, Vector4> dictionary2 = new Dictionary<string, Vector4>();
		Vector4 vector = new Vector4(arrayVec, 0f);
		for (int i = 0; i < paramArray.Length; i++)
		{
			ContentArrayParam contentArrayParam = paramArray[i];
			if (!string.IsNullOrEmpty(contentArrayParam.Name))
			{
				Vector4 vector2 = contentArrayParam.Offset + contentArrayParam.Spacing * vector;
				vector2.X += contentArrayParam.EvalX?.EvalFloat(dictionary) ?? 0f;
				vector2.Y += contentArrayParam.EvalY?.EvalFloat(dictionary) ?? 0f;
				vector2.Z += contentArrayParam.EvalZ?.EvalFloat(dictionary) ?? 0f;
				vector2.W += contentArrayParam.EvalW?.EvalFloat(dictionary) ?? 0f;
				if (contentArrayParam.Min != contentArrayParam.Max)
				{
					vector2 = Vector4.Max(contentArrayParam.Min, vector2);
					vector2 = Vector4.Min(contentArrayParam.Max, vector2);
				}
				dictionary2[contentArrayParam.Name] = vector2;
			}
		}
		return dictionary2;
	}
}
