using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Core.UI;

public class UIScene : Scene
{
	public SceneView OverlayView;

	public UICanvas MainCanvas;

	public UIControl Control;

	public static Setting ScalingSetting = Settings.Register("UI.Scaling", SettingType.Float, 1f, requireRestart: true);

	public UIScene(SceneManager sceneMan)
		: base(sceneMan, "UIScene")
	{
		DefaultAmbientLight = Light.CreateAmbient(envmap: false, new Vector3(0.2f), new Vector3(0.4f), new Vector3(0.2f), new Vector3(0.4f), 1f);
		DefaultDirectionalLight = Light.CreateDirectional(new Vector3(0f, 0f, -1f), new Vector3(2f, 2f, 2f), new Vector3(0.5f, 0.5f, 0.5f), 1f);
		OverlayView = SceneView.CreateOverlay(this);
		OverlayView.LocalOnly = true;
		OverlayView.Params.Order = 100000000;
		MainCanvas = new UICanvas(this);
		Control = MainCanvas.Control;
		if (UIDebug.DebugEnabled)
		{
			Control.Add(new UIDebug());
		}
	}

	public override void Update(float elapsed, InputManager input)
	{
		CurrentRealTime += elapsed;
		CurrentElapsedTime = elapsed;
		CurrentInputManager = input;
		Camera = SceneMan.Camera;
		if (Camera != null)
		{
			DefaultDirectionalLight.Params.Direction = Camera.CurrentLevel?.Scene?.DefaultDirectionalLight?.Params.Direction ?? (-Vector3.UnitZ);
			MainCanvas.SetSize(Camera.Width, Camera.Height);
			MainCanvas.SetTime(elapsed, CurrentRealTime);
			MainCanvas.ProcessInputs(input);
			MainCanvas.Update();
			OverlayView.UpdateAndClear(Camera);
			OverlayView.LocalProjection.Clear();
			OverlayView.LocalProjection.Entities.Add(MainCanvas.OverlayEntity);
			SceneViews.Clear();
			SceneViews.AddRange(MainCanvas.AdditionalViews);
			SceneViews.Add(MainCanvas);
			SceneViews.Add(OverlayView);
		}
	}
}
