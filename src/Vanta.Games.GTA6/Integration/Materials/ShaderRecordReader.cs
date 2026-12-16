using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>Registro de shader de um drawable ("meta" em +4): hash do effect e hash do parametro de cada slot.</summary>
public sealed record ShaderRecord(int Offset, uint EffectHash, uint[] ParamHashes);

/// <summary>
/// Le o registro de shader do segmento virtual de um drawable (port de drawable.rs::shaders_at, SixNG 9a248114).
/// Layout: u32 hash do effect em +0; "atem" em +4; ponteiro para a lista de texturas em +0x10;
/// ponteiro para a tabela de parametros em +0x20 (byte 1 = quantidade; hash do parametro i em +8+8*i).
/// O "effectId" 0x401/0x601/0x701 que o decoder atual le em *(+0x20) e o cabecalho dessa tabela (tipo 1, N parametros),
/// nao o shader.
/// </summary>
public static class ShaderRecordReader
{
    const ulong VirtBase = 0x50000000UL;

    static int VPtr(ReadOnlySpan<byte> d1, ulong q) => q >= VirtBase && q < VirtBase + (ulong)d1.Length ? (int)(q - VirtBase) : -1;

    /// <summary>Le o registro em <paramref name="s"/> (offset em d1); null se nao for um registro valido.</summary>
    public static ShaderRecord Read(ReadOnlySpan<byte> d1, int s)
    {
        if (s < 0 || s + 0x28 > d1.Length || d1[s + 4] != 'a' || d1[s + 5] != 't' || d1[s + 6] != 'e' || d1[s + 7] != 'm') return null;
        int pt = VPtr(d1, BinaryPrimitives.ReadUInt64LittleEndian(d1.Slice(s + 0x20, 8)));
        if (pt < 0 || pt + 8 > d1.Length) return null;
        int np = d1[pt + 1];
        if (pt + 8 + 8 * np > d1.Length) return null;
        var ph = new uint[np];
        for (int i = 0; i < np; i++) ph[i] = BinaryPrimitives.ReadUInt32LittleEndian(d1.Slice(pt + 8 + 8 * i, 4));
        return new ShaderRecord(s, BinaryPrimitives.ReadUInt32LittleEndian(d1.Slice(s, 4)), ph);
    }

    /// <summary>Todos os registros de shader do segmento, por varredura do marcador "atem" (alinhado a 8).</summary>
    /// <remarks>shortcut: varredura em vez de seguir o ponteiro do drawable; trocar por <see cref="Read"/> nos ponteiros do decoder quando o gancho for aplicado.</remarks>
    public static List<ShaderRecord> Scan(ReadOnlySpan<byte> d1)
    {
        var list = new List<ShaderRecord>();
        for (int s = 0; s + 0x28 <= d1.Length; s += 8)
        {
            if (Read(d1, s) is { } r) list.Add(r);
        }
        return list;
    }
}
