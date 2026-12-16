using System;
using System.IO;
using System.Numerics;
using System.Windows.Forms;
using Vanta.Core.Editor;
using Vanta.Core.Engine;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

public class MapEditorForm : SceneForm
{
	public ExploreForm ExploreForm { get; }
	public MapEditorLevel MapLevel { get; private set; }
	public Scene MapScene { get; private set; }

	private ToolStrip EditorToolbar;
	private ToolStripButton AddEntityButton;
	private ToolStripButton DeleteEntityButton;
	private ToolStripButton LoadYbnButton;
	private ToolStripButton ToggleBoundsButton;
	private ToolStripButton SaveYmapButton;
	private ToolStripLabel InfoLabel;

	public override bool UseFormBorderSetting => false;
	public override bool UseMaximisedSetting => false;
	public override bool UseMainMenu => false;
	public override bool UseLoadingScene => false;
	public override bool UseProjectPanel => false;

	public MapEditorForm(ExploreForm exploreForm)
	{
		ExploreForm = exploreForm;
		Text = "3D Map Editor - Vanta";
		BuildToolbar();
	}

	private void BuildToolbar()
	{
		EditorToolbar = new ToolStrip { Dock = DockStyle.Top };
		AddEntityButton = new ToolStripButton("Add Entity", null, AddEntityButton_Click);
		DeleteEntityButton = new ToolStripButton("Delete Selected", null, DeleteEntityButton_Click);
		LoadYbnButton = new ToolStripButton("Load YBN Bounds...", null, LoadYbnButton_Click);
		ToggleBoundsButton = new ToolStripButton("Show YBN Bounds", null, ToggleBoundsButton_Click)
		{
			CheckOnClick = true,
			Checked = true
		};
		SaveYmapButton = new ToolStripButton("Save YMAP...", null, SaveYmapButton_Click);
		InfoLabel = new ToolStripLabel("0 entities");

		EditorToolbar.Items.AddRange(new ToolStripItem[]
		{
			AddEntityButton,
			DeleteEntityButton,
			new ToolStripSeparator(),
			LoadYbnButton,
			ToggleBoundsButton,
			new ToolStripSeparator(),
			SaveYmapButton,
			new ToolStripSeparator(),
			InfoLabel
		});

		Controls.Add(EditorToolbar);
		EditorToolbar.BringToFront();
	}

	public void LoadYmap(GameArchiveFileInfo ymapFile, FileManager fileManager, byte[] rawData = null)
	{
		MapLevel = new MapEditorLevel(fileManager, ymapFile);
		MapLevel.LoadYmap(rawData);

		Text = $"{ymapFile.Name} - 3D Map Editor - Vanta";
		InfoLabel.Text = $"{MapLevel.Entities.Count} entities";

		PlayerUICreateOptions uiOptions = PlayerUICreateOptions.CreateUI | PlayerUICreateOptions.Menu | PlayerUICreateOptions.Mainbar | PlayerUICreateOptions.MainbarHierarchy;
		Scene scene = Scenes.CreateEarthScene(Core.SceneMan, null, MapLevel, uiOptions);
		scene.Camera.FollowEntity.Position = MapLevel.DefaultSpawnPoint;
		scene.Camera.TargetDistance = 25f;
		scene.Camera.CurrentDistance = 25f;
		scene.Player.FirstPersonMode = false;

		Core.SceneMan.AddScene(scene);
		Core.SceneMan.MainScene = scene;
		MapScene = scene;

		Editor.EnableSelectionEntityOutline = true;
		Editor.EnableEntityDefaultGizmo = true;
		Editor.Invoke(() =>
		{
			Editor.SetSelectionMode("Entity");
			Editor.ClearUndoHistory();
		});
	}

	private void AddEntityButton_Click(object sender, EventArgs e)
	{
		if (MapLevel == null || MapScene == null)
		{
			return;
		}
		string name = Prompt.ShowDialog(this, "Archetype name:", "Add Entity", "prop_cs_box_clothes");
		if (string.IsNullOrWhiteSpace(name))
		{
			return;
		}

		Vector3 spawnPos = MapScene.Camera.FollowEntity.Position;
		Entity added = MapLevel.AddPlacement(name.Trim(), spawnPos);
		InfoLabel.Text = $"{MapLevel.Entities.Count} entities";
		Editor.Invoke(() => Editor.Select(new EditorSelectionItem(MapLevel, added), add: false, addUndoStage: true));
	}

	private void DeleteEntityButton_Click(object sender, EventArgs e)
	{
		if (MapLevel == null || Editor?.CurrentSelection?.Items == null)
		{
			return;
		}
		foreach (EditorSelectionItem item in Editor.CurrentSelection.Items)
		{
			if (item.Entity != null)
			{
				MapLevel.RemovePlacement(item.Entity);
			}
		}
		Editor.Invoke(() => Editor.Select(default(EditorSelectionItem), add: false, addUndoStage: false));
		InfoLabel.Text = $"{MapLevel.Entities.Count} entities";
	}

	private void LoadYbnButton_Click(object sender, EventArgs e)
	{
		if (MapLevel == null)
		{
			return;
		}
		using OpenFileDialog ofd = new OpenFileDialog
		{
			Title = "Select YBN Collision Bounds",
			Filter = "YBN Files (*.ybn)|*.ybn|All Files (*.*)|*.*"
		};
		if (ofd.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}

		byte[] bytes = File.ReadAllBytes(ofd.FileName);
		GameArchiveFileInfo info = MapLevel.FileManager.CreateFileEntry(Path.GetFileName(ofd.FileName), ofd.FileName, ref bytes);
		MapLevel.AttachYbnBounds(info, bytes);
		InfoLabel.Text = $"{MapLevel.Entities.Count} entities ({MapLevel.YbnBoundsEntities.Count} YBN)";
	}

	private void ToggleBoundsButton_Click(object sender, EventArgs e)
	{
		MapLevel?.SetBoundsVisible(ToggleBoundsButton.Checked);
	}

	private void SaveYmapButton_Click(object sender, EventArgs e)
	{
		if (MapLevel == null)
		{
			return;
		}
		using SaveFileDialog sfd = new SaveFileDialog
		{
			Title = "Save YMAP",
			FileName = MapLevel.YmapFile.Name,
			Filter = "YMAP Files (*.ymap)|*.ymap|All Files (*.*)|*.*"
		};
		if (sfd.ShowDialog(this) == DialogResult.OK)
		{
			byte[] data = MapLevel.SaveYmapBytes();
			if (data != null)
			{
				File.WriteAllBytes(sfd.FileName, data);
				UpdateStatus($"Saved {sfd.FileName}");
			}
		}
	}
}
