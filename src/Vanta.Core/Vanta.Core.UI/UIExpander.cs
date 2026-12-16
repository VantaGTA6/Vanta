using System;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIExpander : UIFlowbox
{
	public class ExpanderAnim : UIAnim
	{
		public UIExpander Expander;

		public float RotValue;

		public ExpanderAnim(UIExpander expander, float speed = 10f)
			: base(expander, speed)
		{
			Expander = expander;
			Value = 1f;
			RotValue = 1f;
		}

		public override void Update()
		{
			UpdateValue(Expander.Expand);
			if (Value <= 0f && Expander.ChildrenVisible)
			{
				Expander.SetChildrenVisible(visible: false);
			}
			if (Value > 0f && !Expander.ChildrenVisible)
			{
				Expander.SetChildrenVisible(visible: true);
			}
			float titleHeight = Expander.TitleHeight;
			float y = Expander.DesignSize.Y;
			float num = titleHeight + (y - titleHeight) * Value;
			if (Expander.UseRounding)
			{
				num = MathF.Round(num);
			}
			if (Expander.Size.Y != num)
			{
				Expander.Size.Y = num;
				if (Expander.Parent is UIFlowbox uIFlowbox)
				{
					uIFlowbox.DoFlowLayout();
				}
			}
			if (Value != RotValue)
			{
				RotValue = Value;
				Expander.ExpandArrow.SetRotationDeg((1f - Value) * -90f, new Vector2(7f, 8f));
			}
		}
	}

	public UIButton TitleBar;

	public UIControl ExpandArrow;

	public UIButton CloseButton;

	public float TitleHeight = 24f;

	public float FieldLineHeight = 20f;

	public bool Expand = true;

	public ExpanderAnim ExpandAnim;

	public bool ChildrenVisible = true;

	public bool ExpandOnTitleClick = true;

	public bool ExpandOnArrowClick = true;

	public event UIControlEventHandler OnExpandChanged;

	public UIExpander(string id, string title, float designWidth = 240f, bool draggable = false)
	{
		ID = id;
		SetDesignPosition(5f, 5f);
		SetDesignSize(designWidth, TitleHeight);
		Anchor = UIAnchor.Left | UIAnchor.Right;
		DrawBacking = true;
		ClipChildren = true;
		BackColour = new ColourF(0f, 0f, 0f, 0.4f);
		FlowDirection = UIFlowDirection.TopToBottom;
		FlowSpacing = new Vector2(8f);
		TitleBar = new UIButton(title);
		TitleBar.SetDesignSize(DesignSize.X, TitleHeight);
		TitleBar.TextOffset = new Vector2(20f, 2f);
		TitleBar.TextAlign = UITextAlign.Left;
		TitleBar.DrawBacking = true;
		TitleBar.BackColour = new ColourF(0f, 0f, 0f, 0.5f);
		TitleBar.ClickAnimColour.OffColour = new ColourF(0f, 0f, 0f, 0.5f);
		TitleBar.ClickAnimColour.OnColour = new ColourF(0f, 0f, 0f, 0.75f);
		TitleBar.ClickAnimOffset.OnOffset = Vector3.Zero;
		TitleBar.OnClick += TitleBar_OnClick;
		AddFlowBlocker(TitleBar);
		ExpandArrow = new UIControl();
		ExpandArrow.Texture = UIIcons.DropdownArrow.Down;
		ExpandArrow.TextureMode = UITextureMode.DistanceField;
		ExpandArrow.DrawBacking = true;
		ExpandArrow.BackColour = new ColourF(1f, 1f, 1f, 1f);
		ExpandArrow.SetDesignSize(14f, 14f);
		ExpandArrow.SetDesignPosition(3f, 3f);
		TitleBar.Add(ExpandArrow);
		ExpandAnim = new ExpanderAnim(this);
		SetAnims(ExpandAnim);
		if (draggable)
		{
			Anchor = UIAnchor.None;
			ExpandOnTitleClick = false;
			CanDrag = true;
			CanFocus = true;
			TitleBar.CanFocus = false;
			ExpandArrow.CanFocus = true;
			ExpandArrow.OnClick += ExpandArrow_OnClick;
		}
	}

	public override void DoFlowLayout()
	{
		TitleBar?.SetSize(new Vector3(Size.X, TitleHeight, 0f));
		base.DoFlowLayout();
		if (!Expand)
		{
			Size.Y = TitleHeight;
		}
	}

	public void ClearExpander()
	{
		ClearChildren();
		Add(TitleBar);
		DoFlowLayout();
	}

	public UIButton AddCloseButton()
	{
		CloseButton = new UIButton(UIIcons.CloseButton.Default, UITextureMode.DistanceField);
		CloseButton.Anchor = UIAnchor.Right | UIAnchor.Top;
		CloseButton.SetDesignPosition(DesignSize.X - 18f, 4f);
		TitleBar.Add(CloseButton);
		return CloseButton;
	}

	public void SetTitleText(string title)
	{
		TitleBar.SetText(title);
	}

	private void TitleBar_OnClick(UIControl control, int button)
	{
		if (ExpandAnim != null && (ExpandOnTitleClick || (ExpandOnArrowClick && ExpandArrow.Hovered)))
		{
			ToggleExpand();
		}
	}

	private void ExpandArrow_OnClick(UIControl control, int button)
	{
		if (ExpandAnim != null)
		{
			ToggleExpand();
		}
	}

	public void SetExpand(bool expand, bool animate = true)
	{
		Expand = expand;
		if (!animate)
		{
			ExpandAnim.Value = (expand ? 1 : 0);
		}
		if (OnExpandChanged != null)
		{
			OnExpandChanged(this);
		}
	}

	public void ToggleExpand()
	{
		SetExpand(!Expand);
		if (Parent?.Parent?.Parent is UIExpanderContainer uIExpanderContainer)
		{
			uIExpanderContainer.SaveExpandStates();
		}
	}

	private void SetChildrenVisible(bool visible)
	{
		if (Children != null)
		{
			foreach (UIControl child in Children)
			{
				if (child != TitleBar)
				{
					child.Visible = visible;
				}
			}
		}
		ChildrenVisible = visible;
		DoFlowLayout();
	}
}
