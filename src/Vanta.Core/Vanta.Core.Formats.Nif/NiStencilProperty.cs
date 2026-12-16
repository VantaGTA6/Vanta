namespace Vanta.Core.Formats.Nif;

public class NiStencilProperty : NiProperty
{
	public ushort flags;

	public byte stencilEnabled;

	public StencilCompareMode stencilFunction;

	public uint stencilRef;

	public uint stencilMask;

	public StencilAction failAction;

	public StencilAction zFailAction;

	public StencilAction passAction;

	public FaceDrawMode drawMode;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version <= NiFileVersion.V10_0_1_2)
		{
			flags = r.ReadUInt16();
		}
		if (r.Version <= NiFileVersion.V20_0_0_5)
		{
			stencilEnabled = r.ReadByte();
			stencilFunction = (StencilCompareMode)r.ReadUInt32();
			stencilRef = r.ReadUInt32();
			stencilMask = r.ReadUInt32();
			failAction = (StencilAction)r.ReadUInt32();
			zFailAction = (StencilAction)r.ReadUInt32();
			passAction = (StencilAction)r.ReadUInt32();
			drawMode = (FaceDrawMode)r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V20_1_0_3)
		{
			flags = r.ReadUInt16();
			stencilRef = r.ReadUInt32();
			stencilMask = r.ReadUInt32();
		}
	}
}
