using System.Numerics;

namespace Vanta.Core.UI;

public class UINodeGraphUndoStep
{
	public string Type;

	public UINode[] AddedNodes;

	public UINode[] RemovedNodes;

	public UINode[] SelectedNodes;

	public (UINode, Vector2)[] MovedNodes;

	public UINodeConnection[] AddedConnections;

	public UINodeConnection[] RemovedConnections;
}
