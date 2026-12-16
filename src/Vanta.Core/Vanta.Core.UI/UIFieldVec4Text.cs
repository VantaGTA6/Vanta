using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIFieldVec4Text : UIFieldVecText<Vector4>
{
	public UIFieldVec4Text(string name, Vector4 defaultVal = default(Vector4), int decimalPlaces = 3)
		: base(name, defaultVal, GetVector4String(in defaultVal, UIFieldVecText<Vector4>.GetValueFormatText(decimalPlaces)), decimalPlaces)
	{
	}

	protected override string GetText(in Vector4 value, string fmt)
	{
		return GetVector4String(in value, fmt);
	}

	protected override Vector4 ParseText(string text)
	{
		return FloatUtil.ParseVector4String(Text);
	}

	private static string GetVector4String(in Vector4 v, string fmt)
	{
		return FloatUtil.GetVector4StringFormat(v, fmt);
	}
}
