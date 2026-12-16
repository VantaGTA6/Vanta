using System.Numerics;

namespace Vanta.Core.Rendering;

public struct CSMShadowmapVarsCascadeData
{
	public Vector4 V00;

	public Vector4 V01;

	public Vector4 V02;

	public Vector4 V03;

	public Vector4 V04;

	public Vector4 V05;

	public Vector4 V06;

	public Vector4 V07;

	public void Set(int index, Vector4 v)
	{
		switch (index)
		{
		case 0:
			V00 = v;
			break;
		case 1:
			V01 = v;
			break;
		case 2:
			V02 = v;
			break;
		case 3:
			V03 = v;
			break;
		case 4:
			V04 = v;
			break;
		case 5:
			V05 = v;
			break;
		case 6:
			V06 = v;
			break;
		case 7:
			V07 = v;
			break;
		}
	}

	public Vector4 Get(int index)
	{
		return index switch
		{
			0 => V00, 
			1 => V01, 
			2 => V02, 
			3 => V03, 
			4 => V04, 
			5 => V05, 
			6 => V06, 
			7 => V07, 
			_ => Vector4.Zero, 
		};
	}
}
