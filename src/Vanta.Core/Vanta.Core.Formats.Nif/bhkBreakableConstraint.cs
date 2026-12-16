using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class bhkBreakableConstraint : bhkConstraint
{
	public uint[] unknownInts1;

	public short unknownShort1;

	public uint unknownInt1;

	public uint numEntities2;

	public NiPtr<bhkEntity>[] entities2;

	public uint priority2;

	public uint unknownInt2;

	public Vector3 position;

	public Vector3 rotation;

	public uint unknownInt3;

	public float threshold;

	public float unknownFloat1;

	public byte removeIfBroken;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.UserVersion <= 11)
		{
			unknownInts1 = r.ReadUints(41u);
			unknownShort1 = r.ReadInt16();
		}
		if (r.UserVersion == 12)
		{
			unknownInt1 = r.ReadUInt32();
			numEntities2 = r.ReadUInt32();
			entities2 = r.ReadPtrArr<bhkEntity>(numEntities2);
			priority2 = r.ReadUInt32();
			unknownInt2 = r.ReadUInt32();
			position = r.ReadVector3();
			rotation = r.ReadVector3();
			unknownInt3 = r.ReadUInt32();
			threshold = r.ReadSingle();
			if (unknownInt1 >= 1)
			{
				unknownFloat1 = r.ReadSingle();
			}
			removeIfBroken = r.ReadByte();
		}
	}
}
