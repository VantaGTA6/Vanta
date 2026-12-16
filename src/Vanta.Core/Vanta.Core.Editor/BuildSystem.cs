using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Core.Editor;

public class BuildSystem
{
	public EditorScene Editor;

	public ProjectManager ProjectMan;

	public Player Player;

	public Level Level;

	public List<BuildTool> AllTools = new List<BuildTool>();

	public List<BuildTool> PlayerTools = new List<BuildTool>();

	public HashSet<Entity> OverlayEntities = new HashSet<Entity>();

	public SceneView OverlayView;

	public SceneViewProjection OverlayProj;

	public Entity OverlayViewEntity;

	public static Setting OverlayAlphaSetting = Settings.Register("BuildSystem.OverlayAlpha", SettingType.Float, 0.85f);

	public List<BuildEntity> Entities = new List<BuildEntity>();

	public VoxelWorld VoxelWorld;

	public BuildAssetPlacerTool AssetPlacerTool;

	public BuildPrefabPlacerTool PrefabPlacerTool;

	public BuildTool CurrentTool;

	public BaseObject CreateContainer;

	public BuildSystem(EditorScene editor)
	{
		Editor = editor;
		Editor.Notify += Editor_Notify;
		ProjectMan = Editor.ProjectMan;
		ProjectMan.OnSelectionUIChanged += ProjectMan_OnSelectionUIChanged;
		ProjectMan.OnProjectUnloaded += ProjectMan_OnProjectUnloaded;
		ProjectMan.OnItemRemoved += ProjectMan_OnItemRemoved;
		OverlayView = SceneView.CreateTexture(editor, 1024, 768, OverlayAlphaSetting.GetFloat(), out OverlayViewEntity);
		InitTools();
	}

	private void InitTools()
	{
		PlayerTools.Add(new BuildBoxTool(this));
		PlayerTools.Add(new BuildDrawTool(this));
		PlayerTools.Add(new BuildVoxelSculptTool(this));
		AssetPlacerTool = new BuildAssetPlacerTool(this);
		PrefabPlacerTool = new BuildPrefabPlacerTool(this);
		AllTools.AddRange(PlayerTools);
		AllTools.Add(AssetPlacerTool);
		AllTools.Add(PrefabPlacerTool);
	}

	private void Editor_Notify(EditorNotifyType type, object arg)
	{
		switch (type)
		{
		case EditorNotifyType.GameChanged:
			Editor_GameChanged();
			break;
		case EditorNotifyType.SelectionChanged:
			Editor_SelectionChanged();
			break;
		}
	}

	private void Editor_GameChanged()
	{
		foreach (BuildTool allTool in AllTools)
		{
			allTool?.Reset();
			allTool?.Unequip();
		}
		CurrentTool = null;
		Level = Editor?.CurrentLevel;
		Player = Editor?.CurrentPlayer;
		ClearBuildEntities();
		SetCreateContainer(Editor.CurrentLevel);
	}

	private void Editor_SelectionChanged()
	{
		EditorSelectionItem[] array = Editor.CurrentSelection?.Items;
		if (array == null)
		{
			return;
		}
		EditorSelectionItem[] array2 = array;
		foreach (EditorSelectionItem editorSelectionItem in array2)
		{
			BaseObject baseObject = editorSelectionItem.Object;
			if (baseObject != null)
			{
				BaseObject container = baseObject.GetContainer();
				if (container != null)
				{
					SetCreateContainer(container);
					break;
				}
			}
		}
	}

	private void ProjectMan_OnSelectionUIChanged(ProjectItem[] selection)
	{
		if (selection == null || selection.Length == 0)
		{
			return;
		}
		ProjectItem projectItem = selection[0];
		if (projectItem == null)
		{
			return;
		}
		BaseObject cont = projectItem.EditorObject;
		if (cont != null && cont.GetCreateTypes() != null)
		{
			Editor.Invoke(() =>
			{
				SetCreateContainer(cont);
			});
		}
	}

	private void ProjectMan_OnProjectUnloaded(Project project)
	{
		Editor.Invoke(() =>
		{
			SetCreateContainer(null);
		});
	}

	private void ProjectMan_OnItemRemoved(ProjectItem item)
	{
		Editor.Invoke(() =>
		{
			SetCreateContainer(null);
		});
	}

	private void SetCreateContainer(BaseObject container)
	{
		if (container is StreamingLevelBase)
		{
			container = null;
		}
		if (CreateContainer != container)
		{
			CreateContainer = container;
			AssetPlacerTool?.CreateContainerChanged();
		}
	}

	public void EditorUpdate(InputManager input, float elapsed)
	{
		CurrentTool?.EditorUpdate(elapsed);
		if (OverlayEntities.Count <= 0)
		{
			return;
		}
		OverlayView.UpdateAndClear(Editor.Camera);
		OverlayProj = OverlayView.FindProjection(Level);
		if (OverlayProj != null)
		{
			Editor.SceneViews.Add(OverlayView);
			Editor.RenderOverlayEntity(OverlayViewEntity);
			foreach (Entity overlayEntity in OverlayEntities)
			{
				OverlayProj.Entities.Add(overlayEntity);
			}
		}
		OverlayEntities.Clear();
	}

	public void DrawOverlay(Entity overlay)
	{
		OverlayEntities.Add(overlay);
	}

	public void DrawBuildOverlays(BuildEntity build)
	{
		BuildDrawNode[] array = build?.DrawNodes;
		if (array == null)
		{
			return;
		}
		BuildDrawNode[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			BuildDrawingOverlay buildDrawingOverlay = array2[i]?.DrawingOverlay;
			if (buildDrawingOverlay != null)
			{
				OverlayEntities.Add(buildDrawingOverlay);
			}
		}
	}

	public BuildEntity CreateBuildEntity(in Vector3 pos, in Quaternion ori)
	{
		BuildEntity buildEntity = new BuildEntity(this);
		buildEntity.SetTransform(in pos, in ori);
		Entities.Add(buildEntity);
		AddToWorld(buildEntity);
		return buildEntity;
	}

	public void DeleteBuildEntity(BuildEntity e)
	{
		Entities.Remove(e);
		RemoveFromWorld(e);
	}

	public void ClearBuildEntities()
	{
		Entities.Clear();
		if (VoxelWorld?.Generator == null || Editor.Game != null)
		{
			VoxelWorld = null;
		}
	}

	public void AddToWorld(Entity e)
	{
		Level?.Add(e, temp: true);
	}

	public void RemoveFromWorld(Entity e)
	{
		Level?.Remove(e);
	}

	public VoxelWorld EnsureVoxelWorld()
	{
		if (VoxelWorld == null)
		{
			VoxelWorld = new VoxelWorld();
			VoxelWorld.SetVoxelSize(0.25f);
			VoxelWorld.StreamPlayer = Player;
			if (Level != null)
			{
				Level.Add(VoxelWorld);
			}
		}
		return VoxelWorld;
	}
}
