using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class TexDesc : INifReadable
{
	public NiPtr<NiSourceTexture> source;

	public TexClampMode clampMode;

	public TexFilterMode filterMode;

	public ushort flags;

	public short unknownShort;

	public uint uvSet;

	public short ps2L;

	public short ps2K;

	public ushort unknown1;

	public bool hasTextureTransform;

	public Vector2 translation;

	public Vector2 tiling;

	public float wRotation;

	public uint transformType_;

	public Vector2 centerOffset;

	public void Read(NifReader r)
	{
		source = r.ReadPtr<NiSourceTexture>();
		if (r.Version <= NiFileVersion.V20_0_0_5)
		{
			clampMode = (TexClampMode)r.ReadUInt32();
			filterMode = (TexFilterMode)r.ReadUInt32();
		}
		if (r.Version >= NiFileVersion.V20_1_0_3)
		{
			flags = r.ReadUInt16();
		}
		if (r.Version >= NiFileVersion.V20_6_0_0)
		{
			unknownShort = r.ReadInt16();
		}
		if (r.Version <= NiFileVersion.V20_0_0_5)
		{
			uvSet = r.ReadUInt32();
		}
		if (r.Version <= NiFileVersion.V10_4_0_1)
		{
			ps2L = r.ReadInt16();
			ps2K = r.ReadInt16();
		}
		if (r.Version <= NiFileVersion.V4_1_0_12)
		{
			unknown1 = r.ReadUInt16();
		}
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			hasTextureTransform = r.ReadBoolNi();
			if (hasTextureTransform)
			{
				translation = r.ReadVector2();
				tiling = r.ReadVector2();
				wRotation = r.ReadSingle();
				transformType_ = r.ReadUInt32();
				centerOffset = r.ReadVector2();
			}
		}
	}
}
