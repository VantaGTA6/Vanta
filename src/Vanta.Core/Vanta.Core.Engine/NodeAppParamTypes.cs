using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public static class NodeAppParamTypes
{
	public static NodeAppParamTypeDef[] BaseTypes = new NodeAppParamTypeDef[7]
	{
		new NodeAppParamTypeDef
		{
			Type = BaseFieldType.None,
			Colour = new ColourF(0.5f, 0.5f, 0.5f, 1f)
		},
		new NodeAppParamTypeDef
		{
			Type = BaseFieldType.Float,
			Colour = new ColourF(0.6f, 0.8f, 0f, 1f)
		},
		new NodeAppParamTypeDef
		{
			Type = BaseFieldType.Vector2,
			Colour = new ColourF(1f, 0.8f, 0f, 1f)
		},
		new NodeAppParamTypeDef
		{
			Type = BaseFieldType.Vector3,
			Colour = new ColourF(1f, 0.7f, 0f, 1f)
		},
		new NodeAppParamTypeDef
		{
			Type = BaseFieldType.Vector4,
			Colour = new ColourF(1f, 0.6f, 0f, 1f)
		},
		new NodeAppParamTypeDef
		{
			Type = BaseFieldType.Integer,
			Colour = new ColourF(0f, 0.7f, 0.7f, 1f)
		},
		new NodeAppParamTypeDef
		{
			Type = BaseFieldType.Boolean,
			Colour = new ColourF(0.5f, 0f, 0f, 1f)
		}
	};
}
