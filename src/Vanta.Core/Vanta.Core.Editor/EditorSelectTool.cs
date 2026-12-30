using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorSelectTool : EditorRayTool
{
	public class SelectToolUI : UIFlowbox
	{
		public EditorSelectTool Tool;

		public EditorScene Editor;

		public UIFieldChoicebox SelectionModeChoice;

		public UICheckbox MeshFaces;

		public UICheckbox MeshEdges;

		public UICheckbox MeshVerts;

		public UICheckbox SelectDrag;

		public UICheckbox SelectBehind;

		public SelectToolUI(EditorSelectTool tool)
		{
			Tool = tool;
			Editor = tool.Editor;
			FlowSpacing = new Vector2(8f);
			MeshSelectionMode meshSelectionMode = Editor.MeshSelectionMode;
			SelectionModeChoice = new UIFieldChoicebox("Mode", "Entity", Editor.DefaultSelectionModes);
			SelectionModeChoice.ChoiceChanged = SelectionModeChoiceChanged;
			Add(SelectionModeChoice);
			MeshFaces = new UICheckbox("Select Mesh Faces");
			MeshFaces.Checked = (meshSelectionMode & MeshSelectionMode.Face) != 0;
			MeshFaces.OnClick += MeshFaces_OnClick;
			Add(MeshFaces);
			MeshEdges = new UICheckbox("Select Mesh Edges");
			MeshEdges.Checked = (meshSelectionMode & MeshSelectionMode.Edge) != 0;
			MeshEdges.OnClick += MeshEdges_OnClick;
			Add(MeshEdges);
			MeshVerts = new UICheckbox("Select Mesh Vertices");
			MeshVerts.Checked = (meshSelectionMode & MeshSelectionMode.Vertex) != 0;
			MeshVerts.OnClick += MeshVerts_OnClick;
			Add(MeshVerts);
			SelectDrag = new UICheckbox("Drag to select multiple");
			SelectDrag.Checked = EditorScene.EnableSelectDragSetting.GetBool();
			SelectDrag.OnClick += SelectDrag_OnClick;
			Add(SelectDrag);
			SelectBehind = new UICheckbox("Select next item behind");
			SelectBehind.Checked = EditorScene.EnableSelectBehindSetting.GetBool();
			SelectBehind.OnClick += SelectBehind_OnClick;
			Add(SelectBehind);
			UIFieldButtons uIFieldButtons = new UIFieldButtons();
			uIFieldButtons.AddButton("Clear Selection", 2f, 100f).OnClick += ClearSelection_OnClick;
			Add(uIFieldButtons);
			DoFlowLayout();
			Editor.Notify += Editor_Notify;
		}

		private void Editor_Notify(EditorNotifyType type, object arg)
		{
			switch (type)
			{
			case EditorNotifyType.LevelChanged:
			{
				string selectionMode = Editor.SelectionMode;
				string[] array = Editor.AvailableSelectionModes ?? Editor.DefaultSelectionModes;
				UIChoicebox choicebox = SelectionModeChoice.Choicebox;
				choicebox.ClearItems(raiseEvent: false);
				object[] arr = array;
				choicebox.AddItems(arr);
				choicebox.SelectItem(selectionMode, raiseEvent: false);
				break;
			}
			case EditorNotifyType.SelectionModeChanged:
			{
				SelectionModeChoice.SetValue(Editor.SelectionMode, raiseEvent: false);
				MeshSelectionMode meshSelectionMode = Editor.MeshSelectionMode;
				MeshFaces.Checked = (meshSelectionMode & MeshSelectionMode.Face) != 0;
				MeshEdges.Checked = (meshSelectionMode & MeshSelectionMode.Edge) != 0;
				MeshVerts.Checked = (meshSelectionMode & MeshSelectionMode.Vertex) != 0;
				break;
			}
			}
		}

		private void SelectionModeChoiceChanged(string val)
		{
			Editor.SetSelectionMode(val);
		}

		private void MeshSelectionModeChoiceChanged()
		{
			int num = (MeshFaces.Checked ? 4 : 0);
			MeshSelectionMode meshSelectionMode = (MeshEdges.Checked ? MeshSelectionMode.Edge : MeshSelectionMode.None);
			MeshSelectionMode meshSelectionMode2 = (MeshVerts.Checked ? MeshSelectionMode.Vertex : MeshSelectionMode.None);
			MeshSelectionMode mode = (MeshSelectionMode)((int)((uint)num | (uint)meshSelectionMode) | (int)meshSelectionMode2);
			Editor.SetMeshSelectionMode(mode, add: false);
		}

		private void MeshFaces_OnClick(UIControl control, int button)
		{
			MeshSelectionModeChoiceChanged();
		}

		private void MeshEdges_OnClick(UIControl control, int button)
		{
			MeshSelectionModeChoiceChanged();
		}

		private void MeshVerts_OnClick(UIControl control, int button)
		{
			MeshSelectionModeChoiceChanged();
		}

		private void SelectDrag_OnClick(UIControl control, int button)
		{
			EditorScene.EnableSelectDragSetting.Set(SelectDrag.Checked);
		}

		private void SelectBehind_OnClick(UIControl control, int button)
		{
			EditorScene.EnableSelectBehindSetting.Set(SelectBehind.Checked);
		}

		private void ClearSelection_OnClick(UIControl control, int button)
		{
			Editor.Select();
		}
	}

	private static readonly (string, string)[] SelectHints = [("Select", "Select Items"), ("SelectAdd", "Hold to add to the selection"),
		("SelectArea", "Drag to select an area")];

	private static readonly (string, string)[] AreaHints = [("Select", "Drag to select an area")];

	private static readonly (string, string)[] TooFarHints = [("", "Too far away: move closer to select")];

	/// <summary>Drags shorter than this, in pixels, are clicks.</summary>
	private const float MinArea = 5f;

	public SelectToolUI UI;

	/// <summary>The next drag selects an area, without holding a key.</summary>
	public bool AreaNext;

	private readonly UIMarquee _marquee = new();

	private Vector2? _areaStart;

	private Vector2 _areaStartOnCanvas;

	public EditorSelectTool(EditorScene editor)
		: base(editor, "Select", "Select", "Select objects")
	{
		InputHints = SelectHints;
		OptionsUI = (UI = new SelectToolUI(this));
		IconTexture = Player.GetHotbarIcon("HotbarMouse");
	}

	public override void EditorUpdate(InputManager input, float elapsed)
	{
		InputBindingState sel = input.GetState("Select");
		bool add = input.IsButtonPressed("SelectAdd");
		UpdateHoveredItem(input, sel.ButtonJustReleased);
		UpdateInputHints(AreaNext || _areaStart != null ? AreaHints : TooFarToSelect ? TooFarHints : SelectHints);
		if (!UpdateArea(input, in sel, add))
			TryDoSelect(in sel, add);
	}

	public override void Unequip()
	{
		base.Unequip();
		EndArea();
	}

	/// <summary>Draws the rectangle while the button is held and selects on release. Returns whether the button is taken by it.</summary>
	private bool UpdateArea(InputManager input, in InputBindingState sel, bool add)
	{
		var mouse = new Vector2(input.MouseX, input.MouseY);
		if (_areaStart is not { } start)
		{
			if (!sel.ButtonJustPressed || !input.MouseCursorVisible || !(AreaNext || input.IsButtonPressed("SelectArea"))
				|| Editor.EditorUI?.Background is not { Canvas: { } canvas } background)
				return false;
			_areaStart = mouse;
			_areaStartOnCanvas = canvas.MousePosition;
			_marquee.UpdateMarquee(in _areaStartOnCanvas, in _areaStartOnCanvas);
			_marquee.Visible = true;
			background.Add(_marquee);
			return true;
		}
		if (sel.ButtonPressed)
		{
			if (_marquee.Canvas is { } canvas)
				_marquee.UpdateMarquee(in _areaStartOnCanvas, in canvas.MousePosition);
			return true;
		}
		EndArea();
		if (Vector2.Distance(start, mouse) < MinArea)
			Editor.Select(HoveredItem, add);
		else
			Editor.SelectArea(start, mouse, add);
		return true;
	}

	private void EndArea()
	{
		AreaNext = false;
		_areaStart = null;
		_marquee.Visible = false;
		_marquee.Parent?.Remove(_marquee);
	}
}
