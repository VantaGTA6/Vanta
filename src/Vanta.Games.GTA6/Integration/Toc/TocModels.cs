using System.Collections.Generic;

namespace Vanta.Games.GTA6.Integration.Toc;

// Formato lido: saida de `sixng toc <archive> --files` (SixNG 9a248114, sixng-cli/src/main.rs, Cmd::Toc).
// Semantica dos campos: crates/sixng-core/src/rpf9toc.rs (FileEntry). Ver Integration\Toc\NOTICE.md.

/// <summary>Uma entrada do TOC de um RPF9.</summary>
public sealed class TocEntry
{
    public int Row { get; init; }
    /// <summary>Offset dos dados guardados, a partir do inicio do archive da tabela (<see cref="TocTable.Base"/>).</summary>
    public ulong Offset { get; init; }
    /// <summary>Tamanho guardado (comprimido e/ou cifrado), multiplo de 16.</summary>
    public ulong StoredSize { get; init; }
    /// <summary>Tamanho real (descomprimido). Em recurso, o da primeira parte.</summary>
    public ulong UnpackedSize { get; init; }
    public uint Flags { get; init; }
    /// <summary>Id da chave de cifra, ou null se o arquivo nao e cifrado.</summary>
    public uint? KeyId { get; init; }
    public bool IsProtected => KeyId.HasValue;
    /// <summary>Tipo de recurso, ou null para arquivo comum.</summary>
    public uint? ResourceType { get; init; }
    /// <summary>
    /// Id de 64 bits do arquivo (Murmur3 do nome em minusculas). shortcut: o dump atual de `toc --files`
    /// nao exporta essa coluna, entao fica null. Preenchido se o JSON tiver o campo "id".
    /// </summary>
    public ulong? Id { get; init; }
    /// <summary>Base absoluta do archive aninhado que comeca neste offset, ou null.</summary>
    public ulong? NestedBase { get; internal set; }
    public bool IsNestedArchive => NestedBase.HasValue;
}

/// <summary>Um TOC: o do archive de nivel superior (Base 0) ou o de um archive aninhado.</summary>
public sealed class TocTable
{
    public ulong Base { get; init; }
    public int Rows { get; init; }
    /// <summary>Contagens que o SixNG gravou no cabecalho da tabela (para conferir com Entries).</summary>
    public int DeclaredFiles { get; init; }
    public int DeclaredProtected { get; init; }
    public int DeclaredResources { get; init; }
    public IReadOnlyList<TocEntry> Entries { get; init; }
}

/// <summary>Todas as tabelas de um archive (a de Base 0 mais as dos archives aninhados).</summary>
public sealed class TocArchive
{
    public string Archive { get; init; }
    public IReadOnlyList<TocTable> Tables { get; init; }
    public TocTable Root => Tables.Count > 0 && Tables[0].Base == 0 ? Tables[0] : null;
}
