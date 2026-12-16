namespace Vanta.Core.Editor;

public class EditorCreateAction : EditorAction
{
	public EditorCreateAction()
		: base("Create")
	{
	}

	public override EditorUndoStateSet CreateUndoSnapshot(EditorSelection selection, bool redo)
	{
		return CreateTransformSnapshot(selection?.Items);
	}

	public override void ApplyUndoSnapshot(EditorScene editor, EditorSelection selection, EditorUndoStateSet states, bool redo)
	{
		editor.DeleteProc(selection, redo, !redo);
	}
}
