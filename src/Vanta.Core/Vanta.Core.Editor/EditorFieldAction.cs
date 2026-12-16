using Vanta.Core.Engine;

namespace Vanta.Core.Editor;

public class EditorFieldAction : EditorAction
{
	public string FieldName;

	public EditorFieldAction(string fieldName)
		: base("Set " + fieldName)
	{
		FieldName = fieldName;
	}

	public override EditorUndoStateSet CreateUndoSnapshot(EditorSelection selection, bool redo)
	{
		EditorSelectionItem[] array = selection?.Items;
		if (array == null)
		{
			return null;
		}
		EditorUndoStateSet editorUndoStateSet = new EditorUndoStateSet(0, array.Length);
		for (int i = 0; i < array.Length; i++)
		{
			BaseObject baseObject = array[i].Object;
			if (baseObject != null)
			{
				baseObject.GetFieldValue(FieldName, out var value);
				editorUndoStateSet.FieldItems[i].ObjectField = value;
			}
		}
		return editorUndoStateSet;
	}

	public override void ApplyUndoSnapshot(EditorScene editor, EditorSelection selection, EditorUndoStateSet states, bool redo)
	{
		EditorSelectionItem[] array = selection?.Items;
		if (array != null && states != null && states.FieldItems != null && states.FieldItems.Length == array.Length)
		{
			for (int i = 0; i < array.Length; i++)
			{
				array[i].Object?.SetFieldValue(FieldName, in states.FieldItems[i].ObjectField);
			}
		}
	}
}
