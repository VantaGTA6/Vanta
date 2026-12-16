using System.Collections.Generic;
using System.ComponentModel;
using Vanta.Core.Editor;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class BaseObject
{
	public int Index = -1;

	public Dictionary<string, (BaseField, BaseValue)> UserFields;

	public virtual string Name { get; set; }

	public bool Enabled { get; set; } = true;

	public FilePack FilePack { get; set; }

	public int Index_ => Index;

	public virtual void SetName(string name)
	{
		Name = name;
	}

	public virtual void SetEnabled(bool enabled)
	{
		Enabled = enabled;
	}

	public virtual UIControl GetEditorUI(EditorScene editor)
	{
		return null;
	}

	public virtual BaseObject GetContainer()
	{
		return null;
	}

	public virtual BaseField[] GetFields()
	{
		return null;
	}

	public virtual BaseAction[] GetActions()
	{
		return null;
	}

	public virtual BaseObject[] GetChildObjects()
	{
		return null;
	}

	public virtual BaseCreateType[] GetCreateTypes()
	{
		return null;
	}

	public virtual BaseObject CreateObject(in BaseCreateArgs args)
	{
		return null;
	}

	public virtual void InsertObject(BaseObject obj)
	{
	}

	public virtual void DeleteObject(BaseObject obj)
	{
	}

	public virtual void DeleteInstances(int[] ids)
	{
	}

	public virtual int[] CreateInstances(BaseCreateArgs[] args)
	{
		return null;
	}

	public virtual void GetFieldValue(BaseField field, out BaseValue value)
	{
		if (field is DataBagBaseField dataBagBaseField)
		{
			dataBagBaseField.GetValue(out value);
			return;
		}
		value = default;
		string text = field?.Name;
		if (!string.IsNullOrEmpty(text) && UserFields != null && UserFields.TryGetValue(text, out var value2))
		{
			value = value2.Item2;
		}
	}

	public virtual void SetFieldValue(BaseField field, in BaseValue value)
	{
		if (field is DataBagBaseField dataBagBaseField)
		{
			dataBagBaseField.SetValue(in value);
			return;
		}
		string text = field?.Name;
		if (!string.IsNullOrEmpty(text))
		{
			if (UserFields == null)
			{
				UserFields = new Dictionary<string, (BaseField, BaseValue)>();
			}
			UserFields[text] = (field, value);
		}
	}

	public BaseField GetUserField(string name)
	{
		if (UserFields == null)
		{
			return null;
		}
		if (!UserFields.TryGetValue(name, out var value))
		{
			return null;
		}
		return value.Item1;
	}

	public BaseField[] GetUserFields()
	{
		if (UserFields == null)
		{
			return null;
		}
		BaseField[] array = new BaseField[UserFields.Count];
		int num = 0;
		foreach (KeyValuePair<string, (BaseField, BaseValue)> userField in UserFields)
		{
			array[num] = userField.Value.Item1;
			num++;
		}
		return array;
	}

	public BaseField GetField(string name)
	{
		return FindBaseField(name) ?? GetUserField(name);
	}

	public BaseField FindBaseField(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return null;
		}
		BaseField[] fields = GetFields();
		if (fields == null)
		{
			return null;
		}
		BaseField[] array = fields;
		foreach (BaseField baseField in array)
		{
			if (baseField != null && baseField.Name == name)
			{
				return baseField;
			}
		}
		return null;
	}

	public void GetFieldValue(string name, out BaseValue value)
	{
		BaseField field = GetField(name);
		if (field == null)
		{
			value = default;
		}
		else
		{
			GetFieldValue(field, out value);
		}
	}

	public void SetFieldValue(string name, in BaseValue value)
	{
		BaseField field = GetField(name);
		if (field != null)
		{
			SetFieldValue(field, in value);
		}
	}

	public virtual FilePack GetProjectFilePack()
	{
		return FilePack;
	}

	public virtual FilePack[] GetExtraFilePacks()
	{
		return null;
	}

	public virtual void ApplyTransforms()
	{
	}

	public virtual void PreSaveUpdate()
	{
	}

	public override string ToString()
	{
		return Name ?? base.ToString();
	}
}
