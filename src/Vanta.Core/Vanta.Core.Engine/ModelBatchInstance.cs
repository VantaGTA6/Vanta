using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public struct ModelBatchInstance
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

	public void GetTransform(out Vector3 pos, out Quaternion ori, out Vector3 sca)
	{
		GetTransform().Decompose(out sca, out ori, out pos);
	}

	public void SetTransform(in Vector3 pos, in Quaternion ori, in Vector3 sca)
	{
		Matrix4x4 m = Matrix4x4.Transpose(Matrix4x4Ext.Transformation(sca, ori, pos));
		m.Translation = pos;
		Matrix = new Matrix3x4(in m);
	}

	public void GetGizmoTransform(out Vector3 pos, out Quaternion ori, out Vector3 sca)
	{
		GetTransform(out pos, out ori, out sca);
		switch (ParamW & 0xFF)
		{
		case 1u:
			sca = new Vector3(ParamX, ParamY, ParamZ);
			break;
		case 2u:
			sca = new Vector3(ParamX);
			break;
		case 3u:
			sca = new Vector3(ParamX, ParamY, ParamX);
			break;
		case 4u:
			sca = new Vector3(ParamX, ParamY, ParamX);
			break;
		}
	}

	public void SetGizmoTransform(in Vector3 pos, in Quaternion ori, in Vector3 sca)
	{
		Vector3 sca2 = sca;
		switch (ParamW & 0xFF)
		{
		case 1u:
			sca2 = Vector3.One;
			ParamX = sca.X;
			ParamY = sca.Y;
			ParamZ = sca.Z;
			break;
		case 2u:
			sca2 = Vector3.One;
			ParamX = sca.X;
			ParamY = sca.X;
			ParamZ = sca.X;
			break;
		case 3u:
			sca2 = Vector3.One;
			ParamX = sca.X;
			ParamY = sca.Y;
			ParamZ = sca.X;
			break;
		case 4u:
			sca2 = Vector3.One;
			ParamX = sca.X;
			ParamY = sca.Y;
			ParamZ = sca.X;
			break;
		}
		SetTransform(in pos, in ori, in sca2);
	}

	public BoundingBox GetBounds(BoundingBox defaultbox)
	{
		Matrix4x4 mat = GetTransform();
		BoundingBox boundingBox = defaultbox;
		switch (ParamW & 0xFF)
		{
		case 1u:
			boundingBox = new BoundingBox(new Vector3(0f - ParamX, 0f - ParamY, 0f - ParamZ), new Vector3(ParamX, ParamY, ParamZ));
			break;
		case 2u:
			boundingBox = new BoundingBox(new Vector3(0f - ParamX), new Vector3(ParamX));
			break;
		case 3u:
			boundingBox = new BoundingBox(new Vector3(0f - ParamX), new Vector3(ParamX, ParamX + ParamY, ParamX));
			break;
		case 4u:
			boundingBox = new BoundingBox(new Vector3(0f - ParamX, 0f, 0f - ParamX), new Vector3(ParamX, ParamY, ParamX));
			break;
		}
		return boundingBox.Transform(in mat);
	}
}
