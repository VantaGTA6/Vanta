namespace Vanta.Core.Formats.Nif;

public class BSBehaviorGraphExtraData : NiExtraData
{
	public string behaviourGraphFile;

	public byte controlsBaseSkeleton;

	public override void Read(NifReader r)
	{
		base.Read(r);
		behaviourGraphFile = r.ReadIndexString();
		controlsBaseSkeleton = r.ReadByte();
	}
}
