using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuSettingsGraphicsTab : MainMenuTab
{
	public UIText AdapterLabel;

	public UIDropdown AdapterDropdown;

	public UIText WindowModeLabel;

	public UIDropdown WindowModeDropdown;

	public UIText UpscalingLabel;

	public UIDropdown UpscalingDropdown;

	public UIText UpscalingWidthLabel;

	public UINumEdit UpscalingWidthNumEdit;

	public UIText UpscalingFactorLabel;

	public UINumEdit UpscalingFactorNumEdit;

	public UIText AntialiasingLabel;

	public UIDropdown AntialiasingDropdown;

	public UICheckbox BloomCheckbox;

	public UICheckbox FlaresCheckbox;

	public UICheckbox ShadowsCheckbox;

	public UICheckbox SSAOCheckbox;

	public UICheckbox SSRCheckbox;

	public MainMenuSettingsGraphicsTab()
		: base("Graphics")
	{
		SetDesignSize(1500f, 710f);
		AdapterLabel = new UIText("Adapter");
		AdapterLabel.SetDesignSize(150f, 30f);
		AdapterLabel.SetDesignPosition(20f, 21f);
		Add(AdapterLabel);
		AdapterDropdown = new UIDropdown();
		AdapterDropdown.SetDesignSize(250f, 20f);
		AdapterDropdown.SetDesignPosition(170f, 20f);
		Add(AdapterDropdown);
		WindowModeLabel = new UIText("Window Mode");
		WindowModeLabel.SetDesignSize(150f, 30f);
		WindowModeLabel.SetDesignPosition(20f, 51f);
		Add(WindowModeLabel);
		WindowModeDropdown = new UIDropdown();
		WindowModeDropdown.SetDesignSize(250f, 20f);
		WindowModeDropdown.SetDesignPosition(170f, 50f);
		WindowModeDropdown.AddItems("Windowed", "Borderless", "Fullscreen Borderless");
		Add(WindowModeDropdown);
		UpscalingLabel = new UIText("Upscaling");
		UpscalingLabel.SetDesignSize(150f, 30f);
		UpscalingLabel.SetDesignPosition(20f, 81f);
		Add(UpscalingLabel);
		UpscalingDropdown = new UIDropdown();
		UpscalingDropdown.SetDesignSize(250f, 20f);
		UpscalingDropdown.SetDesignPosition(170f, 80f);
		UpscalingDropdown.AddItems("Off", "Auto", "Manual");
		UpscalingDropdown.OnSelectedItemChanged += UpscalingDropdown_OnSelectedItemChanged;
		Add(UpscalingDropdown);
		UpscalingWidthLabel = new UIText("Upscaling Max Width");
		UpscalingWidthLabel.SetDesignSize(150f, 30f);
		UpscalingWidthLabel.SetDesignPosition(20f, 111f);
		Add(UpscalingWidthLabel);
		UpscalingWidthNumEdit = new UINumEdit();
		UpscalingWidthNumEdit.SetDesignSize(250f, 20f);
		UpscalingWidthNumEdit.SetDesignPosition(170f, 110f);
		UpscalingWidthNumEdit.SetDecimalPlaces(0);
		UpscalingWidthNumEdit.SetMinMax(640m, 2560m);
		UpscalingWidthNumEdit.Increment = 1m;
		Add(UpscalingWidthNumEdit);
		UpscalingFactorLabel = new UIText("Upscaling Factor");
		UpscalingFactorLabel.SetDesignSize(150f, 30f);
		UpscalingFactorLabel.SetDesignPosition(20f, 111f);
		UpscalingFactorLabel.Visible = false;
		Add(UpscalingFactorLabel);
		UpscalingFactorNumEdit = new UINumEdit();
		UpscalingFactorNumEdit.SetDesignSize(250f, 20f);
		UpscalingFactorNumEdit.SetDesignPosition(170f, 110f);
		UpscalingFactorNumEdit.SetMinMax(1m, 4m);
		UpscalingFactorNumEdit.Visible = false;
		Add(UpscalingFactorNumEdit);
		AntialiasingLabel = new UIText("Antialiasing");
		AntialiasingLabel.SetDesignSize(150f, 30f);
		AntialiasingLabel.SetDesignPosition(20f, 141f);
		Add(AntialiasingLabel);
		AntialiasingDropdown = new UIDropdown();
		AntialiasingDropdown.SetDesignSize(250f, 20f);
		AntialiasingDropdown.SetDesignPosition(170f, 140f);
		AntialiasingDropdown.AddItems("None", "MSAA 4x", "SSAA 2x", "Custom");
		Add(AntialiasingDropdown);
		BloomCheckbox = new UICheckbox("Enable Bloom");
		BloomCheckbox.SetDesignPosition(170f, 180f);
		Add(BloomCheckbox);
		FlaresCheckbox = new UICheckbox("Enable Lens Flares");
		FlaresCheckbox.SetDesignPosition(170f, 210f);
		Add(FlaresCheckbox);
		ShadowsCheckbox = new UICheckbox("Enable Shadows");
		ShadowsCheckbox.SetDesignPosition(170f, 240f);
		Add(ShadowsCheckbox);
		SSAOCheckbox = new UICheckbox("Enable Screen Space Ambient Occlusion");
		SSAOCheckbox.SetDesignPosition(170f, 270f);
		Add(SSAOCheckbox);
		SSRCheckbox = new UICheckbox("Enable Screen Space Reflections");
		SSRCheckbox.SetDesignPosition(170f, 300f);
		SSRCheckbox.Visible = false;
		Add(SSRCheckbox);
	}

	public void LoadSettings()
	{
		string obj = DXManager.GetAvailableAdapters().FirstOrDefault() ?? "<None!>";
		AdapterDropdown.ClearItems();
		AdapterDropdown.AddItem(obj, select: true);
		WindowModeDropdown.SelectItem(GetWindowModeSettingValue());
		string upscalingSettingValue = GetUpscalingSettingValue();
		UpscalingDropdown.SelectItem(upscalingSettingValue);
		UpscalingWidthNumEdit.SetValue(GetUpscalingWidthSettingValue());
		UpscalingWidthNumEdit.Visible = upscalingSettingValue == "Auto";
		UpscalingWidthLabel.Visible = UpscalingWidthNumEdit.Visible;
		UpscalingFactorNumEdit.SetValue(GetUpscalingFactorSettingValue());
		UpscalingFactorNumEdit.Visible = upscalingSettingValue == "Manual";
		UpscalingFactorLabel.Visible = UpscalingFactorNumEdit.Visible;
		AntialiasingDropdown.SelectItem(GetAntialiasingSettingValue());
		BloomCheckbox.Checked = HDRScene.EnableBloom.GetBool();
		FlaresCheckbox.Checked = HDRScene.EnableFlares.GetBool();
		ShadowsCheckbox.Checked = Renderer.EnableShadows.GetBool();
		SSAOCheckbox.Checked = DeferredScene.SSAOEnable.GetBool();
		SSRCheckbox.Checked = DeferredScene.SSREnable.GetBool();
	}

	public void ApplySettings()
	{
		bool flag = false;
		string selectedText = WindowModeDropdown.SelectedText;
		if (selectedText != GetWindowModeSettingValue())
		{
			bool maximised = false;
			bool formborder = true;
			if (!(selectedText == "Borderless"))
			{
				if (selectedText == "Fullscreen Borderless")
				{
					formborder = false;
					maximised = true;
				}
			}
			else
			{
				formborder = false;
			}
			Canvas?.Scene?.SceneMan?.Core?.Form?.SetWindowState(maximised, formborder);
		}
		string selectedText2 = UpscalingDropdown.SelectedText;
		int num = (int)UpscalingWidthNumEdit.Value;
		float num2 = (float)UpscalingFactorNumEdit.Value;
		if (selectedText2 != GetUpscalingSettingValue())
		{
			bool value = false;
			if (!(selectedText2 == "Off"))
			{
				if (selectedText2 == "Auto")
				{
					value = true;
				}
			}
			else
			{
				num2 = 1f;
			}
			Upscaler.AutoSizeSetting.Set(value);
			flag = true;
		}
		if (num != GetUpscalingWidthSettingValue())
		{
			Upscaler.MaxWidthSetting.Set(num);
			flag = true;
		}
		if (num2 != GetUpscalingFactorSettingValue())
		{
			Upscaler.ScalingFactorSetting.Set(num2);
			flag = true;
		}
		string selectedText3 = AntialiasingDropdown.SelectedText;
		if (selectedText3 != GetAntialiasingSettingValue())
		{
			int value2 = Renderer.MultiSampleCount.GetInt();
			int value3 = Renderer.SuperSampleCount.GetInt();
			switch (selectedText3)
			{
			case "None":
				value2 = 1;
				value3 = 1;
				break;
			case "MSAA 4x":
				value2 = 4;
				value3 = 1;
				break;
			case "SSAA 2x":
				value2 = 1;
				value3 = 2;
				break;
			}
			Renderer.MultiSampleCount.Set(value2);
			Renderer.SuperSampleCount.Set(value3);
			flag = true;
		}
		HDRScene.EnableBloom.Set(BloomCheckbox.Checked);
		HDRScene.EnableFlares.Set(FlaresCheckbox.Checked);
		Renderer.EnableShadows.Set(ShadowsCheckbox.Checked);
		DeferredScene.SSAOEnable.Set(SSAOCheckbox.Checked);
		DeferredScene.SSREnable.Set(SSRCheckbox.Checked);
		if (flag)
		{
			UIDialog.Show(Canvas, "Restart Required", "Please restart Vanta to finish applying these settings.", UIDialogButtons.Ok, null);
		}
	}

	public void ResetSettings()
	{
		WindowModeDropdown.SelectItem("Windowed");
		UpscalingDropdown.SelectItem("Auto");
		UpscalingWidthNumEdit.SetValue(1920);
		UpscalingFactorNumEdit.SetValue(1);
		AntialiasingDropdown.SelectItem("MSAA 4x");
		BloomCheckbox.Checked = true;
		FlaresCheckbox.Checked = true;
		ShadowsCheckbox.Checked = true;
		SSAOCheckbox.Checked = true;
		SSRCheckbox.Checked = true;
		ApplySettings();
	}

	private void UpscalingDropdown_OnSelectedItemChanged(UIControl control)
	{
		string selectedText = UpscalingDropdown.SelectedText;
		UpscalingWidthLabel.Visible = selectedText == "Auto";
		UpscalingWidthNumEdit.Visible = UpscalingWidthLabel.Visible;
		UpscalingFactorLabel.Visible = selectedText == "Manual";
		UpscalingFactorNumEdit.Visible = UpscalingFactorLabel.Visible;
	}

	private string GetWindowModeSettingValue()
	{
		string text = Settings.TryGetSetting("SceneForm.Maximised");
		string text2 = Settings.TryGetSetting("SceneForm.FormBorder");
		string result = "Windowed";
		if (text2 == "None")
		{
			result = ((text == "True") ? "Fullscreen Borderless" : "Borderless");
		}
		return result;
	}

	private string GetUpscalingSettingValue()
	{
		bool flag = Upscaler.AutoSizeSetting.GetBool();
		float num = Upscaler.ScalingFactorSetting.GetFloat();
		if (!flag)
		{
			if (num != 1f)
			{
				return "Manual";
			}
			return "Off";
		}
		return "Auto";
	}

	private int GetUpscalingWidthSettingValue()
	{
		return Upscaler.MaxWidthSetting.GetInt();
	}

	private float GetUpscalingFactorSettingValue()
	{
		return Upscaler.ScalingFactorSetting.GetFloat();
	}

	private string GetAntialiasingSettingValue()
	{
		int num = Renderer.MultiSampleCount.GetInt();
		int num2 = Renderer.SuperSampleCount.GetInt();
		string result = "None";
		if (num != 1)
		{
			result = ((num == 4) ? "MSAA 4x" : "Custom");
		}
		if (num2 != 1)
		{
			result = ((num2 == 2) ? "SSAA 2x" : "Custom");
		}
		return result;
	}
}
