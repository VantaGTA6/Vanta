using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Rendering.DirectX;
using Vanta.Core.Utilities;
using SharpDX.Direct3D11;

namespace Vanta.Core;

public class VantaCore
{
	public DXForm Form;

	public SceneManager SceneMan = new SceneManager();

	public InputManager InputMan = new InputManager();

	public Renderer Renderer = new Renderer();

	public Vanta.Core.Engine.Console Console = new Vanta.Core.Engine.Console();

	public volatile bool FormOpen;

	public volatile bool PauseRendering;

	public volatile bool Initialised;

	public VantaCore(DXForm form)
	{
		Commands.Register("Quit", "", (Action)Quit, (Game)null);
		Vanta.Core.Engine.Console.Write(this, null, "Vanta by zking0d");
		Vanta.Core.Engine.Console.Write(this, "LoadSettings", Settings.Load());
		Form = form;
		Renderer.Init(this);
		SceneMan.Init(this);
		InputMan.Init(this);
		Initialised = true;
	}

	public bool Start(bool useMainMenu)
	{
		if (!Renderer.InitedOk)
		{
			return false;
		}
		Renderer.Start();
		if (useMainMenu)
		{
			SceneMan.InitMainMenu();
		}
		return true;
	}

	public void InitScene(Device device)
	{
		Size outputSize = Form.OutputSize;
		FormOpen = true;
		Renderer.DeviceCreated(device, outputSize.Width, outputSize.Height);
		SceneMan.Start(outputSize.Width, outputSize.Height);
	}

	public void CleanupScene()
	{
		FormOpen = false;
		Renderer.DeviceDestroyed();
		SceneMan.Stop();
		Command.Execute(this, "SaveSettings");
		Vanta.Core.Engine.Console.Write(this, null, "Shutting down");
	}

	public void RenderScene(DeviceContext context)
	{
		if (!PauseRendering && Monitor.TryEnter(Renderer.RenderSyncRoot, 1000))
		{
			SceneMan.RenderThreadSync();
			Renderer.Render(context);
			Monitor.Exit(Renderer.RenderSyncRoot);
		}
	}

	public void BuffersResized(int w, int h)
	{
		SceneMan.BuffersResized(w, h);
		Renderer.BuffersResized(w, h);
	}

	public void Quit()
	{
		Form.Quit();
	}

	public static List<Game> GetGames(bool enabledOnly = true)
	{
		List<Game> list = new List<Game>();
		string[] fileSystemEntries = Directory.GetFileSystemEntries(StartupUtil.GetFolder(), "Vanta.Games.*.dll", SearchOption.TopDirectoryOnly);
		foreach (string path in fileSystemEntries)
		{
			string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(path);
			string text = fileNameWithoutExtension.Replace("Vanta.Games.", "");
			if (Assembly.LoadFile(path).CreateInstance(fileNameWithoutExtension + "." + text + "Game") is Game game && (game.Enabled || !enabledOnly))
			{
				list.Add(game);
			}
		}
		return list;
	}
}
