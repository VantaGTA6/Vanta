using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using Vanta.Core;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Forms.Controls;
using Vanta.Forms.Explorer;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Toolbars;

public class MainToolbar : UserControl
{
	public SceneForm SceneForm;

	public VantaCore Core;

	public EditorScene Editor;

	public EditorUI EditorUI;

	private IContainer components;

	private ToolStripFix MainToolStrip;

	private ToolStripSplitButton NewButton;

	private ToolStripMenuItem NewProjectButton;

	private ToolStripSplitButton OpenButton;

	private ToolStripMenuItem OpenFilesButton;

	private ToolStripMenuItem OpenFolderButton;

	private ToolStripButton SaveButton;

	private ToolStripButton SaveAllButton;
	private bool fileSaveEnabled;
	private bool fileSaveAllEnabled;
	private string fileSaveText = "Save";
	private bool? mapSaveEnabled;

	private ToolStripSeparator Separator1;

	private ToolStripSplitButtonFix SelectionModeButton;

	private ToolStripMenuItem SelectionModeListButton;

	private ToolStripSeparator Separator2;

	private ToolStripButton MoveButton;

	private ToolStripButton RotateButton;

	private ToolStripButton ScaleButton;

	private ToolStripSplitButton TransformSpaceButton;

	private ToolStripMenuItem ObjectSpaceButton;

	private ToolStripMenuItem WorldSpaceButton;

	private ToolStripSplitButtonFix SnapButton;

	private ToolStripMenuItem SnapToGroundButton;

	private ToolStripMenuItem SnapToGridButton;

	private ToolStripMenuItem SnapToGroundGridButton;

	private ToolStripSeparator Separator3;

	private ToolStripSplitButton UndoButton;

	private ToolStripMenuItem UndoListButton;

	private ToolStripSplitButton RedoButton;

	private ToolStripMenuItem RedoListButton;

	private ToolStripSeparator Separator4;

	private ToolStripButton SelectionInfoButton;

	private ToolStripButton ProjectExplorerButton;

	private ToolStripSeparator Separator5;

	private ToolStripButton AddItemButton;

	private ToolStripButton DeleteItemButton;

	private ToolStripSeparator Separator6;

	private ToolStripButton CopyButton;

	private ToolStripButton PasteButton;

	private ToolStripSeparator Separator7;

	private ToolStripSplitButton CameraModeButton;

	private ToolStripMenuItem CameraPerspectiveButton;

	private ToolStripMenuItem CameraMapViewButton;

	private ToolStripMenuItem CameraOrthographicButton;

	private ToolStripSeparator Separator8;

	private ToolStripButton RunSimulationButton;

	private ToolStripButton MouseSelectButton;

	private ToolStripButton ResetSimulationButton;

	private ToolStripButton TextureEditorButton;

	private ToolStripButton ExportWindowButton;

	private ToolStripSeparator Separator9;

	private ToolStripButton SettingsButton;

	private ToolStripButton ObjectBrowserButton;

	private ToolStripButton HierarchyButton;

	private ToolStripMenuItem NewFileButton;

	private ToolStripSeparator SeparatorEditMesh;

	private ToolStripButton EditMeshFacesButton;

	private ToolStripButton EditMeshEdgesButton;

	private ToolStripButton EditMeshVertsButton;

	private ToolStripButton LockStreamPosButton;

	private ToolStripSplitButtonFix GizmoModeButton;

	private ToolStripMenuItem GizmoModeTransformButton;

	private ToolStripMenuItem GizmoModeMoveButton;

	private ToolStripMenuItem GizmoModeRotateButton;

	private ToolStripMenuItem GizmoModeScaleButton;

	private ToolStripMenuItem GizmoModeShowButtonsButton;

	private ToolStripSplitButtonFix EditMeshButton;

	private ToolStripMenuItem EditMeshMenuFacesButton;

	private ToolStripMenuItem EditMeshMenuEdgesButton;

	private ToolStripMenuItem EditMeshMenuVertsButton;

	private ToolStripMenuItem EditMeshShowButtonsButton;

	private ToolStripButton TransformButton;

	private ToolStripButton ItemPropertiesButton;

	public MainToolbar(SceneForm sceneForm)
	{
		SceneForm = sceneForm;
		Core = sceneForm.Core;
		InitializeComponent();
		Theme.Apply(this);
		CreateHandle();
		Editor = Core.SceneMan.EditorScene as EditorScene;
		Editor.Notify += Editor_Notify;
		EditorUI = Editor.EditorUI;
		UpdateSelectionModeOptions();
		MouseSelectButton.Checked = false;
		UndoButton.DropDownItems.Clear();
		RedoButton.DropDownItems.Clear();
		RunSimulationButton.Checked = LevelPhysics.Running.GetBool();
		bool useProjectPanel = sceneForm.UseProjectPanel;
		ProjectExplorerButton.Visible = useProjectPanel;
		NewButton.Visible = useProjectPanel;
		OpenButton.Visible = useProjectPanel;
		SaveButton.Visible = useProjectPanel;
		SaveAllButton.Visible = useProjectPanel;
		Separator1.Visible = useProjectPanel;
		ObjectBrowserButton.Visible = useProjectPanel;
		AddItemButton.Visible = useProjectPanel;
		DeleteItemButton.Visible = useProjectPanel;
		Separator5.Visible = useProjectPanel;
		CopyButton.Visible = useProjectPanel;
		PasteButton.Visible = useProjectPanel;
		Separator6.Visible = useProjectPanel;
	}

	public ToolStrip GetToolStrip()
	{
		return MainToolStrip;
	}

	public void SetProjectExplorerButtonSelected(bool selected)
	{
		ProjectExplorerButton.Checked = selected;
	}

	public void SetSelectionInfoButtonSelected(bool selected)
	{
		SelectionInfoButton.Checked = selected;
	}

	public void SetExportWindowButtonSelected(bool selected)
	{
		ExportWindowButton.Checked = selected;
	}

	public void SetSaveEnabled(bool save, bool saveAll, string saveText)
	{
		fileSaveEnabled = save;
		fileSaveAllEnabled = saveAll;
		fileSaveText = saveText;
		UpdateSaveButtons();
	}

	public void SetMapProjectCommands(bool? save, bool copy, bool paste)
	{
		CopyButton.Enabled = copy;
		PasteButton.Enabled = paste;
		if (mapSaveEnabled != save)
		{
			mapSaveEnabled = save;
			UpdateSaveButtons();
		}
	}

	private void UpdateSaveButtons()
	{
		SaveButton.Text = (mapSaveEnabled.HasValue ? "Salvar projeto" : fileSaveText) + " (Ctrl+S)";
		SaveButton.ToolTipText = SaveButton.Text;
		SaveButton.Enabled = mapSaveEnabled ?? fileSaveEnabled;
		SaveAllButton.Enabled = mapSaveEnabled ?? fileSaveAllEnabled;
		SaveAllButton.Text = mapSaveEnabled.HasValue ? "Salvar como… (Ctrl+Shift+S)" : "Save All";
		SaveAllButton.ToolTipText = SaveAllButton.Text;
	}

	public void SetNewEnabled(bool enable)
	{
		NewButton.Enabled = enable;
	}

	public void PiecePackLoaded(PiecePack pp)
	{
		PreviewPieceLoaded(pp?.Piece);
	}

	public void PreviewPieceLoaded(Piece piece) => UpdateTextureEditorButton(piece?.TexturePack);

	public Player GetPlayer()
	{
		return Editor?.CurrentPlayer;
	}

	public PlayerUI GetPlayerUI()
	{
		return GetPlayer()?.UI;
	}

	private void UpdateTextureEditorButton(TexturePack tp)
	{
		TextureEditorButton.Tag = tp;
		TextureEditorButton.Enabled = tp != null;
	}

	private void UpdateSelectionModeOptions()
	{
		if (Editor == null)
		{
			return;
		}
		SelectionModeButton.DropDownItems.Clear();
		string[] array = Editor.AvailableSelectionModes ?? Editor.DefaultSelectionModes;
		foreach (string text in array)
		{
			ToolStripMenuItem toolStripMenuItem = SelectionModeButton.DropDownItems.Add(text) as ToolStripMenuItem;
			toolStripMenuItem.Click += SelectionModeListButton_Click;
			if (text == Editor.SelectionMode)
			{
				toolStripMenuItem.Checked = true;
			}
		}
	}

	private void UpdateLevelOptions()
	{
		Level level = Editor?.CurrentLevel;
		StreamingLevelBase streamingLevelBase = level as StreamingLevelBase;
		LockStreamPosButton.Enabled = streamingLevelBase != null;
		LockStreamPosButton.Checked = streamingLevelBase?.StreamPositionLock ?? false;
		LevelPhysics levelPhysics = level?.PhysicsSim;
		RunSimulationButton.Checked = levelPhysics != null && LevelPhysics.Running.GetBool();
		RunSimulationButton.Enabled = levelPhysics != null;
		ResetSimulationButton.Enabled = levelPhysics != null;
	}

	private void SetMenuColourIcon(ToolStripMenuItem item, Colour colour)
	{
		Color color = Color.FromArgb(colour.A, colour.R, colour.G, colour.B);
		Bitmap bitmap = new Bitmap(16, 16);
		for (int i = 0; i < 16; i++)
		{
			for (int j = 0; j < 16; j++)
			{
				bitmap.SetPixel(i, j, color);
			}
		}
		item.Image = bitmap;
	}

	/// <summary>Shows a change of the editor in the toolbar. It never waits for the window: the scene thread calls it, and while the
	/// window is being resized the window waits for the renderer, which waits for the scene thread.</summary>
	private void EditorEvent(Action target)
	{
		if (Editor != null)
		{
			BeginInvoke(target);
		}
	}

	private void Editor_Notify(EditorNotifyType type, object arg)
	{
		switch (type)
		{
		case EditorNotifyType.GameChanged:
			Editor_GameChanged();
			break;
		case EditorNotifyType.LevelChanged:
			Editor_LevelChanged();
			break;
		case EditorNotifyType.GizmoModeChanged:
			Editor_GizmoModeChanged();
			break;
		case EditorNotifyType.SelectionChanged:
			Editor_SelectionChanged();
			break;
		case EditorNotifyType.CurrentToolChanged:
			Editor_CurrentToolChanged();
			break;
		case EditorNotifyType.SelectionModeChanged:
			Editor_SelectionModeChanged();
			break;
		case EditorNotifyType.UndoRedoStackChanged:
			Editor_UndoRedoStackChanged();
			break;
		case EditorNotifyType.TransformSpaceChanged:
			Editor_TransformSpaceChanged();
			break;
		case EditorNotifyType.SelectionModified:
			break;
		}
	}

	private void Editor_GameChanged()
	{
	}

	private void Editor_LevelChanged()
	{
		EditorEvent(UpdateSelectionModeOptions);
		EditorEvent(UpdateLevelOptions);
	}

	private void Editor_GizmoModeChanged()
	{
		EditorEvent(() =>
		{
			GizmoMode gizmoMode = Editor.GizmoMode;
			TransformButton.Checked = gizmoMode == GizmoMode.Transform;
			MoveButton.Checked = gizmoMode == GizmoMode.Move;
			RotateButton.Checked = gizmoMode == GizmoMode.Rotate;
			ScaleButton.Checked = gizmoMode == GizmoMode.Scale;
			GizmoModeTransformButton.Checked = TransformButton.Checked;
			GizmoModeMoveButton.Checked = MoveButton.Checked;
			GizmoModeRotateButton.Checked = RotateButton.Checked;
			GizmoModeScaleButton.Checked = ScaleButton.Checked;
			GizmoModeButton.Checked = gizmoMode != GizmoMode.None;
			switch (gizmoMode)
			{
			case GizmoMode.Move:
				GizmoModeButton.Image = GizmoModeMoveButton.Image;
				GizmoModeButton.Text = "Gizmo Mode: Move";
				GizmoModeButton.Tag = "Move";
				break;
			case GizmoMode.Scale:
				GizmoModeButton.Image = GizmoModeScaleButton.Image;
				GizmoModeButton.Text = "Gizmo Mode: Scale";
				GizmoModeButton.Tag = "Scale";
				break;
			case GizmoMode.Rotate:
				GizmoModeButton.Image = GizmoModeRotateButton.Image;
				GizmoModeButton.Text = "Gizmo Mode: Rotate";
				GizmoModeButton.Tag = "Rotate";
				break;
			case GizmoMode.Transform:
				GizmoModeButton.Image = GizmoModeTransformButton.Image;
				GizmoModeButton.Text = "Gizmo Mode: Transform";
				GizmoModeButton.Tag = "Transform";
				break;
			default:
				GizmoModeButton.Image = GizmoModeTransformButton.Image;
				GizmoModeButton.Text = $"Gizmo Mode: {gizmoMode}";
				GizmoModeButton.Tag = gizmoMode.ToString();
				break;
			case GizmoMode.None:
				break;
			}
		});
	}

	private void Editor_SelectionChanged()
	{
		EditorEvent(() =>
		{
			EditorSelectionItem[] items = Editor.CurrentSelection.Items;
			UpdateTextureEditorButton((items == null || items.Length == 0) ? null : items[0].Piece?.TexturePack);
		});
	}

	private void Editor_CurrentToolChanged()
	{
		EditorTool tool = Editor.CurrentTool;
		EditorEvent(() =>
		{
			MouseSelectButton.Checked = tool == Editor.SelectTool;
			DeleteItemButton.Checked = tool == Editor.DeleteTool;
			AddItemButton.Checked = tool == Editor.CreateTool;
		});
	}

	private void Editor_SelectionModeChanged()
	{
		EditorEvent(() =>
		{
			SelectionModeButton.Text = Editor.SelectionMode;
			foreach (object dropDownItem in SelectionModeButton.DropDownItems)
			{
				if (dropDownItem is ToolStripMenuItem toolStripMenuItem)
				{
					toolStripMenuItem.Checked = Lang.Source(toolStripMenuItem) == Editor.SelectionMode;
				}
			}
			MeshSelectionMode meshSelectionMode = Editor.MeshSelectionMode;
			EditMeshFacesButton.Checked = (meshSelectionMode & MeshSelectionMode.Face) != 0;
			EditMeshEdgesButton.Checked = (meshSelectionMode & MeshSelectionMode.Edge) != 0;
			EditMeshVertsButton.Checked = (meshSelectionMode & MeshSelectionMode.Vertex) != 0;
			EditMeshMenuFacesButton.Checked = (meshSelectionMode & MeshSelectionMode.Face) != 0;
			EditMeshMenuEdgesButton.Checked = (meshSelectionMode & MeshSelectionMode.Edge) != 0;
			EditMeshMenuVertsButton.Checked = (meshSelectionMode & MeshSelectionMode.Vertex) != 0;
			EditMeshButton.Checked = meshSelectionMode != MeshSelectionMode.None;
			switch (meshSelectionMode)
			{
			case MeshSelectionMode.Face:
				EditMeshButton.Image = EditMeshMenuFacesButton.Image;
				EditMeshButton.Text = "Edit Mesh: Faces";
				EditMeshButton.Tag = "Face";
				break;
			case MeshSelectionMode.Edge:
				EditMeshButton.Image = EditMeshMenuEdgesButton.Image;
				EditMeshButton.Text = "Edit Mesh: Edges";
				EditMeshButton.Tag = "Edge";
				break;
			case MeshSelectionMode.Vertex:
				EditMeshButton.Image = EditMeshMenuVertsButton.Image;
				EditMeshButton.Text = "Edit Mesh: Vertices";
				EditMeshButton.Tag = "Vertex";
				break;
			default:
				EditMeshButton.Image = EditMeshMenuFacesButton.Image;
				if ((meshSelectionMode & MeshSelectionMode.Edge) != 0)
				{
					EditMeshButton.Image = EditMeshMenuEdgesButton.Image;
				}
				if ((meshSelectionMode & MeshSelectionMode.Vertex) != 0)
				{
					EditMeshButton.Image = EditMeshMenuVertsButton.Image;
				}
				EditMeshButton.Text = $"Edit Mesh: {meshSelectionMode}";
				EditMeshButton.Tag = meshSelectionMode.ToString();
				break;
			case MeshSelectionMode.None:
				break;
			}
		});
	}

	private void Editor_UndoRedoStackChanged()
	{
		// Copied here: the scene thread goes on changing the stacks.
		var undo = Editor.UndoStack.ToArray();
		var redo = Editor.RedoStack.ToArray();
		EditorEvent(() =>
		{
			int num = 0;
			UndoButton.Enabled = undo.Length > 0;
			UndoButton.DropDownItems.Clear();
			foreach (EditorSelection item in undo)
			{
				ToolStripItem toolStripItem = UndoButton.DropDownItems.Add(item.UndoText);
				toolStripItem.Tag = ++num;
				toolStripItem.Click += UndoListButton_Click;
				if (num >= 10)
				{
					break;
				}
			}
			num = 0;
			RedoButton.Enabled = redo.Length > 0;
			RedoButton.DropDownItems.Clear();
			foreach (EditorSelection item2 in redo)
			{
				ToolStripItem toolStripItem2 = RedoButton.DropDownItems.Add(item2.RedoText);
				toolStripItem2.Tag = ++num;
				toolStripItem2.Click += RedoListButton_Click;
				if (num >= 10)
				{
					break;
				}
			}
		});
	}

	private void Editor_TransformSpaceChanged()
	{
		EditorEvent(() =>
		{
			switch (Editor.TransformSpace)
			{
			case EditorTransformSpace.WorldSpace:
				TransformSpaceButton.Image = WorldSpaceButton.Image;
				WorldSpaceButton.Checked = true;
				ObjectSpaceButton.Checked = false;
				break;
			case EditorTransformSpace.ObjectSpace:
				TransformSpaceButton.Image = ObjectSpaceButton.Image;
				ObjectSpaceButton.Checked = true;
				WorldSpaceButton.Checked = false;
				break;
			}
		});
	}

	private void NewButton_ButtonClick(object sender, EventArgs e)
	{
		Editor?.ProjectMan?.NewFile();
	}

	private void NewFileButton_Click(object sender, EventArgs e)
	{
		Editor?.ProjectMan?.NewFile();
	}

	private void NewProjectButton_Click(object sender, EventArgs e)
	{
		Editor?.ProjectMan?.NewProject();
	}

	private void OpenButton_ButtonClick(object sender, EventArgs e)
	{
		Editor?.ProjectMan?.OpenFiles();
	}

	private void OpenFilesButton_Click(object sender, EventArgs e)
	{
		Editor?.ProjectMan?.OpenFiles();
	}

	private void OpenFolderButton_Click(object sender, EventArgs e)
	{
		Editor?.ProjectMan?.OpenFolder();
	}

	private void SaveButton_Click(object sender, EventArgs e)
	{
		Editor?.SaveProject();
	}

	private void SaveAllButton_Click(object sender, EventArgs e)
	{
		Editor?.SaveProject(saveAll: true);
	}

	private void MouseSelectButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("EnableSelect", new BaseValue(!MouseSelectButton.Checked));
	}

	private void SelectionModeButton_ButtonClick(object sender, EventArgs e)
	{
		SelectionModeButton.ShowDropDown();
	}

	private void SelectionModeListButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetSelectionMode", new BaseValue(Lang.Source(sender as ToolStripItem)));
	}

	private void GizmoModeButton_ButtonClick(object sender, EventArgs e)
	{
		string text = "None";
		if (!GizmoModeButton.Checked)
		{
			text = GizmoModeButton.Tag as string;
			if (string.IsNullOrEmpty(text) || text == "None")
			{
				text = "Transform";
			}
		}
		Editor?.InvokeAction("SetGizmoMode", new BaseValue(text));
	}

	private void GizmoModeTransformButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetGizmoMode", new BaseValue(GizmoModeTransformButton.Checked ? "None" : "Transform"));
	}

	private void GizmoModeMoveButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetGizmoMode", new BaseValue(GizmoModeMoveButton.Checked ? "None" : "Move"));
	}

	private void GizmoModeRotateButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetGizmoMode", new BaseValue(GizmoModeRotateButton.Checked ? "None" : "Rotate"));
	}

	private void GizmoModeScaleButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetGizmoMode", new BaseValue(GizmoModeScaleButton.Checked ? "None" : "Scale"));
	}

	private void GizmoModeShowButtonsButton_Click(object sender, EventArgs e)
	{
		bool flag = !GizmoModeShowButtonsButton.Checked;
		GizmoModeShowButtonsButton.Checked = flag;
		TransformButton.Visible = flag;
		MoveButton.Visible = flag;
		RotateButton.Visible = flag;
		ScaleButton.Visible = flag;
	}

	private void TransformButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetGizmoMode", new BaseValue(TransformButton.Checked ? "None" : "Transform"));
	}

	private void MoveButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetGizmoMode", new BaseValue(MoveButton.Checked ? "None" : "Move"));
	}

	private void RotateButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetGizmoMode", new BaseValue(RotateButton.Checked ? "None" : "Rotate"));
	}

	private void ScaleButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetGizmoMode", new BaseValue(ScaleButton.Checked ? "None" : "Scale"));
	}

	private void TransformSpaceButton_ButtonClick(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetTransformSpace", new BaseValue(ObjectSpaceButton.Checked ? "WorldSpace" : "ObjectSpace"));
	}

	private void ObjectSpaceButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetTransformSpace", new BaseValue("ObjectSpace"));
	}

	private void WorldSpaceButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetTransformSpace", new BaseValue("WorldSpace"));
	}

	private void SnapButton_ButtonClick(object sender, EventArgs e)
	{
	}

	private void SnapToGroundButton_Click(object sender, EventArgs e)
	{
	}

	private void SnapToGridButton_Click(object sender, EventArgs e)
	{
	}

	private void SnapToGroundGridButton_Click(object sender, EventArgs e)
	{
	}

	private void EditMeshButton_ButtonClick(object sender, EventArgs e)
	{
		string text = "None";
		if (!EditMeshButton.Checked)
		{
			text = EditMeshButton.Tag as string;
			if (string.IsNullOrEmpty(text) || text == "None")
			{
				text = "Face";
			}
		}
		Editor?.InvokeAction("SetMeshSelectionMode", new BaseValue(text), new BaseValue(val: false));
	}

	private void EditMeshMenuFacesButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetMeshSelectionMode", new BaseValue("Face"), new BaseValue((Control.ModifierKeys & Keys.Shift) != 0));
	}

	private void EditMeshMenuEdgesButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetMeshSelectionMode", new BaseValue("Edge"), new BaseValue((Control.ModifierKeys & Keys.Shift) != 0));
	}

	private void EditMeshMenuVerticesButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetMeshSelectionMode", new BaseValue("Vertex"), new BaseValue((Control.ModifierKeys & Keys.Shift) != 0));
	}

	private void EditMeshShowButtonsButton_Click(object sender, EventArgs e)
	{
		bool flag = !EditMeshShowButtonsButton.Checked;
		EditMeshShowButtonsButton.Checked = flag;
		EditMeshFacesButton.Visible = flag;
		EditMeshEdgesButton.Visible = flag;
		EditMeshVertsButton.Visible = flag;
	}

	private void EditMeshFacesButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetMeshSelectionMode", new BaseValue("Face"), new BaseValue((Control.ModifierKeys & Keys.Shift) != 0));
	}

	private void EditMeshEdgesButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetMeshSelectionMode", new BaseValue("Edge"), new BaseValue((Control.ModifierKeys & Keys.Shift) != 0));
	}

	private void EditMeshVertsButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("SetMeshSelectionMode", new BaseValue("Vertex"), new BaseValue((Control.ModifierKeys & Keys.Shift) != 0));
	}

	private void UndoButton_ButtonClick(object sender, EventArgs e)
	{
		Editor?.Undo();
	}

	private void UndoListButton_Click(object sender, EventArgs e)
	{
		Editor?.Undo((int)(sender as ToolStripDropDownItem)?.Tag);
	}

	private void RedoButton_ButtonClick(object sender, EventArgs e)
	{
		Editor?.Redo();
	}

	private void RedoListButton_Click(object sender, EventArgs e)
	{
		Editor?.Redo((int)(sender as ToolStripDropDownItem)?.Tag);
	}

	private void ProjectExplorerButton_Click(object sender, EventArgs e)
	{
		SceneForm?.ToggleProject();
	}

	private void SelectionInfoButton_Click(object sender, EventArgs e)
	{
		SceneForm?.ToggleInfo();
	}

	private void ExportWindowButton_Click(object sender, EventArgs e)
	{
		SceneForm?.ToggleExport();
	}

	private void TextureEditorButton_Click(object sender, EventArgs e)
	{
		if (TextureEditorButton.Tag is TexturePack pack)
		{
			TextureForm textureForm = new TextureForm(null);
			textureForm.LoadTexturePack(pack, null);
			textureForm.Show();
		}
	}

	private void HierarchyButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("PlayerMenu", new BaseValue("Hierarchy"));
	}

	private void ObjectBrowserButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("PlayerMenu", new BaseValue("Objects"));
	}

	private void AddItemButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("Create");
	}

	private void DeleteItemButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("Delete");
	}

	private void ItemPropertiesButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("ItemProperties");
	}

	private void CopyButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("Copy");
	}

	private void PasteButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("Paste");
	}

	private void CameraModeButton_ButtonClick(object sender, EventArgs e)
	{
	}

	private void CameraPerspectiveButton_Click(object sender, EventArgs e)
	{
	}

	private void CameraMapViewButton_Click(object sender, EventArgs e)
	{
	}

	private void CameraOrthographicButton_Click(object sender, EventArgs e)
	{
	}

	private void RunSimulationButton_Click(object sender, EventArgs e)
	{
		LevelPhysics.Running.Set(!RunSimulationButton.Checked);
		RunSimulationButton.Checked = LevelPhysics.Running.GetBool();
	}

	private void ResetSimulationButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("ResetPhysics");
	}

	private void LockStreamPosButton_Click(object sender, EventArgs e)
	{
		LockStreamPosButton.Checked = !LockStreamPosButton.Checked;
		if (Editor?.CurrentLevel is StreamingLevelBase streamingLevelBase)
		{
			streamingLevelBase.StreamPositionLock = LockStreamPosButton.Checked;
		}
	}

	private void SettingsButton_Click(object sender, EventArgs e)
	{
		Editor?.InvokeAction("Settings");
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && components != null)
		{
			components.Dispose();
		}
		base.Dispose(disposing);
	}

	private void InitializeComponent()
	{
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.Toolbars.MainToolbar));
		this.MainToolStrip = new Vanta.Forms.Controls.ToolStripFix();
		this.NewButton = new System.Windows.Forms.ToolStripSplitButton();
		this.NewFileButton = new System.Windows.Forms.ToolStripMenuItem();
		this.NewProjectButton = new System.Windows.Forms.ToolStripMenuItem();
		this.OpenButton = new System.Windows.Forms.ToolStripSplitButton();
		this.OpenFilesButton = new System.Windows.Forms.ToolStripMenuItem();
		this.OpenFolderButton = new System.Windows.Forms.ToolStripMenuItem();
		this.SaveButton = new System.Windows.Forms.ToolStripButton();
		this.SaveAllButton = new System.Windows.Forms.ToolStripButton();
		this.Separator1 = new System.Windows.Forms.ToolStripSeparator();
		this.MouseSelectButton = new System.Windows.Forms.ToolStripButton();
		this.SelectionModeButton = new Vanta.Forms.Controls.ToolStripSplitButtonFix();
		this.SelectionModeListButton = new System.Windows.Forms.ToolStripMenuItem();
		this.Separator2 = new System.Windows.Forms.ToolStripSeparator();
		this.GizmoModeButton = new Vanta.Forms.Controls.ToolStripSplitButtonFix();
		this.GizmoModeTransformButton = new System.Windows.Forms.ToolStripMenuItem();
		this.GizmoModeMoveButton = new System.Windows.Forms.ToolStripMenuItem();
		this.GizmoModeRotateButton = new System.Windows.Forms.ToolStripMenuItem();
		this.GizmoModeScaleButton = new System.Windows.Forms.ToolStripMenuItem();
		this.GizmoModeShowButtonsButton = new System.Windows.Forms.ToolStripMenuItem();
		this.TransformButton = new System.Windows.Forms.ToolStripButton();
		this.MoveButton = new System.Windows.Forms.ToolStripButton();
		this.RotateButton = new System.Windows.Forms.ToolStripButton();
		this.ScaleButton = new System.Windows.Forms.ToolStripButton();
		this.TransformSpaceButton = new System.Windows.Forms.ToolStripSplitButton();
		this.ObjectSpaceButton = new System.Windows.Forms.ToolStripMenuItem();
		this.WorldSpaceButton = new System.Windows.Forms.ToolStripMenuItem();
		this.SnapButton = new Vanta.Forms.Controls.ToolStripSplitButtonFix();
		this.SnapToGroundButton = new System.Windows.Forms.ToolStripMenuItem();
		this.SnapToGridButton = new System.Windows.Forms.ToolStripMenuItem();
		this.SnapToGroundGridButton = new System.Windows.Forms.ToolStripMenuItem();
		this.Separator3 = new System.Windows.Forms.ToolStripSeparator();
		this.EditMeshButton = new Vanta.Forms.Controls.ToolStripSplitButtonFix();
		this.EditMeshMenuFacesButton = new System.Windows.Forms.ToolStripMenuItem();
		this.EditMeshMenuEdgesButton = new System.Windows.Forms.ToolStripMenuItem();
		this.EditMeshMenuVertsButton = new System.Windows.Forms.ToolStripMenuItem();
		this.EditMeshShowButtonsButton = new System.Windows.Forms.ToolStripMenuItem();
		this.EditMeshFacesButton = new System.Windows.Forms.ToolStripButton();
		this.EditMeshEdgesButton = new System.Windows.Forms.ToolStripButton();
		this.EditMeshVertsButton = new System.Windows.Forms.ToolStripButton();
		this.SeparatorEditMesh = new System.Windows.Forms.ToolStripSeparator();
		this.UndoButton = new System.Windows.Forms.ToolStripSplitButton();
		this.UndoListButton = new System.Windows.Forms.ToolStripMenuItem();
		this.RedoButton = new System.Windows.Forms.ToolStripSplitButton();
		this.RedoListButton = new System.Windows.Forms.ToolStripMenuItem();
		this.Separator4 = new System.Windows.Forms.ToolStripSeparator();
		this.ProjectExplorerButton = new System.Windows.Forms.ToolStripButton();
		this.SelectionInfoButton = new System.Windows.Forms.ToolStripButton();
		this.ExportWindowButton = new System.Windows.Forms.ToolStripButton();
		this.TextureEditorButton = new System.Windows.Forms.ToolStripButton();
		this.HierarchyButton = new System.Windows.Forms.ToolStripButton();
		this.ObjectBrowserButton = new System.Windows.Forms.ToolStripButton();
		this.Separator5 = new System.Windows.Forms.ToolStripSeparator();
		this.AddItemButton = new System.Windows.Forms.ToolStripButton();
		this.DeleteItemButton = new System.Windows.Forms.ToolStripButton();
		this.ItemPropertiesButton = new System.Windows.Forms.ToolStripButton();
		this.Separator6 = new System.Windows.Forms.ToolStripSeparator();
		this.CopyButton = new System.Windows.Forms.ToolStripButton();
		this.PasteButton = new System.Windows.Forms.ToolStripButton();
		this.Separator7 = new System.Windows.Forms.ToolStripSeparator();
		this.CameraModeButton = new System.Windows.Forms.ToolStripSplitButton();
		this.CameraPerspectiveButton = new System.Windows.Forms.ToolStripMenuItem();
		this.CameraMapViewButton = new System.Windows.Forms.ToolStripMenuItem();
		this.CameraOrthographicButton = new System.Windows.Forms.ToolStripMenuItem();
		this.Separator8 = new System.Windows.Forms.ToolStripSeparator();
		this.RunSimulationButton = new System.Windows.Forms.ToolStripButton();
		this.ResetSimulationButton = new System.Windows.Forms.ToolStripButton();
		this.LockStreamPosButton = new System.Windows.Forms.ToolStripButton();
		this.Separator9 = new System.Windows.Forms.ToolStripSeparator();
		this.SettingsButton = new System.Windows.Forms.ToolStripButton();
		this.MainToolStrip.SuspendLayout();
		base.SuspendLayout();
		this.MainToolStrip.Items.AddRange(this.NewButton, this.OpenButton, this.SaveButton, this.SaveAllButton, this.Separator1, this.MouseSelectButton, this.SelectionModeButton, this.Separator2, this.GizmoModeButton, this.TransformButton, this.MoveButton, this.RotateButton, this.ScaleButton, this.TransformSpaceButton, this.SnapButton, this.Separator3, this.EditMeshButton, this.EditMeshFacesButton, this.EditMeshEdgesButton, this.EditMeshVertsButton, this.SeparatorEditMesh, this.UndoButton, this.RedoButton, this.Separator4, this.ProjectExplorerButton, this.SelectionInfoButton, this.ExportWindowButton, this.TextureEditorButton, this.HierarchyButton, this.ObjectBrowserButton, this.Separator5, this.AddItemButton, this.DeleteItemButton, this.ItemPropertiesButton, this.Separator6, this.CopyButton, this.PasteButton, this.Separator7, this.CameraModeButton, this.Separator8, this.RunSimulationButton, this.ResetSimulationButton, this.LockStreamPosButton, this.Separator9, this.SettingsButton);
		this.MainToolStrip.Location = new System.Drawing.Point(0, 0);
		this.MainToolStrip.Name = "MainToolStrip";
		this.MainToolStrip.Size = new System.Drawing.Size(1024, 25);
		this.MainToolStrip.TabIndex = 0;
		this.MainToolStrip.Text = "Main Toolbar";
		this.NewButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.NewButton.DropDownItems.AddRange(this.NewFileButton, this.NewProjectButton);
		this.NewButton.Enabled = false;
		this.NewButton.Image = (System.Drawing.Image)resources.GetObject("NewButton.Image");
		this.NewButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.NewButton.Name = "NewButton";
		this.NewButton.Size = new System.Drawing.Size(32, 22);
		this.NewButton.Text = "New...";
		this.NewButton.ToolTipText = "New... (Ctrl+N)";
		this.NewButton.ButtonClick += new System.EventHandler(this.NewButton_ButtonClick);
		this.NewFileButton.Name = "NewFileButton";
		this.NewFileButton.Size = new System.Drawing.Size(138, 22);
		this.NewFileButton.Text = "New File...";
		this.NewFileButton.Click += new System.EventHandler(this.NewFileButton_Click);
		this.NewProjectButton.Name = "NewProjectButton";
		this.NewProjectButton.Size = new System.Drawing.Size(138, 22);
		this.NewProjectButton.Text = "New Project";
		this.NewProjectButton.Click += new System.EventHandler(this.NewProjectButton_Click);
		this.OpenButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.OpenButton.DropDownItems.AddRange(this.OpenFilesButton, this.OpenFolderButton);
		this.OpenButton.Image = (System.Drawing.Image)resources.GetObject("OpenButton.Image");
		this.OpenButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.OpenButton.Name = "OpenButton";
		this.OpenButton.Size = new System.Drawing.Size(32, 22);
		this.OpenButton.Text = "Open...";
		this.OpenButton.ToolTipText = "Open... (Ctrl+O)";
		this.OpenButton.ButtonClick += new System.EventHandler(this.OpenButton_ButtonClick);
		this.OpenFilesButton.Name = "OpenFilesButton";
		this.OpenFilesButton.Size = new System.Drawing.Size(148, 22);
		this.OpenFilesButton.Text = "Open Files...";
		this.OpenFilesButton.Click += new System.EventHandler(this.OpenFilesButton_Click);
		this.OpenFolderButton.Name = "OpenFolderButton";
		this.OpenFolderButton.Size = new System.Drawing.Size(148, 22);
		this.OpenFolderButton.Text = "Open Folder...";
		this.OpenFolderButton.Click += new System.EventHandler(this.OpenFolderButton_Click);
		this.SaveButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.SaveButton.Enabled = false;
		this.SaveButton.Image = (System.Drawing.Image)resources.GetObject("SaveButton.Image");
		this.SaveButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.SaveButton.Name = "SaveButton";
		this.SaveButton.Size = new System.Drawing.Size(23, 22);
		this.SaveButton.Text = "Save";
		this.SaveButton.ToolTipText = "Save (Ctrl+S)";
		this.SaveButton.Click += new System.EventHandler(this.SaveButton_Click);
		this.SaveAllButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.SaveAllButton.Enabled = false;
		this.SaveAllButton.Image = (System.Drawing.Image)resources.GetObject("SaveAllButton.Image");
		this.SaveAllButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.SaveAllButton.Name = "SaveAllButton";
		this.SaveAllButton.Size = new System.Drawing.Size(23, 22);
		this.SaveAllButton.Text = "Save All";
		this.SaveAllButton.ToolTipText = "Save All (Ctrl+Shift+S)";
		this.SaveAllButton.Click += new System.EventHandler(this.SaveAllButton_Click);
		this.Separator1.Name = "Separator1";
		this.Separator1.Size = new System.Drawing.Size(6, 25);
		this.MouseSelectButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.MouseSelectButton.Image = (System.Drawing.Image)resources.GetObject("MouseSelectButton.Image");
		this.MouseSelectButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.MouseSelectButton.Name = "MouseSelectButton";
		this.MouseSelectButton.Size = new System.Drawing.Size(23, 22);
		this.MouseSelectButton.Text = "Mouse Select";
		this.MouseSelectButton.Click += new System.EventHandler(this.MouseSelectButton_Click);
		this.SelectionModeButton.CheckedBorderColor = System.Drawing.SystemColors.MenuHighlight;
		this.SelectionModeButton.DropDownItems.AddRange(this.SelectionModeListButton);
		this.SelectionModeButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.SelectionModeButton.Name = "SelectionModeButton";
		this.SelectionModeButton.Size = new System.Drawing.Size(53, 22);
		this.SelectionModeButton.Text = "Entity";
		this.SelectionModeButton.ToolTipText = "Selection Mode";
		this.SelectionModeButton.ButtonClick += new System.EventHandler(this.SelectionModeButton_ButtonClick);
		this.SelectionModeListButton.Name = "SelectionModeListButton";
		this.SelectionModeListButton.Size = new System.Drawing.Size(174, 22);
		this.SelectionModeListButton.Text = "Selection mode list";
		this.SelectionModeListButton.Click += new System.EventHandler(this.SelectionModeListButton_Click);
		this.Separator2.Name = "Separator2";
		this.Separator2.Size = new System.Drawing.Size(6, 25);
		this.GizmoModeButton.CheckedBorderColor = System.Drawing.SystemColors.MenuHighlight;
		this.GizmoModeButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.GizmoModeButton.DropDownItems.AddRange(this.GizmoModeTransformButton, this.GizmoModeMoveButton, this.GizmoModeRotateButton, this.GizmoModeScaleButton, this.GizmoModeShowButtonsButton);
		this.GizmoModeButton.Image = (System.Drawing.Image)resources.GetObject("GizmoModeButton.Image");
		this.GizmoModeButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.GizmoModeButton.Name = "GizmoModeButton";
		this.GizmoModeButton.Size = new System.Drawing.Size(32, 22);
		this.GizmoModeButton.Text = "Gizmo Mode: Transform";
		this.GizmoModeButton.ButtonClick += new System.EventHandler(this.GizmoModeButton_ButtonClick);
		this.GizmoModeTransformButton.Image = (System.Drawing.Image)resources.GetObject("GizmoModeTransformButton.Image");
		this.GizmoModeTransformButton.Name = "GizmoModeTransformButton";
		this.GizmoModeTransformButton.Size = new System.Drawing.Size(189, 22);
		this.GizmoModeTransformButton.Text = "Transform";
		this.GizmoModeTransformButton.Click += new System.EventHandler(this.GizmoModeTransformButton_Click);
		this.GizmoModeMoveButton.Image = (System.Drawing.Image)resources.GetObject("GizmoModeMoveButton.Image");
		this.GizmoModeMoveButton.Name = "GizmoModeMoveButton";
		this.GizmoModeMoveButton.Size = new System.Drawing.Size(189, 22);
		this.GizmoModeMoveButton.Text = "Move";
		this.GizmoModeMoveButton.Click += new System.EventHandler(this.GizmoModeMoveButton_Click);
		this.GizmoModeRotateButton.Image = (System.Drawing.Image)resources.GetObject("GizmoModeRotateButton.Image");
		this.GizmoModeRotateButton.Name = "GizmoModeRotateButton";
		this.GizmoModeRotateButton.Size = new System.Drawing.Size(189, 22);
		this.GizmoModeRotateButton.Text = "Rotate";
		this.GizmoModeRotateButton.Click += new System.EventHandler(this.GizmoModeRotateButton_Click);
		this.GizmoModeScaleButton.Image = (System.Drawing.Image)resources.GetObject("GizmoModeScaleButton.Image");
		this.GizmoModeScaleButton.Name = "GizmoModeScaleButton";
		this.GizmoModeScaleButton.Size = new System.Drawing.Size(189, 22);
		this.GizmoModeScaleButton.Text = "Scale";
		this.GizmoModeScaleButton.Click += new System.EventHandler(this.GizmoModeScaleButton_Click);
		this.GizmoModeShowButtonsButton.Name = "GizmoModeShowButtonsButton";
		this.GizmoModeShowButtonsButton.Size = new System.Drawing.Size(189, 22);
		this.GizmoModeShowButtonsButton.Text = "Show Toolbar Buttons";
		this.GizmoModeShowButtonsButton.Click += new System.EventHandler(this.GizmoModeShowButtonsButton_Click);
		this.TransformButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.TransformButton.Image = (System.Drawing.Image)resources.GetObject("TransformButton.Image");
		this.TransformButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.TransformButton.Name = "TransformButton";
		this.TransformButton.Size = new System.Drawing.Size(23, 22);
		this.TransformButton.Text = "Transform";
		this.TransformButton.Visible = false;
		this.TransformButton.Click += new System.EventHandler(this.TransformButton_Click);
		this.MoveButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.MoveButton.Image = (System.Drawing.Image)resources.GetObject("MoveButton.Image");
		this.MoveButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.MoveButton.Name = "MoveButton";
		this.MoveButton.Size = new System.Drawing.Size(23, 22);
		this.MoveButton.Text = "Move";
		this.MoveButton.ToolTipText = "Move";
		this.MoveButton.Visible = false;
		this.MoveButton.Click += new System.EventHandler(this.MoveButton_Click);
		this.RotateButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.RotateButton.Image = (System.Drawing.Image)resources.GetObject("RotateButton.Image");
		this.RotateButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.RotateButton.Name = "RotateButton";
		this.RotateButton.Size = new System.Drawing.Size(23, 22);
		this.RotateButton.Text = "Rotate";
		this.RotateButton.ToolTipText = "Rotate";
		this.RotateButton.Visible = false;
		this.RotateButton.Click += new System.EventHandler(this.RotateButton_Click);
		this.ScaleButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ScaleButton.Image = (System.Drawing.Image)resources.GetObject("ScaleButton.Image");
		this.ScaleButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ScaleButton.Name = "ScaleButton";
		this.ScaleButton.Size = new System.Drawing.Size(23, 22);
		this.ScaleButton.Text = "Scale";
		this.ScaleButton.ToolTipText = "Scale";
		this.ScaleButton.Visible = false;
		this.ScaleButton.Click += new System.EventHandler(this.ScaleButton_Click);
		this.TransformSpaceButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.TransformSpaceButton.DropDownItems.AddRange(this.ObjectSpaceButton, this.WorldSpaceButton);
		this.TransformSpaceButton.Image = (System.Drawing.Image)resources.GetObject("TransformSpaceButton.Image");
		this.TransformSpaceButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.TransformSpaceButton.Name = "TransformSpaceButton";
		this.TransformSpaceButton.Size = new System.Drawing.Size(32, 22);
		this.TransformSpaceButton.Text = "Toggle transform space";
		this.TransformSpaceButton.ButtonClick += new System.EventHandler(this.TransformSpaceButton_ButtonClick);
		this.ObjectSpaceButton.Checked = true;
		this.ObjectSpaceButton.CheckState = System.Windows.Forms.CheckState.Checked;
		this.ObjectSpaceButton.Image = (System.Drawing.Image)resources.GetObject("ObjectSpaceButton.Image");
		this.ObjectSpaceButton.Name = "ObjectSpaceButton";
		this.ObjectSpaceButton.Size = new System.Drawing.Size(142, 22);
		this.ObjectSpaceButton.Text = "Object space";
		this.ObjectSpaceButton.Click += new System.EventHandler(this.ObjectSpaceButton_Click);
		this.WorldSpaceButton.Image = (System.Drawing.Image)resources.GetObject("WorldSpaceButton.Image");
		this.WorldSpaceButton.Name = "WorldSpaceButton";
		this.WorldSpaceButton.Size = new System.Drawing.Size(142, 22);
		this.WorldSpaceButton.Text = "World space";
		this.WorldSpaceButton.Click += new System.EventHandler(this.WorldSpaceButton_Click);
		this.SnapButton.CheckedBorderColor = System.Drawing.SystemColors.MenuHighlight;
		this.SnapButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.SnapButton.DropDownItems.AddRange(this.SnapToGroundButton, this.SnapToGridButton, this.SnapToGroundGridButton);
		this.SnapButton.Enabled = false;
		this.SnapButton.Image = (System.Drawing.Image)resources.GetObject("SnapButton.Image");
		this.SnapButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.SnapButton.Name = "SnapButton";
		this.SnapButton.Size = new System.Drawing.Size(32, 22);
		this.SnapButton.Text = "Snap to Ground";
		this.SnapButton.Visible = false;
		this.SnapButton.ButtonClick += new System.EventHandler(this.SnapButton_ButtonClick);
		this.SnapToGroundButton.Image = (System.Drawing.Image)resources.GetObject("SnapToGroundButton.Image");
		this.SnapToGroundButton.Name = "SnapToGroundButton";
		this.SnapToGroundButton.Size = new System.Drawing.Size(205, 22);
		this.SnapToGroundButton.Text = "Snap to Ground";
		this.SnapToGroundButton.Click += new System.EventHandler(this.SnapToGroundButton_Click);
		this.SnapToGridButton.Image = (System.Drawing.Image)resources.GetObject("SnapToGridButton.Image");
		this.SnapToGridButton.Name = "SnapToGridButton";
		this.SnapToGridButton.Size = new System.Drawing.Size(205, 22);
		this.SnapToGridButton.Text = "Snap to Grid";
		this.SnapToGridButton.Click += new System.EventHandler(this.SnapToGridButton_Click);
		this.SnapToGroundGridButton.Image = (System.Drawing.Image)resources.GetObject("SnapToGroundGridButton.Image");
		this.SnapToGroundGridButton.Name = "SnapToGroundGridButton";
		this.SnapToGroundGridButton.Size = new System.Drawing.Size(205, 22);
		this.SnapToGroundGridButton.Text = "Snap to Grid and Ground";
		this.SnapToGroundGridButton.Click += new System.EventHandler(this.SnapToGroundGridButton_Click);
		this.Separator3.Name = "Separator3";
		this.Separator3.Size = new System.Drawing.Size(6, 25);
		this.EditMeshButton.CheckedBorderColor = System.Drawing.SystemColors.MenuHighlight;
		this.EditMeshButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.EditMeshButton.DropDownItems.AddRange(this.EditMeshMenuFacesButton, this.EditMeshMenuEdgesButton, this.EditMeshMenuVertsButton, this.EditMeshShowButtonsButton);
		this.EditMeshButton.Image = (System.Drawing.Image)resources.GetObject("EditMeshButton.Image");
		this.EditMeshButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.EditMeshButton.Name = "EditMeshButton";
		this.EditMeshButton.Size = new System.Drawing.Size(32, 22);
		this.EditMeshButton.Text = "Edit Mesh: Faces";
		this.EditMeshButton.ButtonClick += new System.EventHandler(this.EditMeshButton_ButtonClick);
		this.EditMeshMenuFacesButton.Image = (System.Drawing.Image)resources.GetObject("EditMeshMenuFacesButton.Image");
		this.EditMeshMenuFacesButton.Name = "EditMeshMenuFacesButton";
		this.EditMeshMenuFacesButton.Size = new System.Drawing.Size(189, 22);
		this.EditMeshMenuFacesButton.Text = "Edit Mesh Faces";
		this.EditMeshMenuFacesButton.Click += new System.EventHandler(this.EditMeshMenuFacesButton_Click);
		this.EditMeshMenuEdgesButton.Image = (System.Drawing.Image)resources.GetObject("EditMeshMenuEdgesButton.Image");
		this.EditMeshMenuEdgesButton.Name = "EditMeshMenuEdgesButton";
		this.EditMeshMenuEdgesButton.Size = new System.Drawing.Size(189, 22);
		this.EditMeshMenuEdgesButton.Text = "Edit Mesh Edges";
		this.EditMeshMenuEdgesButton.Click += new System.EventHandler(this.EditMeshMenuEdgesButton_Click);
		this.EditMeshMenuVertsButton.Image = (System.Drawing.Image)resources.GetObject("EditMeshMenuVertsButton.Image");
		this.EditMeshMenuVertsButton.Name = "EditMeshMenuVertsButton";
		this.EditMeshMenuVertsButton.Size = new System.Drawing.Size(189, 22);
		this.EditMeshMenuVertsButton.Text = "Edit Mesh Vertices";
		this.EditMeshMenuVertsButton.Click += new System.EventHandler(this.EditMeshMenuVerticesButton_Click);
		this.EditMeshShowButtonsButton.Name = "EditMeshShowButtonsButton";
		this.EditMeshShowButtonsButton.Size = new System.Drawing.Size(189, 22);
		this.EditMeshShowButtonsButton.Text = "Show Toolbar Buttons";
		this.EditMeshShowButtonsButton.Click += new System.EventHandler(this.EditMeshShowButtonsButton_Click);
		this.EditMeshFacesButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.EditMeshFacesButton.Image = (System.Drawing.Image)resources.GetObject("EditMeshFacesButton.Image");
		this.EditMeshFacesButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.EditMeshFacesButton.Name = "EditMeshFacesButton";
		this.EditMeshFacesButton.Size = new System.Drawing.Size(23, 22);
		this.EditMeshFacesButton.Text = "Edit Mesh Faces";
		this.EditMeshFacesButton.Visible = false;
		this.EditMeshFacesButton.Click += new System.EventHandler(this.EditMeshFacesButton_Click);
		this.EditMeshEdgesButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.EditMeshEdgesButton.Image = (System.Drawing.Image)resources.GetObject("EditMeshEdgesButton.Image");
		this.EditMeshEdgesButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.EditMeshEdgesButton.Name = "EditMeshEdgesButton";
		this.EditMeshEdgesButton.Size = new System.Drawing.Size(23, 22);
		this.EditMeshEdgesButton.Text = "Edit Mesh Edges";
		this.EditMeshEdgesButton.Visible = false;
		this.EditMeshEdgesButton.Click += new System.EventHandler(this.EditMeshEdgesButton_Click);
		this.EditMeshVertsButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.EditMeshVertsButton.Image = (System.Drawing.Image)resources.GetObject("EditMeshVertsButton.Image");
		this.EditMeshVertsButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.EditMeshVertsButton.Name = "EditMeshVertsButton";
		this.EditMeshVertsButton.Size = new System.Drawing.Size(23, 22);
		this.EditMeshVertsButton.Text = "Edit Mesh Vertices";
		this.EditMeshVertsButton.Visible = false;
		this.EditMeshVertsButton.Click += new System.EventHandler(this.EditMeshVertsButton_Click);
		this.SeparatorEditMesh.Name = "SeparatorEditMesh";
		this.SeparatorEditMesh.Size = new System.Drawing.Size(6, 25);
		this.UndoButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.UndoButton.DropDownItems.AddRange(this.UndoListButton);
		this.UndoButton.Enabled = false;
		this.UndoButton.Image = (System.Drawing.Image)resources.GetObject("UndoButton.Image");
		this.UndoButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.UndoButton.Name = "UndoButton";
		this.UndoButton.Size = new System.Drawing.Size(32, 22);
		this.UndoButton.Text = "Undo";
		this.UndoButton.ToolTipText = "Undo (Ctrl+Z)";
		this.UndoButton.ButtonClick += new System.EventHandler(this.UndoButton_ButtonClick);
		this.UndoListButton.Name = "UndoListButton";
		this.UndoListButton.Size = new System.Drawing.Size(121, 22);
		this.UndoListButton.Text = "Undo list";
		this.UndoListButton.Click += new System.EventHandler(this.UndoListButton_Click);
		this.RedoButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.RedoButton.DropDownItems.AddRange(this.RedoListButton);
		this.RedoButton.Enabled = false;
		this.RedoButton.Image = (System.Drawing.Image)resources.GetObject("RedoButton.Image");
		this.RedoButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.RedoButton.Name = "RedoButton";
		this.RedoButton.Size = new System.Drawing.Size(32, 22);
		this.RedoButton.Text = "Redo";
		this.RedoButton.ToolTipText = "Redo (Ctrl+Y)";
		this.RedoButton.ButtonClick += new System.EventHandler(this.RedoButton_ButtonClick);
		this.RedoListButton.Name = "RedoListButton";
		this.RedoListButton.Size = new System.Drawing.Size(119, 22);
		this.RedoListButton.Text = "Redo list";
		this.RedoListButton.Click += new System.EventHandler(this.RedoListButton_Click);
		this.Separator4.Name = "Separator4";
		this.Separator4.Size = new System.Drawing.Size(6, 25);
		this.ProjectExplorerButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ProjectExplorerButton.Image = (System.Drawing.Image)resources.GetObject("ProjectExplorerButton.Image");
		this.ProjectExplorerButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ProjectExplorerButton.Name = "ProjectExplorerButton";
		this.ProjectExplorerButton.Size = new System.Drawing.Size(23, 22);
		this.ProjectExplorerButton.Text = "Project Explorer";
		this.ProjectExplorerButton.Click += new System.EventHandler(this.ProjectExplorerButton_Click);
		this.SelectionInfoButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.SelectionInfoButton.Image = (System.Drawing.Image)resources.GetObject("SelectionInfoButton.Image");
		this.SelectionInfoButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.SelectionInfoButton.Name = "SelectionInfoButton";
		this.SelectionInfoButton.Size = new System.Drawing.Size(23, 22);
		this.SelectionInfoButton.Text = "Selection Information";
		this.SelectionInfoButton.Click += new System.EventHandler(this.SelectionInfoButton_Click);
		this.ExportWindowButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ExportWindowButton.Image = (System.Drawing.Image)resources.GetObject("ExportWindowButton.Image");
		this.ExportWindowButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ExportWindowButton.Name = "ExportWindowButton";
		this.ExportWindowButton.Size = new System.Drawing.Size(23, 22);
		this.ExportWindowButton.Text = "Export Selection...";
		this.ExportWindowButton.Click += new System.EventHandler(this.ExportWindowButton_Click);
		this.TextureEditorButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.TextureEditorButton.Enabled = false;
		this.TextureEditorButton.Image = (System.Drawing.Image)resources.GetObject("TextureEditorButton.Image");
		this.TextureEditorButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.TextureEditorButton.Name = "TextureEditorButton";
		this.TextureEditorButton.Size = new System.Drawing.Size(23, 22);
		this.TextureEditorButton.Text = "Texture Editor";
		this.TextureEditorButton.Click += new System.EventHandler(this.TextureEditorButton_Click);
		this.HierarchyButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.HierarchyButton.Image = (System.Drawing.Image)resources.GetObject("HierarchyButton.Image");
		this.HierarchyButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.HierarchyButton.Name = "HierarchyButton";
		this.HierarchyButton.Size = new System.Drawing.Size(23, 22);
		this.HierarchyButton.Text = "Hierarchy";
		this.HierarchyButton.Click += new System.EventHandler(this.HierarchyButton_Click);
		this.ObjectBrowserButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ObjectBrowserButton.Image = (System.Drawing.Image)resources.GetObject("ObjectBrowserButton.Image");
		this.ObjectBrowserButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ObjectBrowserButton.Name = "ObjectBrowserButton";
		this.ObjectBrowserButton.Size = new System.Drawing.Size(23, 22);
		this.ObjectBrowserButton.Text = "Object Browser";
		this.ObjectBrowserButton.Visible = false;
		this.ObjectBrowserButton.Click += new System.EventHandler(this.ObjectBrowserButton_Click);
		this.Separator5.Name = "Separator5";
		this.Separator5.Size = new System.Drawing.Size(6, 25);
		this.AddItemButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.AddItemButton.Image = (System.Drawing.Image)resources.GetObject("AddItemButton.Image");
		this.AddItemButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.AddItemButton.Name = "AddItemButton";
		this.AddItemButton.Size = new System.Drawing.Size(23, 22);
		this.AddItemButton.Text = "Create Objects...";
		this.AddItemButton.Click += new System.EventHandler(this.AddItemButton_Click);
		this.DeleteItemButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.DeleteItemButton.Image = (System.Drawing.Image)resources.GetObject("DeleteItemButton.Image");
		this.DeleteItemButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.DeleteItemButton.Name = "DeleteItemButton";
		this.DeleteItemButton.Size = new System.Drawing.Size(23, 22);
		this.DeleteItemButton.Text = "Delete Objects...";
		this.DeleteItemButton.Click += new System.EventHandler(this.DeleteItemButton_Click);
		this.ItemPropertiesButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ItemPropertiesButton.Image = (System.Drawing.Image)resources.GetObject("ItemPropertiesButton.Image");
		this.ItemPropertiesButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ItemPropertiesButton.Name = "ItemPropertiesButton";
		this.ItemPropertiesButton.Size = new System.Drawing.Size(23, 22);
		this.ItemPropertiesButton.Text = "Item Properties";
		this.ItemPropertiesButton.Click += new System.EventHandler(this.ItemPropertiesButton_Click);
		this.Separator6.Name = "Separator6";
		this.Separator6.Size = new System.Drawing.Size(6, 25);
		this.CopyButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.CopyButton.Enabled = false;
		this.CopyButton.Image = (System.Drawing.Image)resources.GetObject("CopyButton.Image");
		this.CopyButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.CopyButton.Name = "CopyButton";
		this.CopyButton.Size = new System.Drawing.Size(23, 22);
		this.CopyButton.Text = "Copy";
		this.CopyButton.ToolTipText = "Copy (Ctrl+C)";
		this.CopyButton.Click += new System.EventHandler(this.CopyButton_Click);
		this.PasteButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.PasteButton.Enabled = false;
		this.PasteButton.Image = (System.Drawing.Image)resources.GetObject("PasteButton.Image");
		this.PasteButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.PasteButton.Name = "PasteButton";
		this.PasteButton.Size = new System.Drawing.Size(23, 22);
		this.PasteButton.Text = "Paste";
		this.PasteButton.ToolTipText = "Paste (Ctrl+V)";
		this.PasteButton.Click += new System.EventHandler(this.PasteButton_Click);
		this.Separator7.Name = "Separator7";
		this.Separator7.Size = new System.Drawing.Size(6, 25);
		this.CameraModeButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.CameraModeButton.DropDownItems.AddRange(this.CameraPerspectiveButton, this.CameraMapViewButton, this.CameraOrthographicButton);
		this.CameraModeButton.Enabled = false;
		this.CameraModeButton.Image = (System.Drawing.Image)resources.GetObject("CameraModeButton.Image");
		this.CameraModeButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.CameraModeButton.Name = "CameraModeButton";
		this.CameraModeButton.Size = new System.Drawing.Size(32, 22);
		this.CameraModeButton.Text = "Camera Mode";
		this.CameraModeButton.Visible = false;
		this.CameraModeButton.ButtonClick += new System.EventHandler(this.CameraModeButton_ButtonClick);
		this.CameraPerspectiveButton.Checked = true;
		this.CameraPerspectiveButton.CheckState = System.Windows.Forms.CheckState.Checked;
		this.CameraPerspectiveButton.Image = (System.Drawing.Image)resources.GetObject("CameraPerspectiveButton.Image");
		this.CameraPerspectiveButton.Name = "CameraPerspectiveButton";
		this.CameraPerspectiveButton.Size = new System.Drawing.Size(145, 22);
		this.CameraPerspectiveButton.Text = "Perspective";
		this.CameraPerspectiveButton.Click += new System.EventHandler(this.CameraPerspectiveButton_Click);
		this.CameraMapViewButton.Image = (System.Drawing.Image)resources.GetObject("CameraMapViewButton.Image");
		this.CameraMapViewButton.Name = "CameraMapViewButton";
		this.CameraMapViewButton.Size = new System.Drawing.Size(145, 22);
		this.CameraMapViewButton.Text = "Map View";
		this.CameraMapViewButton.Click += new System.EventHandler(this.CameraMapViewButton_Click);
		this.CameraOrthographicButton.Image = (System.Drawing.Image)resources.GetObject("CameraOrthographicButton.Image");
		this.CameraOrthographicButton.Name = "CameraOrthographicButton";
		this.CameraOrthographicButton.Size = new System.Drawing.Size(145, 22);
		this.CameraOrthographicButton.Text = "Orthographic";
		this.CameraOrthographicButton.Click += new System.EventHandler(this.CameraOrthographicButton_Click);
		this.Separator8.Name = "Separator8";
		this.Separator8.Size = new System.Drawing.Size(6, 25);
		this.Separator8.Visible = false;
		this.RunSimulationButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.RunSimulationButton.Image = (System.Drawing.Image)resources.GetObject("RunSimulationButton.Image");
		this.RunSimulationButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.RunSimulationButton.Name = "RunSimulationButton";
		this.RunSimulationButton.Size = new System.Drawing.Size(23, 22);
		this.RunSimulationButton.Text = "Run Simulation";
		this.RunSimulationButton.Click += new System.EventHandler(this.RunSimulationButton_Click);
		this.ResetSimulationButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.ResetSimulationButton.Image = (System.Drawing.Image)resources.GetObject("ResetSimulationButton.Image");
		this.ResetSimulationButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.ResetSimulationButton.Name = "ResetSimulationButton";
		this.ResetSimulationButton.Size = new System.Drawing.Size(23, 22);
		this.ResetSimulationButton.Text = "Reset Simulation";
		this.ResetSimulationButton.Click += new System.EventHandler(this.ResetSimulationButton_Click);
		this.LockStreamPosButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.LockStreamPosButton.Image = (System.Drawing.Image)resources.GetObject("LockStreamPosButton.Image");
		this.LockStreamPosButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.LockStreamPosButton.Name = "LockStreamPosButton";
		this.LockStreamPosButton.Size = new System.Drawing.Size(23, 22);
		this.LockStreamPosButton.Text = "Lock Streaming Position";
		this.LockStreamPosButton.Click += new System.EventHandler(this.LockStreamPosButton_Click);
		this.Separator9.Name = "Separator9";
		this.Separator9.Size = new System.Drawing.Size(6, 25);
		this.SettingsButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
		this.SettingsButton.Image = (System.Drawing.Image)resources.GetObject("SettingsButton.Image");
		this.SettingsButton.ImageTransparentColor = System.Drawing.Color.Magenta;
		this.SettingsButton.Name = "SettingsButton";
		this.SettingsButton.Size = new System.Drawing.Size(23, 22);
		this.SettingsButton.Text = "Settings";
		this.SettingsButton.Click += new System.EventHandler(this.SettingsButton_Click);
		base.AutoScaleDimensions = new System.Drawing.SizeF(7f, 15f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.Controls.Add(this.MainToolStrip);
		base.Margin = new System.Windows.Forms.Padding(4, 3, 4, 3);
		base.Name = "MainToolbar";
		base.Size = new System.Drawing.Size(1024, 141);
		this.MainToolStrip.ResumeLayout(false);
		this.MainToolStrip.PerformLayout();
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
