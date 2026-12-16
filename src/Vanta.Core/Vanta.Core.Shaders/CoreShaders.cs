using System;
using System.Collections.Generic;
using System.IO;
using Vanta.Core.Engine;

namespace Vanta.Core.Shaders;

public static class CoreShaders
{
	private static Dictionary<Type, Shader> ShaderCache = new Dictionary<Type, Shader>();

	private static object CacheSyncRoot = new object();

	private static Setting ShadersFolderSetting = Settings.Register("Core.ShadersFolder", SettingType.String, "", requireRestart: true);

	public static T Get<T>() where T : Shader, new()
	{
		lock (CacheSyncRoot)
		{
			Type typeFromHandle = typeof(T);
			if (ShaderCache.TryGetValue(typeFromHandle, out var value))
			{
				return (T)value;
			}
			value = new T();
			ShaderCache.Add(typeFromHandle, value);
			return (T)value;
		}
	}

	public static Shader Get(string name)
	{
		return name switch
		{
			"DefaultShader" => (Shader)Get<DefaultShader>(), 
			"RefractShader" => Get<RefractShader>(), 
			"CloudShader" => Get<CloudShader>(), 
			_ => Get<DefaultShader>(), 
		};
	}

	public static T GetCode<T>(string name) where T : ShaderCode, new()
	{
		string text = ShadersFolderSetting.GetString();
		byte[] array = null;
		if (!string.IsNullOrEmpty(text))
		{
			text = text.Replace("/", "\\");
			if (!text.EndsWith("\\"))
			{
				text += "\\";
			}
			string path = text + name + ".cso";
			if (File.Exists(path))
			{
				array = File.ReadAllBytes(path);
			}
		}
		if (array == null)
		{
			array = (byte[])CoreShadersResource.ResourceManager.GetObject(name, null);
		}
		if (array != null)
		{
			return new T
			{
				Name = name,
				Bytecode = array
			};
		}
		Vanta.Core.Engine.Console.Write("CoreShaders", "Couldn't find " + name);
		return null;
	}
}
