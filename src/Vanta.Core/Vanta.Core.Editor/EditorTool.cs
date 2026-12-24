using Vanta.Core.Engine;

namespace Vanta.Core.Editor;

public abstract class EditorTool : PlayerTool
{
	public EditorScene Editor;

	/// <summary>Whether the transform handles of the selection work while this tool is in hand.</summary>
	public virtual bool UsesGizmo => true;

	public EditorTool(EditorScene editor, string id, string name, string desc)
		: base(id, name, desc, null, null)
	{
		Editor = editor;
		CanAim = false;
		CanUseWhenMouseVisible = true;
	}

	public override void Equip(Player player)
	{
		base.Equip(player);
		Editor.SetCurrentTool(this);
	}

	public override void Unequip()
	{
		base.Unequip();
		Editor.SetCurrentTool(null);
	}

	public virtual void EditorUpdate(InputManager input, float elapsed)
	{
	}
}
