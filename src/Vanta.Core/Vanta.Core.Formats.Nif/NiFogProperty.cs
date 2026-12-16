using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiFogProperty : NiProperty
{
	public ushort flags;

	public float fogDepth;

	public Vector3 fogColor;

	public override void Read(NifReader r)
	{
		base.Read(r);
		flags = r.ReadUInt16();
		fogDepth = r.ReadSingle();
		fogColor = r.ReadVector3();
	}
}
