using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIBorder : UIControl
{
	public UIControl BorderT;

	public UIControl BorderB;

	public UIControl BorderL;

	public UIControl BorderR;

	public ColourF BorderColour = ColourF.White;

	public float BorderThickness = 2f;

	public UIBorder(Vector2 designSize, float thickness = 2f)
	{
		SetDesignSize(designSize.X, designSize.Y);
		BorderThickness = thickness;
		BorderT = new UIControl();
		BorderB = new UIControl();
		BorderL = new UIControl();
		BorderR = new UIControl();
		BorderT.DrawBacking = true;
		BorderB.DrawBacking = true;
		BorderL.DrawBacking = true;
		BorderR.DrawBacking = true;
		BorderT.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		BorderB.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Bottom;
		BorderL.Anchor = UIAnchor.Left | UIAnchor.Top | UIAnchor.Bottom;
		BorderR.Anchor = UIAnchor.Right | UIAnchor.Top | UIAnchor.Bottom;
		BorderT.SetDesignSize(designSize.X, thickness);
		BorderB.SetDesignSize(designSize.X, thickness);
		BorderL.SetDesignSize(thickness, designSize.Y - thickness * 2f);
		BorderR.SetDesignSize(thickness, designSize.Y - thickness * 2f);
		BorderB.SetDesignPosition(0f, designSize.Y - thickness);
		BorderL.SetDesignPosition(0f, thickness);
		BorderR.SetDesignPosition(designSize.X - thickness, thickness);
		Add(BorderT);
		Add(BorderB);
		Add(BorderL);
		Add(BorderR);
	}

	public void SetBorderColour(in ColourF colour)
	{
		BorderColour = colour;
		BorderT.BackColour = colour;
		BorderB.BackColour = colour;
		BorderL.BackColour = colour;
		BorderR.BackColour = colour;
	}
}
