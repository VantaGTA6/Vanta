using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiKeyframeData : NiObject
{
	public uint numRotationKeys;

	public KeyType rotationType;

	public KeyQuaternion[] quaternionKeys;

	public float unknownFloat;

	public KeyGroup<float>[] xyzRotations;

	public KeyGroup<Vector3> translations;

	public KeyGroup<float> scales;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numRotationKeys = r.ReadUInt32();
		if (numRotationKeys != 0)
		{
			rotationType = (KeyType)r.ReadUInt32();
		}
		if (rotationType != KeyType.XYZ_ROTATION_KEY)
		{
			quaternionKeys = new KeyQuaternion[numRotationKeys];
			for (int i = 0; i < numRotationKeys; i++)
			{
				quaternionKeys[i] = new KeyQuaternion(r, rotationType);
			}
		}
		if (r.Version <= NiFileVersion.V10_1_0_0 && rotationType == KeyType.XYZ_ROTATION_KEY)
		{
			unknownFloat = r.ReadSingle();
		}
		if (rotationType == KeyType.XYZ_ROTATION_KEY)
		{
			xyzRotations = new KeyGroup<float>[3];
			for (int j = 0; j < 3; j++)
			{
				xyzRotations[j] = new KeyGroup<float>(r, (NifReader rdr) => rdr.ReadSingle());
			}
		}
		translations = new KeyGroup<Vector3>(r, (NifReader rdr) => rdr.ReadVector3());
		scales = new KeyGroup<float>(r, (NifReader rdr) => rdr.ReadSingle());
	}
}
