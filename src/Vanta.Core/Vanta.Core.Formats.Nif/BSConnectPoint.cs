using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSConnectPoint : BSExtraData
{
	public string root;

	public string variableName;

	public Vector4 rotation;

	public Vector3 translation;

	public float scale;

	public override void Read(NifReader r)
	{
		base.Read(r);
		root = r.ReadString4bLen();
		variableName = r.ReadString4bLen();
		rotation = r.ReadVector4();
		translation = r.ReadVector3();
		scale = r.ReadSingle();
	}
}
