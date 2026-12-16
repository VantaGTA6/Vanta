using System.Numerics;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorSidebarViewPage : EditorSidebarPage
{
	public UIFieldGroup CameraGroup;

	public UIFieldVec3Text CamPosField;

	public UIFieldVec3Text CamRotField;

	public UIFieldGroup TeleportGroup;

	public UIFieldVec3Text GoToField;

	public UIButton GoToButton;

	public UIFieldGroup MarkersGroup;

	public UIFieldButtons MarkersButtons;

	public UIFieldTextEdit MarkersField;

	public UIButton AddMarkerButton;

	public UIButton ClearMarkersButton;

	public UICheckbox ShowLabelsCheckbox;

	public int PointCounter;

	public EditorSidebarViewPage(EditorSidebar owner)
		: base(owner, "View", 3000)
	{
		NeedsUpdate = true;
		CamPosField = new UIFieldVec3Text("Position");
		CamPosField.AddCopyButton();
		CamRotField = new UIFieldVec3Text("Rotation");
		CamRotField.AddCopyButton();
		CameraGroup = AddFieldGroup("Camera", "Camera");
		CameraGroup.AddField(CamPosField);
		CameraGroup.AddField(CamRotField);
		GoToField = new UIFieldVec3Text("Go To");
		GoToField.SetRightButtonsSpace(25);
		GoToField.TextEdit.OnEnterPressed += GoToField_OnEnterPressed;
		GoToButton = GoToField.AddIconButton(UIIcons.GoButton.Default, GoToField.OuterWidth - 25, 4f, "Go");
		GoToButton.OnClick += GoToButton_OnClick;
		TeleportGroup = AddFieldGroup("Teleport", "Teleport");
		TeleportGroup.AddField(GoToField);
		MarkersButtons = new UIFieldButtons();
		AddMarkerButton = MarkersButtons.AddButton("Add", 5f, 60f, UIAnchor.Left | UIAnchor.Top | UIAnchor.RightFrac);
		AddMarkerButton.OnClick += AddMarkerButton_OnClick;
		ClearMarkersButton = MarkersButtons.AddButton("Clear", 72f, 60f, UIAnchor.Top | UIAnchor.LeftFrac | UIAnchor.RightFrac);
		ClearMarkersButton.OnClick += ClearMarkersButton_OnClick;
		ShowLabelsCheckbox = MarkersButtons.AddCheckbox("Show Labels");
		ShowLabelsCheckbox.OnClick += ShowLabelsCheckbox_OnClick;
		ShowLabelsCheckbox.SetDesignPosition(198f, 8f);
		ShowLabelsCheckbox.Anchor = UIAnchor.Right | UIAnchor.Top;
		MarkersField = new UIFieldTextEdit("", "\n\n\n\n", multiline: true);
		MarkersField.SetMultilineAutoExpand();
		MarkersField.TextChanged = MarkersField_TextChanged;
		MarkersGroup = AddFieldGroup("Markers", "Markers");
		MarkersGroup.AddField(MarkersButtons);
		MarkersGroup.AddField(MarkersField);
		MarkersGroup.OnExpandChanged += MarkersGroup_OnExpandChanged;
		LoadExpandStates();
	}

	private void GoToField_OnEnterPressed(UIControl control)
	{
		GoTo(GoToField.Value);
	}

	private void GoToButton_OnClick(UIControl control, int button)
	{
		GoTo(GoToField.Value);
	}

	public void GoTo(Vector3 pos)
	{
		Editor?.CurrentPlayer?.TeleportTo(pos);
	}

	private void AddMarkerButton_OnClick(UIControl control, int button)
	{
		Camera camera = Editor?.SceneMan?.Camera;
		if (camera == null)
		{
			return;
		}
		string text = "";
		EditorSelection editorSelection = Editor?.CurrentSelection;
		if (editorSelection != null && editorSelection.Items?.Length > 0)
		{
			if (editorSelection.Items.Length > 1)
			{
				StringBuilder stringBuilder = new StringBuilder();
				EditorSelectionItem[] items = editorSelection.Items;
				for (int i = 0; i < items.Length; i++)
				{
					EditorSelectionItem editorSelectionItem = items[i];
					StringBuilder stringBuilder2 = stringBuilder;
					StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 2, stringBuilder2);
					handler.AppendFormatted(FloatUtil.GetVector3String(editorSelectionItem.Position));
					handler.AppendLiteral(", ");
					handler.AppendFormatted(editorSelectionItem.GetSelectionName(30));
					handler.AppendLiteral("\n");
					stringBuilder2.Append(ref handler);
				}
				text = stringBuilder.ToString();
			}
			else
			{
				text = FloatUtil.GetVector3String(editorSelection.Position) + ", " + editorSelection.Title + "\n";
			}
		}
		else
		{
			PointCounter++;
			text = $"{FloatUtil.GetVector3String(camera.Position)}, Point {PointCounter}\n";
		}
		string text2 = MarkersField.Text;
		MarkersField.Text = text + text2;
	}

	private void ClearMarkersButton_OnClick(UIControl control, int button)
	{
		MarkersField.Text = "\n\n\n\n";
		PointCounter = 0;
	}

	private void ShowLabelsCheckbox_OnClick(UIControl control, int button)
	{
		Editor?.EditorUI?.MarkersDisplay?.SetLabelsVisible(ShowLabelsCheckbox.Checked);
	}

	private void MarkersField_TextChanged(string text)
	{
		Editor?.EditorUI?.MarkersDisplay?.UpdateMarkers(text);
	}

	private void MarkersGroup_OnExpandChanged(UIControl control)
	{
		Editor?.EditorUI?.MarkersDisplay?.SetMarkersVisible(MarkersGroup.Expand);
	}

	public override void Update()
	{
		base.Update();
		Camera camera = Editor?.SceneMan?.Camera;
		if (camera != null)
		{
			Vector3 v = camera.Position;
			Vector3 v2 = QuaternionExt.GetEulerAnglesDeg(in camera.ViewInvQuaternion) - new Vector3(90f, 0f, 0f);
			CamPosField.SetValue(in v, raiseEvent: false);
			CamRotField.SetValue(in v2, raiseEvent: false);
		}
	}
}
