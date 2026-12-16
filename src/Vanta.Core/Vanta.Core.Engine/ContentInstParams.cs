using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public struct ContentInstParams(SceneManager sceneMan, Dictionary<string, Texture> texDict, Dictionary<string, Vector4> paramVals)
{
	public SceneManager SceneMan = sceneMan;

	public ContentManager ContentMan = sceneMan?.ContentMan;

	public Dictionary<string, Texture> TexDict = texDict;

	public Dictionary<string, Vector4> ParamVals = paramVals;

	public bool TryGetParamValue(string key, out Vector4 valuevec)
	{
		valuevec = Vector4.Zero;
		if (ParamVals == null)
		{
			return false;
		}
		if (string.IsNullOrEmpty(key))
		{
			return false;
		}
		if (!ParamVals.TryGetValue(key, out valuevec))
		{
			return false;
		}
		return true;
	}

	public bool TryGetParamValue(string name, Dictionary<string, string> paramDict, out Vector4 valuevec)
	{
		valuevec = Vector4.Zero;
		if (string.IsNullOrEmpty(name))
		{
			return false;
		}
		if (ParamVals == null)
		{
			return false;
		}
		if (paramDict == null)
		{
			return false;
		}
		if (!paramDict.TryGetValue(name, out var value))
		{
			return false;
		}
		if (string.IsNullOrEmpty(value))
		{
			return false;
		}
		if (!ParamVals.TryGetValue(value, out valuevec))
		{
			return false;
		}
		return true;
	}

	public bool TryGetParamValue(string name, string paramDef, out Vector4 valuevec)
	{
		Dictionary<string, string> simpleDictionary = TextUtil.GetSimpleDictionary(paramDef);
		return TryGetParamValue(name, simpleDictionary, out valuevec);
	}
}
