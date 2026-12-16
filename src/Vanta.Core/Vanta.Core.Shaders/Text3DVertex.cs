using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Shaders;

public struct Text3DVertex(Vector4 position, Vector3 normal, Colour colour, Vector2 texcoord, Vector2 thresh)
{
	public Vector4 Position = position;

	public Vector3 Normal = normal;

	public Colour Colour = colour;

	public Vector2 Texcoord = texcoord;

	public Vector2 TextThresh = thresh;
}
