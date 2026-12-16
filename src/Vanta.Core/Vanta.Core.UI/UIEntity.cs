using Vanta.Core.Engine;
using Vanta.Core.Shaders;

namespace Vanta.Core.UI;

public class UIEntity : Entity
{
	public static Piece ControlPiece;

	public UICanvas Canvas;

	static UIEntity()
	{
		Shape shape = Shape.CreateQuad(signed: false);
		shape.SetCoreShader<UIShader>(ShaderBucket.Solid);
		ControlPiece = new Piece(shape);
	}

	public UIEntity(UICanvas canvas)
		: base(ControlPiece)
	{
		Canvas = canvas;
	}
}
