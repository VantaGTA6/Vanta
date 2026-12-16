using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorBackgroundUI : UIControl
{
	public EditorBackgroundUI(EditorScene editor)
	{
		SetDesignSize(1920f, 1080f);
		Anchor = UIAnchor.All;
		SortOrder = 1;
	}
}
