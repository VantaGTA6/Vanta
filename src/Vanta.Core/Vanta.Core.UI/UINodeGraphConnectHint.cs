using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UINodeGraphConnectHint : UIToolTip
{
	public UIControl Icon;

	public UINodeGraphConnectHint()
	{
		Text.TextOffset = new Vector2(20f, 1f);
		Icon = new UIControl();
		Icon.SetDesignSize(14f, 14f);
		Icon.SetDesignPosition(3f, 5f);
		Icon.DrawBacking = true;
		Icon.TextureMode = UITextureMode.DistanceField;
		Icon.BackColour = ColourF.White;
		Add(Icon);
	}

	public void ShowNewNodeHint(UICanvas canvas)
	{
		Icon.Texture = UIIcons.NodeSocket.Unconnected;
		Icon.BackColour = new ColourF(0.5f, 0.5f, 0.5f, 1f);
		SetToolTipText("Create a new node...");
		ShowToolTip(canvas);
	}

	public void ShowDisconnectHint(UICanvas canvas, UINodeSocket socket)
	{
		Icon.Texture = UIIcons.DeleteButton.Default;
		Icon.BackColour = new ColourF(0.5f, 0.5f, 0.5f, 1f);
		string empty = string.Empty;
		if (socket.IsInput)
		{
			UINode uINode = socket?.Node;
			if (uINode == null)
			{
				return;
			}
			UINodeSocket uINodeSocket = socket.InputConnection?.Source;
			UINode uINode2 = uINodeSocket?.Node;
			if (uINode2 == null)
			{
				return;
			}
			string text = uINode2.Title ?? uINodeSocket.Type.ToString();
			string text2 = socket.Name ?? uINode.Title;
			empty = "Disconnect " + text + " from " + text2;
		}
		else
		{
			UINode uINode3 = socket?.Node;
			if (uINode3 == null)
			{
				return;
			}
			string text3 = uINode3.Title ?? socket.Type.ToString();
			UINodeConnection[] outputConnections = socket.OutputConnections;
			if (outputConnections == null || outputConnections.Length == 0)
			{
				return;
			}
			if (outputConnections.Length == 1)
			{
				UINodeSocket destination = outputConnections[0].Destination;
				UINode uINode4 = destination?.Node;
				if (uINode4 == null)
				{
					return;
				}
				string text4 = destination.Name ?? uINode4.Title;
				empty = "Disconnect " + text3 + " from " + text4;
			}
			else
			{
				empty = $"Disconnect {text3} from {outputConnections.Length} sockets";
			}
		}
		SetToolTipText(empty);
		ShowToolTip(canvas);
	}

	public void ShowConnectHint(UICanvas canvas, bool connectionOk, string message)
	{
		Icon.Texture = (connectionOk ? UIIcons.CheckMark.Default : UIIcons.DeleteButton.Default);
		Icon.BackColour = (connectionOk ? new ColourF(0f, 1f, 0f, 1f) : new ColourF(1f, 0f, 0f, 1f));
		SetToolTipText(message);
		ShowToolTip(canvas);
	}
}
