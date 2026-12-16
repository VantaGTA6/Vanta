using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiLight : NiDynamicEffect
{
	public float dimmer;

	public Vector3 ambientColor;

	public Vector3 diffuseColor;

	public Vector3 specularColor;

	public override void Read(NifReader r)
	{
		base.Read(r);
		dimmer = r.ReadSingle();
		ambientColor = r.ReadVector3();
		diffuseColor = r.ReadVector3();
		specularColor = r.ReadVector3();
	}
}
