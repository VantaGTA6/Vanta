using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Core.Editor;

public static class EditorOutlines
{
	public static Piece BoxOutlinePiece = new Piece(Shape.CreateBox(Vector3.One));

	public static Piece SphereOutlinePiece = new Piece(Shape.CreateSphere());
}
