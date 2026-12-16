using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerCrosshair : UIControl
{
	public Player Player;

	public PlayerUI PlayerUI;

	public bool Initialised;

	public static Setting SizeSetting = Settings.Register("PlayerUI.CrosshairSize", SettingType.Float, 32f);

	public static Setting StyleSetting = Settings.Register("PlayerUI.CrosshairStyle", SettingType.String, "Simple", null, requireRestart: false, debugOnly: false, new string[2] { "None", "Simple" });

	public static Setting ColourSetting = Settings.Register("PlayerUI.CrosshairColour", SettingType.Vector4, new Vector4(1f, 1f, 1f, 0.75f));

	public static Setting PaddingSetting = Settings.Register("PlayerUI.CrosshairPadding", SettingType.Vector2, new Vector2(5f, 5f));

	public static Setting ThicknessSetting = Settings.Register("PlayerUI.CrosshairThickness", SettingType.Float, 1f);

	public static Setting ShadowAmountSetting = Settings.Register("PlayerUI.CrosshairShadowAmount", SettingType.Float, 0.5f);

	public static Setting ShadowOffsetSetting = Settings.Register("PlayerUI.CrosshairShadowOffset", SettingType.Vector2, new Vector2(0f, 0f));

	public PlayerCrosshair(PlayerUI ui)
	{
		Player = ui.Player;
		PlayerUI = ui;
		NeedsUpdate = true;
		Visible = false;
		Anchor = UIAnchor.Manual;
	}

	public override void AnchorManually()
	{
		float num = SizeSetting.GetFloat();
		float num2 = num * 0.5f;
		Vector3 vector = (Parent?.Size ?? new Vector3(1920f, 1080f, 0f)) * 0.5f;
		SetDesignPosition(vector.X - num2, vector.Y - num2);
		SetDesignSize(num, num);
	}

	public override void Update()
	{
		bool flag = false;
		PlayerTool playerTool = Player?.CurrentTool;
		if (playerTool != null)
		{
			flag = ((Player?.Input?.MouseCursorVisible == true) ? playerTool.NeedsCrosshairWhenMouseVisible : playerTool.NeedsCrosshair);
		}
		if (!flag)
		{
			Visible = false;
			return;
		}
		if (!Initialised)
		{
			ushort size = (ushort)SizeSetting.GetFloat();
			Vector2 vector = PaddingSetting.GetVector2();
			float thickness = ThicknessSetting.GetFloat();
			float shadowAmount = ShadowAmountSetting.GetFloat();
			Vector2 vector2 = ShadowOffsetSetting.GetVector2();
			Texture = new UIIcons.Crosshair(size, vector.X, vector.Y, thickness, shadowAmount, vector2.X, vector2.Y);
			TextureMode = UITextureMode.RGBATint;
			BackColour = new ColourF(ColourSetting.GetVector4());
			DrawBacking = true;
			Initialised = true;
		}
		Visible = true;
	}
}
