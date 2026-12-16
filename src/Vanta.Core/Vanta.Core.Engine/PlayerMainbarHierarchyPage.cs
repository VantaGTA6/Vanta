using Vanta.Core.Editor;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerMainbarHierarchyPage : PlayerMainbarPage
{
	public HierarchyUI Hierarchy;

	public PlayerMainbarHierarchyPage(PlayerUI ui, PlayerUICreateOptions createOpt)
		: base(ui, "Hierarchy", 100)
	{
		Hierarchy = new HierarchyUI(Player, createOpt);
		Hierarchy.Anchor = UIAnchor.All;
		Add(Hierarchy);
	}
}
