using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorSidebarPage : UISidebarPage
{
	public EditorScene Editor;

	public EditorSidebarPage(EditorSidebar owner, string tabText, int tabOrder)
		: base(owner, tabText, tabOrder)
	{
		Editor = owner.Editor;
	}
}
