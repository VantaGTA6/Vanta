using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIFieldVec2Text : UIFieldVecText<Vector2>
{
	public UIFieldVec2Text(string name, Vector2 defaultVal, int decimalPlaces = 3)
		: base(name, defaultVal, GetVector2String(in defaultVal, UIFieldVecText<Vector2>.GetValueFormatText(decimalPlaces)), decimalPlaces)
	{
	}

	protected override string GetText(in Vector2 value, string fmt)
	{
		return GetVector2String(in value, fmt);
	}

	protected override Vector2 ParseText(string text)
	{
		return FloatUtil.ParseVector2String(Text);
	}

	private static string GetVector2String(in Vector2 v, string fmt)
	{
		return FloatUtil.GetVector2StringFormat(v, fmt);
	}
}
