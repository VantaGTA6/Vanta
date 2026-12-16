using System.Numerics;
using Vanta.Core.Editor;
using Vanta.Core.Engine;

namespace Vanta.Core.UI;

public class UIFieldBaseObject : UIFlowbox
{
	public BaseObject Object;

	public EditorScene Editor;

	public UIFieldBaseObject(BaseObject obj, bool showHeader = true, EditorScene editor = null)
	{
		Object = obj;
		Editor = editor;
		FlowSpacing = new Vector2(0f, 5f);
		if (obj != null)
		{
			if (showHeader)
			{
				AddHeader(obj);
			}
			BaseAction[] actions = obj.GetActions();
			if (actions != null)
			{
				BaseAction[] array = actions;
				foreach (BaseAction action in array)
				{
					AddAction(action, obj);
				}
			}
			BaseField[] fields = obj.GetFields();
			if (fields != null)
			{
				BaseField[] array2 = fields;
				foreach (BaseField field in array2)
				{
					AddField(field, obj);
				}
			}
			BaseField[] userFields = obj.GetUserFields();
			if (userFields != null)
			{
				BaseField[] array2 = userFields;
				foreach (BaseField field2 in array2)
				{
					AddField(field2, obj);
				}
			}
		}
		DoFlowLayout();
	}

	private void AddHeader(BaseObject obj)
	{
		UIFieldTextEdit uIFieldTextEdit = new UIFieldTextEdit("Name", obj.Name);
		if (Editor != null)
		{
			uIFieldTextEdit.TextChangedDelayed = SetNameValue;
		}
		else
		{
			uIFieldTextEdit.TextChanged = SetNameValue;
		}
		Add(uIFieldTextEdit);
	}

	private void AddAction(BaseAction action, BaseObject obj)
	{
	}

	private void AddField(BaseField field, BaseObject obj)
	{
		if (field != null)
		{
			switch (field.Type)
			{
			case BaseFieldType.String:
				AddFieldString(field, obj);
				break;
			case BaseFieldType.Object:
				AddFieldObject(field, obj);
				break;
			case BaseFieldType.ObjectArray:
				AddFieldObjectArray(field, obj);
				break;
			case BaseFieldType.Integer:
				AddFieldInteger(field, obj);
				break;
			case BaseFieldType.Boolean:
				AddFieldBoolean(field, obj);
				break;
			case BaseFieldType.Float:
				AddFieldFloat(field, obj);
				break;
			case BaseFieldType.Vector2:
				AddFieldVector2(field, obj);
				break;
			case BaseFieldType.Vector3:
				AddFieldVector3(field, obj);
				break;
			case BaseFieldType.Vector4:
				AddFieldVector4(field, obj);
				break;
			}
		}
	}

	private void AddFieldString(BaseField field, BaseObject obj)
	{
		obj.GetFieldValue(field, out var value);
		if (field.MultiChoice)
		{
			UIFieldCheckList uIFieldCheckList = new UIFieldCheckList(field.Name, value.String, field.Options);
			uIFieldCheckList.ValueChanged = (string v) =>
			{
				SetFieldValue(field, new BaseValue(v));
			};
			Add(uIFieldCheckList);
			return;
		}
		if (field.Options != null)
		{
			UIFieldChoicebox uIFieldChoicebox = new UIFieldChoicebox(field.Name, value.String, field.Options);
			uIFieldChoicebox.ChoiceChanged = (string v) =>
			{
				SetFieldValue(field, new BaseValue(v));
			};
			Add(uIFieldChoicebox);
			return;
		}
		UIFieldTextEdit uIFieldTextEdit = new UIFieldTextEdit(field.Name, value.String);
		if (Editor != null)
		{
			uIFieldTextEdit.TextChangedDelayed = (string v) =>
			{
				SetFieldValue(field, new BaseValue(v));
			};
		}
		else
		{
			uIFieldTextEdit.TextChanged = (string v) =>
			{
				SetFieldValue(field, new BaseValue(v));
			};
		}
		Add(uIFieldTextEdit);
	}

	private void AddFieldObject(BaseField field, BaseObject obj)
	{
	}

	private void AddFieldObjectArray(BaseField field, BaseObject obj)
	{
		obj.GetFieldValue(field, out var value);
		BaseObject[] baseObjectArray = value.BaseObjectArray;
		if (baseObjectArray != null)
		{
			UIFieldBaseObjectArray child = new UIFieldBaseObjectArray(field.Name, baseObjectArray);
			Add(child);
		}
	}

	private void AddFieldInteger(BaseField field, BaseObject obj)
	{
		obj.GetFieldValue(field, out var value);
		UIFieldNumEdit numEdit = new UIFieldNumEdit(field.Name, value.Long, field.UnitsText, embedFieldName: false, 0);
		numEdit.SetMinMax(field.MinValue, field.MaxValue);
		numEdit.RaiseNumChangedAfterDrag = Editor != null;
		numEdit.NumChanged = (decimal d) =>
		{
			SetFieldValue(field, new BaseValue((long)d), numEdit.ValueDragging);
		};
		Add(numEdit);
	}

	private void AddFieldBoolean(BaseField field, BaseObject obj)
	{
		obj.GetFieldValue(field, out var value);
		UIFieldCheckbox uIFieldCheckbox = new UIFieldCheckbox(" ", value.Bool, field.Name);
		uIFieldCheckbox.CheckedChanged = (bool b) =>
		{
			SetFieldValue(field, new BaseValue(b));
		};
		Add(uIFieldCheckbox);
	}

	private void AddFieldFloat(BaseField field, BaseObject obj)
	{
		obj.GetFieldValue(field, out var value);
		UIFieldNumEdit numEdit = new UIFieldNumEdit(field.Name, (decimal)value.Float, field.UnitsText, embedFieldName: false, field.DecimalPlaces);
		numEdit.SetMinMax(field.MinValue, field.MaxValue);
		numEdit.RaiseNumChangedAfterDrag = Editor != null;
		numEdit.NumChanged = (decimal d) =>
		{
			SetFieldValue(field, new BaseValue((float)d), numEdit.ValueDragging);
		};
		Add(numEdit);
	}

	private void AddFieldVector2(BaseField field, BaseObject obj)
	{
		obj.GetFieldValue(field, out var value);
		UIFieldVec2Text uIFieldVec2Text = new UIFieldVec2Text(field.Name, value.Vec2, field.DecimalPlaces);
		if (Editor != null)
		{
			uIFieldVec2Text.ValueChangedDelayed = (Vector2 v) =>
			{
				SetFieldValue(field, new BaseValue(in v));
			};
		}
		else
		{
			uIFieldVec2Text.ValueChanged = (Vector2 v) =>
			{
				SetFieldValue(field, new BaseValue(in v));
			};
		}
		Add(uIFieldVec2Text);
	}

	private void AddFieldVector3(BaseField field, BaseObject obj)
	{
		obj.GetFieldValue(field, out var value);
		UIFieldVec3Text uIFieldVec3Text = new UIFieldVec3Text(field.Name, value.Vec3, field.DecimalPlaces);
		if (Editor != null)
		{
			uIFieldVec3Text.ValueChangedDelayed = (Vector3 v) =>
			{
				SetFieldValue(field, new BaseValue(in v));
			};
		}
		else
		{
			uIFieldVec3Text.ValueChanged = (Vector3 v) =>
			{
				SetFieldValue(field, new BaseValue(in v));
			};
		}
		Add(uIFieldVec3Text);
	}

	private void AddFieldVector4(BaseField field, BaseObject obj)
	{
		obj.GetFieldValue(field, out var value);
		UIFieldVec4Text uIFieldVec4Text = new UIFieldVec4Text(field.Name, value.Vec4, field.DecimalPlaces);
		if (Editor != null)
		{
			uIFieldVec4Text.ValueChangedDelayed = (Vector4 v) =>
			{
				SetFieldValue(field, new BaseValue(in v));
			};
		}
		else
		{
			uIFieldVec4Text.ValueChanged = (Vector4 v) =>
			{
				SetFieldValue(field, new BaseValue(in v));
			};
		}
		Add(uIFieldVec4Text);
	}

	private void SetNameValue(string name)
	{
		if (Editor != null)
		{
			Editor.SelectionSetNameValue(Object, name);
		}
		else
		{
			Object.SetName(name);
		}
	}

	private void SetFieldValue(BaseField field, in BaseValue value, bool dragging = false)
	{
		if (Editor != null)
		{
			if (!dragging)
			{
				Editor.SelectionSetFieldValue(Object, field, in value);
			}
		}
		else
		{
			Object.SetFieldValue(field, in value);
		}
	}
}
