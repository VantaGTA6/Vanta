namespace Vanta.Core.Editor;

public class EditorTransformAction : EditorAction
{
	public EditorTransformAction(string name)
		: base(name)
	{
	}

	public override EditorUndoStateSet CreateUndoSnapshot(EditorSelection selection, bool redo)
	{
		return CreateTransformSnapshot(selection?.Items);
	}

	public override void ApplyUndoSnapshot(EditorScene editor, EditorSelection selection, EditorUndoStateSet states, bool redo)
	{
		ApplyTransformSnapshot(selection?.Items, states);
	}
}
