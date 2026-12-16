using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Vanta.Core.Editor;
using Vanta.Core.Menus;
using Vanta.Core.Numerics;
using Vanta.Core.Rendering;
using Vanta.Core.UI;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class SceneManager
{
	private class ErrorDialog : UIControl
	{
		private UIControl Icon;

		private UIText InfoText;

		private UITextEdit ErrorText;

		private UIButton CopyButton;

		public ErrorDialog(Scene scene, Exception ex)
		{
			SetDesignSize(500f, 300f);
			Icon = new UIControl(50f, 50f, 10f, 10f, Colour.Red);
			Icon.Add(new UIControl(10f, 30f, 20f, 3f, Colour.White));
			Icon.Add(new UIControl(10f, 10f, 20f, 37f, Colour.White));
			Add(Icon);
			string text = scene?.Game?.Name ?? "(No game)";
			InfoText = new UIText("An error occurred loading content for " + text + ".\nPlease verify your game files are ok and no mods are installed.\nError details:");
			InfoText.TextWrap = true;
			InfoText.SetDesignSize(420f, 60f);
			InfoText.SetDesignPosition(70f, 10f);
			Add(InfoText);
			ErrorText = new UITextEdit(multiline: true);
			ErrorText.SetDesignSize(500f, 200f);
			ErrorText.SetDesignPosition(0f, 80f);
			ErrorText.SetText((ex?.ToString() ?? "(No info)") + "\nGame: " + text);
			Add(ErrorText);
			CopyButton = new UIButton(UIIcons.CopyButton.Default, UITextureMode.DistanceField);
			CopyButton.ToolTipText = "Copy error details";
			CopyButton.SetDesignPosition(480f, 60f);
			CopyButton.OnClick += CopyButton_OnClick;
			Add(CopyButton);
		}

		public void ExtraError(Exception ex)
		{
		}

		private void CopyButton_OnClick(UIControl control, int button)
		{
			Clipboard.SetText(ErrorText.Text);
		}
	}

	public VantaCore Core;

	public Renderer Renderer;

	public InputManager InputMan;

	public ContentManager ContentMan;

	private Stopwatch FrameTimer = new Stopwatch();

	private volatile bool Running;

	private volatile bool ContentThreadRunning;

	public volatile bool ContentThreadUpdate;

	public int ContentThreadSleepTime = 10;

	private ErrorDialog ContentErrorDialog;

	private Thread UpdateThread;

	private Thread ContentThread;

	public SemaphoreSlim UpdateSemaphore = new SemaphoreSlim(0, 1);

	public SemaphoreSlim RenderSemaphore = new SemaphoreSlim(0, 1);

	public int ScreenWidth;

	public int ScreenHeight;

	public Camera Camera;

	public UIScene UIScene;

	public MainMenu MainMenu;

	public Scene MainScene;

	public Scene EditorScene;

	public Scene LoadingScene;

	private ReaderWriterLockSlim ScenesLock = new ReaderWriterLockSlim(LockRecursionPolicy.SupportsRecursion);

	private List<Scene> Scenes = new List<Scene>();

	private List<Scene> RenderScenes = new List<Scene>();

	private Statistic UpdateTimeStat = Statistics.Register("SceneManager.UpdateTime", StatisticType.Timer);

	private Statistic ContentTimeStat = Statistics.Register("SceneManager.ContentTime", StatisticType.Timer);

	public ConcurrentQueue<Action> ContentInvokeActions = new ConcurrentQueue<Action>();

	public void AddScene(Scene s)
	{
		s.SetWindowSize(ScreenWidth, ScreenHeight);
		ScenesLock.EnterWriteLock();
		try
		{
			Scenes.Add(s);
		}
		finally
		{
			ScenesLock.ExitWriteLock();
		}
	}

	public void RemoveScene(Scene s)
	{
		ScenesLock.EnterWriteLock();
		try
		{
			Scenes.Remove(s);
			s.Dispose();
		}
		finally
		{
			ScenesLock.ExitWriteLock();
		}
	}

	public void ClearScenes()
	{
		ScenesLock.EnterWriteLock();
		try
		{
			for (int i = 0; i < Scenes.Count; i++)
			{
				Scenes[i].Dispose();
			}
			Scenes.Clear();
			MainScene = null;
		}
		finally
		{
			ScenesLock.ExitWriteLock();
		}
	}

	public void LoadScene(Scene s, bool showLoadingScene = true)
	{
		ClearScenes();
		if (showLoadingScene && LoadingScene != null)
		{
			AddScene(LoadingScene);
		}
		AddScene(s);
		MainScene = s;
	}

	public Scene GetCurrentScene()
	{
		Scene scene = MainScene;
		Scene loadingScene = LoadingScene;
		if (loadingScene != null && !loadingScene.DontRender)
		{
			scene = loadingScene;
		}
		if (scene != null && scene.DontRender)
		{
			scene = null;
		}
		return scene;
	}

	public bool Init(VantaCore core)
	{
		Core = core;
		Renderer = core.Renderer;
		InputMan = core.InputMan;
		UIScene = new UIScene(this);
		EditorScene = new EditorScene(this);
		ContentMan = new ContentManager(this);
		if (Core.Form.UseLoadingScene)
		{
			LoadingScene = Vanta.Core.Engine.Scenes.CreateLoadingScene(this);
		}
		return true;
	}

	public void InitMainMenu()
	{
		MainMenu = new MainMenu(this, UIScene);
	}

	public void Start(int w, int h)
	{
		if (UpdateThread == null)
		{
			ScreenWidth = w;
			ScreenHeight = h;
			Running = true;
			UpdateThread = new Thread(UpdateLoop);
			UpdateThread.Name = "Vanta Update Thread";
			UpdateThread.Priority = ThreadPriority.Highest;
			UpdateThread.Start();
			StartContentThread();
		}
	}

	public void Stop()
	{
		Running = false;
		if (UpdateSemaphore.CurrentCount == 0)
		{
			UpdateSemaphore.Release();
		}
		WaitForContentThreadToStop();
		ScenesLock.EnterReadLock();
		try
		{
			for (int i = 0; i < Scenes.Count; i++)
			{
				Scenes[i]?.Dispose();
			}
		}
		finally
		{
			ScenesLock.ExitReadLock();
		}
	}

	public void BuffersResized(int w, int h)
	{
		ScreenWidth = w;
		ScreenHeight = h;
		if (!ScenesLock.TryEnterReadLock(1000))
		{
			return;
		}
		try
		{
			for (int i = 0; i < Scenes.Count; i++)
			{
				Scenes[i].SetWindowSize(w, h);
			}
		}
		finally
		{
			ScenesLock.ExitReadLock();
		}
	}

	private void UpdateLoop()
	{
		FrameTimer.Start();
		while (Running)
		{
			Update();
			RenderSemaphore.Release();
			while (!UpdateSemaphore.Wait(1000))
			{
				Thread.Sleep(200);
			}
		}
	}

	private void Update()
	{
		UpdateTimeStat.StartTimer();
		float num = (float)FrameTimer.Elapsed.TotalSeconds;
		if (num > 0.2f)
		{
			num = 0.2f;
		}
		FrameTimer.Restart();
		var frameInput = VantaDiagnostics.MaterialBenchmarkInput(InputMan);
		frameInput.Update(num);
		if (ScenesLock.TryEnterReadLock(1000))
		{
			try
			{
				Camera = FindCamera();
				VantaDiagnostics.UpdateCamera(MainScene);
				for (int i = 0; i < Scenes.Count; i++)
				{
					Scenes[i]?.Update(num, frameInput);
				}
				EditorScene?.Update(num, frameInput);
				UIScene?.Update(num, frameInput);
				for (int j = 0; j < Scenes.Count; j++)
				{
					Scenes[j]?.PreRender();
				}
				VantaDiagnostics.PickSceneMesh(MainScene);
				VantaDiagnostics.EditMap(MainScene, EditorScene);
				if (MainScene != null && LoadingScene != null)
				{
					LoadingScene.DontRender = !MainScene.DontRender;
				}
			}
			finally
			{
				ScenesLock.ExitReadLock();
			}
		}
		ContentThreadUpdate = true;
		UpdateTimeStat.StopTimer();
	}

	public void RenderThreadSync()
	{
		while (!RenderSemaphore.Wait(1000))
		{
			Thread.Sleep(200);
		}
		if (ScenesLock.TryEnterReadLock(1000))
		{
			try
			{
				RenderScenes.Clear();
				if (Scenes.Count > 0)
				{
					RenderScenes.AddRange(Scenes);
					RenderScenes.Add(EditorScene);
					RenderScenes.Add(UIScene);
				}
			}
			finally
			{
				ScenesLock.ExitReadLock();
			}
		}
		Renderer.SceneThreadSync(RenderScenes);
		UpdateSemaphore.Release();
	}

	public void ContentInvoke(Action a)
	{
		if (a != null)
		{
			ContentInvokeActions.Enqueue(a);
		}
	}

	private void ContentThreadProc()
	{
		ContentTimeStat.StartTimer();
		Action result;
		while (ContentInvokeActions.TryDequeue(out result))
		{
			result();
		}
		if (ScenesLock.TryEnterReadLock(1000))
		{
			try
			{
				ContentMan?.ContentThreadProc();
				UIScene?.ContentThreadProc();
				EditorScene?.ContentThreadProc();
				for (int i = 0; i < Scenes.Count; i++)
				{
					Scenes[i].ContentThreadProc();
				}
			}
			catch (Exception ex)
			{
				ShowContentErrorDialog(ex);
			}
			finally
			{
				ScenesLock.ExitReadLock();
			}
		}
		ContentTimeStat.StopTimer();
	}

	private void StartContentThread()
	{
		if (ContentThread != null)
		{
			return;
		}
		ContentThread = new Thread(() =>
		{
			ContentThreadRunning = true;
			while (Running)
			{
				if (!ContentThreadUpdate)
				{
					Thread.Sleep(ContentThreadSleepTime);
				}
				else
				{
					ContentThreadUpdate = false;
					ContentThreadProc();
					Thread.Sleep(ContentThreadSleepTime);
				}
			}
			ContentThreadRunning = false;
		});
		ContentThread.Name = "Vanta Content Thread";
		ContentThread.Priority = ThreadPriority.BelowNormal;
		ContentThread.Start();
	}

	private void WaitForContentThreadToStop()
	{
		int num = 0;
		while (ContentThreadRunning && num < 5000)
		{
			Thread.Sleep(1);
			num++;
		}
	}

	private Camera FindCamera()
	{
		for (int i = 0; i < Scenes.Count; i++)
		{
			Scene scene = Scenes[i];
			if (!scene.DontRender)
			{
				return scene.Camera;
			}
		}
		return null;
	}

	private void ShowContentErrorDialog(Exception ex)
	{
		UICanvas canvas = UIScene?.MainCanvas;
		canvas?.Invoke(() =>
		{
			if (ContentErrorDialog == null)
			{
				ContentErrorDialog = new ErrorDialog(MainScene, ex);
				UIDialog.Show(canvas, "Error", ContentErrorDialog, UIDialogButtons.Ok, (UIDialog dlg) =>
				{
					ContentErrorDialog = null;
				});
			}
			else
			{
				ContentErrorDialog.ExtraError(ex);
			}
		});
	}
}
