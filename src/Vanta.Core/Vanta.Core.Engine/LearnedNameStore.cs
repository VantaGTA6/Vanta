using System.Collections.Generic;

namespace Vanta.Core.Engine;

/// <summary>A name a game plugin learned from the user's own files: the hash it matched, where it came from, and how sure the match is.</summary>
public sealed record LearnedName(uint Hash, string Name, string Source, string Evidence);

/// <summary>
/// Local cache of names learned from the user's own game files by the game's decoders (see <see cref="FileManager.NameStore"/>).
/// Never filled from third-party name lists.
/// </summary>
public abstract class LearnedNameStore
{
	/// <summary>Where the cache is saved.</summary>
	public abstract string FilePath { get; }

	public abstract IReadOnlyList<LearnedName> Names { get; }

	/// <summary>Hashes still waiting for a name, and candidate words not matched yet (this session).</summary>
	public abstract string Status { get; }

	/// <summary>Learns from one file's bytes; returns how many new names it found.</summary>
	public abstract int Learn(GameArchiveFileInfo file, byte[] data);

	public abstract void Save();
}
