namespace Vanta.Core.Formats.Nif;

public class NiPSysModifierCtlr : NiSingleInterpController
{
	public string modifierName;

	public override void Read(NifReader r)
	{
		base.Read(r);
		modifierName = r.ReadIndexString();
	}
}
