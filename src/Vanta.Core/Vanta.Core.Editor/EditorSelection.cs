using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Core.Editor;

public class EditorSelection
{
	public EditorSelectionItem[] Items;

	public EditorSelectionItem[] ItemsBackup;

	public EditorUndoStateSet UndoStates;

	public EditorUndoStateSet RedoStates;

	public EditorAction RedoAction = EditorActions.Select;

	public EditorAction UndoAction = EditorActions.Select;

	public GizmoMode RedoGizmoMode;

	public GizmoMode UndoGizmoMode;

	public string UndoTitle;

	public Vector3 Position
	{
		get
		{
			GetTransform(out var pos, out var _, out var _);
			return pos;
		}
	}

	public Quaternion Orientation
	{
		get
		{
			if (Items == null)
			{
				return Quaternion.Identity;
			}
			if (Items.Length == 0)
			{
				return Quaternion.Identity;
			}
			return Items[0].Orientation;
		}
	}

	public Vector3 Scale
	{
		get
		{
			if (Items == null)
			{
				return Vector3.One;
			}
			if (Items.Length == 0)
			{
				return Vector3.One;
			}
			return Items[0].Scale;
		}
	}

	public Level Level
	{
		get
		{
			if (Items == null)
			{
				return null;
			}
			if (Items.Length == 0)
			{
				return null;
			}
			return Items[0].Level;
		}
	}

	public Vector3 Velocity
	{
		get
		{
			if (Items == null)
			{
				return Vector3.Zero;
			}
			if (Items.Length == 0)
			{
				return Vector3.Zero;
			}
			Vector3 zero = Vector3.Zero;
			for (int i = 0; i < Items.Length; i++)
			{
				zero += Items[i].Velocity;
			}
			return zero / Items.Length;
		}
		set
		{
			if (Items != null && Items.Length != 0)
			{
				for (int i = 0; i < Items.Length; i++)
				{
					Items[i].Velocity = value;
				}
			}
		}
	}

	public string Title
	{
		get
		{
			if (Items == null || Items.Length == 0)
			{
				return "(No selection)";
			}
			if (Items.Length == 1)
			{
				return Items[0].ToString();
			}
			return $"({Items.Length} Items)";
		}
	}

	public string UndoText => (UndoAction?.Name ?? "Select") + ": " + (UndoTitle ?? Title);

	public string RedoText => (RedoAction?.Name ?? "Select") + ": " + Title;

	public void GetTransform(out Vector3 pos, out Quaternion ori, out Vector3 sca, bool local = false)
	{
		pos = Vector3.Zero;
		ori = Quaternion.Identity;
		sca = Vector3.One;
		EditorSelectionItem[] items = Items;
		if (items == null || items.Length == 0)
		{
			return;
		}
		if (items.Length == 1)
		{
			items[0].GetTransform(out pos, out ori, out sca, local);
			return;
		}
		items[0].GetTransform(out var pos2, out ori, out sca, local);
		for (int i = 0; i < items.Length; i++)
		{
			items[i].GetTransform(out var pos3, out var _, out pos2, local);
			pos += pos3;
		}
		pos *= 1f / (float)items.Length;
	}

	public void PausePhysics(bool pause)
	{
		if (Items != null && Items.Length != 0)
		{
			int num = Items.Length;
			for (int i = 0; i < num; i++)
			{
				Items[i].PausePhysics(pause);
			}
		}
	}

	public string PreventDeleteReason()
	{
		if (Items != null)
		{
			for (int i = 0; i < Items.Length; i++)
			{
				EditorSelectionItem editorSelectionItem = Items[i];
				string text = editorSelectionItem.PreventDeleteReason();
				if (text != null)
				{
					return text;
				}
			}
		}
		return null;
	}

	public bool CanDelete()
	{
		return PreventDeleteReason() == null;
	}

	public bool Contains(BaseObject obj)
	{
		EditorSelectionItem[] items = Items;
		if (items != null)
		{
			for (int i = 0; i < items.Length; i++)
			{
				if (items[i].Object == obj)
				{
					return true;
				}
			}
		}
		return false;
	}

	public bool Contains(in EditorSelectionItem item)
	{
		EditorSelectionItem[] items = Items;
		if (items != null)
		{
			for (int i = 0; i < items.Length; i++)
			{
				if (items[i].IsSameAs(in item))
				{
					return true;
				}
			}
		}
		return false;
	}

	public bool ContainsItemOfType(EditorSelectionType type)
	{
		EditorSelectionItem[] items = Items;
		if (items != null)
		{
			for (int i = 0; i < items.Length; i++)
			{
				if (items[i].Type == type)
				{
					return true;
				}
			}
		}
		return false;
	}

	public bool ContainsItemNotOfType(EditorSelectionType type)
	{
		EditorSelectionItem[] items = Items;
		if (items != null)
		{
			for (int i = 0; i < items.Length; i++)
			{
				if (items[i].Type != type)
				{
					return true;
				}
			}
		}
		return false;
	}

	public bool ContainsMeshEditorItem()
	{
		EditorSelectionItem[] items = Items;
		if (items != null)
		{
			for (int i = 0; i < items.Length; i++)
			{
				EditorSelectionType type = items[i].Type;
				if ((uint)(type - 5) <= 2u)
				{
					return true;
				}
			}
		}
		return false;
	}

	public override string ToString()
	{
		return Title;
	}
}
