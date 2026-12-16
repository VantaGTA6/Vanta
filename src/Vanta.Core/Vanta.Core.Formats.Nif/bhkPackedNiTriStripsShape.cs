using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkPackedNiTriStripsShape : bhkShapeCollection
{
	public ushort numSubShapes;

	public OblivionSubShape[] subShapes;

	public uint unknownInt1;

	public uint unknownInt2;

	public float unknownFloat1;

	public uint unknownInt3;

	public Vector3 scaleCopy_;

	public float unknownFloat2;

	public float unknownFloat3;

	public Vector3 scale;

	public float unknownFloat4;

	public NiPtr<hkPackedNiTriStripsData> data;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version <= NiFileVersion.V20_0_0_5)
		{
			numSubShapes = r.ReadUInt16();
			subShapes = r.ReadNifArray<OblivionSubShape>(numSubShapes);
		}
		unknownInt1 = r.ReadUInt32();
		unknownInt2 = r.ReadUInt32();
		unknownFloat1 = r.ReadSingle();
		unknownInt3 = r.ReadUInt32();
		scaleCopy_ = r.ReadVector3();
		unknownFloat2 = r.ReadSingle();
		unknownFloat3 = r.ReadSingle();
		scale = r.ReadVector3();
		unknownFloat4 = r.ReadSingle();
		data = r.ReadPtr<hkPackedNiTriStripsData>();
	}
}
