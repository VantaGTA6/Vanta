using System;
using System.Collections.Generic;
using System.Text;

namespace Vanta.Core.Engine;

/// <summary>One header field of a compiled script: a label and its value.</summary>
public sealed record ScriptInfoRow(string Section, string Key, string Value);

/// <summary>A string literal of a compiled script: where it sits in the data section, its text and how many instructions push it.</summary>
public sealed record ScriptStringRow(int Offset, string Text, int References);

/// <summary>An engine function or built-in method a script calls: kind, id (address or class/method), name when known, signature, call count.</summary>
public sealed record ScriptNativeRow(string Kind, string Id, string Name, string Signature, int Calls);

/// <summary>One disassembly row: offset (null for a switch case), mnemonic, operands with comment, and the code offset a jump or call leads to.</summary>
public sealed record ScriptAsmRow(int? Offset, string Opcode, string Operands, int? Target);

/// <summary>A function of the decompiled text and the zero-based line its header starts on.</summary>
public sealed record ScriptFunctionRow(string Name, int Offset, int Line);

/// <summary>The decompiled pseudo-code of a script, with its functions and a one-line quality summary.</summary>
public sealed class ScriptDecompilation
{
	public string Text { get; init; } = "";

	public IReadOnlyList<ScriptFunctionRow> Functions { get; init; } = Array.Empty<ScriptFunctionRow>();

	public string Summary { get; init; } = "";
}

/// <summary>
/// A compiled game script as the Script Viewer shows it (see <see cref="FileManager.LoadScript"/>): header fields, string
/// literals, natives used, disassembly and, on demand, decompiled pseudo-code. The game plugin fills it.
/// </summary>
public sealed class ScriptDocument
{
	public string Name { get; init; } = "";

	public List<ScriptInfoRow> Header { get; init; } = new List<ScriptInfoRow>();

	public List<ScriptStringRow> Strings { get; init; } = new List<ScriptStringRow>();

	public List<ScriptNativeRow> Natives { get; init; } = new List<ScriptNativeRow>();

	public IReadOnlyList<ScriptAsmRow> Disassembly { get; init; } = Array.Empty<ScriptAsmRow>();

	/// <summary>Instructions in the code, and how many <see cref="Disassembly"/> shows (very large scripts are capped).</summary>
	public int InstructionCount { get; init; }

	/// <summary>A note shown with the disassembly, e.g. where decoding stopped; empty when nothing to say.</summary>
	public string DisassemblyNote { get; init; } = "";

	/// <summary>Decompiles the script (slow for large ones: call it off the UI thread), or null when the plugin cannot.</summary>
	public Func<ScriptDecompilation> Decompile { get; init; }

	/// <summary>The whole report as plain text: header, strings, natives and disassembly.</summary>
	public string ToText(bool withDisassembly = true)
	{
		var sb = new StringBuilder();
		sb.Append("// ").Append(Name).Append("\r\n");
		string section = null;
		foreach (var row in Header)
		{
			if (row.Section != section)
			{
				section = row.Section;
				sb.Append("\r\n[").Append(section).Append("]\r\n");
			}
			sb.Append(row.Key).Append(": ").Append(row.Value).Append("\r\n");
		}
		sb.Append("\r\n[Strings] ").Append(Strings.Count).Append("\r\n");
		foreach (var s in Strings)
			sb.Append("data+0x").Append(s.Offset.ToString("X")).Append('\t').Append(s.References).Append('\t').Append(Escape(s.Text)).Append("\r\n");
		sb.Append("\r\n[Natives] ").Append(Natives.Count).Append("\r\n");
		foreach (var n in Natives)
			sb.Append(n.Kind).Append('\t').Append(n.Id).Append('\t').Append(n.Name).Append('\t').Append(n.Calls).Append('\t').Append(n.Signature).Append("\r\n");
		if (withDisassembly)
		{
			sb.Append("\r\n[Disassembly] ").Append(InstructionCount).Append(" instructions\r\n");
			if (DisassemblyNote.Length > 0)
				sb.Append("; ").Append(DisassemblyNote).Append("\r\n");
			foreach (var r in Disassembly)
				sb.Append(r.Offset is int o ? o.ToString("X8") : "        ").Append("  ").Append(r.Opcode.PadRight(14)).Append(' ').Append(r.Operands).Append("\r\n");
		}
		return sb.ToString();
	}

	static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
}
