using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

namespace Vanta.Core.Engine;

public class Commands
{
	public static Dictionary<string, Command> AllCommands = new Dictionary<string, Command>();

	// Only transient preview construction opts into this scope. Static commands and
	// registrations outside the scope retain their previous behavior.
	[ThreadStatic] private static RegistrationScope activeScope;
	private static readonly object registrationLock=new();
	private static readonly Dictionary<Command,Command> scopedPrevious=new();

	public sealed class RegistrationScope : IDisposable
	{
		private readonly List<Command> owned=new();
		private RegistrationScope outer;
		private bool ended,disposed;
		internal RegistrationScope()
		{
			outer=activeScope;
			activeScope=this;
		}
		internal void Track(Command current,Command previous)
		{
			owned.Add(current);
			scopedPrevious.Add(current,previous);
		}
		public void EndRegistration()
		{
			if(ended)return;
			if(!ReferenceEquals(activeScope,this))throw new InvalidOperationException("Command registration scopes must end in construction order.");
			activeScope=outer;outer=null;ended=true;
		}
		public void Dispose()
		{
			if(disposed)return;
			EndRegistration();
			lock(registrationLock)
			{
				for(int i=owned.Count-1;i>=0;i--)
				{
					var command=owned[i];var previous=scopedPrevious[command];
					string key=command.Name.ToLowerInvariant();
					if(AllCommands.TryGetValue(key,out var current) && ReferenceEquals(current,command))
					{
						if(previous==null)AllCommands.Remove(key);
						else AllCommands[key]=previous;
					}
					// Closing an older preview while a newer one is active must
					// not resurrect the older preview when the newer one closes.
					var successors=new List<Command>();
					foreach(var pair in scopedPrevious)
						if(ReferenceEquals(pair.Value,command))successors.Add(pair.Key);
					foreach(var successor in successors)scopedPrevious[successor]=previous;
					scopedPrevious.Remove(command);
				}
				owned.Clear();disposed=true;
			}
		}
	}

	public static RegistrationScope BeginPreviewRegistrationScope()=>new RegistrationScope();


	private static Command CommandsCommand = Register("Commands", "", (Func<string>)GetAllCommands, (Game)null);

	private static Command GarbageCommand = Register("GC", "Collect Garbage", (Func<string>)CollectGarbage, (Game)null);

	private static Command ErrorCommand = Register("Error", "", (Func<string>)GetLastError, (Game)null);

	public static Command Register(string name, string info, Func<string[], string> func, Game game = null)
	{
		return RegisterProc(name, info, func, game);
	}

	public static Command Register(string name, string info, Func<string> func, Game game = null)
	{
		return RegisterProc(name, info, func, game);
	}

	public static Command Register(string name, string info, Action<string[]> func, Game game = null)
	{
		return RegisterProc(name, info, func, game);
	}

	public static Command Register(string name, string info, Action func, Game game = null)
	{
		return RegisterProc(name, info, func, game);
	}

	private static Command RegisterProc(string name, string info, object func, Game game)
	{
		lock(registrationLock)
		{
			string key = name.ToLowerInvariant();
			if (AllCommands.TryGetValue(key, out var value) && value.Func == func)
				return value;
			Command command = new Command(name, info, func, game);
			// Capture only known instance-owned commands of the preview's Core,
			// editor, project, sidebar or WinForms DXForm. Never own static setup.
			if(activeScope!=null && func is Delegate d && d.Target is
				(VantaCore or Vanta.Core.Editor.EditorScene or ProjectManager or
				 Vanta.Core.Editor.EditorSidebarPage or Vanta.Core.Rendering.DirectX.DXForm))
				activeScope.Track(command,value);
			AllCommands[key] = command;
			return command;
		}
	}

	internal static bool TryGetCommand(string key,out Command command)
	{
		lock(registrationLock)return AllCommands.TryGetValue(key,out command);
	}

	public static bool ConsoleTryExecute(VantaCore core, string name, string[] args)
	{
		if (TryGetCommand(name, out var value))
		{
			string text = value.Execute(args);
			if (!string.IsNullOrEmpty(text))
			{
				Console.Write(core, value.Name, text);
			}
			return true;
		}
		return false;
	}

	public static string TryExecute(string name, params string[] args)
	{
		if (TryGetCommand(name?.ToLowerInvariant(), out var value))
		{
			return value.Execute(args);
		}
		return null;
	}

	public static void TryExecuteTask(string name, string[] args, Action<string> callback)
	{
		if (!TryGetCommand(name?.ToLowerInvariant(), out var command))
		{
			return;
		}
		Task.Run(() =>
		{
			string obj = command.Execute(args);
			if (callback != null)
			{
				callback(obj);
			}
		});
	}

	public static void CleanupGameCommands()
	{
		lock(registrationLock)
		{
		List<string> list = new List<string>();
		foreach (KeyValuePair<string, Command> allCommand in AllCommands)
		{
			if (allCommand.Value.Game != null)
			{
				list.Add(allCommand.Key);
			}
		}
		foreach (string item in list)
		{
			AllCommands.Remove(item);
		}
			}
	}

	private static string GetAllCommands()
	{
		lock(registrationLock)
		{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (KeyValuePair<string, Command> allCommand in AllCommands)
		{
			stringBuilder.AppendLine();
			stringBuilder.Append(" ");
			stringBuilder.Append(allCommand.Value.Name);
		}
		return stringBuilder.ToString();
			}
	}

	private static string CollectGarbage()
	{
		GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
		return "Garbage collected.";
	}

	private static string GetLastError()
	{
		EventLog eventLog = new EventLog();
		eventLog.Log = "Application";
		_ = eventLog.Entries[eventLog.Entries.Count - 1].Message;
		for (int num = eventLog.Entries.Count - 1; num > 0; num--)
		{
			EventLogEntry eventLogEntry = eventLog.Entries[num];
			if (eventLogEntry.EntryType == EventLogEntryType.Error && eventLogEntry.Source == ".NET Runtime")
			{
				string message = eventLogEntry.Message;
				string[] array = message.Split('\n');
				if (array.Length != 0 && array[0].Contains("Vanta.exe"))
				{
					return message.Replace("\n", "\r\n");
				}
			}
		}
		return "No Vanta error found.";
	}
}
