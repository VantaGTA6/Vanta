using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerChatbox : UISizebox
{
	public class ChatboxAnim : UIAnim
	{
		public PlayerChatbox Chatbox;

		public ChatboxAnim(PlayerChatbox chatbox)
			: base(chatbox)
		{
			Chatbox = chatbox;
		}

		public override void Update()
		{
		}
	}

	public Player Player;

	public PlayerUI PlayerUI;

	public UITextLog HistoryBox;

	public UITextEdit InputBox;

	public ChatboxAnim Anim;

	public PlayerChatbox(PlayerUI ui)
	{
		Player = ui.Player;
		PlayerUI = ui;
		Visible = false;
		SortOrder = 1000000;
		DrawBacking = true;
		BackColour = new ColourF(0f, 0f, 0f, 0.1f);
		Anchor = UIAnchor.LeftFrac | UIAnchor.BottomFrac;
		SetDesignSize(450f, 200f);
		SetDesignPosition(20f, 670f);
		HistoryBox = new UITextLog();
		HistoryBox.SetDesignSize(438f, 162f);
		HistoryBox.SetDesignPosition(6f, 6f);
		HistoryBox.Anchor = UIAnchor.All;
		HistoryBox.DrawBacking = true;
		HistoryBox.BackColour = new ColourF(0f, 0f, 0f, 0.5f);
		Add(HistoryBox);
		InputBox = new UITextEdit();
		InputBox.SetDesignSize(438f, 20f);
		InputBox.SetDesignPosition(6f, 174f);
		InputBox.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Bottom;
		InputBox.HoverAnimColour.OffColour = new ColourF(0f, 0f, 0f, 0.5f);
		InputBox.HoverAnimColour.OnColour = new ColourF(0f, 0f, 0f, 0.5f);
		InputBox.Caret.BackColour = ColourF.White;
		InputBox.OnKeyStroke += InputBox_OnKeyStroke;
		Add(InputBox);
	}

	private void InputBox_OnKeyStroke(UIControl control, in InputKeyStroke key)
	{
		if (key.Key == InputKeys.Return && key.Pressed)
		{
			HistoryBox.Log("Player", InputBox.Text);
			InputBox.SetText("", setsel: true, canundo: false);
			PlayerUI.Focus();
		}
	}

	public void Show()
	{
		Canvas?.Invoke(InputBox.Focus);
		Visible = true;
	}

	public void Hide()
	{
		PlayerUI.Focus();
		Visible = false;
	}
}
