namespace Vanta.Core.Editor;

public class EditorUndoStateSet
{
	public EditorUndoState[] Items;

	public EditorUndoFieldState[] FieldItems;

	public MeshEditorUndoStateSet MeshStates;

	public int Length => Items.Length;

	public EditorUndoStateSet(int itemCount, int fieldItemCount)
	{
		if (itemCount > 0)
		{
			Items = new EditorUndoState[itemCount];
		}
		if (fieldItemCount > 0)
		{
			FieldItems = new EditorUndoFieldState[fieldItemCount];
		}
	}
}
