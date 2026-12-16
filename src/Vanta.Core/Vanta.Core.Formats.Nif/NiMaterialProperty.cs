using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiMaterialProperty : NiProperty
{
	public ushort flags;

	public Vector3 ambientColor;

	public Vector3 diffuseColor;

	public Vector3 specularColor;

	public Vector3 emissiveColor;

	public float glossiness;

	public float alpha;

	public float emitMulti;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V3_0 && r.Version <= NiFileVersion.V10_0_1_2)
		{
			flags = r.ReadUInt16();
		}
		if (r.Version != NiFileVersion.V20_2_0_7 || r.UserVersion < 11 || r.UserVersion2 <= 21)
		{
			ambientColor = r.ReadVector3();
			diffuseColor = r.ReadVector3();
		}
		specularColor = r.ReadVector3();
		emissiveColor = r.ReadVector3();
		glossiness = r.ReadSingle();
		alpha = r.ReadSingle();
		if (r.Version == NiFileVersion.V20_2_0_7 && r.UserVersion >= 11 && r.UserVersion2 > 21)
		{
			emitMulti = r.ReadSingle();
		}
	}
}
