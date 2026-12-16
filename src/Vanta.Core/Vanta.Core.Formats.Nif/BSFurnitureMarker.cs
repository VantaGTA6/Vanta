namespace Vanta.Core.Formats.Nif;

public class BSFurnitureMarker : NiExtraData
{
	public uint numPositions;

	public FurniturePosition[] positions;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numPositions = r.ReadUInt32();
		positions = r.ReadNifArray<FurniturePosition>(numPositions);
	}
}
