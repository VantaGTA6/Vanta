namespace Vanta.Core.Formats.Nif;

public class NiBlendInterpolator : NiInterpolator
{
	public class InterpBlendItem : INifReadable
	{
		public NiPtr<NiInterpolator> interpolator;

		public float weight;

		public float normalizedWeight;

		public int priority;

		public float easeSpinner;

		public void Read(NifReader r)
		{
			interpolator = r.ReadPtr<NiInterpolator>();
			weight = r.ReadSingle();
			normalizedWeight = r.ReadSingle();
			if (r.Version <= NiFileVersion.V10_1_0_109)
			{
				priority = r.ReadInt32();
			}
			else
			{
				priority = r.ReadByte();
			}
			easeSpinner = r.ReadSingle();
		}
	}

	public byte flags;

	public ushort arraySize;

	public ushort arrayGrowBy;

	public float weightThreshold;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version >= NiFileVersion.V10_1_0_112)
		{
			flags = r.ReadByte();
		}
		if (r.Version <= NiFileVersion.V10_1_0_109)
		{
			arraySize = r.ReadUInt16();
			arrayGrowBy = r.ReadUInt16();
		}
		else
		{
			arraySize = r.ReadByte();
		}
		if (r.Version >= NiFileVersion.V10_1_0_112)
		{
			weightThreshold = r.ReadSingle();
		}
		if (r.Version >= NiFileVersion.V10_1_0_112)
		{
			if ((flags & 1) == 0)
			{
				r.ReadByte();
				r.ReadByte();
				r.ReadByte();
				r.ReadByte();
				r.ReadSingle();
				r.ReadSingle();
				r.ReadSingle();
				r.ReadNifArray<InterpBlendItem>(arraySize);
			}
			return;
		}
		r.ReadNifArray<InterpBlendItem>(arraySize);
		r.ReadBoolNi();
		r.ReadSingle();
		r.ReadBoolNi();
		if (r.Version <= NiFileVersion.V10_1_0_109)
		{
			r.ReadUInt16();
			r.ReadUInt16();
		}
		else
		{
			r.ReadByte();
			r.ReadByte();
		}
		if (r.Version >= NiFileVersion.V10_1_0_108)
		{
			r.ReadPtr<NiInterpolator>();
			r.ReadSingle();
		}
		if (r.Version <= NiFileVersion.V10_1_0_109)
		{
			r.ReadInt32();
			r.ReadInt32();
		}
		else
		{
			r.ReadByte();
			r.ReadByte();
		}
	}
}
