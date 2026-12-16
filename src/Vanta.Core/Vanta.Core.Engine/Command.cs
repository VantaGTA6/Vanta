using System;

namespace Vanta.Core.Engine;

public class Command
{
	public string Name;

	public string Info;

	public object Func;

	public Game Game;

	public Command(string name, string info, object func, Game game)
	{
		Name = name;
		Info = info;
		Func = func;
		Game = game;
	}

	public string Execute(params string[] args)
	{
		if (Func != null)
		{
			try
			{
				if (Func is Func<string[], string> func)
				{
					return func(args);
				}
				if (Func is Func<string> func2)
				{
					return func2();
				}
				if (Func is Action<string[]> action)
				{
					action(args);
					return null;
				}
				if (Func is Action action2)
				{
					action2();
					return null;
				}
			}
			catch (Exception ex)
			{
				return ex.ToString();
			}
		}
		return null;
	}

	public override string ToString()
	{
		return Name;
	}

	public static string Execute(VantaCore core, string cmd, params string[] args)
	{
		if (string.IsNullOrEmpty(cmd))
		{
			return null;
		}
		string key = cmd.ToLowerInvariant();
		if (Commands.TryGetCommand(key, out var value))
		{
			string text = value.Execute(args);
			if (!string.IsNullOrEmpty(text))
			{
				Console.Write(core, value.Name, text);
			}
			return text;
		}
		return null;
	}
}
