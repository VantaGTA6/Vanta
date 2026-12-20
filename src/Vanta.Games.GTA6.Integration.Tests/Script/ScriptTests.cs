#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Script;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Script;

/// <summary>
/// The script reader, disassembler, report and decompiler on a script module built in the test (invented names, an
/// invented engine function address): no game file is read.
/// </summary>
public class ScriptTests
{
    const uint NativeRva = 0x01234560;
    const string Greeting = "hello vanta";

    public ScriptTests()
    {
        // keep the user's own tables out of the tests
        Environment.SetEnvironmentVariable("VANTA_GTA6_SCRIPT_TABLES", Path.Combine(Path.GetTempPath(), "vanta-script-tests-empty"));
        var tables = new Gta6ScriptNatives();
        tables.AddCatalogJson($$"""{"natives":[{"hash":"0x1122334455667788","name":"TESTNS::DO_THING","rva":"0x{{NativeRva:X8}}"}]}""");
        tables.AddBuiltIns(new[] { "6\t3\t00000000\tVantaTest\t80000013\t0\t0" });
        Gta6ScriptNatives.Use(tables);
    }

    [Fact]
    public void OpcodesAndOperandsRoundTripTheirEncoding()
    {
        for (int op = 0; op < Gta6ScriptOpcodes.Count; op++)
        {
            Assert.Equal(op, Gta6ScriptOpcodes.Decode(Gta6ScriptOpcodes.Encode(op)));
            Assert.InRange(Gta6ScriptOpcodes.Length(op), 2, 18);
        }
        var plain = Enumerable.Range(0, 16).Select(i => (byte)(i * 37 + 5)).ToArray();
        var stored = new byte[16];
        var back = new byte[16];
        Gta6ScriptOpcodes.EncodeOperands(plain, stored);
        Gta6ScriptOpcodes.DecodeOperands(stored, back);
        Assert.Equal(plain, back);
    }

    [Fact]
    public void ReadsTheHeaderAndDisassemblesToTheEnd()
    {
        var script = Gta6Script.Load(BuildScript());
        Assert.Equal(NameHash.Joaat("vanta_test"), script.NameHash);
        Assert.Equal(0xC0FFEEu, script.ContentHash);
        Assert.Single(script.Methods);
        Assert.Single(script.EntryPoints);
        Assert.Equal(2, script.Imports.Count);
        Assert.Equal(NameHash.Joaat("vanta_shared"), script.Imports[1].NameHash);

        var code = script.Disassemble(out int error);
        Assert.Equal(-1, error);
        Assert.Equal(script.CodeSize, code[^1].Offset + code[^1].Length);
        Assert.Equal(new[] { 131, 38, 52, 139, 34, 160, 138, 144 }, code.Select(i => i.Opcode));

        // the conditional jump skips the built-in call and lands on the return
        var branch = code[5];
        var ops = new byte[branch.Length - 2];
        script.ReadOperands(branch, ops);
        Assert.Equal(code[7].Offset, Gta6Script.BranchTarget(branch, ops));
    }

    [Fact]
    public void ReportsStringsNativesAndHeader()
    {
        var script = Gta6Script.Load(BuildScript());
        var names = new Gta6ScriptNames(new[] { "vanta_test.zscript", "vanta_shared" });
        var doc = Gta6ScriptReport.Build(script, "vanta_test.zscript", names);

        Assert.Contains(doc.Header, r => r.Key == "Name" && r.Value == "vanta_test");
        Assert.Contains(doc.Header, r => r.Section == "Imports" && r.Key.Contains("vanta_shared"));
        var s = Assert.Single(doc.Strings);
        Assert.Equal((Greeting, 1, 0), (s.Text, s.References, s.Offset));

        var engine = Assert.Single(doc.Natives, n => n.Kind == "engine");
        Assert.Equal(("TESTNS::DO_THING", 1, "+0x01234560"), (engine.Name, engine.Calls, engine.Id));
        var builtIn = Assert.Single(doc.Natives, n => n.Kind == "built-in");
        Assert.Equal("System.String.VantaTest", builtIn.Name);

        Assert.Equal(8, doc.InstructionCount);
        Assert.Contains(doc.Disassembly, r => r.Opcode == "callcpp" && r.Operands.Contains("TESTNS::DO_THING"));
        Assert.Equal("", doc.DisassemblyNote);
        string text = doc.ToText();
        Assert.Contains("[Strings] 1", text);
        Assert.Contains("TESTNS::DO_THING", text);
        Assert.Contains("callcpp", text);
    }

    [Fact]
    public void DecompilesToPseudoCodeWithNamesAndStrings()
    {
        var script = Gta6Script.Load(BuildScript());
        var result = Gta6ScriptReport.Decompile(script, new Gta6ScriptNames(new[] { "vanta_test" }));
        Assert.Contains("\"" + Greeting + "\"", result.Text);
        Assert.Contains("DO_THING", result.Text);
        Assert.Contains("VantaTest", result.Text);
        Assert.NotEmpty(result.Functions);
        Assert.Contains("1 engine calls, 1 named", result.Summary);
    }

    [Fact]
    public void UnwrapsStoredResources()
    {
        byte[] script = BuildScript();
        Assert.Same(script, Gta6ScriptReport.Unwrap(script));
        Assert.Equal(script, Gta6ScriptReport.Unwrap(new byte[0x10].Concat(script).ToArray()));

        // two zlib streams, the second at the next 16-byte boundary (how resources are stored in an archive)
        int half = script.Length / 2;
        var first = Zlib(script[..half]);
        var stored = new List<byte>(first);
        while (stored.Count % 16 != 0) stored.Add(0);
        stored.AddRange(Zlib(script[half..]));
        Assert.Equal(script, Gta6ScriptReport.Unwrap(stored.ToArray()));
        Assert.Equal(script, Gta6ScriptReport.Unwrap(new byte[0x10].Concat(stored).ToArray()));

        Assert.Null(Gta6ScriptReport.Unwrap(Encoding.ASCII.GetBytes("RBF0 not a script, but long enough")));
        Assert.Null(Gta6ScriptReport.Unwrap(Zlib(new byte[0x400])));
    }

    [Fact]
    public void ReadsNativeCatalogs()
    {
        var tables = new Gta6ScriptNatives();
        int added = tables.AddCatalogJson("""
            {"schema":"x","natives":[
              {"hash":"0x00000000000000AA","name":"NS::FIRST","rva":"0x00001000"},
              {"hash":"0x00000000000000BB","name":"NS::NO_ADDRESS"}],
             "signatures":[{"name":"NS::FIRST","hash":"0x00000000000000AA","rva":"0x00001000","sig":"(int p0, BOOL p1) -> void"}]}
            """);
        Assert.Equal(1, added);
        var native = tables.Find(0x1000)!;
        Assert.Equal("void NS::FIRST(int p0, BOOL p1)", native.Signature);
        Assert.Null(tables.Find(0x2000));
        Assert.Equal(("Vector3", "Entity e"), Gta6ScriptNatives.SplitSignature("Vector3 (Entity e)"));

        tables.AddNatives(new[] { "rva\thash\tname", "00002000\t00000000000000CC\tNS::FROM_TSV\tint\tint a" });
        Assert.Equal("int NS::FROM_TSV(int a)", tables.Find(0x2000)!.Signature);
    }

    [Fact]
    public void NamesModulesAndMethodsByTheirHashes()
    {
        var names = new Gta6ScriptNames(new[] { "folder/vanta_test.zscript" });
        Assert.Equal("vanta_test", names.Module(NameHash.Joaat("vanta_test")));
        Assert.Equal(".ctor", names.Method(NameHash.JoaatExact(".ctor")));
        Assert.Equal("System.String", Gta6ScriptNames.BuiltInType(6));

        var saved = Gta6ScriptNames.Fallback;
        try
        {
            Gta6ScriptNames.Fallback = (hash, exact) => hash == 42 ? "from_vanta_names" : null;
            Assert.Equal("from_vanta_names", names.Module(42));
            Gta6ScriptNames.Fallback = null;
            Assert.Null(names.Module(42));
        }
        finally
        {
            Gta6ScriptNames.Fallback = saved;
        }
    }

    [Fact]
    public void RejectsWhatIsNotAScript()
    {
        Assert.False(Gta6Script.HasSignature(new byte[0x180]));
        Assert.Throws<InvalidDataException>(() => Gta6Script.Load(new byte[0x180]));
        var broken = BuildScript();
        BinaryPrimitives.WriteUInt32LittleEndian(broken.AsSpan(0xF8), 0x7FFFFFFF); // code size past the end
        Assert.Throws<InvalidDataException>(() => Gta6Script.Load(broken));
    }

    /// <summary>
    /// A one-function module: <c>DO_THING(5, "hello vanta"); if (1) String.VantaTest(); return;</c>, with a method
    /// record, a main entry point and one import.
    /// </summary>
    internal static byte[] BuildScript()
    {
        var code = new List<byte>();
        void Emit(int op, params byte[] plain)
        {
            Assert.Equal(Gta6ScriptOpcodes.Length(op), plain.Length + 2);
            ushort word = Gta6ScriptOpcodes.Encode(op);
            code.Add((byte)word);
            code.Add((byte)(word >> 8));
            var stored = new byte[plain.Length];
            Gta6ScriptOpcodes.EncodeOperands(plain, stored);
            code.AddRange(stored);
        }
        byte[] U32(uint v) => BitConverter.GetBytes(v);

        Emit(131, 0x00);                                    // enter: no params, no locals
        Emit(38);                                           // ldc.i4.5
        Emit(52, U32(0));                                   // ldsdata data+0 (the string object)
        Emit(139, U32(NativeRva).Concat(new byte[] { 2, 0 }).ToArray()); // callcpp, 2 arg slots, 0 results
        Emit(34);                                           // ldc.i4.1
        Assert.Equal(Gta6ScriptOperands.Rel8, Gta6ScriptOpcodes.Operands(160));
        Emit(160, (byte)(1 + Gta6ScriptOpcodes.Length(138))); // brfalse.s: the offset counts from its operand byte
        Emit(138, 3, 6);                                    // callnative method 3 of built-in class 6 (System.String)
        Emit(144);                                          // ret

        // data: a string object (length at +8, element size at +16, text at +0x28)
        var data = new byte[0x40];
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(8), (uint)Greeting.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(16), 1);
        Encoding.ASCII.GetBytes(Greeting).CopyTo(data, 0x28);

        const int methods = 0x180, imports = 0x1A0, entries = 0x1D0, codeAt = 0x1F0;
        int dataAt = (codeAt + code.Count + 15) & ~15;
        var b = new byte[dataAt + data.Length];
        void W32(int at, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at), v);
        void Ptr(int at, int target) => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(at), 0x50000000UL | (uint)target);

        W32(0x10, NameHash.Joaat("vanta_test"));
        W32(0x18, Gta6Script.FormatVersion);
        BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(0x1C), Gta6Script.FormatHash);
        W32(0x24, 0x1D109B0);
        W32(0x58, 1);
        Ptr(0x60, methods);
        W32(0xBC, uint.MaxValue);
        W32(0xC0, uint.MaxValue);
        Ptr(0xE8, codeAt);
        Ptr(0xF0, dataAt);
        W32(0xF8, (uint)code.Count);
        W32(0xFC, (uint)data.Length);
        Ptr(0x100, entries);
        W32(0x114, 0xC0FFEE);
        W32(0x144, 2);
        Ptr(0x148, imports);

        // method record: name hash, code offset, flags, vtable slot, results, arguments, return type, owner
        W32(methods, NameHash.JoaatExact("Main"));
        W32(methods + 4, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(methods + 18), 0xFFFF);
        W32(methods + 24, 0x80000013);
        W32(methods + 28, 0x80000000);
        // import 1: content hash, name hash, slot, first and end type
        W32(imports + 24, 0xABCDEF01);
        W32(imports + 24 + 8, NameHash.Joaat("vanta_shared"));
        // entry point: main (hash 0) at code+0, then the zero terminator
        W32(entries + 8, 1);
        code.CopyTo(b, codeAt);
        data.CopyTo(b, dataAt);
        return b;
    }

    static byte[] Zlib(byte[] data)
    {
        using var output = new MemoryStream();
        using (var z = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            z.Write(data);
        return output.ToArray();
    }
}
