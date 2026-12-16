namespace Vanta.Core.Formats.Nif;

public class ControllerLink : INifReadable
{
	public string targetName;

	public NiPtr<NiObject> controller;

	public NiPtr<NiObject> interpolator;

	public NiPtr<NiObject> unknownLink2;

	public ushort unknownShort0;

	public byte priority;

	public NiPtr<NiStringPalette> stringPalette;

	public string nodeName;

	public uint nodeNameOffset;

	public string propertyType;

	public uint propertyTypeOffset;

	public string controllerType;

	public uint controllerTypeOffset;

	public string variable1;

	public uint variable1Offset;

	public string variable2;

	public uint variable2Offset;

	public void Read(NifReader r)
	{
		if (r.Version <= NiFileVersion.V10_1_0_0)
		{
			targetName = r.ReadIndexString();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106)
		{
			controller = r.ReadPtr<NiObject>();
			interpolator = r.ReadPtr<NiObject>();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106 && r.Version <= NiFileVersion.V10_1_0_106)
		{
			unknownLink2 = r.ReadPtr<NiObject>();
			unknownShort0 = r.ReadUInt16();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106 && r.UserVersion >= 10)
		{
			priority = r.ReadByte();
		}
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V20_0_0_5)
		{
			stringPalette = r.ReadPtr<NiStringPalette>();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106 && r.Version <= NiFileVersion.V10_1_0_106)
		{
			nodeName = r.ReadIndexString();
		}
		if (r.Version >= NiFileVersion.V20_1_0_3)
		{
			nodeName = r.ReadIndexString();
		}
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V20_0_0_5)
		{
			nodeNameOffset = r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106 && r.Version <= NiFileVersion.V10_1_0_106)
		{
			propertyType = r.ReadIndexString();
		}
		if (r.Version >= NiFileVersion.V20_1_0_3)
		{
			propertyType = r.ReadIndexString();
		}
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V20_0_0_5)
		{
			propertyTypeOffset = r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106 && r.Version <= NiFileVersion.V10_1_0_106)
		{
			controllerType = r.ReadIndexString();
		}
		if (r.Version >= NiFileVersion.V20_1_0_3)
		{
			controllerType = r.ReadIndexString();
		}
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V20_0_0_5)
		{
			controllerTypeOffset = r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106 && r.Version <= NiFileVersion.V10_1_0_106)
		{
			variable1 = r.ReadIndexString();
		}
		if (r.Version >= NiFileVersion.V20_1_0_3)
		{
			variable1 = r.ReadIndexString();
		}
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V20_0_0_5)
		{
			variable1Offset = r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V10_1_0_106 && r.Version <= NiFileVersion.V10_1_0_106)
		{
			variable2 = r.ReadIndexString();
		}
		if (r.Version >= NiFileVersion.V20_1_0_3)
		{
			variable2 = r.ReadIndexString();
		}
		if (r.Version >= NiFileVersion.V10_2_0_0 && r.Version <= NiFileVersion.V20_0_0_5)
		{
			variable2Offset = r.ReadUInt32();
		}
	}
}
