namespace Vanta.Core.Formats.Nif;

public class BSProceduralLightningController : NiFloatInterpController
{
	public NiPtr<NiInterpolator> interpolator2_Mutation;

	public NiPtr<NiInterpolator> interpolator3;

	public NiPtr<NiInterpolator> interpolator4;

	public NiPtr<NiInterpolator> interpolator5;

	public NiPtr<NiInterpolator> interpolator6;

	public NiPtr<NiInterpolator> interpolator7;

	public NiPtr<NiInterpolator> interpolator8;

	public NiPtr<NiInterpolator> interpolator9_ArcOffset;

	public ushort unknownShort1;

	public ushort unknownShort2;

	public ushort unknownShort3;

	public float distanceWeight;

	public float float2;

	public float stripWidth;

	public float fork;

	public float float5;

	public byte byte1;

	public byte byte2;

	public byte byte3;

	public NiPtr<NiInterpolator> interpolator10_;

	public override void Read(NifReader r)
	{
		base.Read(r);
		interpolator2_Mutation = r.ReadPtr<NiInterpolator>();
		interpolator3 = r.ReadPtr<NiInterpolator>();
		interpolator4 = r.ReadPtr<NiInterpolator>();
		interpolator5 = r.ReadPtr<NiInterpolator>();
		interpolator6 = r.ReadPtr<NiInterpolator>();
		interpolator7 = r.ReadPtr<NiInterpolator>();
		interpolator8 = r.ReadPtr<NiInterpolator>();
		interpolator9_ArcOffset = r.ReadPtr<NiInterpolator>();
		unknownShort1 = r.ReadUInt16();
		unknownShort2 = r.ReadUInt16();
		unknownShort3 = r.ReadUInt16();
		distanceWeight = r.ReadSingle();
		float2 = r.ReadSingle();
		stripWidth = r.ReadSingle();
		fork = r.ReadSingle();
		float5 = r.ReadSingle();
		byte1 = r.ReadByte();
		byte2 = r.ReadByte();
		byte3 = r.ReadByte();
		interpolator10_ = r.ReadPtr<NiInterpolator>();
	}
}
