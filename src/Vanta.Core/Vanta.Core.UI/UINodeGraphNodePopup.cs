namespace Vanta.Core.UI;

public class UINodeGraphNodePopup : UIPopupMenu
{
	public UINodeGraphNodePopup(UINodeGraph graph)
	{
		AddItem("Undo", graph.Undo, "Ctrl+Z");
		AddItem("Redo", graph.Redo, "Ctrl+Y");
		AddSeparator();
		AddItem("Cut", graph.Cut, "Ctrl+X", UIIcons.CutButton.Default);
		AddItem("Copy", graph.Copy, "Ctrl+C", UIIcons.CopyButton.Default);
		AddItem("Paste", graph.Paste, "Ctrl+V", UIIcons.PasteButton.Default);
		AddItem("Duplicate", graph.DuplicateSelection, "Ctrl+D");
		AddSeparator();
		AddItem("Delete", graph.DeleteSelection, "Del", UIIcons.DeleteButton.Default);
	}
}
