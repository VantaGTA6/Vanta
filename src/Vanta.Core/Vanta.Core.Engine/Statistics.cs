using System;
using System.Collections.Generic;
using System.Text;

namespace Vanta.Core.Engine;

public static class Statistics
{
	public static Dictionary<string, Statistic> AllStatistics;

	static Statistics()
	{
		AllStatistics = new Dictionary<string, Statistic>();
		Commands.Register("Stats", "", (Func<string>)GetAllStatistics, (Game)null);
	}

	public static Statistic Register(string name, StatisticType type)
	{
		string key = name.ToLowerInvariant();
		Statistic statistic = new Statistic(name, type);
		AllStatistics[key] = statistic;
		return statistic;
	}

	public static bool ConsoleTryGet(VantaCore core, string name)
	{
		if (AllStatistics.TryGetValue(name, out var value))
		{
			string text = value.ToString();
			if (!string.IsNullOrEmpty(text))
			{
				Console.Write(core, value.Name, text);
			}
			return true;
		}
		return false;
	}

	private static string GetAllStatistics()
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (KeyValuePair<string, Statistic> allStatistic in AllStatistics)
		{
			stringBuilder.AppendLine();
			stringBuilder.AppendFormat(" {0} : {1}", allStatistic.Value.Name, allStatistic.Value.ToString());
		}
		return stringBuilder.ToString();
	}
}
