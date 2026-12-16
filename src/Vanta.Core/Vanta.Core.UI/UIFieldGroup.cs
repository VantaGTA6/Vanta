using System.Numerics;

namespace Vanta.Core.UI;

public class UIFieldGroup : UIExpander
{
	public UIFieldGroup(string id, string title, float designWidth = 300f)
		: base(id, title, designWidth)
	{
		FlowSpacing = new Vector2(0f, 5f);
	}

	public void AddField(UIField field)
	{
		AddFlow(field);
	}
}
