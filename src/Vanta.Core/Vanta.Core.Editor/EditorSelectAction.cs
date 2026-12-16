namespace Vanta.Core.Editor;

public class EditorSelectAction : EditorAction
{
	public EditorSelectAction()
		: base("Select")
	{
	}

	public override EditorUndoStateSet CreateUndoSnapshot(EditorSelection selection, bool redo)
	{
		return null;
	}

	public override void ApplyUndoSnapshot(EditorScene editor, EditorSelection selection, EditorUndoStateSet states, bool redo)
	{
	}
}
