using System;
using System.Collections.Generic;
using System.Text;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class Console
{
	private List<ConsoleMessage> Log = new List<ConsoleMessage>();

	private object SyncRoot = new object();

	private static Console ActiveConsole;

	private static Command LogCommand = Commands.Register("Log", "Output the current message log", (Func<string>)GetAllActiveMessagesStr, (Game)null);

	private static Command LogFileCommand = Commands.Register("LogFile", "Output the current message log to a file", (Func<string>)CreateLogFile, (Game)null);

	private static Command ClearLogCommand = Commands.Register("ClearLog", "Clear the current message log", (Func<string>)ClearAllActiveMessages, (Game)null);

	public event EventHandler<ConsoleMessage> OnMessage;

	public Console()
	{
		if (ActiveConsole == null)
		{
			ActiveConsole = this;
		}
	}

	public static void Clear()
	{
		if (ActiveConsole != null)
		{
			ActiveConsole.ClearProc();
		}
	}

	public static void Write(object source, string message)
	{
		if (ActiveConsole != null)
		{
			ActiveConsole.WriteProc(source, message);
		}
	}

	public static void Write(VantaCore core, object source, string message)
	{
		if (core != null)
		{
			core.Console.WriteProc(source, message);
		}
		else if (ActiveConsole != null)
		{
			ActiveConsole.WriteProc(source, message);
		}
	}

	private void WriteProc(object source, string message)
	{
		ConsoleMessage consoleMessage = new ConsoleMessage(source, message);
		lock (SyncRoot)
		{
			Log.Add(consoleMessage);
		}
		if (OnMessage != null)
		{
			OnMessage(source, consoleMessage);
		}
	}

	private void ClearProc()
	{
		lock (SyncRoot)
		{
			Log.Clear();
		}
	}

	public void UserInput(VantaCore core, string message)
	{
		try
		{
			if (string.IsNullOrEmpty(message))
			{
				return;
			}
			List<string> list = new List<string>();
			string text = "";
			bool tryset = false;
			int num = message.Length - 1;
			int num2 = 0;
			for (int i = 0; i < message.Length; i++)
			{
				char c = message[i];
				if (i != num)
				{
					bool flag = c == '\'';
					bool flag2 = c == '"';
					if (flag | flag2)
					{
						int num3 = message.IndexOf(flag ? '\'' : '"', i + 1);
						if (num3 >= 0)
						{
							list.Add(message.Substring(i + 1, num3 - i - 1));
							i = num3;
							num2 = num3 + 1;
							continue;
						}
						list.Add(message.Substring(i + 1));
						break;
					}
				}
				if (c != ' ' && c != '=' && c != ':' && c != '\t' && i != num)
				{
					continue;
				}
				int num4 = i - num2;
				if (i == num)
				{
					num4++;
				}
				if (num4 > 0)
				{
					string text2 = message.Substring(num2, num4).Trim();
					if (string.IsNullOrEmpty(text))
					{
						if (text2.StartsWith("/"))
						{
							text2 = text2.Substring(1);
						}
						if (!(text2 == "get"))
						{
							if (text2 == "set")
							{
								tryset = true;
							}
							else
							{
								text = text2;
							}
						}
					}
					else
					{
						list.Add(text2);
					}
				}
				num2 = i + 1;
			}
			if (string.IsNullOrEmpty(text) && list.Count > 0)
			{
				text = list[0];
				list.RemoveAt(0);
			}
			string name = text.ToLowerInvariant();
			string[] args = list.ToArray();
			if (!Settings.ConsoleTrySetOrGet(core, name, args, tryset) && !Commands.ConsoleTryExecute(core, name, args) && !Statistics.ConsoleTryGet(core, name))
			{
				Write(core, "Command not recognised", message);
			}
		}
		catch (Exception ex)
		{
			Write(core, "Error", "Error processing input:\r\n" + ex.ToString());
		}
	}

	public ConsoleMessage[] GetAllMessages()
	{
		lock (SyncRoot)
		{
			return Log.ToArray();
		}
	}

	public string GetAllMessagesStr()
	{
		ConsoleMessage[] allMessages = GetAllMessages();
		StringBuilder stringBuilder = new StringBuilder();
		ConsoleMessage[] array = allMessages;
		for (int i = 0; i < array.Length; i++)
		{
			ConsoleMessage consoleMessage = array[i];
			if (stringBuilder.Length > 0)
			{
				stringBuilder.AppendLine();
			}
			stringBuilder.Append(consoleMessage.ToString());
		}
		return stringBuilder.ToString();
	}

	public static string GetAllActiveMessagesStr()
	{
		if (ActiveConsole != null)
		{
			return ActiveConsole.GetAllMessagesStr();
		}
		return "(No log available!)";
	}

	public static string ClearAllActiveMessages()
	{
		Clear();
		return "Log cleared.";
	}

	public static string CreateLogFile()
	{
		string allActiveMessagesStr = GetAllActiveMessagesStr();
		string text = DateTime.Now.ToString("yyyyMMddHHmmss");
		string name = "Vanta.log." + text + ".txt";
		string filePath = StartupUtil.GetFilePath(name);
		StartupUtil.SaveString(name, allActiveMessagesStr);
		return "Saved " + filePath;
	}
}
