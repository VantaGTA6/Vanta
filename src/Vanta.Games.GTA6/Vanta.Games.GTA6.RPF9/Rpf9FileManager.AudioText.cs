using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Audio;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Text;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>Audio banks (AWC), localized text tables and the local learned-name cache for the Explorer panels.</summary>
public partial class Rpf9FileManager
{
	public override AudioPack LoadAudioPack(GameArchiveFileInfo file, byte[] data = null)
	{
		data = AwcBank.IsAwc(data) ? data : ReadRawEntry(file) ?? data;
		if (!AwcBank.IsAwc(data))
			return null;
		var bank = AwcBank.Parse(data);
		NamesIntegration.LocalCache?.LearnAudio(bank);
		NamesIntegration.LocalCache?.Save();
		var pack = new AudioPack(file);
		foreach (var audio in AwcAudio.FromBank(bank))
		{
			string key = audio.Name;
			for (int i = 2; pack.Audios.ContainsKey(key); i++)
				key = $"{audio.Name} ({i})";
			audio.Name = key;
			audio.FilePack = pack;
			pack.Audios.Add(key, audio);
		}
		return pack;
	}

	public override IReadOnlyList<StringTable> LoadStringTables(GameArchiveFileInfo file, byte[] data = null)
	{
		byte[] bytes = TextTable.IsTextTable(data) ? data : ReadResource(file);
		if (bytes == null || !TextTable.IsTextTable(bytes))
			return null;
		var strings = TextTable.Parse(bytes);
		return new[] { ToStringTable(file?.Name ?? "text", strings) };
	}

	public override IReadOnlyList<StringTable> LoadGameStringTables(Action<string, float> progress = null)
	{
		var catalog = TextIntegration.Catalog;
		if (catalog == null)
			return null;
		progress?.Invoke($"Reading {catalog.CandidateCount:N0} text tables...", 0f);
		var tables = catalog.ReadAll(out int errors);
		progress?.Invoke(errors > 0 ? $"{tables.Count:N0} tables ({errors} failed to decode)" : $"{tables.Count:N0} tables", 1f);
		return tables.Select(t => ToStringTable(t.Id, t.Strings)).ToList();
	}

	public override LearnedNameStore NameStore => NamesIntegration.LocalCache;

	static StringTable ToStringTable(string name, SortedDictionary<uint, string> strings)
	{
		NamesIntegration.LocalCache?.LearnText(strings.Keys);
		var dict = NamesIntegration.Dictionary;
		var cache = NamesIntegration.LocalCache;
		var rows = new List<StringTableRow>(strings.Count);
		foreach (var (hash, text) in strings)
			rows.Add(new StringTableRow(hash, dict?.Lookup(hash, NameContext.Field) ?? cache?.Lookup(hash), text));
		return new StringTable { Name = name, Rows = rows };
	}

	/// <summary>The stored bytes of an archive entry, unchanged (AWC banks are stored without compression).</summary>
	static byte[] ReadRawEntry(GameArchiveFileInfo file)
	{
		if (file is not Rpf9FileEntry entry || entry.Archive is not Rpf9File archive || entry.GetFileSize() <= 0)
			return null;
		try
		{
			using var fs = File.Open(archive.GetPhysicalFilePath(), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			long at = archive.StartPos + (long)entry.Offset;
			int len = (int)Math.Min(entry.GetFileSize(), Math.Max(0, fs.Length - at));
			if (len <= 0)
				return null;
			var b = new byte[len];
			fs.Position = at;
			fs.ReadExactly(b);
			return b;
		}
		catch (IOException)
		{
			return null;
		}
	}

	/// <summary>A whole resource (every zlib chunk) of an archive entry: at the entry offset (SixNG index tree) or 0x10 after it (TOC tree).</summary>
	static byte[] ReadResource(GameArchiveFileInfo file)
	{
		if (file is not Rpf9FileEntry entry || entry.Archive is not Rpf9File archive)
			return null;
		foreach (long off in new[] { (long)entry.Offset, (long)entry.Offset + 0x10 })
		{
			try
			{
				var b = ClipDictionaryLoader.ReadResourceBytes(archive.GetPhysicalFilePath(), archive.StartPos + off, false, entry.Size > 0 ? entry.Size : 0);
				if (b != null && TextTable.IsTextTable(b))
					return b;
			}
			catch (Exception ex) when (ex is IOException or InvalidDataException)
			{
			}
		}
		return null;
	}
}
