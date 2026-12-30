using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

public class EditorScene : Scene
{
	public event Action<bool> MapSaveRequested;
	/// <summary>A key of the map menu: "Places", "New" or "Open".</summary>
	public event Action<string> MapCommandRequested;

	/// <summary>Raised after a rectangle was drawn, with how many objects are selected.</summary>
	public event Action<int> AreaSelected;

	public string[] AvailableSelectionModes;

	public string[] DefaultSelectionModes = new string[5] { "Entity", "Light", "Physics", "Navmesh", "Skeleton" };

	public string SelectionMode = "Entity";

	public JenkHash SelectionModeHash = JenkHash.GenHash("Entity");

	public MeshSelectionMode MeshSelectionMode;

	public EditorSelectionItem HoveredItem;

	public List<EditorSelectionItem> SelectionItems = new List<EditorSelectionItem>();

	public Stack<EditorSelection> UndoStack = new Stack<EditorSelection>();

	public Stack<EditorSelection> RedoStack = new Stack<EditorSelection>();

	public EditorSelection CurrentSelection = new EditorSelection();

	public EditorTransformSpace TransformSpace;

	private EditorHighlightCache HighlightCache = new EditorHighlightCache();

	private HashSet<EditorHelperPiece> SelectionHelpers = new HashSet<EditorHelperPiece>();

	private HashSet<Entity> OutlineSkipEntities = new HashSet<Entity>();

	public EditorOutlineType HoverOutlineType = EditorOutlineType.Shape;

	public EditorOutlineType SelectionOutlineType = EditorOutlineType.Shape;

	public bool EnableSelectionEntityOutline = true;

	public bool EnableEntityDefaultGizmo = true;

	public bool EnableSelectionColourOverride;

	public ColourF SelectionColourOverride;

	public float SelectionColourOverrideFill;

	public float SelectionColourOverrideHover;

	public static Setting HoverOutlineTypeSetting = Settings.Register("Editor.HoverOutlineType", SettingType.String, "Shape");

	public static Setting HoverOutlineColourSetting = Settings.Register("Editor.HoverOutlineColour", SettingType.Vector4, new Vector4(1f, 1f, 1f, 0.3f));

	public static Setting SelectionOutlineTypeSetting = Settings.Register("Editor.SelectionOutlineType", SettingType.String, "Shape");

	public static Setting SelectionOutlineColourSetting = Settings.Register("Editor.SelectionOutlineColour", SettingType.Vector4, new Vector4(0f, 1f, 0f, 0.5f));

	public static Setting HelperOverlayAlphaSetting = Settings.Register("Editor.HelperOverlayAlpha", SettingType.Float, 0.85f);

	public static Setting HelperRenderModeSetting = Settings.Register("Editor.HelperRenderMode", SettingType.String, "Overlay");

	public static Setting RotationSnappingSetting = Settings.Register("Editor.RotationSnapping", SettingType.Float, 0f);

	public static Setting MoveSnappingSetting = Settings.Register("Editor.MoveSnapping", SettingType.Float, 0f);

	public static Setting HoverNameLabelSetting = Settings.Register("Editor.HoverNameLabel", SettingType.String, "Below");

	public static Setting SelectMeshEdgeDistSetting = Settings.Register("Editor.SelectMeshEdgeDist", SettingType.Float, 0.01f);

	public static Setting SelectMeshVertexDistSetting = Settings.Register("Editor.SelectMeshVertexDist", SettingType.Float, 0.01f);

	public static Setting MeshEditorBaseColourSetting = Settings.Register("Editor.MeshEditorBaseColour", SettingType.Vector4, new Vector4(0.63f, 0.63f, 0.63f, 0f));

	public static Setting MeshEditorEdgeColourSetting = Settings.Register("Editor.MeshEditorEdgeColour", SettingType.Vector4, new Vector4(0f, 0f, 0f, 0.5f));

	public static Setting EnableSelectDragSetting = Settings.Register("Editor.EnableSelectDrag", SettingType.Bool, true);

	public static Setting EnableSelectBehindSetting = Settings.Register("Editor.EnableSelectBehind", SettingType.Bool, false);

	public EditorHelperMode HelperMode;

	private bool ForceDrawHelpers;

	private List<Entity> HelperEntities = new List<Entity>();

	private Dictionary<JenkHash, EditorHelperCache> HelperCaches = new Dictionary<JenkHash, EditorHelperCache>();

	public Entity HelperOverlayEntity;

	public SceneView HelpersView;

	public SceneView OverlayView;

	internal IClothPreviewSession DiagnosticsClothPreview;

	public EditorVertexDataMode VertexDataMode;

	public bool VertexDataWireframe;

	public int VertexDataSemanticInd;

	private SimpleCache<Entity, EditorVertexDataEntity> VertexDataEntities = new SimpleCache<Entity, EditorVertexDataEntity>();

	private SimpleCache<Piece, EditorVertexDataPiece> VertexDataPieces = new SimpleCache<Piece, EditorVertexDataPiece>();

	private List<Entity> VertexDataTempList = new List<Entity>();

	private EditorVertexDataMode VertexDataModePrev;

	private bool VertexDataWireframePrev;

	private int VertexDataSemanticIndPrev;

	public ConcurrentQueue<Action> InvokeActions = new ConcurrentQueue<Action>();

	public Gizmo Gizmo;

	public GizmoMode GizmoMode;

	public EditorUI EditorUI;

	public ProjectManager ProjectMan;

	public BuildSystem BuildSystem;

	public MeshEditor MeshEditor;

	public Scene CurrentScene;

	public Level CurrentLevel;

	public Player CurrentPlayer;

	public EditorTool CurrentTool;

	public EditorSelectTool SelectTool;

	public EditorDeleteTool DeleteTool;

	public EditorCreateTool CreateTool;

	public List<EditorTool> PlayerTools = new List<EditorTool>();

	public event EditorNotifyEvent Notify;

	public void RaiseNotify(EditorNotifyType type, object arg = null)
	{
		Notify?.Invoke(type, arg);
		CurrentPlayer?.EditorNotify(type, arg);
	}

	public EditorScene(SceneManager sceneMan)
		: base(sceneMan, "EditorScene")
	{
		Gizmo = new Gizmo(this);
		Gizmo.OnOperationBegin += Gizmo_OnOperationBegin;
		Gizmo.OnOperationEnd += Gizmo_OnOperationEnd;
		Gizmo.OnMoveOperation += Gizmo_OnMoveOperation;
		Gizmo.OnScaleOperation += Gizmo_OnScaleOperation;
		Gizmo.OnRotateOperation += Gizmo_OnRotateOperation;
		Gizmo.SnapAngleDegrees = RotationSnappingSetting.GetFloat();
		Gizmo.SnapMoveStep = MoveSnappingSetting.GetFloat();
		DefaultAmbientLight = Light.CreateAmbient(envmap: false, new Vector3(0.2f), new Vector3(0.4f), new Vector3(0.2f), new Vector3(0.4f), 1f);
		DefaultDirectionalLight = Light.CreateDirectional(new Vector3(0f, 0f, -1f), new Vector3(2f, 2f, 2f), new Vector3(0.5f, 0.5f, 0.5f), 1f);
		OverlayView = SceneView.CreateOverlay(this);
		HelpersView = SceneView.CreateTexture(this, 1024, 768, HelperOverlayAlphaSetting.GetFloat(), out HelperOverlayEntity, 0u);
		HelperMode = HelperRenderModeSetting.GetEnum<EditorHelperMode>(EditorHelperMode.Overlay);
		HoverOutlineType = HoverOutlineTypeSetting.GetEnum<EditorOutlineType>(EditorOutlineType.Shape);
		SelectionOutlineType = SelectionOutlineTypeSetting.GetEnum<EditorOutlineType>(EditorOutlineType.Shape);
		ProjectMan = new ProjectManager(this);
		MeshEditor = new MeshEditor(this);
		BuildSystem = new BuildSystem(this);
		EditorUI = new EditorUI(this);
		SelectTool = new EditorSelectTool(this);
		DeleteTool = new EditorDeleteTool(this);
		CreateTool = new EditorCreateTool(this);
		PlayerTools.Add(SelectTool);
		PlayerTools.Add(DeleteTool);
		PlayerTools.Add(CreateTool);
		RegisterCommands();
		RegisterKeyShortcuts();
	}

	private void RegisterCommands()
	{
		Commands.Register("Editor.SetSelectEnabled", "", (Action<string[]>)SetSelectEnabled, (Game)null);
		Commands.Register("Editor.SetTransformSpace", "", (Action<string[]>)SetTransformSpace, (Game)null);
		Commands.Register("Editor.SetGizmoMode", "", (Action<string[]>)SetGizmoMode, (Game)null);
		Commands.Register("Editor.SetSelectionMode", "", (Action<string[]>)SetSelectionMode, (Game)null);
		Commands.Register("Editor.SetMeshSelectionMode", "", (Action<string[]>)SetMeshSelectionMode, (Game)null);
		Commands.Register("Editor.SetSelectionOutlineType", "", (Action<string[]>)SetSelectionOutlineType, (Game)null);
		Commands.Register("Editor.SetSelectionOutlineColour", "", (Action<string[]>)SetSelectionOutlineColour, (Game)null);
		Commands.Register("Editor.SetHoverOutlineType", "", (Action<string[]>)SetHoverOutlineType, (Game)null);
		Commands.Register("Editor.SetHoverOutlineColour", "", (Action<string[]>)SetHoverOutlineColour, (Game)null);
		Commands.Register("Editor.SetHelperOverlayAlpha", "", (Action<string[]>)SetHelperOverlayAlpha, (Game)null);
		Commands.Register("Editor.SetRotationSnappingDeg", "", (Action<string[]>)SetRotationSnappingDeg, (Game)null);
		Commands.Register("Editor.SetMoveSnapping", "", (Action<string[]>)SetMoveSnapping, (Game)null);
		Commands.Register("Editor.Select", "", (Action<string[]>)Select, (Game)null);
		Commands.Register("Editor.Undo", "", (Action)Undo, (Game)null);
		Commands.Register("Editor.Redo", "", (Action)Redo, (Game)null);
		Commands.Register("Editor.CreateObject", "", (Action<string[]>)CreateObject, (Game)null);
		Commands.Register("Editor.DeleteObject", "", (Action)DeleteObject, (Game)null);
		Commands.Register("Editor.Cut", "", (Action)Cut, (Game)null);
		Commands.Register("Editor.Copy", "", (Action)Copy, (Game)null);
		Commands.Register("Editor.Paste", "", (Action)Paste, (Game)null);
		Commands.Register("Editor.Delete", "", (Action)Delete, (Game)null);
		Commands.Register("Editor.Duplicate", "", (Action)Duplicate, (Game)null);
		Commands.Register("Editor.ResetPhysics", "", (Action)ResetPhysics, (Game)null);
	}

	private void RegisterKeyShortcuts()
	{
		InputManager inputMan = SceneMan.InputMan;
		inputMan.RegisterKeyShortcut("Undo", Undo, InputKeys.Z, InputKeys.Control);
		inputMan.RegisterKeyShortcut("Redo", Redo, InputKeys.Y, InputKeys.Control);
		inputMan.RegisterKeyShortcut("Cut", Cut, InputKeys.X, InputKeys.Control);
		inputMan.RegisterKeyShortcut("Copy", Copy, InputKeys.C, InputKeys.Control);
		inputMan.RegisterKeyShortcut("Paste", Paste, InputKeys.V, InputKeys.Control);
		inputMan.RegisterKeyShortcut("Duplicate", Duplicate, InputKeys.D, InputKeys.Control);
		inputMan.RegisterKeyShortcut("Delete", Delete, InputKeys.Delete, InputKeys.Shift);
		inputMan.RegisterKeyShortcut("DeleteSelected", Delete, InputKeys.Delete, InputKeys.None);
		inputMan.RegisterKeyShortcut("FrameSelection", () => Invoke(() => FrameSelection()), InputKeys.Home, InputKeys.None);
		inputMan.RegisterKeyShortcut("DropSelection", () => Invoke(() => DropSelectionToGround()), InputKeys.End, InputKeys.None);
		inputMan.RegisterKeyShortcut("MapPlaces", () => MapCommandRequested?.Invoke("Places"), InputKeys.G, InputKeys.Control);
		inputMan.RegisterKeyShortcut("MapNew", () => MapCommandRequested?.Invoke("New"), InputKeys.N, InputKeys.Control);
		inputMan.RegisterKeyShortcut("MapOpen", () => MapCommandRequested?.Invoke("Open"), InputKeys.O, InputKeys.Control);
		inputMan.RegisterKeyShortcut("MapMore", () => MapCommandRequested?.Invoke("More"), InputKeys.M, InputKeys.Control);
		inputMan.RegisterKeyShortcut("MapRepeat", () => MapCommandRequested?.Invoke("Repeat"), InputKeys.R, InputKeys.Control);
		inputMan.RegisterKeyShortcut("Save", () => SaveProject(), InputKeys.S, InputKeys.Control);
		inputMan.RegisterKeyShortcut("SaveAll", () => SaveProject(saveAll: true), InputKeys.S, InputKeys.Shift | InputKeys.Control);
	}

	public override void Update(float elapsed, InputManager input)
	{
		CurrentRealTime += elapsed;
		CurrentElapsedTime = elapsed;
		CurrentInputManager = input;
		HighlightCache.BeginFrame();
		if (HelperCaches.TryGetValue(SelectionModeHash, out var value))
		{
			value.BeginFrame();
		}
		SetCurrentScene(SceneMan.GetCurrentScene());
		SetCurrentLevel(CurrentPlayer?.Level);
		Camera = SceneMan.Camera;
		if (Camera == null)
		{
			return;
		}
		DefaultDirectionalLight.Params.Direction = Camera.CurrentLevel?.Scene?.DefaultDirectionalLight?.Params.Direction ?? (-Vector3.UnitZ);
		HelpersView.UpdateAndClear(Camera);
		OverlayView.UpdateAndClear(Camera);
		SceneViews.Clear();
		bool flag = ForceDrawHelpers || (uint)SelectionModeHash != 950613734;
		if (!flag)
		{
			flag = CurrentSelection.ContainsItemNotOfType(EditorSelectionType.Entity);
		}
		if (flag)
		{
			ForceDrawHelpers = false;
			SceneViews.Add(HelpersView);
			RenderOverlayEntity(HelperOverlayEntity);
			for (int i = 0; i < HelpersView.Projections.Count; i++)
			{
				RenderHelpers(HelpersView.Projections[i]);
			}
		}
		SceneViews.Add(OverlayView);
		if (DiagnosticsClothPreview?.ClothPreviewOverlay is { } cloth && cloth.Level?.Scene == CurrentScene)
			RenderOverlayEntity(cloth);
		else
			DiagnosticsClothPreview = null;
		CurrentTool?.EditorUpdate(input, elapsed);
		HoveredItem = ((CurrentTool as EditorRayTool) ?? SelectTool).HoveredItem;
		Action result;
		while (InvokeActions.TryDequeue(out result))
		{
			result();
		}
		if (CurrentTool?.UsesGizmo != false
			&& (EnableEntityDefaultGizmo || GizmoMode != GizmoMode.None || CurrentSelection.ContainsItemNotOfType(EditorSelectionType.Entity)))
		{
			Gizmo.TransformSpace = TransformSpace;
			Gizmo.Mode = GizmoMode;
			Gizmo.SetSelectionTransform(CurrentSelection);
			Gizmo.Update(input, elapsed);
		}
		MeshEditor.EditorUpdate(input, elapsed);
		BuildSystem.EditorUpdate(input, elapsed);
		EditorUI.EditorUpdate(input, elapsed);
		CurrentPlayer?.EditorUpdate(elapsed);
		RenderVertexDataEntities();
		if (flag)
		{
			RenderHelpersMergeReplace();
		}
		EditorSelectionItem[] items = CurrentSelection.Items;
		if (items != null)
		{
			for (int j = 0; j < items.Length; j++)
			{
				RenderSelectionItem(in items[j], selected: true);
			}
		}
		if (HoveredItem.Entity != null)
		{
			RenderSelectionItem(in HoveredItem, selected: false);
		}
		if (SelectionHelpers.Count > 0)
		{
			foreach (EditorHelperPiece selectionHelper in SelectionHelpers)
			{
				selectionHelper.InvalidateSelectionGeometry = false;
			}
		}
		SelectionHelpers.Clear();
		OutlineSkipEntities.Clear();
	}

	public override void ContentThreadProc()
	{
		ProjectMan.ContentThreadProc();
		base.ContentThreadProc();
	}

	private void SetCurrentScene(Scene curScene)
	{
		if (CurrentScene != curScene)
		{
			CurrentTool?.Unequip();
			CurrentScene = curScene;
			CurrentPlayer = curScene?.Player;
			Game = curScene?.Game;
			SetCurrentLevel(CurrentPlayer?.Level);
			RaiseNotify(EditorNotifyType.GameChanged);
			ClearUndoHistory();
		}
	}

	private void SetCurrentLevel(Level curLevel)
	{
		if (CurrentLevel == curLevel)
		{
			return;
		}
		CurrentLevel = curLevel;
		AvailableSelectionModes = CurrentLevel?.GetSelectionModes() ?? DefaultSelectionModes;
		if (AvailableSelectionModes != null)
		{
			string[] availableSelectionModes = AvailableSelectionModes;
			for (int i = 0; i < availableSelectionModes.Length; i++)
			{
				JenkIndex.Ensure(availableSelectionModes[i]);
			}
		}
		RaiseNotify(EditorNotifyType.LevelChanged);
	}

	public void RenderEntityOutline(Entity e, int instID = -1, Colour colour = default(Colour), EditorOutlineType shape = EditorOutlineType.None, float fillAlpha = 0f)
	{
		if (colour == default(Colour))
		{
			colour = (Colour)HoverOutlineColourSetting.GetVector4();
		}
		if (shape == EditorOutlineType.None)
		{
			shape = HoverOutlineType;
		}
		RenderSelectionItemEntityOutline(new EditorSelectionItem(CurrentLevel, e, instID), (Vector4)colour, shape, canSkipDuplicates: false, fillAlpha);
	}

	public void RenderSelectionItem(in EditorSelectionItem item, Colour colour = default(Colour))
	{
		if (colour == default(Colour))
		{
			colour = (Colour)HoverOutlineColourSetting.GetVector4();
		}
		Vector4 colour2 = new Vector4(((Vector4)colour).XYZ(), (float)(int)colour.A * 0.5f);
		RenderSelectionItemPart(in item, in colour2);
		RenderSelectionItemBone(in item, in colour2);
		ForceDrawHelpers = true;
	}

	private void RenderSelectionItem(in EditorSelectionItem item, bool selected)
	{
		float fillAlpha = 0f;
		Vector4 colour = (selected ? SelectionOutlineColourSetting.GetVector4() : HoverOutlineColourSetting.GetVector4());
		EditorOutlineType shape = (selected ? SelectionOutlineType : HoverOutlineType);
		if (EnableSelectionColourOverride)
		{
			if (selected)
			{
				colour = SelectionColourOverride;
				fillAlpha = ((item.Type == EditorSelectionType.Entity) ? SelectionColourOverrideFill : 0f);
			}
			else if (SelectionColourOverrideHover != 0f)
			{
				colour = SelectionColourOverride;
				colour.W *= SelectionColourOverrideHover;
			}
		}
		Vector4 colour2 = new Vector4(colour.XYZ(), colour.W * 0.5f);
		if (!selected || EnableSelectionEntityOutline)
		{
			RenderSelectionItemEntityOutline(in item, in colour, shape, selected, fillAlpha);
		}
		RenderSelectionItemPart(in item, in colour2);
		RenderSelectionItemBone(in item, in colour2);
		if (item.Piece is EditorHelperPiece item2)
		{
			SelectionHelpers.Add(item2);
		}
	}

	private void RenderSelectionItemEntityOutline(in EditorSelectionItem item, in Vector4 colour, EditorOutlineType shape = EditorOutlineType.Shape, bool canSkipDuplicates = false, float fillAlpha = 0f)
	{
		if (shape == EditorOutlineType.None)
		{
			return;
		}
		Entity entity = item.Entity;
		if (entity == null)
		{
			return;
		}
		if (canSkipDuplicates && item.Light == null && item.InstanceID < 0 && item.ModelInstID < 0)
		{
			if (OutlineSkipEntities.Contains(entity))
			{
				return;
			}
			OutlineSkipEntities.Add(entity);
		}
		if (entity is EditorHelper editorHelper)
		{
			editorHelper.UpdateFromEditorEntity();
		}
		SimpleCache<EditorSelectionItem, Entity> outlineCache = HighlightCache.GetOutlineCache(in colour);
		if (!outlineCache.TryGet(in item, out var val))
		{
			val = new Entity();
			val.SetShaderOverride(new OutlineShaderOverride
			{
				ShaderConfig = new ShaderConfig
				{
					Shader = CoreShaders.Get<OutlineShader>(),
					Bucket = ShaderBucket.Overlay1
				},
				OutlineColour = colour,
				FillColour = colour * new Vector4(1f, 1f, 1f, fillAlpha),
				Light = item.Light,
				Bone = ((item.Light != null) ? item.Bone : null)
			});
			outlineCache.Create(in item, in val);
		}
		val.CopyFrom(entity);
		val.Level = entity.Level;
		val.Batch = null;
		val.BatchLod = null;
		val.UpdateNeedsRenderable();
		if (item.Light != null)
		{
			switch (item.Light.Params.Type)
			{
			default:
				return;
			case LightType.Spot:
				val.Piece = Light.GetSpotPiece();
				break;
			case LightType.Point:
				val.Piece = Light.GetPointPiece();
				break;
			case LightType.Capsule:
				val.Piece = Light.GetCapsulePiece();
				break;
			}
		}
		else if (item.InstanceID >= 0)
		{
			EntityBatch batch = entity.GetBatch();
			if (batch != null)
			{
				val.WorldTransform = batch.GetInstanceTransform(item.InstanceID);
				val.WorldTransformInv = Matrix4x4Ext.Invert(in val.WorldTransform);
			}
			val.CurrentDistance = 0f;
		}
		switch (shape)
		{
		case EditorOutlineType.Box:
		{
			BoundingBox boundingBox = ((val.Piece != null) ? val.Piece.BoundingBox : val.BoundingBox);
			Vector3 center2 = boundingBox.Center;
			Vector3 size = boundingBox.Size;
			val.Piece = EditorOutlines.BoxOutlinePiece;
			val.Position += val.Orientation.Multiply(center2 * val.Scale);
			val.Scale *= size;
			val.UpdateWorldTransform();
			break;
		}
		case EditorOutlineType.Sphere:
		{
			BoundingSphere boundingSphere = ((val.Piece != null) ? val.Piece.BoundingSphere : val.BoundingSphere);
			Vector3 center = boundingSphere.Center;
			float radius = boundingSphere.Radius;
			val.Piece = EditorOutlines.SphereOutlinePiece;
			val.Position += val.Orientation.Multiply(center * val.Scale);
			val.Scale *= radius;
			val.UpdateWorldTransform();
			break;
		}
		}
		RenderOverlayEntity(val);
	}

	private void RenderSelectionItemPart(in EditorSelectionItem item, in Vector4 colour)
	{
		if (item.Type != EditorSelectionType.Part || item.Entity == null)
		{
			return;
		}
		EditablePart part = item.Part;
		if (part == null)
		{
			return;
		}
		bool flag = part.PartInstances != null && item.ModelInstID >= 0 && item.ModelInstID < part.PartInstances.Length;
		bool flag2 = (item.Piece as EditorHelperPiece)?.InvalidateSelectionGeometry ?? false;
		SimpleCache<EditorSelectionItem, Entity> partCache = HighlightCache.GetPartCache(in colour);
		if (flag2 || !partCache.TryGet(in item, out var val))
		{
			uint colour2 = (uint)new ColourF(colour).ToRgba();
			Mesh mesh = EditorHelperPiece.CreateOrGetPartMesh(part, flag ? item.ModelInstID : (-1), colour2);
			if (mesh == null)
			{
				return;
			}
			mesh.ShaderInputs = mesh.Shader.CreateShaderInputs();
			mesh.ShaderInputs.SetFloat(3084573439u, 1f);
			mesh.ShaderInputs.SetFloat(1297270271u, 1f);
			mesh.ShaderState = ShaderState.Decal;
			mesh.ShaderBucket = ShaderBucket.Alpha1;
			val = new Entity(mesh);
			val.Level = item.Level;
			val.Piece.ImmediateLoad = flag2;
			partCache.Create(in item, in val);
		}
		Vector3 pos = Vector3.Zero;
		Quaternion ori = Quaternion.Identity;
		Vector3 sca = Vector3.One;
		if (flag)
		{
			part.PartInstances[item.ModelInstID].GetTransform(out pos, out ori, out sca);
		}
		else if (!part.PartTransform.IsIdentity())
		{
			Transform transform = new Transform(in part.PartTransform);
			pos = transform.Position;
			ori = transform.Orientation;
			sca = transform.Scale;
		}
		if (item.Bone != null)
		{
			new Transform(in item.Bone.AnimTransform).TransformOut(pos, ori, sca, out pos, out ori, out sca);
		}
		if (item.Entity != null)
		{
			item.Entity.GetTransform(item.InstanceID, out var pos2, out var ori2, out var sca2);
			new Transform(in pos2, in ori2, in sca2).TransformOut(pos, ori, sca, out pos, out ori, out sca);
		}
		val.Position = pos;
		val.Orientation = ori;
		val.OrientationInv = Quaternion.Inverse(ori);
		val.Scale = sca;
		val.UpdateBounds();
		RenderHelperEntity(val);
	}

	private void RenderSelectionItemBone(in EditorSelectionItem item, in Vector4 colour)
	{
		if (item.Type != EditorSelectionType.Bone || item.Entity == null)
		{
			return;
		}
		Bone bone = item.Bone;
		if (bone == null)
		{
			return;
		}
		Mesh mesh = item.Mesh;
		if (mesh == null)
		{
			return;
		}
		SimpleCache<EditorSelectionItem, Entity> partCache = HighlightCache.GetPartCache(in colour);
		if (!partCache.TryGet(in item, out var val))
		{
			Colour colour2 = new Colour(colour);
			ShapeVertex[] array = BufferUtil.ReadArray<ShapeVertex>(mesh.VertexData, 0, mesh.VertexCount);
			for (int i = 0; i < array.Length; i++)
			{
				array[i].Colour = colour2;
			}
			Shape shape = new Shape();
			shape.SetVertices(array);
			shape.SetIndices(mesh.Indices);
			shape.UpdateBounds();
			shape.SetDefaultShader();
			shape.ShaderInputs = shape.Shader.CreateShaderInputs();
			shape.ShaderInputs.SetFloat(3084573439u, 1f);
			shape.ShaderInputs.SetFloat(1297270271u, 1f);
			shape.ShaderState = ShaderState.Decal;
			shape.ShaderBucket = ShaderBucket.Alpha1;
			val = new Entity(shape);
			val.Level = item.Level;
			partCache.Create(in item, in val);
		}
		Transform transform = new Transform(in bone.AnimTransform);
		Vector3 _pos = transform.Position;
		Quaternion _ori = transform.Orientation;
		Vector3 _sca = transform.Scale;
		if (item.Entity != null)
		{
			item.Entity.GetTransform(item.InstanceID, out var pos, out var ori, out var sca);
			new Transform(in pos, in ori, in sca).TransformOut(_pos, _ori, _sca, out _pos, out _ori, out _sca);
		}
		val.Position = _pos;
		val.Orientation = _ori;
		val.OrientationInv = Quaternion.Inverse(_ori);
		val.Scale = _sca;
		val.UpdateBounds();
		RenderHelperEntity(val);
	}

	private void RenderHelpers(SceneViewProjection proj)
	{
		Level level = proj.Level;
		if (level == null)
		{
			return;
		}
		EditorHelperCache helperCache = GetHelperCache(SelectionModeHash);
		if (helperCache == null)
		{
			return;
		}
		HelperEntities.Clear();
		level.GetHelpers(SelectionModeHash, HelperEntities);
		for (int i = 0; i < HelperEntities.Count; i++)
		{
			Entity entity = HelperEntities[i];
			if (entity == null || !entity.Enabled)
			{
				continue;
			}
			Piece piece = entity.Piece;
			if (piece == null)
			{
				continue;
			}
			float num = 1000000f;
			switch (SelectionModeHash)
			{
			case 3888315107u:
				if (piece.Skeleton == null)
				{
					continue;
				}
				num = entity.BoundingSphere.Radius * 20f;
				break;
			case 1053388389u:
				if (entity.Piece.Collider == null || !entity.Piece.Collider.Enabled)
				{
					continue;
				}
				break;
			}
			if (num < 1000000f && entity.CurrentDistance > num)
			{
				continue;
			}
			EditorHelper helper = helperCache.GetHelper(entity);
			if (helper != null)
			{
				if ((uint)SelectionModeHash == 3888315107u)
				{
					helper.Piece?.UpdateBounds();
					helper.UpdateBounds();
				}
				if (proj.Frustum.ContainsAABB(ref helper.BoundingBox))
				{
					proj.Entities.Add(helper);
				}
			}
		}
		HelperEntities.Clear();
	}

	private void RenderHelpersMergeReplace()
	{
		if (HelperMode != EditorHelperMode.Merge && HelperMode != EditorHelperMode.Replace)
		{
			return;
		}
		SceneView sceneView = CurrentScene?.DefaultView;
		if (sceneView == null)
		{
			return;
		}
		List<SceneViewProjection> projections = HelpersView.Projections;
		for (int i = 0; i < projections.Count; i++)
		{
			SceneViewProjection sceneViewProjection = projections[i];
			SceneViewProjection sceneViewProjection2 = sceneView.FindProjection(sceneViewProjection.Level);
			if (sceneViewProjection2 != null && !sceneViewProjection.Level.Use64bitCoords)
			{
				if (HelperMode == EditorHelperMode.Replace)
				{
					sceneViewProjection2.Entities.Clear();
					sceneViewProjection2.EntityInds.Clear();
				}
				sceneViewProjection2.Entities.AddRange(sceneViewProjection.Entities);
				sceneViewProjection.Clear();
			}
		}
	}

	private void RenderVertexDataEntities()
	{
		VertexDataEntities.BeginFrame();
		VertexDataPieces.BeginFrame();
		bool flag = VertexDataMode != VertexDataModePrev;
		bool flag2 = VertexDataWireframe != VertexDataWireframePrev;
		bool flag3 = VertexDataSemanticInd != VertexDataSemanticIndPrev;
		if (flag | flag2 | flag3)
		{
			VertexDataPieces.Clear();
			VertexDataModePrev = VertexDataMode;
			VertexDataWireframePrev = VertexDataWireframe;
			VertexDataSemanticIndPrev = VertexDataSemanticInd;
		}
		if (VertexDataMode == EditorVertexDataMode.None && !VertexDataWireframe)
		{
			return;
		}
		List<SceneViewProjection> list = CurrentScene?.DefaultView?.Projections;
		if (list == null)
		{
			return;
		}
		for (int i = 0; i < list.Count; i++)
		{
			SceneViewProjection sceneViewProjection = list[i];
			if (sceneViewProjection?.Level == null || sceneViewProjection.Level.Use64bitCoords)
			{
				continue;
			}
			int count = sceneViewProjection.Entities.Count;
			int num = sceneViewProjection.Entities.Count + sceneViewProjection.EntityInds.Count;
			List<Entity> entities = sceneViewProjection.Entities;
			List<(int, int)> entityInds = sceneViewProjection.EntityInds;
			RenderableInst[] array = sceneViewProjection.Level.RenderData?.Insts;
			int num2 = array?.Length ?? 0;
			VertexDataTempList.Clear();
			for (int j = 0; j < num; j++)
			{
				Entity key = ((j < count) ? entities[j] : null);
				if (j >= count)
				{
					int item = entityInds[j - count].Item1;
					if (item >= num2)
					{
						continue;
					}
					key = array[item].EntityRef;
				}
				if (key == null)
				{
					continue;
				}
				Piece key2 = key.Piece;
				if (key2 != null)
				{
					if (!VertexDataEntities.TryGet(in key, out var val))
					{
						val = new EditorVertexDataEntity(key);
						VertexDataEntities.Create(in key, in val);
					}
					else
					{
						val.CopyTransformFrom(key);
					}
					if (!VertexDataPieces.TryGet(in key2, out var val2))
					{
						val2 = new EditorVertexDataPiece(key2, VertexDataMode, VertexDataSemanticInd, VertexDataWireframe);
						VertexDataPieces.Create(in key2, in val2);
					}
					val.Piece = val2;
					VertexDataTempList.Add(val);
				}
			}
			if (!VertexDataWireframe)
			{
				entityInds.Clear();
				entities.Clear();
			}
			entities.AddRange(VertexDataTempList);
			VertexDataTempList.Clear();
		}
	}

	public void RenderOverlayEntity(Entity e)
	{
		if (e != null)
		{
			(OverlayView.FindProjection(e.Level) ?? OverlayView.GetFirstProjection())?.Entities.Add(e);
		}
	}

	/// <summary>
	/// Shows an entity among those of the scene for this frame, with an outline. The overlay is not for models of the game:
	/// it has no pass that draws their materials.
	/// </summary>
	public void RenderPreviewEntity(Entity e)
	{
		if (e?.Level is not { } level || CurrentScene?.DefaultView?.FindProjection(level) is not { } projection)
			return;
		projection.Entities.Add(e);
		RenderEntityOutline(e);
	}

	public void RenderHelperEntity(Entity e)
	{
		if (e != null)
		{
			HelpersView.FindProjection(e.Level)?.Entities.Add(e);
		}
	}

	public EditorHelperCache GetHelperCache(JenkHash selectionModeHash)
	{
		if (!HelperCaches.TryGetValue(selectionModeHash, out var value))
		{
			value = new EditorHelperCache();
			value.SelectionModeHash = selectionModeHash;
			HelperCaches[selectionModeHash] = value;
		}
		return value;
	}

	public EditorHelperPiece GetHelperPiece(JenkHash selectionModeHash, Piece piece)
	{
		if (piece == null)
		{
			return null;
		}
		return GetHelperCache(selectionModeHash)?.GetHelperPiece(piece);
	}

	public EditorHelper GetHelperEntity(JenkHash selectionModeHash, Entity entity)
	{
		if (entity == null)
		{
			return null;
		}
		return GetHelperCache(selectionModeHash)?.GetHelper(entity);
	}

	public void SetCurrentTool(EditorTool tool)
	{
		if (CurrentTool != tool)
		{
			CurrentTool = tool;
			RaiseNotify(EditorNotifyType.CurrentToolChanged);
		}
	}

	public void SetSelectEnabled(bool enable)
	{
		if (enable)
		{
			if (CurrentTool != SelectTool)
			{
				CurrentPlayer?.EquipTool(SelectTool);
			}
		}
		else if (CurrentTool == SelectTool)
		{
			CurrentPlayer?.EquipTool(SelectTool);
		}
	}

	public void SetSelectEnabled(params string[] args)
	{
		if (bool.TryParse(((args?.Length ?? 0) > 0) ? args[0] : "false", out var result))
		{
			SetSelectEnabled(result);
		}
	}

	public void SetTransformSpace(params string[] args)
	{
		if (Enum.TryParse<EditorTransformSpace>(((args?.Length ?? 0) > 0) ? args[0] : "ObjectSpace", out var result))
		{
			TransformSpace = result;
			RaiseNotify(EditorNotifyType.TransformSpaceChanged);
		}
	}

	public void SetGizmoMode(params string[] args)
	{
		Enum.TryParse<GizmoMode>(((args?.Length ?? 0) > 0) ? args[0] : "None", out var result);
		SetGizmoMode(result);
	}

	public void SetGizmoMode(GizmoMode mode, bool allowTransform = false)
	{
		if (mode != GizmoMode && (!allowTransform || GizmoMode != GizmoMode.Transform))
		{
			GizmoMode = mode;
			RaiseNotify(EditorNotifyType.GizmoModeChanged);
		}
	}

	/// <summary>Moves the camera to show a sphere, keeping its heading. Returns where the camera went, or null without an editor camera.</summary>
	public Vector3? FrameView(Vector3 center, float radius)
	{
		if (CurrentPlayer is not { Mode: PlayerMode.Editor } player || player.Camera is not { IsMapView: false, IsOrthographic: false } camera)
			return null;
		float heading = camera.TargetRotation.X;
		Vector3 local = EditorFraming.Back(heading, EditorFraming.DownAngle);
		Vector3 back = player.Orientation.Multiply(in local);
		Vector3 position = center + back * EditorFraming.Distance(radius, camera.CurrentFieldOfView);
		player.TeleportTo(position);
		camera.TargetRotation = camera.CurrentRotation = new Vector3(heading, EditorFraming.DownAngle, 0f);
		camera.Update(0f);
		return position;
	}

	/// <summary>The camera as it is now, or null when there is none to move.</summary>
	public CameraView? GetView() => CurrentPlayer is { Mode: PlayerMode.Editor, Camera: { } camera } player
		? new CameraView(player.Position, new Vector2(camera.TargetRotation.X, camera.TargetRotation.Y)) : null;

	public bool SetView(CameraView view)
	{
		if (CurrentPlayer is not { Mode: PlayerMode.Editor } player || player.Camera is not { IsMapView: false, IsOrthographic: false } camera)
			return false;
		player.TeleportTo(view.Position);
		camera.TargetRotation = camera.CurrentRotation = new Vector3(view.Rotation, 0f);
		camera.Update(0f);
		return true;
	}

	/// <summary>Puts the camera at a point, level, looking along a direction of the world.</summary>
	public bool SetView(Vector3 position, Vector3 direction)
	{
		if (CurrentPlayer is not { } player)
			return false;
		var local = Vector3.Transform(direction, Quaternion.Inverse(player.Orientation));
		return SetView(new CameraView(position, new Vector2(EditorFraming.Heading(local), 0f)));
	}

	/// <summary>Shows the selected objects. Returns false when nothing is selected.</summary>
	public bool FrameSelection()
	{
		if (CurrentSelection?.Items is not { Length: > 0 } items)
			return false;
		Vector3 min = new Vector3(float.MaxValue), max = new Vector3(float.MinValue);
		foreach (EditorSelectionItem item in items)
		{
			Vector3 center;
			float radius = 2f;
			if (item.Type == EditorSelectionType.Entity && item.InstanceID < 0 && item.Entity is { Piece: not null } entity)
			{
				center = entity.BoundingSphere.Center;
				radius = entity.BoundingSphere.Radius;
			}
			else
				item.GetTransform(out center, out _, out _);
			min = Vector3.Min(min, center - new Vector3(radius));
			max = Vector3.Max(max, center + new Vector3(radius));
		}
		// The box of one sphere has a longer diagonal than the sphere.
		float size = items.Length == 1 ? (max.X - min.X) * 0.5f : Vector3.Distance(min, max) * 0.5f;
		return FrameView((min + max) * 0.5f, size) != null;
	}

	/// <summary>Drops each selected object on what is right below it. Returns how many were moved.</summary>
	public int DropSelectionToGround()
	{
		if (CurrentPlayer is not { Mode: PlayerMode.Editor } player || CurrentSelection?.Items is not { Length: > 0 } items)
			return 0;
		Vector3 unitUp = Vector3.UnitY;
		Vector3 up = player.Orientation.Multiply(in unitUp);
		var selected = new HashSet<Entity>();
		foreach (EditorSelectionItem item in items)
			if (item.Type == EditorSelectionType.Entity && item.Entity != null)
				selected.Add(item.Entity);
		var moves = new List<(int Index, Vector3 Offset)>();
		for (int i = 0; i < items.Length; i++)
		{
			if (items[i].Type != EditorSelectionType.Entity || items[i].InstanceID >= 0
				|| items[i].Entity is not { Piece: not null, EditorLocked: false } entity)
				continue;
			float offset = 0f;
			foreach (float height in EditorGround.StartHeights(entity.BoundingBox, up))
			{
				float nearest = float.MaxValue;
				foreach (Ray ray in EditorGround.DownRays(entity.BoundingBox, up, height))
				{
					var hit = new SceneRayIntersection { Ray = ray, MaxHitDist = 2000f };
					foreach (Entity other in entity.Level?.RenderData?.Entities ?? new List<Entity>())
						if (other != null && !other.DisableMouseSelect && other.RenderInMainView
							&& !selected.Contains(other.StandsInFor ?? other) && other.RayIntersect(hit))
							nearest = MathF.Min(nearest, hit.CurrentHitDist);
					if (entity.Level?.Water?.SurfaceDistance(ray) is { } water)
						nearest = MathF.Min(nearest, water);
				}
				if (nearest < float.MaxValue)
				{
					offset = height - nearest;
					break;
				}
			}
			if (MathF.Abs(offset) > 1e-3f)
				moves.Add((i, up * offset));
		}
		if (moves.Count == 0)
			return 0;
		SelectionTransformDrag(EditorActions.Move, dragging: true);
		foreach (var (index, offset) in moves)
		{
			Transform transform = CurrentSelection.Items[index].UndoTransform;
			transform.Position += offset;
			CurrentSelection.Items[index].UndoTransform = transform;
		}
		SelectionTransformDrag(EditorActions.Move, dragging: false);
		return moves.Count;
	}

	/// <summary>Records a change already made to the whole project as one undo step.</summary>
	public void AddStateStep(string name, Action<bool> apply)
	{
		SelectionItems.Clear();
		CreateUndoStage(new EditorStateAction(name, apply), undoSnapshot: true, redoSnapshot: true);
		RaiseNotify(EditorNotifyType.SelectionChanged, CurrentSelection);
	}

	public void SetSelectionMode(params string[] args)
	{
		SelectionModeHash = JenkHash.GenHash(SelectionMode = (((args?.Length ?? 0) > 0) ? args[0] : "Entity"));
		RaiseNotify(EditorNotifyType.SelectionModeChanged);
	}

	public void SetMeshSelectionMode(params string[] args)
	{
		string value = (((args?.Length ?? 0) > 0) ? args[0] : "None");
		string text = (((args?.Length ?? 0) > 1) ? args[1] : "");
		Enum.TryParse<MeshSelectionMode>(value, out var result);
		SetMeshSelectionMode(result, text == "Add");
	}

	public void SetMeshSelectionMode(MeshSelectionMode mode, bool add)
	{
		if (!add)
		{
			MeshSelectionMode = ((MeshSelectionMode != mode) ? mode : MeshSelectionMode.None);
		}
		else if ((MeshSelectionMode & mode) != 0)
		{
			MeshSelectionMode &= ~mode;
		}
		else
		{
			MeshSelectionMode |= mode;
		}
		RaiseNotify(EditorNotifyType.SelectionModeChanged);
	}

	public void SetSelectionOutlineType(params string[] args)
	{
		if (Enum.TryParse<EditorOutlineType>(((args?.Length ?? 0) > 0) ? args[0] : "None", out var result))
		{
			SelectionOutlineType = result;
			SelectionOutlineTypeSetting.SetEnum(result);
		}
	}

	public void SetSelectionOutlineColour(params string[] args)
	{
		string text = (((args?.Length ?? 0) > 0) ? args[0] : "");
		if (!string.IsNullOrEmpty(text))
		{
			Colour colour = Colour.FromHexString(text);
			SelectionOutlineColourSetting.Set((Vector4)colour);
		}
	}

	public void SetHoverOutlineType(params string[] args)
	{
		if (Enum.TryParse<EditorOutlineType>(((args?.Length ?? 0) > 0) ? args[0] : "None", out var result))
		{
			HoverOutlineType = result;
			HoverOutlineTypeSetting.SetEnum(result);
		}
	}

	public void SetHoverOutlineColour(params string[] args)
	{
		string text = (((args?.Length ?? 0) > 0) ? args[0] : "");
		if (!string.IsNullOrEmpty(text))
		{
			Colour colour = Colour.FromHexString(text);
			HoverOutlineColourSetting.Set((Vector4)colour);
		}
	}

	public void SetHelperRenderMode(params string[] args)
	{
		if (Enum.TryParse<EditorHelperMode>(((args?.Length ?? 0) > 0) ? args[0] : "Overlay", out var result))
		{
			HelperMode = result;
			HelperRenderModeSetting.SetEnum(result);
		}
	}

	public void SetHelperOverlayAlpha(float alpha)
	{
		HelperOverlayEntity?.Piece?.GetFirstMesh()?.ShaderInputs?.SetFloat(691835170u, alpha);
		HelperOverlayAlphaSetting.Set(alpha);
	}

	public void SetHelperOverlayAlpha(params string[] args)
	{
		if (FloatUtil.TryParse(((args?.Length ?? 0) > 0) ? args[0] : "0.85", out var f))
		{
			SetHelperOverlayAlpha(f);
		}
	}

	public void SetRotationSnappingDeg(float deg)
	{
		Gizmo.SnapAngleDegrees = deg;
		RotationSnappingSetting.Set(deg);
	}

	/// <summary>Sets the gizmo grid step in metres (0 = off) and persists it.</summary>
	public void SetMoveSnapping(float step)
	{
		step = float.IsFinite(step) && step > 0f ? Math.Clamp(step, EditorSnapping.MinGridStep, EditorSnapping.MaxGridStep) : 0f;
		Gizmo.SnapMoveStep = step;
		MoveSnappingSetting.Set(step);
	}

	public void SetMoveSnapping(params string[] args)
	{
		if (FloatUtil.TryParse(((args?.Length ?? 0) > 0) ? args[0] : "0", out var f))
		{
			SetMoveSnapping(f);
		}
	}

	public void SetRotationSnappingDeg(params string[] args)
	{
		if (FloatUtil.TryParse(((args?.Length ?? 0) > 0) ? args[0] : "0", out var f))
		{
			SetRotationSnappingDeg(f);
		}
	}

	public void Select(string[] args = null)
	{
		string obj = ((args != null && args.Length != 0) ? args[0].ToLowerInvariant() : null);
		bool flag = obj == "none";
		bool flag2 = obj == "add";
		bool add = CurrentInputManager.IsButtonPressed("SelectAdd") | flag2;
		EditorSelectionItem item = (flag ? default(EditorSelectionItem) : HoveredItem);
		Select(item, add);
	}

	public void Select(EditorSelectionItem item, bool add = false, bool addUndoStage = true)
	{
		if (add)
		{
			if (item.IsEmpty())
			{
				return;
			}
			bool flag = false;
			for (int i = 0; i < SelectionItems.Count; i++)
			{
				if (SelectionItems[i].IsSameAs(in item))
				{
					SelectionItems.RemoveAt(i);
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				SelectionItems.Add(item);
			}
		}
		else
		{
			bool flag2 = item.IsEmpty();
			if (SelectionItems.Count == 0)
			{
				if (flag2)
				{
					return;
				}
			}
			else if (SelectionItems.Count == 1 && SelectionItems[0].IsSameAs(in item))
			{
				return;
			}
			SelectionItems.Clear();
			if (!flag2)
			{
				SelectionItems.Add(item);
			}
		}
		if (addUndoStage)
		{
			CreateUndoStage(EditorActions.Select, undoSnapshot: false, redoSnapshot: false);
		}
		else
		{
			UpdateUndoStage();
		}
		RaiseNotify(EditorNotifyType.SelectionChanged, CurrentSelection);
	}

	public void Select(IEnumerable<EditorSelectionItem> items, bool addUndoStage = true)
	{
		int count = SelectionItems.Count;
		int num = 0;
		bool flag = true;
		foreach (EditorSelectionItem item2 in items)
		{
			EditorSelectionItem item = item2;
			if (num >= count)
			{
				flag = false;
				break;
			}
			if (!SelectionItems[num].IsSameAs(in item))
			{
				flag = false;
				break;
			}
			num++;
		}
		if (num != count)
		{
			flag = false;
		}
		if (!flag)
		{
			SelectionItems.Clear();
			SelectionItems.AddRange(items);
			if (addUndoStage)
			{
				CreateUndoStage(EditorActions.Select, undoSnapshot: false, redoSnapshot: false);
			}
			else
			{
				UpdateUndoStage();
			}
			RaiseNotify(EditorNotifyType.SelectionChanged, CurrentSelection);
		}
	}

	/// <summary>Most objects one command selects: every selected object is outlined at every frame.</summary>
	public const int MaxSelected = 1000;

	/// <summary>
	/// Selects the objects that are whole inside a rectangle of the screen, in pixels, and can be seen from here. Returns how many
	/// objects are selected.
	/// </summary>
	public int SelectArea(Vector2 from, Vector2 to, bool add)
	{
		if (CurrentScene?.DefaultView is not { Params: { Width: > 0, Height: > 0 } } view)
			return 0;
		var (min, max) = EditorArea.ToView(from, to, view.Params.Width, view.Params.Height);
		var found = new List<Entity>();
		foreach (SceneViewProjection projection in view.Projections)
		{
			if (projection.Level is not { Use64bitCoords: false } level)
				continue;
			List<Entity> shown = level.RenderData?.Entities;
			IEnumerable<Entity> entities = shown == null ? projection.Entities : projection.EntityInds.Select(i => shown[i.Item1]).Concat(projection.Entities);
			foreach (Entity entity in entities)
				if (found.Count < MaxSelected && entity is { Piece: { } piece, EditorLocked: false, DisableMouseSelect: false, Distant: DistantModel.None }
					&& entity.GetBatch() == null
					&& EditorArea.Contains(min, max, EditorArea.Corners(piece.BoundingBox, new Transform(entity.Position, entity.Orientation, entity.Scale)),
						projection.Params.Position, projection.Params.ViewProjMatrix)
					&& CanSee(projection, entity))
					found.Add(entity);
		}
		int count = SelectEntities(found, add);
		AreaSelected?.Invoke(count);
		return count;
	}

	/// <summary>Selects entities, or adds them to the selection. Returns how many objects are selected.</summary>
	public int SelectEntities(IEnumerable<Entity> entities, bool add)
	{
		var items = add ? new List<EditorSelectionItem>(SelectionItems) : [];
		var known = items.Where(item => item.InstanceID < 0).Select(item => item.Entity).ToHashSet();
		foreach (Entity entity in entities)
			if (items.Count < MaxSelected && known.Add(entity))
				items.Add(new EditorSelectionItem(entity.Level, entity));
		if (items.Count == 0)
			ClearSelection();
		else
			Select(items);
		return items.Count;
	}

	/// <summary>Whether nothing stands in front of the middle of an object, or of a point above or below it.</summary>
	private static bool CanSee(SceneViewProjection projection, Entity entity)
	{
		Vector3 camera = projection.Params.Position;
		BoundingBox box = entity.BoundingBox;
		Vector3 middle = (box.Minimum + box.Maximum) * 0.5f;
		float up = (box.Maximum.Z - box.Minimum.Z) * 0.35f;
		foreach (float offset in new[] { 0f, up, -up })
		{
			Vector3 to = middle + Vector3.UnitZ * offset - camera;
			float distance = to.Length();
			if (!(distance > 1e-3f))
				return true;
			var hit = new SceneRayIntersection { Ray = new Ray(camera, to / distance) };
			projection.RayIntersect(hit, dynamicOnly: false);
			if (hit.CurrentHitEntity == null || hit.CurrentHitEntity == entity || hit.CurrentHitDist >= distance)
				return true;
		}
		return false;
	}

	public void ClearSelection()
	{
		Select(default, false, true);
	}

	public void Undo()
	{
		Undo(1);
	}

	public void Undo(int n)
	{
		Invoke(() =>
		{
			for (int i = 0; i < n; i++)
			{
				UndoProc();
			}
		});
	}

	public void Redo()
	{
		Redo(1);
	}

	public void Redo(int n)
	{
		Invoke(() =>
		{
			for (int i = 0; i < n; i++)
			{
				RedoProc();
			}
		});
	}

	public void ClearUndoHistory()
	{
		UndoStack.Clear();
		RedoStack.Clear();
		CurrentSelection = new EditorSelection();
		SelectionItems.Clear();
		HelperCaches.Clear();
		RaiseNotify(EditorNotifyType.SelectionChanged, CurrentSelection);
		RaiseNotify(EditorNotifyType.UndoRedoStackChanged);
	}

	public void CreateObject(string[] args = null)
	{
		CurrentPlayer?.EquipTool(CreateTool);
	}

	public void CreateObject(BaseObject container, in BaseCreateArgs args, bool canUndo = true, bool select = true)
	{
		if (container == null)
		{
			return;
		}
		EditorSelectionItem item;
		if (args.Type.IsInstanced)
		{
			int num = -1;
			if (num < 0)
			{
				return;
			}
			item = EditorSelectionItem.Create(CurrentLevel, container, num);
		}
		else
		{
			BaseObject baseObject = container.CreateObject(in args);
			if (baseObject == null)
			{
				return;
			}
			item = EditorSelectionItem.Create(CurrentLevel, baseObject);
		}
		if (canUndo)
		{
			RecordCreatedObjects([item]);
		}
		else if (select)
		{
			Select(item);
		}
		RaiseNotify(EditorNotifyType.SelectionModified, CurrentSelection);
	}

	public int CreateObjects(Level level, IReadOnlyList<BaseCreateArgs> objects)
	{
		var items = new List<EditorSelectionItem>(objects.Count);
		foreach (var args in objects)
		{
			if (!args.Type.IsInstanced && level.CreateObject(in args) is { } created)
				items.Add(EditorSelectionItem.Create(level, created));
		}
		if (items.Count > 0)
		{
			RecordCreatedObjects(items);
			RaiseNotify(EditorNotifyType.SelectionModified, CurrentSelection);
		}
		return items.Count;
	}

	private void RecordCreatedObjects(IEnumerable<EditorSelectionItem> items)
	{
		SelectionItems.Clear();
		SelectionItems.AddRange(items);
		CreateUndoStage(EditorActions.Create, undoSnapshot: true, redoSnapshot: true);
		RaiseNotify(EditorNotifyType.SelectionChanged, CurrentSelection);
	}

	public void DeleteObject()
	{
		CurrentPlayer?.EquipTool(DeleteTool);
	}

	public void DeleteSelection(bool canUndo = true)
	{
		EditorSelectionItem[] items = CurrentSelection.Items;
		if (items != null && items.Length != 0 && CurrentSelection.CanDelete())
		{
			if (canUndo)
			{
				CreateUndoStage(EditorActions.Delete, undoSnapshot: true, redoSnapshot: true);
			}
			RaiseNotify(EditorNotifyType.SelectionModified, CurrentSelection);
			DeleteProc(CurrentSelection);
			if (canUndo)
			{
				SelectionItems.Clear();
				CurrentSelection.Items = null;
				RaiseNotify(EditorNotifyType.SelectionChanged, CurrentSelection);
			}
			else
			{
				ClearSelection();
			}
		}
	}

	public void Cut()
	{
		Invoke(() =>
		{
			if (GetMapEditSession() is { } session && session.CopySelection(this))
				session.Delete(this);
		});
	}

	public void Copy()
	{
		Invoke(() => GetMapEditSession()?.CopySelection(this));
	}

	public void Paste()
	{
		Invoke(() => GetMapEditSession()?.PasteSelection(this));
	}

	public void Delete()
	{
		Invoke(() =>
		{
			DeleteSelection();
		});
	}

	public void Delete(Entity entity, bool canUndo = true)
	{
		Invoke(() =>
		{
			if (CurrentSelection.Items != null)
			{
				ClearSelection();
			}
			EditorSelectionItem item = new EditorSelectionItem(CurrentLevel, entity);
			SelectionItems.Clear();
			SelectionItems.Add(item);
			CreateUndoStage(EditorActions.Delete, undoSnapshot: true, redoSnapshot: true);
			RaiseNotify(EditorNotifyType.SelectionModified, CurrentSelection);
			DeleteProc(CurrentSelection);
			SelectionItems.Clear();
			CurrentSelection.Items = null;
			RaiseNotify(EditorNotifyType.SelectionChanged, CurrentSelection);
		});
	}

	public void Duplicate()
	{
		Invoke(() => GetMapEditSession()?.Duplicate(this));
	}

	public void SaveProject(bool saveAll = false)
	{
		Invoke(() =>
		{
			if (GetMapEditSession() != null && MapSaveRequested is { } mapSave)
				mapSave(saveAll);
			else if (saveAll)
				ProjectMan.SaveAll();
			else
				ProjectMan.Save();
		});
	}

	private IMapEditSession GetMapEditSession()
	{
		var scene = SceneMan?.MainScene;
		if (scene == null || scene.DontRender || CurrentScene != scene || CurrentPlayer?.Mode != PlayerMode.Editor)
			return null;
		return (CurrentLevel?.Scene == scene ? CurrentLevel as IMapEditSession : null)
			?? scene.AllLevels.OfType<IMapEditSession>().FirstOrDefault()
			?? scene.FixedLevels.OfType<IMapEditSession>().FirstOrDefault();
	}

	public void ResetPhysics()
	{
		EditorSelectionItem[] items = CurrentSelection.Items;
		if (items != null && items.Length != 0)
		{
			for (int i = 0; i < items.Length; i++)
			{
				items[i].ResetPhysics();
			}
			return;
		}
		Level currentLevel = Camera.CurrentLevel;
		if (currentLevel?.PhysicsSim != null)
		{
			currentLevel.PhysicsSim.SendCommand(PhysicsCommandType.ResetAll, null);
		}
	}

	public void Invoke(Action a)
	{
		if (a != null)
		{
			InvokeActions.Enqueue(a);
		}
	}

	public void UIInvoke(Action action)
	{
		EditorUI.Canvas?.Invoke(action);
	}

	public void StreamInvoke(Action a)
	{
		SceneMan?.ContentInvoke(a);
	}

	public void InvokeAction(string name, params BaseValue[] args)
	{
		Invoke(() =>
		{
			ExecuteAction(name, args);
		});
	}

	public void ExecuteAction(string name, params BaseValue[] args)
	{
		if (name == null)
		{
			return;
		}
		switch (name.Length)
		{
		case 12:
			switch (name[0])
			{
			case 'E':
				if (name == "EnableSelect")
				{
					SetSelectEnabled(arg().Bool);
				}
				break;
			case 'S':
				if (name == "SetGizmoMode")
				{
					SetGizmoMode(arg().String);
				}
				break;
			case 'R':
				if (name == "ResetPhysics")
				{
					ResetPhysics();
				}
				break;
			}
			break;
		case 4:
			switch (name[0])
			{
			case 'U':
				if (name == "Undo")
				{
					Undo(Math.Max(arg().Int, 1));
				}
				break;
			case 'R':
				if (name == "Redo")
				{
					Redo(Math.Max(arg().Int, 1));
				}
				break;
			case 'C':
				if (name == "Copy")
				{
					Copy();
				}
				break;
			}
			break;
		case 6:
			switch (name[0])
			{
			case 'C':
				if (name == "Create")
				{
					CreateObject();
				}
				break;
			case 'D':
				if (name == "Delete")
				{
					DeleteObject();
				}
				break;
			}
			break;
		case 16:
			if (name == "SetSelectionMode")
			{
				SetSelectionMode(arg().String);
			}
			break;
		case 20:
			if (name == "SetMeshSelectionMode")
			{
				SetMeshSelectionMode(arg().String, arg(1).Bool ? "Add" : "");
			}
			break;
		case 17:
			if (name == "SetTransformSpace")
			{
				SetTransformSpace(arg().String);
			}
			break;
		case 3:
			if (name == "Cut")
			{
				Cut();
			}
			break;
		case 5:
			if (name == "Paste")
			{
				Paste();
			}
			break;
		case 10:
			if (name == "PlayerMenu")
			{
				CurrentPlayer?.UI?.Menu?.ToggleMainbarPage(arg().String);
			}
			break;
		case 14:
			if (name == "ItemProperties")
			{
				EditorUI.Sidebar?.ToggleItemPanel();
			}
			break;
		case 8:
			if (name == "Settings")
			{
				EditorUI.Sidebar?.ToggleSettings();
			}
			break;
		case 7:
		case 9:
		case 11:
		case 13:
		case 15:
		case 18:
		case 19:
			break;
		}
		BaseValue arg(int i = 0)
		{
			if ((args?.Length ?? 0) <= i)
			{
				return default;
			}
			return args[i];
		}
	}

	private void RefreshSelectionItems()
	{
		SelectionItems.Clear();
		if (CurrentSelection.Items != null)
		{
			SelectionItems.AddRange(CurrentSelection.Items);
		}
	}

	private void UndoProc()
	{
		if (UndoStack.Count != 0)
		{
			RedoStack.Push(CurrentSelection);
			ApplyUndoStage(UndoStack.Pop(), redo: false);
			RaiseNotify(EditorNotifyType.UndoRedoStackChanged);
		}
	}

	private void RedoProc()
	{
		if (RedoStack.Count != 0)
		{
			UndoStack.Push(CurrentSelection);
			ApplyUndoStage(RedoStack.Pop(), redo: true);
			RaiseNotify(EditorNotifyType.UndoRedoStackChanged);
		}
	}

	private void CreateUndoStage(EditorAction action, bool undoSnapshot, bool redoSnapshot, bool reuseItems = false)
	{
		RedoStack.Clear();
		UndoStack.Push(CurrentSelection);
		EditorSelection currentSelection = CurrentSelection;
		EditorSelection editorSelection = new EditorSelection();
		editorSelection.Items = (reuseItems ? currentSelection.Items : SelectionItems.ToArray());
		editorSelection.RedoAction = action;
		editorSelection.RedoGizmoMode = GizmoMode;
		currentSelection.UndoAction = action;
		currentSelection.UndoGizmoMode = GizmoMode;
		currentSelection.UndoTitle = editorSelection.Title;
		CurrentSelection = editorSelection;
		if (undoSnapshot)
		{
			CreateUndoSnapshot(CurrentSelection, redo: false);
		}
		if (redoSnapshot)
		{
			CreateUndoSnapshot(CurrentSelection, redo: true);
		}
		RaiseNotify(EditorNotifyType.UndoRedoStackChanged);
	}

	private void UpdateUndoStage()
	{
		CurrentSelection.Items = SelectionItems.ToArray();
		if (UndoStack.Count != 0)
		{
			EditorSelection editorSelection = UndoStack.Peek();
			if (editorSelection != null)
			{
				editorSelection.UndoTitle = CurrentSelection.Title;
			}
			RaiseNotify(EditorNotifyType.UndoRedoStackChanged);
		}
	}

	private void ApplyUndoStage(EditorSelection selection, bool redo)
	{
		ApplyUndoSnapshot(redo ? selection : CurrentSelection, redo);
		CurrentSelection = selection;
		SelectionItems.Clear();
		if (selection.Items != null)
		{
			SelectionItems.AddRange(selection.Items);
		}
		RaiseNotify(EditorNotifyType.SelectionChanged, CurrentSelection);
		SetGizmoMode(redo ? selection.RedoGizmoMode : selection.UndoGizmoMode);
	}

	private void CreateUndoSnapshot(EditorSelection selection, bool redo)
	{
		EditorUndoStateSet editorUndoStateSet = selection.RedoAction?.CreateUndoSnapshot(selection, redo);
		if (redo)
		{
			selection.RedoStates = editorUndoStateSet;
		}
		else
		{
			selection.UndoStates = editorUndoStateSet;
		}
		MeshEditor?.CreateUndoSnapshot(selection, redo);
	}

	private void ApplyUndoSnapshot(EditorSelection selection, bool redo)
	{
		if (selection != null)
		{
			EditorUndoStateSet editorUndoStateSet = (redo ? selection.RedoStates : selection.UndoStates);
			if (editorUndoStateSet != null)
			{
				selection.RedoAction?.ApplyUndoSnapshot(this, selection, editorUndoStateSet, redo);
				MeshEditor?.ApplyUndoSnapshot(selection, redo);
			}
		}
	}

	public void DeleteProc(EditorSelection selection, bool undelete = false, bool reverse = false)
	{
		EditorSelectionItem[] array = selection?.Items;
		if (array == null)
		{
			return;
		}
		List<BaseObject> list = new List<BaseObject>();
		Dictionary<BaseObject, List<(int, object)>> dictionary = new Dictionary<BaseObject, List<(int, object)>>();
		Dictionary<(EditablePart, int), EditorHelperPiece> dictionary2 = new Dictionary<(EditablePart, int), EditorHelperPiece>();
		for (int i = 0; i < array.Length; i++)
		{
			int num = (reverse ? (array.Length - 1 - i) : i);
			array[num].GatherForDelete(out var obj, out var id, out var helper);
			if (obj == null)
			{
				continue;
			}
			if (id < 0)
			{
				list.Add(obj);
			}
			else
			{
				object item = ((!undelete) ? null : selection.UndoStates?.Items[num].InstanceData);
				if (!dictionary.TryGetValue(obj, out var value))
				{
					value = (dictionary[obj] = new List<(int, object)>());
				}
				value.Add((id, item));
			}
			if (obj is EditablePart item2 && helper != null)
			{
				dictionary2[(item2, id)] = helper;
			}
		}
		for (int j = 0; j < list.Count; j++)
		{
			BaseObject baseObject = list[j];
			BaseObject container = baseObject.GetContainer();
			if (container == null)
			{
				continue;
			}
			if (undelete)
			{
				container.InsertObject(baseObject);
			}
			else
			{
				container.DeleteObject(baseObject);
			}
			if (baseObject is EditablePart editablePart)
			{
				int num2 = -1;
				if (dictionary2.TryGetValue((editablePart, num2), out var value2))
				{
					value2.UpdatePartDelete(editablePart, num2, !undelete);
				}
			}
		}
		foreach (KeyValuePair<BaseObject, List<(int, object)>> item3 in dictionary)
		{
			BaseObject key = item3.Key;
			List<(int, object)> value3 = item3.Value;
			if (undelete)
			{
				BaseCreateArgs[] array2 = new BaseCreateArgs[value3.Count];
				for (int k = 0; k < value3.Count; k++)
				{
					array2[k].InstanceID = value3[k].Item1;
					array2[k].InstanceData = value3[k].Item2;
				}
				key.CreateInstances(array2);
			}
			else
			{
				int[] array3 = new int[value3.Count];
				for (int l = 0; l < value3.Count; l++)
				{
					array3[l] = value3[l].Item1;
				}
				key.DeleteInstances(array3);
			}
		}
		MeshEditor?.DeleteSelection(selection, undelete);
	}

	private void Gizmo_OnOperationBegin(object sender, EventArgs e)
	{
		SelectionTransformDrag(EditorActions.GetTransformAction(GizmoMode), dragging: true);
	}

	private void Gizmo_OnOperationEnd(object sender, EventArgs e)
	{
		SelectionTransformDrag(EditorActions.GetTransformAction(GizmoMode), dragging: false);
	}

	private void Gizmo_OnMoveOperation(Vector3 oldValue, Vector3 newValue)
	{
		if (newValue != oldValue)
		{
			SelectionTransformPosition(newValue, newValue - oldValue, dragging: true);
		}
		else
		{
			CurrentSelection.Velocity = Vector3.Zero;
		}
	}

	private void Gizmo_OnScaleOperation(Vector3 oldValue, Vector3 newValue)
	{
		if (newValue != oldValue)
		{
			SelectionTransformScale(newValue, dragging: true, TransformSpace == EditorTransformSpace.ObjectSpace);
		}
	}

	private void Gizmo_OnRotateOperation(Quaternion oldValue, Quaternion newValue)
	{
		if (newValue != oldValue)
		{
			SelectionTransformRotation(newValue, dragging: true);
		}
	}

	public void SelectionTransformDrag(EditorTransformAction action, bool dragging)
	{
		if (dragging)
		{
			RefreshSelectionItems();
			CreateUndoStage(action, undoSnapshot: true, redoSnapshot: false);
			CurrentSelection.PausePhysics(pause: true);
		}
		else
		{
			CreateUndoSnapshot(CurrentSelection, redo: true);
			CurrentSelection.PausePhysics(pause: false);
			RaiseNotify(EditorNotifyType.SelectionModified, CurrentSelection);
		}
	}

	public void SelectionTransformPosition(Vector3 pos, Vector3 displacement, bool dragging, bool local = false)
	{
		Vector3 vel = displacement / CurrentElapsedTime;
		if (dragging)
		{
			SelectionSetPosition(in pos, in vel, local);
			return;
		}
		RefreshSelectionItems();
		CreateUndoStage(EditorActions.Move, undoSnapshot: true, redoSnapshot: false);
		CurrentSelection.PausePhysics(pause: true);
		SelectionSetPosition(in pos, in vel, local);
		CreateUndoSnapshot(CurrentSelection, redo: true);
		CurrentSelection.PausePhysics(pause: false);
		RaiseNotify(EditorNotifyType.SelectionModified, CurrentSelection);
	}

	public void SelectionTransformRotation(Quaternion rot, bool dragging, bool local = false)
	{
		if (dragging)
		{
			SelectionSetRotation(in rot, local);
			return;
		}
		RefreshSelectionItems();
		CreateUndoStage(EditorActions.Rotate, undoSnapshot: true, redoSnapshot: false);
		CurrentSelection.PausePhysics(pause: true);
		SelectionSetRotation(in rot, local);
		CreateUndoSnapshot(CurrentSelection, redo: true);
		CurrentSelection.PausePhysics(pause: false);
		RaiseNotify(EditorNotifyType.SelectionModified, CurrentSelection);
	}

	public void SelectionTransformScale(Vector3 sca, bool dragging, bool local = false)
	{
		if (dragging)
		{
			SelectionSetScale(in sca, local);
			return;
		}
		RefreshSelectionItems();
		CreateUndoStage(EditorActions.Scale, undoSnapshot: true, redoSnapshot: false);
		CurrentSelection.PausePhysics(pause: true);
		SelectionSetScale(in sca, local);
		CreateUndoSnapshot(CurrentSelection, redo: true);
		CurrentSelection.PausePhysics(pause: false);
		RaiseNotify(EditorNotifyType.SelectionModified, CurrentSelection);
	}

	private void SelectionSetPosition(in Vector3 pos, in Vector3 vel, bool local = false)
	{
		EditorSelection currentSelection = CurrentSelection;
		EditorSelectionItem[] array = currentSelection?.Items;
		if (array == null || array.Length == 0)
		{
			return;
		}
		currentSelection.GetTransform(out var pos2, out var _, out var sca, local);
		Vector3 vector = pos - pos2;
		if (array.Length == 1)
		{
			array[0].GetTransform(out sca, out var ori2, out var sca2, local);
			array[0].SetTransform(pos, ori2, sca2, local);
		}
		else
		{
			for (int i = 0; i < array.Length; i++)
			{
				array[i].GetTransform(out var pos3, out var ori3, out var sca3, local);
				array[i].SetTransform(pos3 + vector, ori3, sca3, local);
			}
		}
		currentSelection.Velocity = vel;
		if (MeshEditor != null && currentSelection.ContainsMeshEditorItem())
		{
			Matrix4x4 x = Matrix4x4.CreateTranslation(vector);
			MeshEditor.ApplyTransform(currentSelection, in x, local);
		}
	}

	private void SelectionSetRotation(in Quaternion ori, bool local = false)
	{
		EditorSelection currentSelection = CurrentSelection;
		EditorSelectionItem[] array = currentSelection?.Items;
		if (array == null || array.Length == 0)
		{
			return;
		}
		currentSelection.GetTransform(out var pos, out var ori2, out var _, local);
		Quaternion quaternion = ori * Quaternion.Inverse(ori2);
		if (array.Length == 1)
		{
			array[0].GetTransform(out var pos2, out var _, out var sca2, local);
			array[0].SetTransform(pos2, ori, sca2, local);
		}
		else
		{
			for (int i = 0; i < array.Length; i++)
			{
				array[i].GetTransform(out var pos3, out var ori4, out var sca3, local);
				array[i].SetTransform(pos + quaternion.Multiply(pos3 - pos), quaternion * ori4, sca3, local);
			}
		}
		if (MeshEditor != null && currentSelection.ContainsMeshEditorItem())
		{
			Matrix4x4 x = Matrix4x4.CreateFromQuaternion(quaternion);
			if (pos != Vector3.Zero)
			{
				x = Matrix4x4.CreateTranslation(-pos) * x * Matrix4x4.CreateTranslation(pos);
			}
			MeshEditor.ApplyTransform(currentSelection, in x, local);
		}
	}

	private void SelectionSetScale(in Vector3 sca, bool local = false)
	{
		EditorSelection currentSelection = CurrentSelection;
		EditorSelectionItem[] array = currentSelection?.Items;
		if (array == null || array.Length == 0)
		{
			return;
		}
		currentSelection.GetTransform(out var pos, out var ori, out var sca2, local);
		Vector3 one = Vector3.One;
		if (array.Length == 1)
		{
			Vector3 v = sca;
			Vector3 defaultVal = default;
			one = v.SafeDivide(in sca2, in defaultVal);
			array[0].GetTransform(out var pos2, out var ori2, out defaultVal, local);
			array[0].SetTransform(pos2, ori2, sca, local);
		}
		else
		{
			Vector3 denom = array[0].CustomTransform.Scale;
			one = sca.SafeDivide(in denom, default(Vector3));
			Quaternion a = (local ? Quaternion.Inverse(ori) : Quaternion.Identity);
			for (int i = 0; i < array.Length; i++)
			{
				array[i].GetTransform(out var pos3, out var ori3, out var sca3, local);
				Vector3 vector = (local ? ori.Multiply(one * a.Multiply(pos3 - pos)) : (one * (pos3 - pos)));
				array[i].SetTransform(pos + vector, ori3, sca3, local);
			}
			array[0].CustomTransform.Scale = sca;
		}
		if (MeshEditor != null && currentSelection.ContainsMeshEditorItem())
		{
			Matrix4x4 x = Matrix4x4.CreateScale(one, pos);
			MeshEditor.ApplyTransform(currentSelection, in x, local);
		}
	}

	public void SelectionSetNameValue(BaseObject obj, string name)
	{
		if (obj == null || obj is Entity { EditorLocked: true })
		{
			return;
		}
		if (!CurrentSelection.Contains(obj))
		{
			obj.SetName(name);
			return;
		}
		EditorSelectionItem[] items = CurrentSelection.Items;
		if (items != null)
		{
			CreateUndoStage(EditorActions.Rename, undoSnapshot: true, redoSnapshot: false, reuseItems: true);
			EditorSelectionItem[] array = items;
			foreach (EditorSelectionItem editorSelectionItem in array)
			{
				if (editorSelectionItem.Entity?.EditorLocked != true)
					editorSelectionItem.Object?.SetName(name);
			}
			CreateUndoSnapshot(CurrentSelection, redo: true);
			RaiseNotify(EditorNotifyType.SelectionModified, CurrentSelection);
		}
	}

	public void SelectionSetFieldValue(BaseObject obj, BaseField field, in BaseValue value)
	{
		if (obj == null || field == null)
		{
			return;
		}
		if (!CurrentSelection.Contains(obj))
		{
			obj.SetFieldValue(field, in value);
			return;
		}
		EditorSelectionItem[] items = CurrentSelection.Items;
		if (items == null)
		{
			return;
		}
		string name = field.Name;
		if (!string.IsNullOrEmpty(name))
		{
			CreateUndoStage(new EditorFieldAction(name), undoSnapshot: true, redoSnapshot: false, reuseItems: true);
			EditorSelectionItem[] array = items;
			foreach (EditorSelectionItem editorSelectionItem in array)
			{
				editorSelectionItem.Object?.SetFieldValue(name, in value);
			}
			CreateUndoSnapshot(CurrentSelection, redo: true);
			RaiseNotify(EditorNotifyType.SelectionModified, CurrentSelection);
		}
	}
}
