using System;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.UI;

public class UIFieldVec3Edit : UIField
{
	public UINumEdit NumEditX;

	public UINumEdit NumEditY;

	public UINumEdit NumEditZ;

	public UIButton CopyButton;

	public UIButton PasteButton;

	public Vector3 Value;

	public Action<Vector3> ValueChanged;

	public Action<bool> ValueDrag;

	public UIFieldVec3Edit(string name, Vector3 defaultVal, string unitsText)
		: base(name + ":", textOnly: true)
	{
		OuterHeight = 95;
		ControlLeft = SidePadding;
		ControlWidth = OuterWidth - SidePadding * 2;
		ControlAnchor = UIAnchor.Left | UIAnchor.Right;
		SetDesignSize(OuterWidth, OuterHeight);
		NumEditX = AddNumEdit("X", (decimal)defaultVal.X, unitsText);
		NumEditY = AddNumEdit("Y", (decimal)defaultVal.Y, unitsText);
		NumEditZ = AddNumEdit("Z", (decimal)defaultVal.Z, unitsText);
		NumEditX.OnValueChanged += NumEditX_OnValueChanged;
		NumEditY.OnValueChanged += NumEditY_OnValueChanged;
		NumEditZ.OnValueChanged += NumEditZ_OnValueChanged;
		NumEditX.OnValueDragBegin += NumEdit_OnValueDragBegin;
		NumEditY.OnValueDragBegin += NumEdit_OnValueDragBegin;
		NumEditZ.OnValueDragBegin += NumEdit_OnValueDragBegin;
		NumEditX.OnValueDragEnd += NumEdit_OnValueDragEnd;
		NumEditY.OnValueDragEnd += NumEdit_OnValueDragEnd;
		NumEditZ.OnValueDragEnd += NumEdit_OnValueDragEnd;
		NumEditX.SetDesignPosition(ControlLeft, 25f);
		NumEditY.SetDesignPosition(ControlLeft, 50f);
		NumEditZ.SetDesignPosition(ControlLeft, 75f);
		NumEditX.NextNumEdit = NumEditY;
		NumEditY.NextNumEdit = NumEditZ;
		CopyButton = AddIconButton(UIIcons.CopyButton.Default, OuterWidth - 45, 4f, "Copy " + name);
		PasteButton = AddIconButton(UIIcons.PasteButton.Default, OuterWidth - 25, 4f, "Paste " + name);
		CopyButton.OnClick += CopyButton_OnClick;
		PasteButton.OnClick += PasteButton_OnClick;
	}

	public void SetValue(in Vector3 val, bool raiseEvent = true)
	{
		bool flag = Value != val;
		Value = val;
		NumEditX.SetValue(val.X, raiseEvent: false);
		NumEditY.SetValue(val.Y, raiseEvent: false);
		NumEditZ.SetValue(val.Z, raiseEvent: false);
		if ((raiseEvent & flag) && ValueChanged != null)
		{
			ValueChanged(val);
		}
	}

	public void SetValue(string str, bool raiseEvent = true)
	{
		SetValue(FloatUtil.ParseVector3String(str), raiseEvent);
	}

	public string GetValueString()
	{
		return FloatUtil.GetVector3String(Value);
	}

	private void NumEditX_OnValueChanged(UIControl control)
	{
		float num = (float)NumEditX.Value;
		bool flag = Value.X != num;
		Value.X = num;
		if (flag && ValueChanged != null)
		{
			ValueChanged(Value);
		}
	}

	private void NumEditY_OnValueChanged(UIControl control)
	{
		float num = (float)NumEditY.Value;
		bool flag = Value.Y != num;
		Value.Y = num;
		if (flag && ValueChanged != null)
		{
			ValueChanged(Value);
		}
	}

	private void NumEditZ_OnValueChanged(UIControl control)
	{
		float num = (float)NumEditZ.Value;
		bool flag = Value.Z != num;
		Value.Z = num;
		if (flag && ValueChanged != null)
		{
			ValueChanged(Value);
		}
	}

	private void NumEdit_OnValueDragBegin(UIControl control)
	{
		if (ValueDrag != null)
		{
			ValueDrag(obj: true);
		}
	}

	private void NumEdit_OnValueDragEnd(UIControl control)
	{
		if (ValueDrag != null)
		{
			ValueDrag(obj: false);
		}
	}

	private void CopyButton_OnClick(UIControl control, int button)
	{
		Clipboard.SetText(GetValueString());
	}

	private void PasteButton_OnClick(UIControl control, int button)
	{
		string text = Clipboard.GetText();
		SetValue(text);
	}
}
