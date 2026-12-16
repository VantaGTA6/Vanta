using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorHoverText : UIText
{
	public EditorScene Editor;

	public EditorSelectionItem HoverItem;

	public EditorHoverText(EditorScene editor)
	{
		Editor = editor;
		Visible = false;
		TextAutoSize = true;
		TextShadow = true;
		NeedsRenderSync = true;
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		EditorScene editor = Editor;
		if (editor == null)
		{
			return;
		}
		string text = EditorScene.HoverNameLabelSetting.GetString();
		if (!string.IsNullOrEmpty(text) && editor.HoveredItem.Entity != null)
		{
			EditorSelectionItem item = editor.HoveredItem;
			if (!HoverItem.IsSameAs(in item))
			{
				SetText(item.ToString());
				Visible = true;
				HoverItem = item;
			}
			Vector3 size = Size;
			Vector2 vector = Canvas.MousePosition;
			InputManager currentInputManager = editor.CurrentInputManager;
			if (currentInputManager != null && !currentInputManager.MouseCursorVisible)
			{
				Vector3 size2 = Canvas.Control.Size;
				vector = new Vector2(size2.X, size2.Y) * 0.5f;
			}
			float num = 30f;
			if (text == "Above")
			{
				num = 0f - num;
			}
			SetPosition(new Vector3(vector.X - size.X * 0.5f, vector.Y + num, 0.1f));
		}
		else if (Visible)
		{
			HoverItem = default;
			Visible = false;
		}
	}
}
