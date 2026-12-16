using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIDebug : UIControl
{
	public static bool DebugEnabled => false;

	public UIDebug()
	{
		SetDesignSize(1920f, 1080f);
		Anchor = UIAnchor.All;
	}

	public override void Load()
	{
		base.Load();
		CreateWindow4();
	}

	private void CreateWindow1()
	{
		UIWindow uIWindow = new UIWindow("Vanta");
		UIControl contentArea = uIWindow.ContentArea;
		uIWindow.SetDesignPosition(20f, 20f);
		Add(uIWindow);
		UIText uIText = new UIText();
		uIText.SetDesignSize(390f, 150f);
		uIText.SetDesignPosition(3f, 3f);
		uIText.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uIText.Text = "Vanta is a modding toolkit for GTA VI, featuring PBR rendering and BepuPhysics2.";
		uIText.TextWrap = true;
		uIText.TextAlign = UITextAlign.Center;
		uIText.TextAutoEllipsis = true;
		contentArea.Add(uIText);
		UIButton uIButton = new UIButton("Test me");
		uIButton.SetDesignPosition(20f, 150f);
		contentArea.Add(uIButton);
		UIButton uIButton2 = new UIButton("Test me2");
		uIButton2.SetDesignPosition(110f, 150f);
		uIButton2.CanDrag = true;
		uIButton2.BringToFrontOnFocus = true;
		contentArea.Add(uIButton2);
		UIButton uIButton3 = new UIButton("This button's text is too long.");
		uIButton3.Anchor = UIAnchor.Right | UIAnchor.Top;
		uIButton3.SetDesignPosition(200f, 150f);
		contentArea.Add(uIButton3);
		uIButton3.Focus();
		UISlider uISlider = new UISlider();
		uISlider.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uISlider.SetDesignPosition(20f, 200f);
		contentArea.Add(uISlider);
		UISlider uISlider2 = new UISlider();
		uISlider2.SetDesignPosition(20f, 230f);
		contentArea.Add(uISlider2);
		UICheckbox uICheckbox = new UICheckbox("Checkbox me later");
		uICheckbox.SetDesignPosition(20f, 260f);
		contentArea.Add(uICheckbox);
		UITextEdit uITextEdit = new UITextEdit();
		uITextEdit.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uITextEdit.SetDesignSize(354f, 20f);
		uITextEdit.SetDesignPosition(20f, 290f);
		uITextEdit.SetText("Text editing test");
		contentArea.Add(uITextEdit);
		UITextEdit uITextEdit2 = new UITextEdit(multiline: true);
		uITextEdit2.Anchor = UIAnchor.All;
		uITextEdit2.SetDesignSize(354f, 90f);
		uITextEdit2.SetDesignPosition(20f, 320f);
		uITextEdit2.SetText("Text area test\nHello I can type here now! 1/10 The UI is maybe usable, can do something");
		contentArea.Add(uITextEdit2);
	}

	private void CreateWindow2()
	{
		UIWindow uIWindow = new UIWindow("Test Window #2", 250f, 200f);
		uIWindow.SetDesignPosition(440f, 20f);
		Add(uIWindow);
		UIScrollbox uIScrollbox = new UIScrollbox(vertical: true, horizontal: true);
		uIWindow.AddContent(uIScrollbox);
		UIText uIText = new UIText("This second window is just for another test, because one window isn't enough.\nNeed a lot more text here to test this properly, because a scrollbox is here!");
		uIText.SetDesignSize(200f, 120f);
		uIText.SetDesignPosition(3f, 3f);
		uIText.Anchor = UIAnchor.Left | UIAnchor.Top;
		uIText.TextWrap = true;
		uIText.TextAutoEllipsis = true;
		uIScrollbox.AddContent(uIText);
		UISlider uISlider = new UISlider(vertical: false, buttons: false, showvalue: false);
		uISlider.SetDesignPosition(10f, 130f);
		uISlider.SetSliderSize(10f, 200f, 80f);
		uIScrollbox.AddContent(uISlider);
		UIButton uIButton = new UIButton("Button4");
		uIButton.SetDesignPosition(20f, 160f);
		uIScrollbox.AddContent(uIButton);
		UITextEdit uITextEdit = new UITextEdit();
		uITextEdit.SetDesignPosition(10f, 200f);
		uITextEdit.SetText("There's a textbox hiding here!");
		uIScrollbox.AddContent(uITextEdit);
		uIScrollbox.SetDesignPosition(0f, 0f);
		uIScrollbox.SetDesignSize(uIWindow.ContentArea.Size);
		uIScrollbox.Anchor = UIAnchor.All;
	}

	private void CreateWindow3()
	{
		UIWindow uIWindow = new UIWindow("Test Window #3", 250f, 230f);
		uIWindow.MaximumSize = new Vector3(500f, 500f, 0f);
		uIWindow.SetDesignPosition(440f, 240f);
		Add(uIWindow);
		UIText uIText = new UIText("This third window is just for yet another test, because two windows still isn't enough. Also it can't be maximised by double-clicking.");
		uIText.SetDesignSize(240f, 55f);
		uIText.SetDesignPosition(3f, 3f);
		uIText.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uIText.TextWrap = true;
		uIText.TextAutoEllipsis = true;
		uIWindow.AddContent(uIText);
		UIListbox uIListbox = new UIListbox();
		uIListbox.Anchor = UIAnchor.All;
		uIListbox.SetDesignSize(240f, 140f);
		uIListbox.SetDesignPosition(2f, 60f);
		uIListbox.AddItem("This is a list box item.");
		uIListbox.AddItem("Another item is here! But it's longer.");
		uIListbox.AddItem("Items can be too big, like this one. Will it be clipped or will there be a scroll bar?");
		uIListbox.AddItem("Test");
		uIListbox.AddItem("Test 2");
		uIListbox.AddItem("Test 3");
		uIListbox.AddItem("More Test");
		uIListbox.AddItem("Keep testing forever");
		uIListbox.AddItem("How many more items?");
		uIListbox.AddItem("Keep going");
		uIWindow.AddContent(uIListbox);
	}

	private void CreateWindow4()
	{
		UIWindow uIWindow = new UIWindow("Test Window #4", 350f, 450f, canClose: true, minimiseOnClose: false);
		uIWindow.SetDesignPosition(710f, 20f);
		Add(uIWindow);
		UIText uIText = new UIText("Choose something:", autosize: true);
		uIText.SetDesignPosition(10f, 11f);
		uIWindow.AddContent(uIText);
		UIDropdown uIDropdown = new UIDropdown();
		uIDropdown.SetDesignSize(200f, 20f);
		uIDropdown.SetDesignPosition(135f, 10f);
		uIDropdown.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uIDropdown.AddItems("Test", "Test2", "Test too", "More testing", "Another test here, but better", "Test 4 life", "Debugger that", "Also this", "Scroll", "Scroll1", "Scroll2", "Scroll3", "Scroll4", "Scroll more", "Scroll6", "Scroll7", "End");
		uIWindow.AddContent(uIDropdown);
		UIText uIText2 = new UIText("Type something:", autosize: true);
		uIText2.SetDesignPosition(10f, 41f);
		uIWindow.AddContent(uIText2);
		UIDropdown uIDropdown2 = new UIDropdown(typable: true);
		uIDropdown2.SetDesignSize(200f, 20f);
		uIDropdown2.SetDesignPosition(135f, 40f);
		uIDropdown2.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uIDropdown2.AddItems("Test", "Test2", "Test too", "More testing", "Another test here, but better", "Test 4 life", "Debugger that", "Also this", "Scroll", "Scroll1", "Scroll2", "Scroll3", "Scroll4", "Scroll more", "Scroll6", "Scroll7", "End");
		uIWindow.AddContent(uIDropdown2);
		UIExpanderContainer uIExpanderContainer = new UIExpanderContainer(339f, 300f);
		uIExpanderContainer.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uIExpanderContainer.SetDesignPosition(5f, 65f);
		UIFieldGroup uIFieldGroup = new UIFieldGroup("TestGroup", "Test Field Group");
		uIFieldGroup.AddField(new UIFieldTextEdit("Test text edit", "default text"));
		uIFieldGroup.AddField(new UIFieldCheckbox("Test checkbox", defaultVal: true));
		uIFieldGroup.AddField(new UIFieldDropdown("Test dropdown", "Option 1", false, "Option 1", "Option 2", "More options are good", "Another thing to choose", "And another"));
		uIFieldGroup.AddField(new UIFieldChoicebox("Test choice", "Option 1", "Option 1", "Option 2", "More options are good", "Another thing to choose", "And another"));
		uIFieldGroup.AddField(new UIFieldNumEdit("Test num edit", 0.123m));
		uIExpanderContainer.AddExpander(uIFieldGroup);
		uIWindow.AddContent(uIExpanderContainer);
		UIText uIText3 = new UIText("Test auto-ellipsis left");
		UIText uIText4 = new UIText("Test auto-ellipsis center");
		UIText uIText5 = new UIText("Test auto-ellipsis right");
		UIText uIText6 = new UIText("Another test for the auto-ellipsis left");
		UIText uIText7 = new UIText("Another test for the auto-ellipsis center");
		UIText uIText8 = new UIText("Another test for the auto-ellipsis right");
		uIText3.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uIText4.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uIText5.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uIText6.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uIText7.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uIText8.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uIText3.TextAlign = UITextAlign.Left;
		uIText4.TextAlign = UITextAlign.Center;
		uIText5.TextAlign = UITextAlign.Right;
		uIText6.TextAlign = UITextAlign.Left;
		uIText7.TextAlign = UITextAlign.Center;
		uIText8.TextAlign = UITextAlign.Right;
		uIText3.TextAutoEllipsis = true;
		uIText4.TextAutoEllipsis = true;
		uIText5.TextAutoEllipsis = true;
		uIText6.TextAutoEllipsis = true;
		uIText7.TextAutoEllipsis = true;
		uIText8.TextAutoEllipsis = true;
		uIText3.SetDesignSize(300f, 20f);
		uIText4.SetDesignSize(300f, 20f);
		uIText5.SetDesignSize(300f, 20f);
		uIText6.SetDesignSize(300f, 20f);
		uIText7.SetDesignSize(300f, 20f);
		uIText8.SetDesignSize(300f, 20f);
		uIText3.SetDesignPosition(10f, 250f);
		uIText4.SetDesignPosition(10f, 270f);
		uIText5.SetDesignPosition(10f, 290f);
		uIText6.SetDesignPosition(10f, 310f);
		uIText7.SetDesignPosition(10f, 330f);
		uIText8.SetDesignPosition(10f, 350f);
		uIWindow.AddContent(uIText3);
		uIWindow.AddContent(uIText4);
		uIWindow.AddContent(uIText5);
		uIWindow.AddContent(uIText6);
		uIWindow.AddContent(uIText7);
		uIWindow.AddContent(uIText8);
		UIText uIText9 = new UIText("Choose something:", autosize: true);
		uIText9.SetDesignPosition(10f, 381f);
		uIWindow.AddContent(uIText9);
		UIChoicebox uIChoicebox = new UIChoicebox();
		uIChoicebox.SetDesignSize(200f, 20f);
		uIChoicebox.SetDesignPosition(135f, 380f);
		uIChoicebox.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		uIChoicebox.AddItems("Test", "Test2", "Test too", "More testing", "Another test here, but better", "Test 4 life", "Debugger that", "Also this", "Scroll", "Scroll1", "Scroll2", "Scroll3", "Scroll4", "Scroll more", "Scroll6", "Scroll7", "End");
		uIWindow.AddContent(uIChoicebox);
	}

	private void CreateFontTest()
	{
		UIControl uIControl = new UIControl();
		uIControl.SetDesignSize(512f, 512f);
		uIControl.SetDesignPosition(0f, 0f);
		uIControl.DrawBacking = true;
		uIControl.BackColour = new ColourF(1f, 1f, 1f, 1f);
		uIControl.Texture = UIFont.SmallFont.Texture;
		uIControl.TextureMode = UITextureMode.DistanceField;
		Add(uIControl);
	}

	private void CreateTreeViewTest()
	{
		UIWindow uIWindow = new UIWindow("Tree View Test", 650f, 500f);
		UIControl contentArea = uIWindow.ContentArea;
		uIWindow.SetDesignPosition(20f, 20f);
		Add(uIWindow);
		UITreeView uITreeView = new UITreeView();
		uITreeView.SetDesignPosition(10f, 30f);
		uITreeView.SetDesignSize(350f, 420f);
		uITreeView.Anchor = UIAnchor.All;
		contentArea.Add(uITreeView);
		uITreeView.AddNode(null, "Test Node Zero");
		UITreeNode uITreeNode = uITreeView.AddNode(null, "Test Node One");
		UITreeNode parentNode = uITreeView.AddNode(null, "Test Node Two");
		UITreeNode uITreeNode2 = uITreeView.AddNode(null, "Test Node Three");
		uITreeView.AddNode(null, "Test Node Four");
		uITreeNode.SetExpanded(expanded: true);
		uITreeNode2.SetExpanded(expanded: true);
		uITreeView.AddNode(uITreeNode, "A child nodey one-zero great");
		uITreeView.AddNode(uITreeNode, "A child nodey one-one");
		uITreeView.AddNode(parentNode, "A child nodey two-zero");
		uITreeView.AddNode(uITreeNode2, "Three-zero delta yogi");
		uITreeView.AddNode(uITreeNode2, "Three-one");
		uITreeView.AddNode(uITreeNode2, "Three-two");
		uITreeView.AddNode(uITreeNode2, "Three-three");
		UITreeNode uITreeNode3 = uITreeView.AddNode(uITreeNode2, "Three-four");
		UITreeNode parentNode2 = uITreeView.AddNode(uITreeNode2, "Three-five");
		uITreeView.AddNode(uITreeNode2, "Three-six");
		uITreeView.AddNode(uITreeNode2, "Three-seven");
		uITreeView.AddNode(uITreeNode2, "Three-eight");
		uITreeView.AddNode(uITreeNode2, "Three-nine");
		uITreeView.AddNode(uITreeNode2, "Three-ten");
		uITreeNode3.SetExpanded(expanded: true);
		uITreeView.AddNode(uITreeNode3, "Three-four-zero");
		uITreeView.AddNode(uITreeNode3, "Three-four-one");
		uITreeView.AddNode(uITreeNode3, "Three-four-two");
		uITreeView.AddNode(uITreeNode3, "Three-four-three");
		uITreeView.AddNode(uITreeNode3, "Three-four-four");
		uITreeView.AddNode(parentNode2, "Three-five-zero");
		uITreeView.AddNode(parentNode2, "Three-five-one");
	}
}
