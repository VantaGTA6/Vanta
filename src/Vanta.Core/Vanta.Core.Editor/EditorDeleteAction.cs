namespace Vanta.Core.Editor;

public class EditorDeleteAction : EditorAction
{
	public EditorDeleteAction()
		: base("Delete")
	{
	}

	public override EditorUndoStateSet CreateUndoSnapshot(EditorSelection selection, bool redo)
	{
		EditorSelectionItem[] array = selection?.Items;
		if (array == null)
		{
			return null;
		}
		EditorUndoStateSet editorUndoStateSet = CreateTransformSnapshot(array);
		for (int i = 0; i < array.Length; i++)
		{
			editorUndoStateSet.Items[i].InstanceData = array[i].GetInstanceData();
		}
		selection.ItemsBackup = array;
		return editorUndoStateSet;
	}

	public override void ApplyUndoSnapshot(EditorScene editor, EditorSelection selection, EditorUndoStateSet states, bool redo)
	{
		if (selection != null)
		{
			if (!redo)
			{
				selection.Items = selection.ItemsBackup;
			}
			editor.DeleteProc(selection, !redo, !redo);
			if (redo)
			{
				selection.Items = null;
			}
		}
	}
}
