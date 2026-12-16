using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public struct EntityBatchInstance1
{
	public Matrix3x4 Matrix;

	public float ParamX;

	public float ParamY;

	public float ParamZ;

	public uint ParamW;

	public Vector3 GetPosition()
	{
		return Matrix.Translation;
	}

	public Matrix4x4 GetTransform()
	{
		Matrix4x4 m = default;
		m.Row1(in Matrix.Row1);
		m.Row2(in Matrix.Row2);
		m.Row3(in Matrix.Row3);
		m.Column4(new Vector4(0f, 0f, 0f, 1f));
		m.Translation = Matrix.Translation;
		return m;
	}

	public void SetTransform(in Matrix4x4 imat)
	{
		Matrix.Row1 = imat.Row1();
		Matrix.Row2 = imat.Row2();
		Matrix.Row3 = imat.Row3();
		Matrix.Translation = imat.Translation;
	}
}
