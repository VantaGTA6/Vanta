using System.Numerics;

namespace Vanta.Core.Rendering;

public struct CSMShadowmapVars
{
	public Vector4 CamScenePos;

	public Matrix4x4 CamSceneView;

	public Matrix4x4 LightView;

	public Vector4 LightDir;

	public CSMShadowmapVarsCascadeData CascadeOffsets;

	public CSMShadowmapVarsCascadeData CascadeScales;

	public CSMShadowmapVarsCascadeData CascadeDepths;

	public int CascadeCount;

	public int CascadeVisual;

	public int PCFLoopStart;

	public int PCFLoopEnd;

	public float BorderPaddingMin;

	public float BorderPaddingMax;

	public float Bias;

	public float BlurBetweenCascades;

	public float CascadeCountInv;

	public float TexelSize;

	public float TexelSizeX;

	public float ShadowMaxDistance;
}
