using System;

namespace Vanta.Core.UI;

public class UIFieldChoicebox : UIField
{
	public UIChoicebox Choicebox;

	public Action<string> ChoiceChanged;

	public string Choice
	{
		get
		{
			return Choicebox.SelectedText;
		}
		set
		{
			Choicebox.SelectItem(value);
		}
	}

	public UIFieldChoicebox(string name, string defaultVal, params string[] choices)
		: base(name)
	{
		Choicebox = AddChoicebox(choices);
		Choicebox.SelectItem(defaultVal);
		Choicebox.OnSelectedItemChanged += Choicebox_OnSelectedItemChanged;
	}

	public void SetValue(string val, bool raiseEvent)
	{
		Choicebox.SelectItem(val, raiseEvent);
	}

	private void Choicebox_OnSelectedItemChanged(UIControl control)
	{
		if (ChoiceChanged != null)
		{
			ChoiceChanged(Choicebox.SelectedText);
		}
	}
}
