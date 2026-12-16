using System;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public struct EntityBatchInstance2
{
	public ushort PositionX;

	public ushort PositionY;

	public ushort PositionZ;

	public byte NormalX;

	public byte NormalY;

	public byte ColourR;

	public byte ColourG;

	public byte ColourB;

	public byte Scale;

	public byte ParamX;

	public byte ParamY;

	public byte ParamZ;

	public byte ParamW;

	public Vector3 GetPosition(in BoundingBox box)
	{
		Vector3 vector = new Vector3((int)PositionX, (int)PositionY, (int)PositionZ) / 65535f;
		return box.Minimum + box.Size * vector;
	}

	public Matrix4x4 GetTransform(in BoundingBox box, float scmin, float scrng, int i, bool useirot)
	{
		Vector3 position = GetPosition(in box);
		Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)Math.PI * ((float)((useirot ? i : ParamY) % 72) / 36f));
		return Matrix4x4Ext.Transformation(new Vector3(scmin + (float)(int)Scale / 255f * scrng), rotation, position);
	}

	public void SetTransform(in BoundingBox box, float scmin, float scrng, in Matrix4x4 imat, int i, bool useirot)
	{
		imat.Decompose(out var scale, out var _, out var translation);
		Scale = (byte)(FloatUtil.Saturate((scale.X - scmin) / scrng) * 255f);
		Vector3 vector = (translation - box.Minimum).SafeDivide(box.Size, default(Vector3)).Saturate() * 65535f;
		PositionX = (ushort)vector.X;
		PositionY = (ushort)vector.Y;
		PositionZ = (ushort)vector.Z;
	}
}
