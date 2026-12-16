using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public struct SceneViewProjectionParams
{
	public Matrix4x4 RelMatrix;

	public Matrix4x4 RelInvMatrix;

	public Matrix4x4 ViewMatrix;

	public Matrix4x4 ViewInvMatrix;

	public Matrix4x4 ProjMatrix;

	public Matrix4x4 ProjInvMatrix;

	public Matrix4x4 ViewProjMatrix;

	public Matrix4x4 ViewProjInvMatrix;

	public Vector3 Position;

	public Vector3L Position64;
}
