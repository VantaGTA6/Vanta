#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Script;

/// <summary>
/// Builds the Script Viewer's <see cref="ScriptDocument"/> from a GTA VI script (Vanta code over the script reader):
/// header fields, imports, entry points, types and methods, string literals, the engine functions and built-in methods
/// it calls, the disassembly and a lazy decompilation.
/// </summary>
public static class Gta6ScriptReport
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The script bytes inside <paramref name="data"/>: the data itself when it starts with a script header,
    /// a header 0x10 bytes in (a resource record before it), or the zlib streams of a stored resource inflated and
    /// joined. Null when none of these holds a script.</summary>
    public static byte[]? Unwrap(byte[]? data)
    {
        if (data == null || data.Length < 0x10)
            return null;
        if (Gta6Script.HasSignature(data))
            return data;
        if (data.Length > 0x10 && Gta6Script.HasSignature(data.AsSpan(0x10)))
            return data[0x10..];
        foreach (int start in new[] { 0, 0x10 })
        {
            if (start + 2 > data.Length || !IsZlibHeader(data[start], data[start + 1]))
                continue;
            var inflated = InflateChain(data, start);
            if (inflated != null && Gta6Script.HasSignature(inflated))
                return inflated;
        }
        return null;
    }

    /// <summary>True when the data is, or holds, a GTA VI script (see <see cref="Unwrap"/>).</summary>
    public static bool IsScript(byte[]? data) => Unwrap(data) != null;

    static bool IsZlibHeader(byte b0, byte b1) => (b0 & 0x0F) == 8 && ((b0 << 8) | b1) % 31 == 0;

    /// <summary>Inflates consecutive zlib streams from <paramref name="start"/>: each ends with the Adler-32 of its
    /// output, and the next starts at the following 16-byte boundary.</summary>
    static byte[]? InflateChain(byte[] data, int start)
    {
        using var all = new MemoryStream();
        int at = start;
        for (int chunk = 0; chunk < 4096 && at + 2 < data.Length && IsZlibHeader(data[at], data[at + 1]); chunk++)
        {
            byte[] output;
            try
            {
                using var input = new MemoryStream(data, at, data.Length - at, writable: false);
                using var z = new ZLibStream(input, CompressionMode.Decompress);
                using var o = new MemoryStream();
                z.CopyTo(o);
                output = o.ToArray();
            }
            catch (InvalidDataException)
            {
                break;
            }
            all.Write(output);
            uint adler = Adler32(output);
            Span<byte> tail = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(tail, adler);
            int end = data.AsSpan(at + 2).IndexOf(tail);
            if (end < 0)
                break;
            at = (at + 2 + end + 4 + 15) & ~15;
        }
        return all.Length > 0 ? all.ToArray() : null;
    }

    static uint Adler32(byte[] data)
    {
        uint a = 1, b = 0;
        foreach (byte x in data)
        {
            a = (a + x) % 65521;
            b = (b + a) % 65521;
        }
        return (b << 16) | a;
    }

    /// <summary>The report for a script.</summary>
    /// <param name="imports">Finds an imported module by the joaat of its name (better argument counts for calls into it); may be null.</param>
    public static ScriptDocument Build(Gta6Script script, string name, Gta6ScriptNames? names = null, Func<uint, Gta6Script?>? imports = null,
        int instructionLimit = Gta6ScriptListing.DefaultInstructionLimit)
    {
        names ??= new Gta6ScriptNames();
        var natives = Gta6ScriptNatives.Shared;
        var code = script.Disassemble(out int error);
        var header = HeaderRows(script, names);
        var (strings, nativeRows) = Scan(script, code, names, natives);
        var rows = Gta6ScriptListing.Rows(script, names, instructionLimit)
            .Select(r => new ScriptAsmRow(r.Offset, r.Opcode, r.Operands, r.Target)).ToList();
        string note = "";
        if (error >= 0)
            note = $"decoding stopped at code+0x{error:X}: the word there is no known instruction";
        if (code.Count > instructionLimit)
            note = (note.Length > 0 ? note + "; " : "") + $"showing the first {instructionLimit:N0} of {code.Count:N0} instructions (export the full listing for all)";
        return new ScriptDocument
        {
            Name = name,
            Header = header,
            Strings = strings,
            Natives = nativeRows,
            Disassembly = rows,
            InstructionCount = code.Count,
            DisassemblyNote = note,
            Decompile = () => Decompile(script, names, imports, natives),
        };
    }

    /// <summary>Decompiles a script to pseudo-code with a one-line summary of how well it went.</summary>
    public static ScriptDecompilation Decompile(Gta6Script script, Gta6ScriptNames? names, Func<uint, Gta6Script?>? imports = null,
        Gta6ScriptNatives? natives = null)
    {
        var result = new Gta6ScriptDecompiler(script, names, imports, natives).Decompile(64 << 20);
        string summary = string.Format(Inv, "{0:N0} functions, {1:N0} fully structured; {2:N0} engine calls, {3:N0} named; {4:N0} stack mismatches{5}",
            result.FunctionCount, result.StructuredCount, result.NativeCalls, result.NamedNativeCalls, result.StackIssues,
            result.Truncated ? "; text truncated" : "");
        return new ScriptDecompilation
        {
            Text = result.Text.Replace("\r\n", "\n").Replace("\n", "\r\n"),
            Functions = result.Functions.Select(f => new ScriptFunctionRow(f.Name, f.Offset, f.Line)).ToList(),
            Summary = summary,
        };
    }

    static List<ScriptInfoRow> HeaderRows(Gta6Script script, Gta6ScriptNames names)
    {
        var rows = new List<ScriptInfoRow>();
        void Add(string section, string key, string value) => rows.Add(new ScriptInfoRow(section, key, value));
        string Hex(uint v) => "0x" + v.ToString("X8", Inv);
        string Module(uint hash) => Gta6ScriptListing.ModuleName(script, hash, names);

        Add("Module", "Name", Module(script.NameHash));
        Add("Module", "Name hash (joaat)", Hex(script.NameHash));
        Add("Module", "Content hash", Hex(script.ContentHash));
        Add("Module", "Module key", Hex(script.ModuleKey));
        Add("Module", "Format", $"0x{Gta6Script.FormatVersion:X}");
        Add("Module", "Code", $"{script.CodeSize:N0} bytes at 0x{script.CodeFileOffset:X}");
        Add("Module", "Data", $"{script.DataSize:N0} bytes at 0x{script.DataFileOffset:X}");
        Add("Module", "Types", script.Types.Count.ToString("N0", Inv));
        Add("Module", "Methods", $"{script.Methods.Count:N0} ({script.Methods.Count(m => m.IsNative):N0} supplied by the engine)");
        Add("Module", "Fields", script.FieldCount.ToString("N0", Inv));
        Add("Module", "Imports", Math.Max(0, script.Imports.Count - 1).ToString("N0", Inv));
        Add("Module", "Entry points", script.EntryPoints.Count.ToString("N0", Inv));
        if (script.InitializerOffset >= 0 && script.InitializerOffset < script.CodeSize)
            Add("Module", "Initializer", $"code+0x{script.InitializerOffset:X}");
        if (script.SecondInitializerOffset >= 0 && script.SecondInitializerOffset < script.CodeSize)
            Add("Module", "Second initializer", $"code+0x{script.SecondInitializerOffset:X}");
        if (script.EncryptedTableCount > 0)
            Add("Module", "Encrypted tables", $"{script.EncryptedTableCount:N0} entries (not decoded)");

        foreach (var import in script.Imports.Skip(1))
            Add("Imports", $"#{import.Index} {Module(import.NameHash)}",
                $"name {Hex(import.NameHash)}, built against content {Hex(import.ContentHash)}, types {import.FirstType}..{import.EndType}");
        foreach (var entry in script.EntryPoints)
            Add("Entry points", entry.NameHash == 0 ? "main" : names.Method(entry.NameHash) ?? Hex(entry.NameHash),
                $"code+0x{entry.CodeOffset:X}, flags {Hex(entry.Flags)}");
        foreach (var type in script.Types)
            Add("Types", $"#{type.Index} {Gta6ScriptListing.TypeName(script, type.TypeId, names)}",
                $"id {Hex(type.TypeId)}, base {Gta6ScriptListing.TypeName(script, (uint)type.BaseType, names)}, {type.MethodCount} methods, value size {type.ValueSize}, flags {Hex(type.Flags)}");
        foreach (var method in script.Methods)
            Add("Methods", $"#{method.Index} {names.Method(method.NameHash) ?? "method_" + method.NameHash.ToString("X8", Inv)}",
                (method.IsNative ? "engine" : $"code+0x{method.CodeOffset:X}") +
                $", {method.Arguments} args, {method.Results} results, owner {Gta6ScriptListing.TypeName(script, method.Owner, names)}");
        return rows;
    }

    static (List<ScriptStringRow>, List<ScriptNativeRow>) Scan(Gta6Script script, List<Gta6ScriptInstruction> code, Gta6ScriptNames names,
        Gta6ScriptNatives natives)
    {
        var stringRefs = new SortedDictionary<uint, int>();
        var cpp = new Dictionary<uint, (int Calls, int Args, int Results)>();
        var builtIn = new Dictionary<(int Class, int Method), int>();
        Span<byte> ops = stackalloc byte[16];
        foreach (var instruction in code)
        {
            if (instruction.Opcode is not (52 or 138 or 139))
                continue;
            var o = ops[..(instruction.Length - 2)];
            script.ReadOperands(instruction, o);
            switch (instruction.Opcode)
            {
                case 52:
                    uint at = BinaryPrimitives.ReadUInt32LittleEndian(o);
                    stringRefs[at] = stringRefs.GetValueOrDefault(at) + 1;
                    break;
                case 139:
                    uint rva = BinaryPrimitives.ReadUInt32LittleEndian(o);
                    var c = cpp.GetValueOrDefault(rva);
                    cpp[rva] = (c.Calls + 1, o[4], o[5]);
                    break;
                case 138:
                    var key = ((int)o[1], (int)o[0]);
                    builtIn[key] = builtIn.GetValueOrDefault(key) + 1;
                    break;
            }
        }

        var strings = new List<ScriptStringRow>();
        foreach (var (offset, refs) in stringRefs)
            strings.Add(new ScriptStringRow((int)offset, DataString(script, offset) ?? $"(data+0x{offset:X}: not text)", refs));

        var rows = new List<ScriptNativeRow>();
        foreach (var (rva, info) in cpp.OrderByDescending(x => x.Value.Calls).ThenBy(x => x.Key))
        {
            var native = natives.Find(rva);
            rows.Add(new ScriptNativeRow("engine", "+0x" + rva.ToString("X8", Inv), native?.DisplayName ?? "",
                native != null ? native.Signature : $"{info.Args} arg slots, {info.Results} result slots", info.Calls));
        }
        foreach (var ((cls, method), calls) in builtIn.OrderByDescending(x => x.Value).ThenBy(x => x.Key))
        {
            var m = natives.BuiltIn(cls, method);
            string type = Gta6ScriptNames.BuiltInType(cls) ?? "builtin#" + cls.ToString(Inv);
            rows.Add(new ScriptNativeRow("built-in", $"{cls}:{method}", m?.Name != null ? type + "." + m.Name : type + ".method_" + method.ToString(Inv),
                m != null ? $"{m.Arguments} args, {m.Results} results, returns 0x{m.ReturnType:X8}" : "", calls));
        }
        return (strings, rows);
    }

    /// <summary>A string object in the data section (as opcode 52 pushes it): length at +8, element size at +16, text at +0x28.</summary>
    public static string? DataString(Gta6Script script, uint offset)
    {
        var data = script.DataSection;
        if ((long)offset + 0x28 > data.Length)
            return null;
        uint length = BinaryPrimitives.ReadUInt32LittleEndian(data[(int)(offset + 8)..]);
        uint elementSize = BinaryPrimitives.ReadUInt32LittleEndian(data[(int)(offset + 16)..]);
        int start = (int)offset + 0x28;
        if (elementSize is not (1 or 2) || length > 1 << 20 || (long)start + length * elementSize > data.Length)
            return null;
        string value = elementSize == 1 ? Encoding.UTF8.GetString(data.Slice(start, (int)length)) : Encoding.Unicode.GetString(data.Slice(start, (int)length * 2));
        return value.Contains('\uFFFD') ? null : value;
    }
}
