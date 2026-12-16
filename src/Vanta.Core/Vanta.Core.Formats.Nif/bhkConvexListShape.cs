namespace Vanta.Core.Formats.Nif;

public class bhkConvexListShape : bhkShape
{
	public uint numShapesData;

	public NiPtr<bhkConvexShape>[] shapesData;

	public HavokMaterial material;

	public float radius;

	public uint unkInt1;

	public float unkFloat1;

	public uint unknown1;

	public uint unknown2;

	public uint unknown3;

	public byte useCachedAABB;

	public float closestPointMinDistance;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numShapesData = r.ReadUInt32();
		shapesData = r.ReadPtrArr<bhkConvexShape>(numShapesData);
		material = (HavokMaterial)r.ReadUInt32();
		radius = r.ReadSingle();
		unkInt1 = r.ReadUInt32();
		unkFloat1 = r.ReadSingle();
		unknown1 = r.ReadUInt32();
		unknown2 = r.ReadUInt32();
		unknown3 = r.ReadUInt32();
		useCachedAABB = r.ReadByte();
		closestPointMinDistance = r.ReadSingle();
	}
}
