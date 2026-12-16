namespace Vanta.Core.Engine;

public struct SceneViewParams
{
	public SceneViewType Type;

	public SceneViewShading Shading;

	public int Width;

	public int Height;

	public int LodLevel;

	public int Order;

	public int Cascade;

	public int SampleCount;

	public int SampleQuality;

	public bool PostProcessing;
}
