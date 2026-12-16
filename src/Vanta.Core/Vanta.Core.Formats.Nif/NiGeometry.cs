using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiGeometry : NiAVObject
{
	public NiPtr<NiGeometryData> data;

	public NiPtr<NiSkinInstance> skinInstance;

	public uint numMaterials;

	public string[] materialName;

	public int[] materialExtraData;

	public int activeMaterial;

	public bool hasShader;

	public string shaderName;

	public int unknownInteger;

	public byte unknownByte2;

	public int unknownInteger2;

	public bool dirtyFlag;

	public NiPtr<NiProperty>[] bsProperties;

	public Vector4 _particlesBoundingSphere;

	public Vector3 _particlesBoundingBoxMin;

	public Vector3 _particlesBoundingBoxMax;

	public NiPtr<NiObject> _particlesSkin;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version == NiFileVersion.V20_2_0_7 && r.UserVersion2 >= 100 && this is NiParticleSystem)
		{
			_particlesBoundingSphere = r.ReadVector4();
			if (r.UserVersion2 == 155)
			{
				_particlesBoundingBoxMin = r.ReadVector3();
				_particlesBoundingBoxMax = r.ReadVector3();
			}
			_particlesSkin = r.ReadPtr<NiObject>();
		}
		else
		{
			data = r.ReadPtr<NiGeometryData>();
			if (r.Version >= NiFileVersion.V3_3_0_13)
			{
				skinInstance = r.ReadPtr<NiSkinInstance>();
			}
			if (r.Version >= NiFileVersion.V20_2_0_7)
			{
				numMaterials = r.ReadUInt32();
				materialName = r.ReadIndexStrings(numMaterials);
				materialExtraData = r.ReadInts(numMaterials);
				activeMaterial = r.ReadInt32();
			}
			if (r.Version >= NiFileVersion.V10_0_1_0 && r.Version <= NiFileVersion.V20_1_0_3)
			{
				hasShader = r.ReadBoolNi();
				if (hasShader)
				{
					shaderName = r.ReadIndexString();
					unknownInteger = r.ReadInt32();
				}
			}
			if (r.UserVersion == 1)
			{
				unknownByte2 = r.ReadByte();
			}
			if (r.Version >= NiFileVersion.V10_4_0_1 && r.Version <= NiFileVersion.V10_4_0_1)
			{
				unknownInteger2 = r.ReadInt32();
			}
			if (r.Version >= NiFileVersion.V20_2_0_7)
			{
				dirtyFlag = r.ReadBoolNi();
			}
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion2 > 34)
		{
			bsProperties = r.ReadPtrArr<NiProperty>(2u);
		}
	}
}
