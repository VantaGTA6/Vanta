using Vanta.Core.Editor;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerMainbarMaterialsPage : PlayerMainbarPage
{
	public MaterialBrowser MaterialBrowser;

	public PlayerMainbarMaterialsPage(PlayerUI ui)
		: base(ui, "Materials", 300)
	{
		MaterialBrowser = new MaterialBrowser(Player, 400f, 1020f);
		MaterialBrowser.Anchor = UIAnchor.All;
		MaterialBrowser.SetTileSize(75);
		MaterialBrowser.ResultsBox.DrawBacking = false;
		Add(MaterialBrowser);
		ui.KeepCachedControls.Add(MaterialBrowser.ResultsBox);
	}
}
