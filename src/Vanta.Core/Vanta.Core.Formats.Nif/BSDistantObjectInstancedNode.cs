using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class BSDistantObjectInstancedNode : BSExtraData
{
	public uint unknown1;

	public uint unknown2;

	public uint unknown3;

	public int unknown4;

	public ushort unknown5;

	public ushort unknown6;

	public Vector3 sector;

	public Vector2 unknown7;

	public Vector4 unknown8;

	public Vector4 unknown9;

	public Vector2 unknown10;

	public int unknown11;

	public uint unknown12;

	public uint unknown13;

	public uint unknown14;

	public int numModels;

	public DistantObjectInstancedModel[] models;

	public DistantObjectInstancedTextures texturesNotAlphaTested;

	public DistantObjectInstancedTextures texturesAlphaTested;

	public DistantObjectInstancedTextures texturesTranslucent;

	public override void Read(NifReader r)
	{
		base.Read(r);
		unknown1 = r.ReadUInt32();
		unknown2 = r.ReadUInt32();
		unknown3 = r.ReadUInt32();
		unknown4 = r.ReadInt32();
		unknown5 = r.ReadUInt16();
		unknown6 = r.ReadUInt16();
		sector = r.ReadVector3();
		unknown8 = r.ReadVector4();
		unknown9 = r.ReadVector4();
		unknown10 = r.ReadVector2();
		unknown11 = r.ReadInt32();
		unknown12 = r.ReadUInt32();
		unknown13 = r.ReadUInt32();
		unknown14 = r.ReadUInt32();
		numModels = r.ReadInt32();
		models = new DistantObjectInstancedModel[numModels];
		for (int i = 0; i < numModels; i++)
		{
			models[i] = r.ReadNif<DistantObjectInstancedModel>();
		}
		texturesNotAlphaTested = r.ReadNif<DistantObjectInstancedTextures>();
		texturesAlphaTested = r.ReadNif<DistantObjectInstancedTextures>();
		texturesTranslucent = r.ReadNif<DistantObjectInstancedTextures>();
	}
}
