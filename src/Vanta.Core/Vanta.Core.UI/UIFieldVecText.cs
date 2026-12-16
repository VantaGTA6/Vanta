using System;
using System.Collections.Generic;

namespace Vanta.Core.UI;

public abstract class UIFieldVecText<T> : UIFieldTextEdit
{
	public int DecimalPlaces = 3;

	public Action<T> ValueChanged;

	public Action<T> ValueChangedDelayed;

	private T CurrentValue;

	private string ValueFormatText = GetValueFormatText(3);

	public T Value
	{
		get
		{
			return ParseText(Text);
		}
		set
		{
			if (!EqualityComparer<T>.Default.Equals(CurrentValue, value))
			{
				CurrentValue = value;
				Text = GetText(in value, ValueFormatText);
			}
		}
	}

	public UIFieldVecText(string name, T defaultVal, string defaultStr, int decimalPlaces = 3)
		: base(name, defaultStr)
	{
		TextEdit.OnTextChanged += TextEdit_OnTextChanged;
		TextEdit.OnTextChangedDelayed += TextEdit_OnTextChangedDelayed;
		CurrentValue = defaultVal;
		DecimalPlaces = decimalPlaces;
		ValueFormatText = GetValueFormatText(DecimalPlaces);
	}

	private void TextEdit_OnTextChanged(UIControl control)
	{
		CurrentValue = Value;
		if (ValueChanged != null)
		{
			ValueChanged(CurrentValue);
		}
	}

	private void TextEdit_OnTextChangedDelayed(UIControl control)
	{
		if (ValueChangedDelayed != null)
		{
			ValueChangedDelayed(CurrentValue);
		}
	}

	public void SetValue(in T v, bool raiseEvent = true)
	{
		if (!EqualityComparer<T>.Default.Equals(CurrentValue, v))
		{
			CurrentValue = v;
			TextEdit.SetText(GetText(in v, ValueFormatText), setsel: true, canundo: false, raiseEvent);
		}
	}

	public void SetDecimalPlaces(int dp)
	{
		DecimalPlaces = dp;
		ValueFormatText = GetValueFormatText(DecimalPlaces);
		TextEdit.SetText(GetText(in CurrentValue, ValueFormatText), setsel: true, canundo: false, raiseevent: false);
	}

	protected abstract string GetText(in T value, string fmt);

	protected abstract T ParseText(string text);

	protected static string GetValueFormatText(int decimalPlaces)
	{
		return "0." + new string('#', decimalPlaces);
	}
}
