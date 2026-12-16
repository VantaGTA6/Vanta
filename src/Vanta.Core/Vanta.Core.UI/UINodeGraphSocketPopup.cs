namespace Vanta.Core.UI;

public class UINodeGraphSocketPopup : UIPopupMenu
{
	public UINodeGraph Graph;

	public UINodeSocket Socket;

	public UINodeGraphSocketPopup(UINodeGraph graph)
	{
		Graph = graph;
		AddItem("Disconnect", Disconnect, null, UIIcons.DeleteButton.Default);
	}

	public void Disconnect()
	{
		Graph?.RemoveConnections(Socket, canUndo: true);
	}
}
