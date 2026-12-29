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

	/// <summary>The camera is inside a room: the sky does not light what it sees.</summary>
	public bool Indoors;
}
