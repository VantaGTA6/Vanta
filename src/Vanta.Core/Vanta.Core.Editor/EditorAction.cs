namespace Vanta.Core.Editor;

public abstract class EditorAction
{
	public string Name;

	public EditorAction(string name)
	{
		Name = name;
	}

	public abstract EditorUndoStateSet CreateUndoSnapshot(EditorSelection selection, bool redo);

	public abstract void ApplyUndoSnapshot(EditorScene editor, EditorSelection selection, EditorUndoStateSet states, bool redo);

	protected EditorUndoStateSet CreateTransformSnapshot(EditorSelectionItem[] items)
	{
		if (items == null)
		{
			return null;
		}
		EditorUndoStateSet editorUndoStateSet = new EditorUndoStateSet(items.Length, 0);
		for (int i = 0; i < items.Length; i++)
		{
			editorUndoStateSet.Items[i].Transform = items[i].UndoTransform;
		}
		return editorUndoStateSet;
	}

	protected void ApplyTransformSnapshot(EditorSelectionItem[] items, EditorUndoStateSet states)
	{
		if (items != null && states != null && states.Items != null && states.Items.Length == items.Length)
		{
			for (int i = 0; i < items.Length; i++)
			{
				items[i].UndoTransform = states.Items[i].Transform;
			}
		}
	}
}
