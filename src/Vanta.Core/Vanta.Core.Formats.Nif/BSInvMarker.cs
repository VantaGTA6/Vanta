namespace Vanta.Core.Formats.Nif;

public class BSInvMarker : NiExtraData
{
	public ushort rotationX;

	public ushort rotationY;

	public ushort rotationZ;

	public float zoom;

	public override void Read(NifReader r)
	{
		base.Read(r);
		rotationX = r.ReadUInt16();
		rotationY = r.ReadUInt16();
		rotationZ = r.ReadUInt16();
		zoom = r.ReadSingle();
	}
}
