namespace Vanta.Core.Formats.Nif;

public class bhkListShape : bhkShapeCollection
{
	public uint numSubShapes;

	public NiPtr<bhkShape>[] subShapes;

	public HavokMaterial material;

	public SkyrimHavokMaterial skyrimMaterial;

	public float[] unknownFloats;

	public uint numUnknownInts;

	public uint[] unknownInts;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version < NiFileVersion.V10_1_0_0)
		{
			r.ReadUInt32();
			numUnknownInts = r.ReadUInt32();
			unknownInts = r.ReadUints(numUnknownInts);
			if (r.ReadUInt32() == 0)
			{
				unknownFloats = r.ReadFloats(6u);
			}
			numSubShapes = r.ReadUInt32();
			subShapes = r.ReadPtrArr<bhkShape>(numSubShapes);
		}
		else
		{
			numSubShapes = r.ReadUInt32();
			subShapes = r.ReadPtrArr<bhkShape>(numSubShapes);
			if (r.UserVersion < 12)
			{
				material = (HavokMaterial)r.ReadUInt32();
			}
			else
			{
				skyrimMaterial = (SkyrimHavokMaterial)r.ReadUInt32();
			}
			unknownFloats = r.ReadFloats(6u);
			numUnknownInts = r.ReadUInt32();
			unknownInts = r.ReadUints(numUnknownInts);
		}
	}
}
