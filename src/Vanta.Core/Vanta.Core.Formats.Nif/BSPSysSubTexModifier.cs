namespace Vanta.Core.Formats.Nif;

public class BSPSysSubTexModifier : NiPSysModifier
{
	public uint startFrame;

	public float startFrameFudge;

	public float endFrame;

	public float loopStartFrame;

	public float loopStartFrameFudge;

	public float frameCount;

	public float frameCountFudge;

	public override void Read(NifReader r)
	{
		base.Read(r);
		startFrame = r.ReadUInt32();
		startFrameFudge = r.ReadSingle();
		endFrame = r.ReadSingle();
		loopStartFrame = r.ReadSingle();
		loopStartFrameFudge = r.ReadSingle();
		frameCount = r.ReadSingle();
		frameCountFudge = r.ReadSingle();
	}
}
