using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public class NiTextureEffect : NiDynamicEffect
{
	public Matrix3x3 modelProjectionMatrix;

	public Vector3 modelProjectionTranslation;

	public uint textureFiltering;

	public uint textureClamping;

	public uint textureType;

	public uint coordinateGenerationType;

	public NiPtr<NiSourceTexture> sourceTexture;

	public byte clippingPlane;

	public Vector3 unkVector;

	public float unkFloat;

	public override void Read(NifReader r)
	{
		base.Read(r);
		modelProjectionMatrix = r.ReadMatrix3x3();
		modelProjectionTranslation = r.ReadVector3();
		textureFiltering = r.ReadUInt32();
		textureClamping = r.ReadUInt32();
		textureType = r.ReadUInt32();
		coordinateGenerationType = r.ReadUInt32();
		sourceTexture = r.ReadPtr<NiSourceTexture>();
		clippingPlane = r.ReadByte();
		unkVector = r.ReadVector3();
		unkFloat = r.ReadSingle();
	}
}
