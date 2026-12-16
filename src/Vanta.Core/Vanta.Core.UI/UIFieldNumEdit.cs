using System;

namespace Vanta.Core.UI;

public class UIFieldNumEdit : UIField
{
	public UINumEdit NumEdit;

	public Action<decimal> NumChanged;

	public Action<bool> ValueDrag;

	public bool ValueDragging;

	public bool RaiseNumChangedAfterDrag;

	private bool NumChangedDuringDrag;

	public decimal Value
	{
		get
		{
			return NumEdit.Value;
		}
		set
		{
			NumEdit.SetValue(value);
		}
	}

	public UIFieldNumEdit(string name, decimal defaultVal, string unitsText = null, bool embedFieldName = false, int decimalPlaces = 5)
		: base(embedFieldName ? null : name)
	{
		NumEdit = AddNumEdit(embedFieldName ? name : null, defaultVal, unitsText);
		if (decimalPlaces != NumEdit.DecimalPlaces)
		{
			NumEdit.SetDecimalPlaces(decimalPlaces);
		}
		if (decimalPlaces == 0)
		{
			SetIncrement(1m);
		}
		NumEdit.OnValueChanged += NumEdit_OnValueChanged;
		NumEdit.OnValueDragBegin += NumEdit_OnValueDragBegin;
		NumEdit.OnValueDragEnd += NumEdit_OnValueDragEnd;
	}

	public void SetMinMax(decimal min, decimal max)
	{
		NumEdit.SetMinMax(min, max);
	}

	public void SetIncrement(decimal increment)
	{
		NumEdit.Increment = increment;
	}

	public void SetValue(decimal val, bool raiseEvent = true)
	{
		NumEdit.SetValue(val, raiseEvent);
	}

	private void NumEdit_OnValueChanged(UIControl control)
	{
		if (ValueDragging)
		{
			NumChangedDuringDrag = true;
		}
		if (NumChanged != null)
		{
			NumChanged(NumEdit.Value);
		}
	}

	private void NumEdit_OnValueDragBegin(UIControl control)
	{
		ValueDragging = true;
		NumChangedDuringDrag = false;
		if (ValueDrag != null)
		{
			ValueDrag(obj: true);
		}
	}

	private void NumEdit_OnValueDragEnd(UIControl control)
	{
		ValueDragging = false;
		if (ValueDrag != null)
		{
			ValueDrag(obj: false);
		}
		if (RaiseNumChangedAfterDrag && NumChangedDuringDrag && NumChanged != null)
		{
			NumChanged(NumEdit.Value);
			NumChangedDuringDrag = false;
		}
	}
}
