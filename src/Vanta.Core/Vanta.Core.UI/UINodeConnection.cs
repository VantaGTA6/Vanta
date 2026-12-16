using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UINodeConnection : UISpline
{
	public UINodeSocket Source;

	public UINodeSocket Destination;

	public UINodeConnection(UINodeSocket source, UINodeSocket destination)
	{
		Source = source;
		Destination = destination;
		UpdateConnectionLine();
		BackColour = new ColourF(0.5f, 0.5f, 0.5f, 1f);
	}

	public void UpdateConnectionLine(Vector2 previewPos = default(Vector2))
	{
		Vector2 targetPos = (Source?.ConnectionPoint ?? previewPos).Round();
		Vector2 p = (Destination?.ConnectionPoint ?? previewPos).Round() - targetPos;
		Vector2 p2 = new Vector2(p.X * 0.5f, 0f);
		SetControlPoints(in targetPos, default(Vector2), in p2, new Vector2(p2.X, p.Y), in p);
	}

	public void UpdateColours()
	{
		UINodeSocket uINodeSocket = Source ?? Destination;
		UINodeGraph uINodeGraph = uINodeSocket?.Node?.Graph;
		if (uINodeGraph != null && uINodeGraph.ParamTypesDict.TryGetValue(uINodeSocket.Type, out var value))
		{
			BackColour = value.Colour;
		}
	}
}
