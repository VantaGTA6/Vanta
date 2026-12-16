namespace Vanta.Core.Editor;

public class EditorRenameAction : EditorAction
{
	public EditorRenameAction()
		: base("Rename")
	{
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
			editorUndoStateSet.FieldItems[i].ObjectName = array[i].Object?.Name;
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
				array[i].Object?.SetName(states.FieldItems[i].ObjectName);
			}
		}
	}
}
