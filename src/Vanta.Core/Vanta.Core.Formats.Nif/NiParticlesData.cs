using System.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiParticlesData : NiGeometryData
{
	public ushort numParticles;

	public float particleRadius;

	public bool hasRadii;

	public float[] radii;

	public ushort numActive;

	public bool hasSizes;

	public float[] sizes;

	public bool hasRotations;

	public Vector4[] rotations;

	public byte unknownByte1;

	public NiPtr<NiObject> unknownLink;

	public bool hasRotationAngles;

	public float[] rotationAngles;

	public bool hasRotationAxes;

	public Vector3[] rotationAxes;

	public bool hasUvQuadrants;

	public byte numUvQuadrants;

	public Vector4[] uvQuadrants;

	public byte unknownByte2;

	public override void Read(NifReader r)
	{
		base.Read(r);
		if (r.Version <= NiFileVersion.V4_0_0_2)
		{
			numParticles = r.ReadUInt16();
		}
		if (r.Version <= NiFileVersion.V10_0_1_0)
		{
			particleRadius = r.ReadSingle();
		}
		if (r.Version >= NiFileVersion.V10_1_0_0)
		{
			hasRadii = r.ReadBoolNi();
		}
		if (r.Version >= NiFileVersion.V10_1_0_0 && (r.Version < NiFileVersion.V20_2_0_7 || r.UserVersion < 11) && hasRadii)
		{
			radii = r.ReadFloats(numVertices);
		}
		numActive = r.ReadUInt16();
		hasSizes = r.ReadBoolNi();
		if ((r.Version < NiFileVersion.V20_2_0_7 || r.UserVersion < 11) && hasSizes)
		{
			sizes = r.ReadFloats(numVertices);
		}
		if (r.Version >= NiFileVersion.V10_0_1_0)
		{
			hasRotations = r.ReadBoolNi();
		}
		if (r.Version >= NiFileVersion.V10_0_1_0 && (r.Version < NiFileVersion.V20_2_0_7 || r.UserVersion < 11) && hasRotations)
		{
			rotations = r.ReadVector4s(numVertices);
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion >= 12)
		{
			unknownByte1 = r.ReadByte();
			unknownLink = r.ReadPtr<NiObject>();
		}
		if (r.Version >= NiFileVersion.V20_0_0_4)
		{
			hasRotationAngles = r.ReadBoolNi();
		}
		if ((r.Version < NiFileVersion.V20_2_0_7 || r.UserVersion < 11) && hasRotationAngles)
		{
			rotationAngles = r.ReadFloats(numVertices);
		}
		if (r.Version >= NiFileVersion.V20_0_0_4)
		{
			hasRotationAxes = r.ReadBoolNi();
		}
		if (r.Version >= NiFileVersion.V20_0_0_4 && (r.Version < NiFileVersion.V20_2_0_7 || r.UserVersion < 11) && hasRotationAxes)
		{
			rotationAxes = r.ReadVector3s(numVertices);
		}
		if (r.Version >= NiFileVersion.V20_2_0_7 && r.UserVersion == 11)
		{
			hasUvQuadrants = r.ReadBoolNi();
			numUvQuadrants = r.ReadByte();
			if (hasUvQuadrants)
			{
				uvQuadrants = r.ReadVector4s(numUvQuadrants);
			}
		}
		if (r.Version == NiFileVersion.V20_2_0_7 && r.UserVersion >= 11)
		{
			unknownByte2 = r.ReadByte();
		}
	}
}
