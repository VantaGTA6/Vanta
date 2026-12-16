using System;
using System.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class GizmoSettingsUI : UIExpander
{
	public Gizmo Gizmo;

	public UIFieldChoicebox ModeChoice;

	public UIFieldNumEdit SizeEdit;

	public UIFieldChoicebox RingChoice;

	public GizmoSettingsUI(Gizmo gizmo, float designWidth = 300f)
		: base("GizmoSettings", "Gizmo", designWidth)
	{
		Gizmo = gizmo;
		FlowSpacing = new Vector2(0f, 5f);
		TitleBar.DrawBacking = false;
		ModeChoice = new UIFieldChoicebox("Mode", gizmo.Mode.ToString(), "None", "Transform", "Move", "Scale", "Rotate");
		ModeChoice.ChoiceChanged = ModeChoice_ChoiceChanged;
		Add(ModeChoice);
		SizeEdit = new UIFieldNumEdit("Size", (decimal)gizmo.PixelSize, "px", embedFieldName: false, 0);
		SizeEdit.SetMinMax(10m, 1000m);
		SizeEdit.NumChanged = SizeEdit_NumChanged;
		Add(SizeEdit);
		RingChoice = new UIFieldChoicebox("Transform Ring", gizmo.TransformOuterRingMode.ToString(), "Move", "Rotate", "Scale");
		RingChoice.ChoiceChanged = RingChoice_ChoiceChanged;
		Add(RingChoice);
		DoFlowLayout();
		SetExpand(expand: false, animate: false);
	}

	public void SetCurrentGizmoMode(GizmoMode mode)
	{
		ModeChoice.SetValue(mode.ToString(), raiseEvent: false);
	}

	private void ModeChoice_ChoiceChanged(string val)
	{
		Gizmo.Editor.SetGizmoMode(val);
	}

	private void SizeEdit_NumChanged(decimal val)
	{
		Gizmo.PixelSize = (float)val;
	}

	private void RingChoice_ChoiceChanged(string val)
	{
		Enum.TryParse<GizmoMode>(val, out var result);
		Gizmo.TransformOuterRingMode = result;
	}
}
