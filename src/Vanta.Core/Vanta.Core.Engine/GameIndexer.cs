using System;
using System.Collections.Generic;
using System.Threading;

namespace Vanta.Core.Engine;

/// <summary>
/// Data a game plugin builds once from the game files and keeps on disk (for GTA VI: the archive indices, names
/// and tables under %LOCALAPPDATA%\Vanta). The setup window shows its state and runs <see cref="Build"/>.
/// </summary>
public abstract class GameIndexer
{
	/// <summary>One line: what the index is for and how long it takes.</summary>
	public abstract string Description { get; }

	/// <summary>Where it is stored.</summary>
	public abstract string Folder { get; }

	/// <summary>Short state for the given game folder ("Built", "3 of 12 parts missing: ...").</summary>
	public abstract GameIndexState GetState(string gameFolder);

	/// <summary>
	/// Builds whatever is missing. <paramref name="progress"/> gets (what, done, total) and <paramref name="log"/> one line
	/// per finished part. Throws <see cref="OperationCanceledException"/> when cancelled; what was finished is kept.
	/// </summary>
	public abstract void Build(string gameFolder, Action<string, long, long> progress, Action<string> log, CancellationToken cancel);
}

public sealed record GameIndexState(bool Complete, string Summary, IReadOnlyList<string> Missing);
