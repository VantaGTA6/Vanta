using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorUI : UIControl
{
	public EditorScene Editor;

	public EditorSidebar Sidebar;

	public EditorBackgroundUI Background;

	public EditorHoverText HoverText;

	public EditorMarkersDisplay MarkersDisplay;

	public EditorUI(EditorScene editor)
	{
		SetDesignSize(1920f, 1080f);
		Anchor = UIAnchor.All;
		SortOrder = 100;
		Editor = editor;
		Editor.AddUIControl(this);
		Background = new EditorBackgroundUI(Editor);
		Editor.AddUIControl(Background);
		MarkersDisplay = new EditorMarkersDisplay(Editor);
		Background.Add(MarkersDisplay);
		HoverText = new EditorHoverText(Editor);
		Background.Add(HoverText);
		Sidebar = new EditorSidebar(this);
	}

	public void EditorUpdate(InputManager input, float elapsed)
	{
	}
}
