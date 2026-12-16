namespace Vanta.Core.UI;

public struct UICharLayoutInfo
{
	public float OffsetX;

	public int LineIndex;

	public int BufferIndex;

	public int CellIncrement;

	public bool WasOutput;

	public bool WhiteSpace;

	public override string ToString()
	{
		return $"{BufferIndex} : {LineIndex} : {OffsetX} : {WasOutput}";
	}
}
