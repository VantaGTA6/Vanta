using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Vanta.Core.Content;

namespace Vanta.Core.Engine;

public class ContentManager
{
	private ContentDB DB;

	private SceneManager SceneMan;

	private static Dictionary<string, FilePack> CoreFilePacks = new Dictionary<string, FilePack>();

	private static object CoreFilePacksSync = new object();

	private static string CoreFilePacksPath;

	public ContentManager(SceneManager sceneMan)
	{
		SceneMan = sceneMan;
	}

	public ContentDB GetDB()
	{
		if (DB == null)
		{
			DB = new ContentDB();
		}
		return DB;
	}

	public TexturePack GetGeneratedTexture(string name, string cxtgxml)
	{
		string text = name + ".cxtp";
		string text2 = name + ".cxtg";
		ContentDB dB = GetDB();
		if (dB.LoadItem(text) is TexturePack result)
		{
			return result;
		}
		TextureGenFile textureGenFile = dB.LoadItem(text2) as TextureGenFile;
		if (textureGenFile == null)
		{
			textureGenFile = new TextureGenFile(cxtgxml);
			dB.SaveItem(text2, textureGenFile);
		}
		TexturePack texturePack = new TexturePackFile(textureGenFile);
		dB.SaveItem(text, texturePack);
		return texturePack;
	}

	public static T GetCore<T>(string path) where T : FilePack, new()
	{
		if (string.IsNullOrEmpty(path))
		{
			return null;
		}
		string key = path.ToLowerInvariant();
		lock (CoreFilePacksSync)
		{
			if (CoreFilePacks.TryGetValue(key, out var value))
			{
				return value as T;
			}
			T val = LoadCore<T>(path);
			CoreFilePacks[key] = val;
			return val;
		}
	}

	public static T LoadCore<T>(string path) where T : FilePack, new()
	{
		if (string.IsNullOrEmpty(path))
		{
			return null;
		}
		string text = CoreFilePacksPath;
		if (string.IsNullOrEmpty(text))
		{
			text = (CoreFilePacksPath = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) + "\\Content\\");
		}
		string text2 = Path.Combine(text, path.Replace('/', '\\'));
		T val = new T
		{
			FilePath = text2
		};
		if (File.Exists(text2))
		{
			try
			{
				byte[] data = File.ReadAllBytes(text2);
				val.Load(data);
				return val;
			}
			catch
			{
			}
		}
		byte[] data2 = CoreContentResource.ResourceManager.GetObject(path, null) as byte[];
		val.Load(data2);
		return val;
	}

	public static T Get<T>(string path, bool cached, in ContentInstParams instParams) where T : FilePack, new()
	{
		if (cached)
		{
			return GetCore<T>(path);
		}
		return LoadCore<T>(path);
	}

	public void ContentThreadProc()
	{
	}

	public void Invoke(Action a)
	{
		SceneMan?.ContentInvoke(a);
	}
}
