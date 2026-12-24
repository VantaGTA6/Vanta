using System;

namespace Vanta.Core.Editor;

/// <summary>An undo step that is not about the selected objects: apply(true) does the change again, apply(false) takes it back.</summary>
public sealed class EditorStateAction : EditorAction
{
	private readonly Action<bool> _apply;

	public EditorStateAction(string name, Action<bool> apply)
		: base(name)
	{
		_apply = apply ?? throw new ArgumentNullException(nameof(apply));
	}

	public override EditorUndoStateSet CreateUndoSnapshot(EditorSelection selection, bool redo) => new EditorUndoStateSet(0, 0);

	public override void ApplyUndoSnapshot(EditorScene editor, EditorSelection selection, EditorUndoStateSet states, bool redo) => _apply(redo);
}
