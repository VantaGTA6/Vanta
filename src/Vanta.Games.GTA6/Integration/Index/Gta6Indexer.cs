using System;
using System.Linq;
using System.Threading;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Index;

/// <summary>The setup window's view of <see cref="IndexBuilder"/>.</summary>
public sealed class Gta6Indexer : GameIndexer
{
    public override string Description =>
        "Vanta reads the archives once to find every file in them, recover their names and build the tables the " +
        "Explorer, peds, vehicles, cutscenes, text tables and the map use. It takes a while the first time (about " +
        "half an hour for the whole game on a fast disk), needs about 10 GB of free disk space and can be stopped and resumed. Nothing in the game folder is changed.";

    public override string Folder => IndexStore.Folder;

    public override GameIndexState GetState(string gameFolder)
    {
        if (string.IsNullOrEmpty(gameFolder) || !System.IO.Directory.Exists(gameFolder))
            return new GameIndexState(false, "Pick the game folder first.", Array.Empty<string>());
        var s = IndexBuilder.GetStatus(gameFolder);
        if (s.Complete)
            return new GameIndexState(true, $"Built: {s.ArchivesTotal} archives and {s.StepsTotal} tables.", s.Missing);
        string summary = $"{s.ArchivesCurrent} of {s.ArchivesTotal} archives and {s.StepsCurrent} of {s.StepsTotal} tables built.";
        if (s.ArchivesCurrent == 0 && s.StepsCurrent == 0) summary = "Not built yet. " + summary;
        return new GameIndexState(false, summary, s.Missing);
    }

    public override void Build(string gameFolder, Action<string, long, long> progress, Action<string> log, CancellationToken cancel) =>
        IndexBuilder.Build(gameFolder, progress, log, cancel);
}
