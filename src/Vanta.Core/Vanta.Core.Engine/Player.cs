using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Editor;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Physics.Characters;
using Vanta.Core.Physics.Vehicles;
using Vanta.Core.Resources.Hotbar;

namespace Vanta.Core.Engine;

public class Player : Entity
{
	public Scene Scene;

	public Camera Camera;

	public InputManager Input;

	public PlayerUI UI;

	public PlayerMode Mode;

	public Vector3 DirectionalLightControl = new Vector3(0.3f, 0.5f, 0f);

	public float TimeOfDayControl = 14f;

	public bool UseTimeOfDay = true;

	public float MoveSpeed = 5f;

	public float MoveSpeedMaxMultiplier = 10000f;

	public bool FirstPersonMode = true;

	public bool ModeSwitchCursorVisible;

	public Character Character;

	public PlayerProjectileLauncher ProjectileLauncher;

	public PlayerEntityGrabber EntityGrabber;

	public PlayerTool CurrentTool;

	public Vehicle Vehicle;

	public Vector3 CameraCharacterOffset = new Vector3(0f, 0.6f, 0f);

	public Vector3 CameraVehicleOffset = new Vector3(0f, 1.2f, 0f);

	public float ActivationRange = 3f;

	public List<PlayerItem> BaseActions = new List<PlayerItem>();

	public List<PlayerItem> InventoryItems = new List<PlayerItem>();

	public Dictionary<string, PlayerItem> ItemsLookup = new Dictionary<string, PlayerItem>();

	private static Dictionary<string, Texture> HotbarTextures = new Dictionary<string, Texture>();

	public bool MainMenuVisible => Scene?.SceneMan?.MainMenu?.Parent != null;

	public event EditorNotifyEvent OnEditorNotify;

	public Player(Scene scene, PlayerUICreateOptions uiOptions = PlayerUICreateOptions.All)
	{
		Orientation = QuaternionExt.LookAtLH(Vector3.Zero, Vector3.UnitY, Vector3.UnitZ);
		Scene = scene;
		ProjectileLauncher = new PlayerProjectileLauncher(this);
		EntityGrabber = new PlayerEntityGrabber(this);
		CurrentTool = ProjectileLauncher;
		if (uiOptions != PlayerUICreateOptions.None)
		{
			if ((uiOptions & PlayerUICreateOptions.BaseActions) != PlayerUICreateOptions.None)
			{
				InitBaseActions();
			}
			if ((uiOptions & PlayerUICreateOptions.CreateUI) != PlayerUICreateOptions.None)
			{
				CreateUI(uiOptions);
			}
			if ((uiOptions & PlayerUICreateOptions.Loadouts) != PlayerUICreateOptions.None)
			{
				InitHotbarLoadouts();
			}
		}
	}

	public void SetCamera(Camera c)
	{
		Camera = c;
		c.TargetDistance = 0.001f;
		c.CurrentDistance = 0.001f;
	}

	public virtual void Update(float elapsed)
	{
		if (elapsed > 0.1f)
		{
			elapsed = 0.1f;
		}
		Input = Scene.CurrentInputManager;
		if (Input.IsButtonJustPressed("ToggleMenu"))
		{
			ToggleMenu();
		}
		if (Input.IsButtonJustPressed("ToggleView"))
		{
			ChangeModes();
		}
		if (Input.IsButtonJustPressed("ToggleSelect"))
		{
			ToggleSelect();
		}
		if (Input.IsButtonJustPressed("ToggleSidebar"))
		{
			ToggleSidebar();
		}
		if (Input.IsButtonJustPressed("ToggleMouse"))
		{
			Input.SetMouseCursorVisible(!Input.MouseCursorVisible);
		}
		if (Input.IsButtonJustPressed("ToggleBuild"))
		{
			ToggleBuild();
		}
		if (Input.IsButtonJustPressed("ToggleChat"))
		{
			ToggleChat();
		}
		UI?.Hotbar?.ProcessInputs(Input);
		switch (Mode)
		{
		case PlayerMode.Editor:
			UpdateEditorMode(elapsed);
			break;
		case PlayerMode.Character:
			UpdateCharacterMode(elapsed);
			break;
		}
		if (!Position.IsFinite())
		{
			TeleportTo(Vector3.Zero);
		}
		UpdateTools(elapsed);
		UpdateSceneLight();
	}

	public virtual void EditorUpdate(float elapsed)
	{
	}

	public virtual void EditorNotify(EditorNotifyType type, object arg)
	{
		OnEditorNotify?.Invoke(type, arg);
	}

	private static readonly bool DiagnosticFixedStaticTime =
		System.Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_STATIC_FRAME_AUDIT") == "1"
		&& System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "--diagnostics");

	/// <summary>Sets the hour of the day (0 to 24), with the light the sky reflects.</summary>
	public void SetTimeOfDay(float hour)
	{
		UseTimeOfDay = true;
		TimeOfDayControl = ((hour % 24f) + 24f) % 24f;
		Scene?.InvalidateEnvironmentMap(immediate: false);
	}

	protected virtual void UpdateSceneLight()
	{
		if (Scene.DefaultDirectionalLight == null)
		{
			return;
		}
		if (DiagnosticFixedStaticTime || (VantaDiagnostics.PreviewMemberAudit && !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("VANTA_DIAGNOSTIC_FORWARD_SURFACES")))) { TimeOfDayControl = 14f; UseTimeOfDay = true; }
		InputManager currentInputManager = Scene.CurrentInputManager;
		Level level = Camera.FollowEntity.Level;
		Vector3L pos = level.Position64;
		Level level2 = level;
		while (level2 != null && level2.Name != "Planet")
		{
			pos = level2.Position64;
			level2 = level2.Level;
		}
		Level level3 = level2;
		Atmosphere atmosphere = null;
		if (level3?.Piece?.Lods != null && level3.Piece.Lods.Length != 0)
		{
			PieceLod pieceLod = level3.Piece.Lods[0];
			if (pieceLod?.Models != null && pieceLod.Models.Length != 0)
			{
				atmosphere = level3.Piece.Lods[0].Models[0] as Atmosphere;
			}
		}
		bool flag = false;
		Vector3 vector = Vector3.One;
		Vector3 vector2 = vector * 0.001f;
		if (atmosphere != null)
		{
			vector = atmosphere.LightSources[0].Colour.XYZ();
			vector2 = atmosphere.LightSources[1].Colour.XYZ();
		}
		bool num = CurrentTool?.CanUseWhenMouseVisible ?? false;
		bool flag2 = UI?.Canvas?.FocusedControl != null;
		bool flag3 = Mode == PlayerMode.Editor;
		if (!DiagnosticFixedStaticTime && ((!num && !flag2) & flag3) && currentInputManager.IsButtonPressed("TimeOfDay"))
		{
			float mouseControlXDeltaF = currentInputManager.MouseControlXDeltaF;
			float mouseControlYDeltaF = currentInputManager.MouseControlYDeltaF;
			if (mouseControlXDeltaF != 0f || mouseControlYDeltaF != 0f)
			{
				if (UseTimeOfDay)
				{
					TimeOfDayControl = (TimeOfDayControl + mouseControlYDeltaF * 5f) % 24f;
					if (TimeOfDayControl < 0f)
					{
						TimeOfDayControl += 24f;
					}
				}
				else
				{
					DirectionalLightControl += new Vector3(mouseControlYDeltaF, mouseControlXDeltaF, 0f);
				}
				flag = true;
			}
		}
		Vector3 b = default;
		Vector3 lightcolour;
		Vector3 b2;
		if (UseTimeOfDay)
		{
			Quaternion value = Quaternion.CreateFromAxisAngle(Vector3.UnitX, FloatUtil.DegToRad(66.5f));
			Quaternion value2 = Quaternion.CreateFromAxisAngle(Vector3.UnitY, TimeOfDayControl / 24f * ((float)Math.PI * 2f) + (float)Math.PI);
			level3.SetOrientation(Quaternion.Multiply(value, value2));
			b = Vector3.UnitY;
			lightcolour = vector;
			b2 = level3.OrientationInv.Multiply(in b);
			b2 = level.OrientationInv.Multiply(in b2);
		}
		else
		{
			level3.SetOrientation(Quaternion.Identity);
			Vector3 directionalLightControl = DirectionalLightControl;
			float num2 = MathF.Cos(directionalLightControl.Y);
			b.X = (0f - MathF.Sin(0f - directionalLightControl.X)) * num2;
			b.Z = (0f - MathF.Cos(0f - directionalLightControl.X)) * num2;
			b.Y = MathF.Sin(directionalLightControl.Y);
			lightcolour = vector;
			b2 = b;
		}
		if (b2.Z > 0f)
		{
			b2 = -b2;
			lightcolour = vector2;
		}
		if (atmosphere != null)
		{
			lightcolour = atmosphere.GetAttenuatedLight(in pos, in lightcolour, -b2);
			atmosphere.LightSources[0].Direction = new Vector4(-b, 0f);
			atmosphere.LightSources[1].Direction = new Vector4(b, 0f);
		}
		Scene.DefaultDirectionalLight.Params.Direction = b2;
		Scene.DefaultDirectionalLight.Params.Colour1 = lightcolour;
		Scene.TimeOfDay = TimeOfDayControl;
		if (flag)
		{
			Scene.InvalidateEnvironmentMap(immediate: false);
		}
	}

	protected virtual void CreateUI(PlayerUICreateOptions uiOptions = PlayerUICreateOptions.All)
	{
		UI = new PlayerUI(this, uiOptions);
	}

	public Game GetGame()
	{
		return Scene?.Game;
	}

	public EditorScene GetEditor()
	{
		return Scene?.SceneMan?.EditorScene as EditorScene;
	}

	public BuildSystem GetBuildSystem()
	{
		return GetEditor()?.BuildSystem;
	}

	public void ToggleSelect()
	{
		EquipTool("Select");
	}

	public void ToggleSidebar()
	{
		GetEditor()?.EditorUI?.Sidebar?.ToggleVisible();
	}

	public void ToggleBuild()
	{
		switch (CurrentTool?.ID)
		{
		case "BuildBox":
			EquipTool("BuildDraw");
			break;
		case "BuildDraw":
			EquipTool("VoxelSculpt");
			break;
		case "VoxelSculpt":
			EquipTool(ProjectileLauncher);
			break;
		default:
			EquipTool("BuildBox");
			break;
		}
	}

	public void ToggleChat()
	{
		if (UI != null && !MainMenuVisible)
		{
			bool flag = !UI.ChatboxVisible;
			UI.ChatboxVisible = flag;
			if (flag)
			{
				Input.SetMouseCursorVisible(visible: true);
			}
		}
	}

	public void ToggleMenu()
	{
		if (UI != null && !MainMenuVisible)
		{
			bool flag = !UI.MenuVisible;
			UI.MenuVisible = flag;
			Input.SetMouseCursorVisible(flag);
		}
	}

	public void ChangeModes()
	{
		switch (Mode)
		{
		case PlayerMode.Editor:
			ChangeToMode(PlayerMode.Character);
			break;
		case PlayerMode.Character:
			ChangeToMode(PlayerMode.Editor);
			break;
		}
	}

	public void ChangeToMode(PlayerMode m)
	{
		if (m == Mode)
		{
			return;
		}
		if (m == PlayerMode.Editor && ModeSwitchCursorVisible)
		{
			Input.SetMouseCursorVisible(visible: true);
		}
		_ = Mode;
		if (m == PlayerMode.Character)
		{
			ModeSwitchCursorVisible = Input.MouseCursorVisible;
			Input.SetMouseCursorVisible(visible: false);
			SpawnCharacter();
			if (Vehicle != null)
			{
				EnterVehicle(Vehicle);
				ResetVehicle();
			}
		}
		if (Mode == PlayerMode.Character)
		{
			DespawnCharacter();
		}
		Mode = m;
	}

	protected void RotateAndZoomCamera()
	{
		Camera.Rotate(Input.LookVector);
		Camera.Zoom(Input.ZoomValue);
	}

	protected void UpdateEditorMode(float elapsed)
	{
		RotateAndZoomCamera();
		float num = MoveSpeed;
		float num2 = Camera.TargetDistance;
		if (FirstPersonMode)
		{
			num2 *= 1000f;
		}
		if (Vehicle != null)
		{
			num2 *= 0.001f;
		}
		if (Input.IsButtonPressed("MoveBoost"))
		{
			num *= 5f;
		}
		if (Input.IsButtonPressed("MoveSlow"))
		{
			num *= 0.2f;
		}
		Vector3 vector = Input.MoveVector * num * Math.Min(num2, MoveSpeedMaxMultiplier) * elapsed;
		Position += Camera.ViewInvQuaternion.Multiply(new Vector3(vector.X, vector.Z, 0f - vector.Y));
	}

	protected void UpdateCharacterMode(float elapsed)
	{
		RotateAndZoomCamera();
		if (Character == null || Level == null)
		{
			return;
		}
		if (Input.IsButtonJustPressed("Activate"))
		{
			Interact();
		}
		if (Input.IsButtonJustPressed("ToggleLight"))
		{
			ToggleLight();
		}
		if (Input.IsButtonJustPressed("ToggleJetpack"))
		{
			ToggleJetpack();
		}
		if (Level != Character.Level)
		{
			Level = Character.Level;
			if (Vehicle != null)
			{
				EnableCharacterPhysics(enable: false);
			}
		}
		if (Vehicle != null)
		{
			Vector3 position = Character.Position;
			Vehicle.Boost = Input.IsButtonPressed("MoveBoost");
			Vehicle.Jump = Input.IsButtonJustPressed("Jump");
			Vehicle.HandBrake = Input.IsButtonPressed("Handbrake");
			Vehicle.Acceleration = Input.GetAnalogState("Accelerate");
			Vehicle.Braking = Input.GetAnalogState("Brake");
			Vehicle.ViewDirection = Camera.ViewDirection;
			Vehicle.RotationInput = Input.LookVector;
			Vehicle.MovementInput = Input.MoveVector;
			Vehicle.UpdateInputs(elapsed);
			Character.SetPosition(Vehicle.LocalToWorld(in Vehicle.DriverSeatPosition));
			if (Vehicle.Level == Character.Level)
			{
				SetTransform(Vehicle.Position + Character.Orientation.Multiply(in CameraVehicleOffset), Character.Orientation, updateBounds: false);
				UI?.Speedometer?.UpdateSpeedometer((Character.Position - position).Length() / elapsed);
				UI?.Speedometer?.ShowSpeedometer(show: true);
			}
		}
		else
		{
			if (Input.IsButtonJustPressed("MoveBoost"))
			{
				Character.Sprint = !Character.Sprint;
			}
			Character.TryJump = Input.IsButtonJustPressed("Jump");
			Character.ViewDirection = Camera.ViewDirection;
			Character.RotationInput = Input.LookVector;
			Character.MovementInput = Input.MoveVector;
			Character.UpdateCharacterGoals(elapsed);
			SetTransform(Character.LocalToWorld(in CameraCharacterOffset), Character.Orientation, updateBounds: false);
			UI?.Speedometer?.ShowSpeedometer(show: false);
		}
	}

	protected void UpdateTools(float elapsed)
	{
		InputBindingState state = Input.GetState("Fire");
		if (state.ButtonJustPressed)
		{
			UseTool();
		}
		else if (state.ButtonJustReleased)
		{
			StopUsingTool();
		}
		else if (state.ButtonPressed)
		{
			ContinueUsingTool(0, elapsed);
		}
		InputBindingState state2 = Input.GetState("Fire2");
		if (state2.ButtonJustPressed)
		{
			UseTool(1);
		}
		else if (state2.ButtonJustReleased)
		{
			StopUsingTool(1);
		}
		else if (state2.ButtonPressed)
		{
			ContinueUsingTool(1, elapsed);
		}
		bool flag = Input.IsButtonPressed("Aim");
		if (CurrentTool != null)
		{
			if (!CurrentTool.CanAim)
			{
				flag = false;
			}
			if (CurrentTool.NeedsReload)
			{
				if (Input.IsOverrideButtonJustPressed("Reload"))
				{
					ReloadTool();
				}
				if (Input.IsOverrideButtonJustPressed("Reload2"))
				{
					ReloadTool(1);
				}
			}
		}
		if (Camera != null)
		{
			Camera.IsAiming = flag && Mode == PlayerMode.Character;
		}
		CurrentTool?.Update(elapsed);
		if (CurrentTool != EntityGrabber)
		{
			EntityGrabber?.Update(elapsed);
		}
		if (CurrentTool != ProjectileLauncher)
		{
			ProjectileLauncher?.Update(elapsed);
		}
	}

	protected virtual void DoAction(string actionid)
	{
		switch (actionid)
		{
		case "Interact":
			Interact();
			break;
		case "ToggleLight":
			ToggleLight();
			break;
		case "ToggleJetpack":
			ToggleJetpack();
			break;
		case "SpawnVehicle":
			SpawnVehicle();
			break;
		case "ResetVehicle":
			ResetVehicle();
			break;
		}
	}

	protected virtual void InitBaseActions()
	{
		BaseActions.Add(new PlayerAction("Interact", "Interact", "Interact with the targeted object", null, "HotbarInteract"));
		BaseActions.Add(new PlayerAction("ToggleLight", "Toggle Light", "Activate or deactivate the character or vehicle lights", null, "HotbarLight"));
		BaseActions.Add(new PlayerAction("ToggleJetpack", "Toggle Jetpack", "Activate or deactivate the character jetpack \n\nWORK IN PROGRESS: \n\"The thrust to weight ratio still isn't right.\"", null, "HotbarJetpack"));
		BaseActions.Add(new PlayerAction("SpawnVehicle", "Spawn Vehicle", "Spawn a new vehicle", null, "HotbarCarNew"));
		BaseActions.Add(new PlayerAction("ResetVehicle", "Reset Vehicle", "Restore a crashed vehicle to its upright state", null, "HotbarCarReset"));
		BaseActions.Add(ProjectileLauncher);
		EditorScene editor = GetEditor();
		if (editor != null)
		{
			BaseActions.AddRange(editor.PlayerTools);
		}
		BuildSystem buildSystem = GetBuildSystem();
		if (buildSystem != null)
		{
			BaseActions.AddRange(buildSystem.PlayerTools);
		}
		UpdateItemsLookup();
	}

	protected virtual void InitHotbarLoadouts()
	{
		PlayerHotbar playerHotbar = UI?.Hotbar;
		if (playerHotbar != null)
		{
			playerHotbar.SetSlotItem("Default", 0, GetPlayerItem("SpawnVehicle"));
			playerHotbar.SetSlotItem("Default", 1, GetPlayerItem("Select"));
			playerHotbar.SetSlotItem("Default", 2, GetPlayerItem("ToggleLight"));
			playerHotbar.SetSlotItem("Default", 3, GetPlayerItem("BuildBox"));
			playerHotbar.SetSlotItem("Default", 4, GetPlayerItem("BuildDraw"));
			playerHotbar.SetSlotItem("Default", 5, GetPlayerItem("VoxelSculpt"));
			playerHotbar.SetSlotItem("Default", 10, GetPlayerItem("Delete"));
			playerHotbar.SetSlotItem("Default", 11, GetPlayerItem("Create"));
			playerHotbar.SetSlotItem("Vehicle", 1, GetPlayerItem("ResetVehicle"));
			playerHotbar.SetSlotItem("Vehicle", 2, GetPlayerItem("ToggleLight"));
		}
	}

	protected virtual void SetCurrentHotbarLoadout()
	{
		UI?.Hotbar?.SetCurrentLoadout((Vehicle != null) ? "Vehicle" : "Default");
	}

	protected virtual void Interact()
	{
		if (Vehicle != null)
		{
			ExitVehicle();
			return;
		}
		if (EntityGrabber.Entity != null)
		{
			EntityGrabber.Drop();
			return;
		}
		SceneRayIntersection aimingIntersection = GetAimingIntersection(ActivationRange);
		if (aimingIntersection.CurrentHitEntity is Vehicle v)
		{
			EnterVehicle(v);
		}
		else
		{
			EntityGrabber.Grab(aimingIntersection);
		}
	}

	protected virtual void UseTool(int type = 0, bool justPressed = true)
	{
		if (CurrentTool != null && (CurrentTool.CanUseInEditorMode || Mode != PlayerMode.Editor) && (CurrentTool.CanUseWhenMouseVisible || !Input.MouseCursorVisible) && !Input.MouseControlDisabled)
		{
			CurrentTool.Use(type);
			if (CurrentTool != null && justPressed)
			{
				CurrentTool.CurrentUseTimer = 0f;
			}
		}
	}

	protected virtual void StopUsingTool(int type = 0)
	{
		if (CurrentTool != null)
		{
			CurrentTool.Stop(type);
			CurrentTool.CurrentUseTimer = 0f;
		}
	}

	protected virtual void ContinueUsingTool(int type = 0, float elapsed = 0f)
	{
		if (CurrentTool == null)
		{
			return;
		}
		if (CurrentTool.AutomaticUseTime > 0f)
		{
			while (CurrentTool.CurrentUseTimer >= CurrentTool.AutomaticUseTime)
			{
				UseTool(type, justPressed: false);
				CurrentTool.CurrentUseTimer -= CurrentTool.AutomaticUseTime;
				if (CurrentTool.AutomaticUseMaxOncePerFrame)
				{
					CurrentTool.CurrentUseTimer = 0f;
					break;
				}
			}
		}
		CurrentTool.CurrentUseTimer += elapsed;
	}

	protected virtual void ReloadTool(int type = 0)
	{
		CurrentTool?.Reload(type);
	}

	public virtual void EquipTool(PlayerTool tool)
	{
		CurrentTool?.Unequip();
		CurrentTool = ((CurrentTool == tool) ? null : tool);
		CurrentTool?.Equip(this);
		UI?.UpdateCurrentToolUI(CurrentTool);
	}

	public virtual void EquipTool(string id)
	{
		EquipTool(GetPlayerItem(id) as PlayerTool);
	}

	protected virtual void SpawnCharacter(bool createNew = false)
	{
		if (createNew || Character == null)
		{
			Character = new Character();
		}
		Character.SetTransform(Position - new Vector3(0f, 0f, 0.6f), Orientation);
		Character.Velocity = Vector3.Zero;
		Character.AngularVelocity = Vector3.Zero;
		Level?.Add(Character, temp: true);
	}

	protected virtual void DespawnCharacter()
	{
		Level?.Remove(Character);
		Character.Level = null;
	}

	protected virtual void EnableCharacterPhysics(bool enable)
	{
		if (Character == null || Character.Piece == null || Character.Piece.Collider == null)
		{
			return;
		}
		Character.Piece.Collider.Enabled = enable;
		LevelPhysics levelPhysics = Level?.PhysicsSim;
		if (levelPhysics != null)
		{
			if (enable)
			{
				levelPhysics.Add(Character);
			}
			else
			{
				levelPhysics.Remove(Character);
			}
		}
	}

	protected virtual void ResetCharacter(Vector3 pos)
	{
		Position = pos;
		DespawnCharacter();
		SpawnCharacter();
	}

	protected virtual void SpawnVehicle(bool charInside = false)
	{
		if (Level != null)
		{
			Vector3 viewDirection = Camera.ViewDirection;
			float angle = MathF.Atan2(viewDirection.Y, viewDirection.X) + (charInside ? (-(float)Math.PI / 2f) : ((float)Math.PI));
			Quaternion vehicleSpawnOrientation = GetVehicleSpawnOrientation(angle);
			Vector3 position = Position + (charInside ? Vector3.Zero : (viewDirection * 4f));
			Vehicle vehicle = new Vehicle();
			vehicle.Position = position;
			vehicle.Orientation = vehicleSpawnOrientation;
			vehicle.OrientationInv = Quaternion.Inverse(vehicleSpawnOrientation);
			vehicle.CreateTestCar2();
			Level.Add(vehicle, temp: true);
			if (charInside && Character != null)
			{
				EnterVehicle(vehicle);
			}
		}
	}

	protected virtual void EnterVehicle(Vehicle v)
	{
		Vehicle = v;
		EnableCharacterPhysics(enable: false);
		Camera.TargetDistance = 5f;
		Camera.CurrentDistance = 1f;
		SetCurrentHotbarLoadout();
	}

	protected virtual void ExitVehicle()
	{
		Character.Position = Vehicle.LocalToWorld(new Vector3(2f, 0f, 0.5f));
		Vehicle = null;
		EnableCharacterPhysics(enable: true);
		Camera.TargetDistance = 0.001f;
		Level?.PhysicsSim?.SendCommand(PhysicsCommandType.UpdateEntity, Character);
		SetCurrentHotbarLoadout();
	}

	protected virtual void ResetVehicle()
	{
		if (Vehicle != null)
		{
			Vector3 viewDirection = Camera.ViewDirection;
			float angle = MathF.Atan2(viewDirection.Y, viewDirection.X) - (float)Math.PI / 2f;
			Quaternion orientation = GetVehicleSpawnOrientation(angle);
			Vector3 position = Position + viewDirection * 1f;
			Vehicle.SetTransform(in position, in orientation);
			Vehicle.Velocity = Vector3.Zero;
			Vehicle.AngularVelocity = Vector3.Zero;
			(Vehicle.Skeleton ?? Vehicle.Piece?.Skeleton)?.ResetBoneTransforms();
			Level?.PhysicsSim?.SendCommand(PhysicsCommandType.UpdateEntity, Vehicle);
		}
	}

	protected virtual Quaternion GetVehicleSpawnOrientation(float angle)
	{
		Vector3 viewDirection = Camera.ViewDirection;
		Quaternion result = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle);
		LevelPhysics levelPhysics = Level?.PhysicsSim;
		if (levelPhysics != null)
		{
			Vector3 gravityVec = levelPhysics.GravityVec;
			if (gravityVec.X != 0f || gravityVec.Y != 0f || gravityVec.Z == 0f)
			{
				result = Quaternion.Inverse(QuaternionExt.LookAtRH(Vector3.Zero, -Camera.UpDirection, viewDirection));
			}
		}
		return result;
	}

	public virtual void TeleportTo(Vector3 position)
	{
		if (Mode == PlayerMode.Editor)
		{
			SetPosition(in position, updateBounds: false);
			Camera.TargetDistance = 0.001f;
			Camera.CurrentDistance = 0.001f;
		}
		else if (Mode == PlayerMode.Character)
		{
			DespawnCharacter();
			SetPosition(in position);
			SpawnCharacter();
			if (Vehicle != null)
			{
				EnterVehicle(Vehicle);
				ResetVehicle();
			}
		}
	}

	public SceneViewProjection GetScreenProjection()
	{
		return Scene?.DefaultView?.FindProjection(Level);
	}

	public Ray GetAimingRay()
	{
		return GetScreenProjection()?.GetMouseRay(Input) ?? new Ray(Vector3.Zero, Vector3.UnitZ);
	}

	public SceneRayIntersection GetAimingIntersection(float maxdist, bool dynamicOnly = true)
	{
		SceneRayIntersection sceneRayIntersection = new SceneRayIntersection();
		GetAimingIntersection(sceneRayIntersection, maxdist, dynamicOnly);
		return sceneRayIntersection;
	}

	public void GetAimingIntersection(SceneRayIntersection sri, float maxdist, bool dynamicOnly = true, bool followMouseInMenu = true)
	{
		if (sri == null)
		{
			return;
		}
		SceneViewProjection screenProjection = GetScreenProjection();
		if (screenProjection != null)
		{
			if (followMouseInMenu || UI == null || (!UI.MenuVisible && !UI.SidebarVisible))
			{
				sri.Ray = screenProjection.GetMouseRay(Input);
			}
			else
			{
				sri.Ray = screenProjection.GetForwardRay();
			}
			sri.MaxHitDist = maxdist;
			screenProjection.RayIntersect(sri, dynamicOnly);
		}
	}

	protected virtual void ToggleLight()
	{
		if (Vehicle != null)
		{
			Vehicle.EnableLights(!Vehicle.LightsEnabled);
		}
		else if (Character != null)
		{
			Character.EnableLights(!Character.LightsEnabled);
		}
	}

	protected virtual void ToggleJetpack()
	{
		if (Vehicle == null && Character != null)
		{
			Character.Jetpack = !Character.Jetpack;
		}
	}

	public virtual PlayerItem GetPlayerItem(string id)
	{
		ItemsLookup.TryGetValue(id, out var value);
		return value;
	}

	public virtual void UpdateItemsLookup()
	{
		List<PlayerItem> list = new List<PlayerItem>();
		GetToolboxItems(list);
		ItemsLookup.Clear();
		foreach (PlayerItem item in list)
		{
			if (item != null && item.ID != null)
			{
				ItemsLookup[item.ID] = item;
			}
		}
	}

	public virtual void GetToolboxItems(List<PlayerItem> items)
	{
		items.AddRange(BaseActions);
		items.AddRange(InventoryItems);
	}

	public virtual void ActivateItem(PlayerItem item)
	{
		if (item != null)
		{
			switch (item.Type)
			{
			case PlayerItemType.Action:
				DoAction(item.ID);
				break;
			case PlayerItemType.Tool:
				EquipTool(item as PlayerTool);
				break;
			case PlayerItemType.Asset:
				BeginPlaceAsset((item as PlayerAsset)?.Asset);
				break;
			case PlayerItemType.Prefab:
				BeginPlacePrefab((item as PlayerPrefab)?.Prefab);
				break;
			case PlayerItemType.Resource:
				break;
			}
		}
	}

	public void BeginPlaceAsset(Asset asset)
	{
		if (asset != null && GetEditor() is { } editor && asset.BeginPlacement(editor))
			return;
		BuildAssetPlacerTool buildAssetPlacerTool = (CurrentTool as BuildAssetPlacerTool) ?? GetBuildSystem()?.AssetPlacerTool;
		if (buildAssetPlacerTool != null)
		{
			if (CurrentTool != buildAssetPlacerTool)
			{
				ActivateItem(buildAssetPlacerTool);
			}
			buildAssetPlacerTool.SetAsset(asset);
		}
	}

	public void BeginPlacePrefab(Prefab prefab)
	{
		BuildPrefabPlacerTool buildPrefabPlacerTool = (CurrentTool as BuildPrefabPlacerTool) ?? GetBuildSystem()?.PrefabPlacerTool;
		if (buildPrefabPlacerTool != null)
		{
			if (CurrentTool != buildPrefabPlacerTool)
			{
				ActivateItem(buildPrefabPlacerTool);
			}
			buildPrefabPlacerTool.SetPrefab(prefab);
		}
	}

	public static Texture GetHotbarIcon(string name)
	{
		if (HotbarTextures.TryGetValue(name, out var value))
		{
			return value;
		}
		byte[] array = (byte[])HotbarResources.ResourceManager.GetObject(name);
		if (array == null)
		{
			return null;
		}
		value = Texture.CreateFromImageFile(name, array);
		HotbarTextures[name] = value;
		return value;
	}
}
