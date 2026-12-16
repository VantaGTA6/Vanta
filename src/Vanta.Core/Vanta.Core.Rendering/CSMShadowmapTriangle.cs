using System.Numerics;

namespace Vanta.Core.Rendering;

public struct CSMShadowmapTriangle
{
	public Vector4 pt0;

	public Vector4 pt1;

	public Vector4 pt2;

	public bool culled;

	public Vector4 pt(int i)
	{
		return i switch
		{
			1 => pt1, 
			2 => pt2, 
			_ => pt0, 
		};
	}

	public void pt(int i, Vector4 v)
	{
		switch (i)
		{
		default:
			pt0 = v;
			break;
		case 1:
			pt1 = v;
			break;
		case 2:
			pt2 = v;
			break;
		}
	}
}
