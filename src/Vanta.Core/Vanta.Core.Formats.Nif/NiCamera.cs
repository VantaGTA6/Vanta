namespace Vanta.Core.Formats.Nif;

public class NiCamera : NiAVObject
{
	public ushort unknownShort;

	public float frustumLeft;

	public float frustumRight;

	public float frustumTop;

	public float frustumBottom;

	public float frustumNear;

	public float frustumFar;

	public bool useOrthographicProjection;

	public float viewportLeft;

	public float viewportRight;

	public float viewportTop;

	public float viewportBottom;

	public float lodAdjust;

	public NiPtr<NiObject> unknownLink;

	public uint unknownInt;

	public uint unknownInt2;

	public uint unknownInt3;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			unknownShort = r.ReadUInt16();
		}
		frustumLeft = r.ReadSingle();
		frustumRight = r.ReadSingle();
		frustumTop = r.ReadSingle();
		frustumBottom = r.ReadSingle();
		frustumNear = r.ReadSingle();
		frustumFar = r.ReadSingle();
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			useOrthographicProjection = r.ReadBoolNi();
		}
		viewportLeft = r.ReadSingle();
		viewportRight = r.ReadSingle();
		viewportTop = r.ReadSingle();
		viewportBottom = r.ReadSingle();
		lodAdjust = r.ReadSingle();
		unknownLink = r.ReadPtr<NiObject>();
		unknownInt = r.ReadUInt32();
		if (r.Version >= NiFileVersion.V4_2_1_0)
		{
			unknownInt2 = r.ReadUInt32();
		}
		if (r.Version <= NiFileVersion.V3_1)
		{
			unknownInt3 = r.ReadUInt32();
		}
	}
}
