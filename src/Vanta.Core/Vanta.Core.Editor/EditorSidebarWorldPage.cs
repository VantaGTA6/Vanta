using System;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorSidebarWorldPage : EditorSidebarPage
{
	public EditorSidebarWorldPage(EditorSidebar owner)
		: base(owner, "World", 4000)
	{
		Editor.Notify += Editor_Notify;
		Commands.Register("Sidebar.ReloadWorldSettings", "Refresh World Settings UI", (Action)LevelChanged, (Game)null);
	}

	private void Editor_Notify(EditorNotifyType type, object arg)
	{
		if (type == EditorNotifyType.LevelChanged)
		{
			LevelChanged();
		}
	}

	private void LevelChanged()
	{
		Level currentLevel = Editor.CurrentLevel;
		ClearFlow();
		UIFieldBaseObject control = new UIFieldBaseObject(currentLevel);
		AddFlow(control);
	}
}
