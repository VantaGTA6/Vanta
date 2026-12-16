using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Vanta.Core.Engine;

namespace Vanta.Core.UI;

public class UIExpanderContainer : UIScrollbox
{
	public UIFlowbox Flowbox;

	public Setting ExpandStates;

	public float ScrollbarPadding = 5f;

	public float FlowboxBaseHeight = 20f;

	public UIExpanderContainer(float width = 245f, float height = 1080f)
	{
		Flowbox = new UIFlowbox();
		Flowbox.FlowSpacing = new Vector2(0f, 5f);
		Flowbox.SetDesignSize(width - ScrollbarPadding, FlowboxBaseHeight);
		AddContent(Flowbox);
		SetScrollIncrements(60f);
		SetDesignSize(width, height);
		Anchor = UIAnchor.All;
	}

	public void AddExpander(UIExpander expander)
	{
		Flowbox.AddFlow(expander);
	}

	public void AddFlow(UIControl control)
	{
		Flowbox.AddFlow(control);
	}

	public void ClearFlow()
	{
		Flowbox.ClearFlow();
	}

	public void SaveExpandStates()
	{
		if (ExpandStates == null)
		{
			return;
		}
		List<UIControl> list = Flowbox?.Children;
		if (list == null)
		{
			return;
		}
		StringBuilder stringBuilder = new StringBuilder();
		foreach (UIControl item in list)
		{
			if (item is UIExpander uIExpander && !string.IsNullOrEmpty(uIExpander.ID))
			{
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(2, 2, stringBuilder2);
				handler.AppendFormatted(uIExpander.ID);
				handler.AppendLiteral(":");
				handler.AppendFormatted(uIExpander.Expand);
				handler.AppendLiteral(";");
				stringBuilder2.Append(ref handler);
			}
		}
		ExpandStates.Set(stringBuilder.ToString());
	}

	public void LoadExpandStates(Setting expandStates)
	{
		ExpandStates = expandStates;
		if (ExpandStates == null)
		{
			return;
		}
		List<UIControl> list = Flowbox?.Children;
		if (list == null)
		{
			return;
		}
		StringSplitOptions options = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;
		string[] array = ExpandStates.GetString()?.Split(';', options);
		if (array == null)
		{
			return;
		}
		Dictionary<string, bool> dictionary = new Dictionary<string, bool>();
		string[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			string[] array3 = array2[i].Split(':', options);
			if (array3 != null && array3.Length == 2)
			{
				string key = array3[0];
				bool.TryParse(array3[1], out var result);
				dictionary[key] = result;
			}
		}
		foreach (UIControl item in list)
		{
			if (item is UIExpander uIExpander && !string.IsNullOrEmpty(uIExpander.ID) && dictionary.TryGetValue(uIExpander.ID, out var value))
			{
				uIExpander.SetExpand(value, animate: false);
			}
		}
		Flowbox.DoFlowLayout();
	}

	public void LoadExpandStates(string settingName)
	{
		Setting expandStates = Settings.Register(settingName, SettingType.String, "");
		LoadExpandStates(expandStates);
	}

	public override void AnchorChildren()
	{
		base.AnchorChildren();
		Flowbox.SetDesignSize(Size.X - ScrollbarPadding, FlowboxBaseHeight);
	}
}
