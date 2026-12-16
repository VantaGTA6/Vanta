using System;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.UI;

public class UIFieldQuatEdit : UIField
{
	public UINumEdit NumEditEX;

	public UINumEdit NumEditEY;

	public UINumEdit NumEditEZ;

	public UINumEdit NumEditQX;

	public UINumEdit NumEditQY;

	public UINumEdit NumEditQZ;

	public UINumEdit NumEditQW;

	public UIDropdown TypeDropdown;

	public UIButton CopyButton;

	public UIButton PasteButton;

	public Quaternion Value;

	public Vector3 ValueEul;

	public Action<Quaternion> ValueChanged;

	public Action<bool> ValueDrag;

	public int EulerRoundingDigits = 3;

	private bool IsQuaternion => TypeDropdown.SelectedText == "Quaternion";

	public UIFieldQuatEdit(string name, Quaternion defaultVal)
		: base(name + ":", textOnly: true)
	{
		OuterHeight = 120;
		ControlLeft = SidePadding;
		ControlWidth = OuterWidth - SidePadding * 2;
		SetDesignSize(OuterWidth, OuterHeight);
		Vector3 eulerAnglesDeg = QuaternionExt.GetEulerAnglesDeg(in defaultVal);
		NumEditEX = AddNumEdit("X", (decimal)eulerAnglesDeg.X, " °");
		NumEditEY = AddNumEdit("Y", (decimal)eulerAnglesDeg.Y, " °");
		NumEditEZ = AddNumEdit("Z", (decimal)eulerAnglesDeg.Z, " °");
		NumEditEX.Increment = 1m;
		NumEditEY.Increment = 1m;
		NumEditEZ.Increment = 1m;
		NumEditEX.OnValueChanged += NumEditEX_OnValueChanged;
		NumEditEY.OnValueChanged += NumEditEY_OnValueChanged;
		NumEditEZ.OnValueChanged += NumEditEZ_OnValueChanged;
		NumEditEX.OnValueDragBegin += NumEdit_OnValueDragBegin;
		NumEditEY.OnValueDragBegin += NumEdit_OnValueDragBegin;
		NumEditEZ.OnValueDragBegin += NumEdit_OnValueDragBegin;
		NumEditEX.OnValueDragEnd += NumEdit_OnValueDragEnd;
		NumEditEY.OnValueDragEnd += NumEdit_OnValueDragEnd;
		NumEditEZ.OnValueDragEnd += NumEdit_OnValueDragEnd;
		NumEditQX = AddNumEdit("X", (decimal)defaultVal.X, null);
		NumEditQY = AddNumEdit("Y", (decimal)defaultVal.Y, null);
		NumEditQZ = AddNumEdit("Z", (decimal)defaultVal.Z, null);
		NumEditQW = AddNumEdit("W", (decimal)defaultVal.W, null);
		NumEditQX.SetMinMax(-1m, 1m);
		NumEditQY.SetMinMax(-1m, 1m);
		NumEditQZ.SetMinMax(-1m, 1m);
		NumEditQW.SetMinMax(-1m, 1m);
		NumEditQX.OnValueChanged += NumEditQX_OnValueChanged;
		NumEditQY.OnValueChanged += NumEditQY_OnValueChanged;
		NumEditQZ.OnValueChanged += NumEditQZ_OnValueChanged;
		NumEditQW.OnValueChanged += NumEditQW_OnValueChanged;
		NumEditQX.OnValueDragBegin += NumEdit_OnValueDragBegin;
		NumEditQY.OnValueDragBegin += NumEdit_OnValueDragBegin;
		NumEditQZ.OnValueDragBegin += NumEdit_OnValueDragBegin;
		NumEditQW.OnValueDragBegin += NumEdit_OnValueDragBegin;
		NumEditQX.OnValueDragEnd += NumEdit_OnValueDragEnd;
		NumEditQY.OnValueDragEnd += NumEdit_OnValueDragEnd;
		NumEditQZ.OnValueDragEnd += NumEdit_OnValueDragEnd;
		NumEditQW.OnValueDragEnd += NumEdit_OnValueDragEnd;
		NumEditQX.Visible = false;
		NumEditQY.Visible = false;
		NumEditQZ.Visible = false;
		NumEditQW.Visible = false;
		NumEditEX.NextNumEdit = NumEditEY;
		NumEditEY.NextNumEdit = NumEditEZ;
		NumEditQX.NextNumEdit = NumEditQY;
		NumEditQY.NextNumEdit = NumEditQZ;
		NumEditQZ.NextNumEdit = NumEditQW;
		TypeDropdown = AddDropdown(false, "Euler XYZ", "Quaternion");
		TypeDropdown.SelectItem("Euler XYZ");
		TypeDropdown.OnSelectedItemChanged += TypeDropdown_OnSelectedItemChanged;
		CopyButton = AddIconButton(UIIcons.CopyButton.Default, OuterWidth - 45, 4f, "Copy " + name);
		PasteButton = AddIconButton(UIIcons.PasteButton.Default, OuterWidth - 25, 4f, "Paste " + name);
		CopyButton.OnClick += CopyButton_OnClick;
		PasteButton.OnClick += PasteButton_OnClick;
		LayoutControls();
	}

	public void SetValue(in Quaternion val, bool raiseEvent = true)
	{
		bool flag = Value != val;
		Value = val;
		NumEditQX.SetValue(val.X, raiseEvent: false);
		NumEditQY.SetValue(val.Y, raiseEvent: false);
		NumEditQZ.SetValue(val.Z, raiseEvent: false);
		NumEditQW.SetValue(val.W, raiseEvent: false);
		UpdateEulerFromQuaternion(raiseEvent & flag);
	}

	public void SetValue(in Vector3 eul, bool raiseEvent = true)
	{
		bool flag = ValueEul != eul;
		ValueEul = eul;
		NumEditEX.SetValue(eul.X, raiseEvent: false);
		NumEditEY.SetValue(eul.Y, raiseEvent: false);
		NumEditEZ.SetValue(eul.Z, raiseEvent: false);
		UpdateQuaternionFromEuler(raiseEvent & flag);
	}

	public void SetValue(string str, bool quat, bool raiseEvent = true)
	{
		if (quat)
		{
			SetValue(FloatUtil.ParseQuaternionString(str), raiseEvent);
		}
		else
		{
			SetValue(FloatUtil.ParseVector3String(str), raiseEvent);
		}
	}

	public string GetValueString(bool quat)
	{
		if (quat)
		{
			return FloatUtil.GetQuaternionString(Value);
		}
		return FloatUtil.GetVector3String(ValueEul);
	}

	private void UpdateEulerFromQuaternion(bool raiseEvent)
	{
		Vector3 vector = (ValueEul = QuaternionExt.GetEulerAnglesDeg(in Value));
		NumEditEX.SetValue(MathF.Round(vector.X, EulerRoundingDigits), raiseEvent: false);
		NumEditEY.SetValue(MathF.Round(vector.Y, EulerRoundingDigits), raiseEvent: false);
		NumEditEZ.SetValue(MathF.Round(vector.Z, EulerRoundingDigits), raiseEvent: false);
		if (raiseEvent && ValueChanged != null)
		{
			ValueChanged(Value);
		}
	}

	private void UpdateQuaternionFromEuler(bool raiseEvent)
	{
		Quaternion quaternion = (Value = QuaternionExt.CreateFromEulerAnglesDeg(in ValueEul));
		NumEditQX.SetValue(quaternion.X, raiseEvent: false);
		NumEditQY.SetValue(quaternion.Y, raiseEvent: false);
		NumEditQZ.SetValue(quaternion.Z, raiseEvent: false);
		NumEditQW.SetValue(quaternion.W, raiseEvent: false);
		if (raiseEvent && ValueChanged != null)
		{
			ValueChanged(Value);
		}
	}

	private void UpdateQuaternionAxis(int axis, bool raiseEvent)
	{
		Quaternion quaternion = (Value = QuaternionExt.NormalizePreserveAxis(in Value, axis));
		if (axis != 0)
		{
			NumEditQX.SetValue(quaternion.X, raiseEvent: false);
		}
		if (axis != 1)
		{
			NumEditQY.SetValue(quaternion.Y, raiseEvent: false);
		}
		if (axis != 2)
		{
			NumEditQZ.SetValue(quaternion.Z, raiseEvent: false);
		}
		if (axis != 3)
		{
			NumEditQW.SetValue(quaternion.W, raiseEvent: false);
		}
		UpdateEulerFromQuaternion(raiseEvent);
	}

	private void NumEditEX_OnValueChanged(UIControl control)
	{
		float num = (float)NumEditEX.Value;
		bool raiseEvent = ValueEul.X != num;
		ValueEul.X = num;
		UpdateQuaternionFromEuler(raiseEvent);
	}

	private void NumEditEY_OnValueChanged(UIControl control)
	{
		float num = (float)NumEditEY.Value;
		bool raiseEvent = ValueEul.Y != num;
		ValueEul.Y = num;
		UpdateQuaternionFromEuler(raiseEvent);
	}

	private void NumEditEZ_OnValueChanged(UIControl control)
	{
		float num = (float)NumEditEZ.Value;
		bool raiseEvent = ValueEul.Z != num;
		ValueEul.Z = num;
		UpdateQuaternionFromEuler(raiseEvent);
	}

	private void NumEditQX_OnValueChanged(UIControl control)
	{
		float num = (float)NumEditQX.Value;
		bool raiseEvent = Value.X != num;
		Value.X = num;
		UpdateQuaternionAxis(0, raiseEvent);
	}

	private void NumEditQY_OnValueChanged(UIControl control)
	{
		float num = (float)NumEditQY.Value;
		bool raiseEvent = Value.Y != num;
		Value.Y = num;
		UpdateQuaternionAxis(1, raiseEvent);
	}

	private void NumEditQZ_OnValueChanged(UIControl control)
	{
		float num = (float)NumEditQZ.Value;
		bool raiseEvent = Value.Z != num;
		Value.Z = num;
		UpdateQuaternionAxis(2, raiseEvent);
	}

	private void NumEditQW_OnValueChanged(UIControl control)
	{
		float num = (float)NumEditQW.Value;
		bool raiseEvent = Value.W != num;
		Value.W = num;
		UpdateQuaternionAxis(3, raiseEvent);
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

	public void LayoutControls()
	{
		bool isQuaternion = IsQuaternion;
		bool visible = !isQuaternion;
		NumEditEX.SetDesignPosition(ControlLeft, 25f);
		NumEditEY.SetDesignPosition(ControlLeft, 50f);
		NumEditEZ.SetDesignPosition(ControlLeft, 75f);
		NumEditQX.SetDesignPosition(ControlLeft, 25f);
		NumEditQY.SetDesignPosition(ControlLeft, 50f);
		NumEditQZ.SetDesignPosition(ControlLeft, 75f);
		NumEditQW.SetDesignPosition(ControlLeft, 100f);
		TypeDropdown.SetDesignPosition(ControlLeft, isQuaternion ? 125 : 100);
		NumEditEX.Visible = visible;
		NumEditEY.Visible = visible;
		NumEditEZ.Visible = visible;
		NumEditQX.Visible = isQuaternion;
		NumEditQY.Visible = isQuaternion;
		NumEditQZ.Visible = isQuaternion;
		NumEditQW.Visible = isQuaternion;
		SetOuterHeight(isQuaternion ? 145 : 120);
	}

	private void TypeDropdown_OnSelectedItemChanged(UIControl control)
	{
		LayoutControls();
	}

	private void CopyButton_OnClick(UIControl control, int button)
	{
		Clipboard.SetText(GetValueString(IsQuaternion));
	}

	private void PasteButton_OnClick(UIControl control, int button)
	{
		string text = Clipboard.GetText();
		SetValue(text, IsQuaternion);
	}
}
