using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Physics;

namespace Vanta.Core.Editor;

public class PrefabSystem
{
	public EditorScene Editor;

	public Player Player;

	public Level Level;

	public PrefabSystemUI UI;

	public bool Enabled;

	public Entity CurrentInstance;

	public float SpawnDistanceFactor = 1.5f;

	public bool LockInstanceToCamera = true;

	public bool EditorVisible
	{
		get
		{
			return Enabled;
		}
		set
		{
			if (Enabled == value)
			{
				return;
			}
			Enabled = value;
			EditorUI editorUI = Editor.EditorUI;
			if (Enabled)
			{
				editorUI?.Add(UI);
				if (CurrentInstance != null)
				{
					Level?.Add(CurrentInstance, temp: true);
				}
			}
			else
			{
				editorUI?.Remove(UI);
				if (CurrentInstance != null)
				{
					Level?.Remove(CurrentInstance);
				}
			}
		}
	}

	public PrefabSystem(EditorScene editor)
	{
		Editor = editor;
		Editor.Notify += Editor_Notify;
		UI = new PrefabSystemUI(this);
	}

	private void Editor_Notify(EditorNotifyType type, object arg)
	{
		if (type == EditorNotifyType.GameChanged)
		{
			Editor_GameChanged();
		}
	}

	private void Editor_GameChanged()
	{
		Level = Editor?.CurrentLevel;
		Player = Editor?.CurrentPlayer;
		UI?.SetGame(Editor?.Game);
		CurrentInstance = null;
	}

	public void EditorUpdate(InputManager input, float elapsed)
	{
		if (input.IsButtonJustPressed("TogglePrefabs"))
		{
			EditorVisible = !EditorVisible;
		}
		if (Enabled && LockInstanceToCamera)
		{
			CurrentInstance?.SetPosition(GetInstanceSpawnPos());
		}
	}

	public void SetPrefabInstance(Entity inst)
	{
		double num = 0.0;
		if (CurrentInstance == inst)
		{
			return;
		}
		if (CurrentInstance != null && CurrentInstance.Level == Level)
		{
			num = CurrentInstance.Animator?.CurrentTime ?? num;
			Level?.Remove(CurrentInstance);
		}
		CurrentInstance = inst;
		if (CurrentInstance != null)
		{
			if (CurrentInstance.Animator != null)
			{
				CurrentInstance.Animator.CurrentTime = num;
			}
			CurrentInstance.SetPosition(GetInstanceSpawnPos());
			CurrentInstance.DisablePhysics = true;
			CurrentInstance.PhysicsType = PhysicsObjectType.Static;
			Level?.Add(CurrentInstance, temp: true);
		}
	}

	public Vector3 GetInstanceSpawnPos()
	{
		Vector3 position = Player.Position;
		Vector3 viewDirection = Player.Camera.ViewDirection;
		if (CurrentInstance == null)
		{
			return position + viewDirection * SpawnDistanceFactor;
		}
		return position + viewDirection * (CurrentInstance.BoundingSphere.Radius * SpawnDistanceFactor);
	}

	public void SpawnNewInstance()
	{
		if (CurrentInstance is PrefabInstance prefabInstance)
		{
			Prefab prefab = prefabInstance.GetPrefab();
			if (prefab != null)
			{
				string presetString = prefabInstance.GetPresetString();
				Entity entity = prefab.CreateInstance(preview: false, presetString);
				entity.SetPosition(GetInstanceSpawnPos());
				Level?.Add(entity, temp: true);
			}
		}
	}
}
