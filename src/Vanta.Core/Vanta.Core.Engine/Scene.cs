using System.Collections.Generic;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class Scene
{
	public string Name;

	public SceneManager SceneMan;

	public Game Game;

	public Player Player;

	public Camera Camera;

	public double CurrentRealTime;

	public float CurrentElapsedTime;

	public InputManager CurrentInputManager;

	public List<Level> FixedLevels = new List<Level>();

	public List<Level> AllLevels = new List<Level>();

	public List<SceneView> SceneViews = new List<SceneView>();

	public SceneView DefaultView;

	public Light DefaultAmbientLight;

	public Light DefaultDirectionalLight;

	public float TimeOfDay = 14f;

	public Weather Weather;

	public bool DontRender;

	/// <summary>The rooms round the camera, in the space of its level. Replaced as a whole, from any thread; null for none.</summary>
	public volatile IReadOnlyList<IndoorSpace> Rooms;

	public List<UIControl> UIControls;

	public Scene(SceneManager sceneMan, string name = null)
	{
		SceneMan = sceneMan;
		Name = name;
	}

	public void SetWindowSize(int w, int h)
	{
		if (Camera != null)
		{
			Camera.SetWindowSize(w, h);
		}
	}

	public void Dispose()
	{
		for (int i = 0; i < FixedLevels.Count; i++)
		{
			FixedLevels[i].Dispose();
		}
		if (UIControls != null)
		{
			SceneMan.UIScene.Control.Remove(UIControls);
			UIControls = null;
		}
	}

	public void InvalidateEnvironmentMap(bool immediate = true)
	{
		if (DefaultAmbientLight != null)
		{
			DefaultAmbientLight.SceneView?.Invalidate(immediate);
			return;
		}
		for (int i = 0; i < SceneViews.Count; i++)
		{
			SceneView sceneView = SceneViews[i];
			if (sceneView.Params.Type == SceneViewType.EnviroMap)
			{
				sceneView.Invalidate(immediate);
			}
		}
	}

	public void CreateDefaultPlayer(PlayerUICreateOptions uiOptions = PlayerUICreateOptions.All)
	{
		Player = new Player(this, uiOptions);
	}

	public void CreateDefaultCamera()
	{
		Camera = new Camera();
		Camera.FollowEntity = Player;
		Camera.LoadFieldOfViewSettings();
		DefaultView = SceneView.CreateDefault(this);
		Player.SetCamera(Camera);
	}

	public void CreateDefaultWeather()
	{
		Weather = new Weather(this);
	}

	public void AddFixedLevel(Level l)
	{
		l.SetScene(this);
		FixedLevels.Add(l);
	}

	public void RemoveFixedLevel(Level l)
	{
		FixedLevels.Remove(l);
	}

	public void AddUIControl(UIControl c)
	{
		if (UIControls == null)
		{
			UIControls = new List<UIControl>();
		}
		UIControls.Add(c);
		SceneMan.UIScene.Control.Add(c);
	}

	public void RemoveUIControl(UIControl c)
	{
		UIControls?.Remove(c);
		SceneMan.UIScene.Control.Remove(c);
	}

	public virtual void Update(float elapsed, InputManager input)
	{
		CurrentRealTime += elapsed;
		CurrentElapsedTime = elapsed;
		CurrentInputManager = input;
		for (int i = 0; i < FixedLevels.Count; i++)
		{
			FixedLevels[i].Update(elapsed);
		}
		if (!DontRender && Player != null)
		{
			Player.Update(elapsed);
		}
		if (Camera != null)
		{
			Camera.Update(elapsed);
		}
		if (Weather != null)
		{
			Weather.Update(elapsed);
		}
		Level level = Camera.FollowEntity.Level;
		if (level != null && DontRender && !level.IsLoading)
		{
			DontRender = false;
			InvalidateEnvironmentMap();
		}
		AllLevels.Clear();
		SceneViews.Clear();
		if (DontRender)
		{
			return;
		}
		for (int j = 0; j < FixedLevels.Count; j++)
		{
			FixedLevels[j].GetAllLevels(AllLevels);
		}
		for (int k = 0; k < AllLevels.Count; k++)
		{
			AllLevels[k].UpdateRenderData();
		}
		SceneViews.Add(DefaultView);
		for (int l = 0; l < AllLevels.Count; l++)
		{
			AllLevels[l].GetSceneViews(SceneViews);
		}
		for (int m = 0; m < SceneViews.Count; m++)
		{
			SceneView sceneView = SceneViews[m];
			if (!sceneView.Update())
			{
				continue;
			}
			while (sceneView != null)
			{
				for (int n = 0; n < sceneView.Projections.Count; n++)
				{
					SceneViewProjection sceneViewProjection = sceneView.Projections[n];
					sceneViewProjection.Level.GetEntities(sceneViewProjection);
				}
				sceneView = sceneView.Cascade;
			}
		}
	}

	public virtual void PreRender()
	{
		for (int i = 0; i < AllLevels.Count; i++)
		{
			AllLevels[i].PreRender();
		}
	}

	public virtual void ContentThreadProc()
	{
		for (int i = 0; i < FixedLevels.Count; i++)
		{
			FixedLevels[i].ContentThreadProc();
		}
	}

	public override string ToString()
	{
		return Name ?? base.ToString();
	}
}
