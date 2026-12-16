using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIFieldVec3Text : UIFieldVecText<Vector3>
{
	public UIFieldVec3Text(string name, Vector3 defaultVal = default(Vector3), int decimalPlaces = 3)
		: base(name, defaultVal, GetVector3String(in defaultVal, UIFieldVecText<Vector3>.GetValueFormatText(decimalPlaces)), decimalPlaces)
	{
	}

	protected override string GetText(in Vector3 value, string fmt)
	{
		return GetVector3String(in value, fmt);
	}

	protected override Vector3 ParseText(string text)
	{
		return FloatUtil.ParseVector3String(Text);
	}

	private static string GetVector3String(in Vector3 v, string fmt)
	{
		return FloatUtil.GetVector3StringFormat(v, fmt);
	}
}
