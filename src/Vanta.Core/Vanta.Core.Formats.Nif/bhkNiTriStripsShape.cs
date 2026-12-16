using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkNiTriStripsShape : bhkShapeCollection
{
	public HavokMaterial material;

	public SkyrimHavokMaterial skyrimMaterial;

	public float unknownFloat1;

	public uint unknownInt1;

	public uint[] unknownInts1;

	public uint unknownInt2;

	public Vector3 scale;

	public uint unknownInt3;

	public uint numStripsData;

	public NiPtr<NiTriStripsData>[] stripsData;

	public uint numDataLayers;

	public OblivionColFilter[] dataLayers;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.UserVersion < 12)
		{
			material = (HavokMaterial)r.ReadUInt32();
		}
		if (r.UserVersion >= 12)
		{
			skyrimMaterial = (SkyrimHavokMaterial)r.ReadUInt32();
		}
		unknownFloat1 = r.ReadSingle();
		unknownInt1 = r.ReadUInt32();
		unknownInts1 = r.ReadUints(4u);
		unknownInt2 = r.ReadUInt32();
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			scale = r.ReadVector3();
			unknownInt3 = r.ReadUInt32();
		}
		numStripsData = r.ReadUInt32();
		stripsData = r.ReadPtrArr<NiTriStripsData>(numStripsData);
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			numDataLayers = r.ReadUInt32();
		}
		else
		{
			numDataLayers = numStripsData;
		}
		dataLayers = r.ReadNifArray<OblivionColFilter>(numDataLayers);
	}
}
