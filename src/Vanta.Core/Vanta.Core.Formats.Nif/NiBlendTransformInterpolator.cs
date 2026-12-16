using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiBlendTransformInterpolator : NiBlendInterpolator
{
	public class QuatTransform
	{
		public Vector3 translation;

		public Vector4 rotation;

		public float scale;

		public bool trsValid1;

		public bool trsValid2;

		public bool trsValid3;

		public QuatTransform(NifReader r)
		{
			translation = r.ReadVector3();
			rotation = r.ReadVector4();
			scale = r.ReadSingle();
			if (r.Version <= NiFileVersion.V10_1_0_109)
			{
				trsValid1 = r.ReadBoolNi();
				trsValid2 = r.ReadBoolNi();
				trsValid3 = r.ReadBoolNi();
			}
		}
	}

	public QuatTransform transformValue;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version <= NiFileVersion.V10_1_0_109)
		{
			transformValue = new QuatTransform(r);
		}
	}
}
