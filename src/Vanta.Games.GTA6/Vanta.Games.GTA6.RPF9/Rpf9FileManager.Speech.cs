using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Audio;
using Vanta.Games.GTA6.Integration.Index;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>What is said in the missions: the list in the index folder, or read from the story pack once and kept there.</summary>
public partial class Rpf9FileManager : ISpeechProvider
{
    readonly object speechLock = new();
    IReadOnlyList<SpeechLine> speech;

    public IReadOnlyList<SpeechLine> ReadSpeech(Action<string, float> progress, CancellationToken cancel)
    {
        lock (speechLock)
        {
            if (speech != null) return speech;
            string file = MissionSpeech.FileName();
            if (IndexStore.Find(file) is { } known)
                try { return speech = MissionSpeech.Load(known); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException) { }
            if (IndexStore.Find(IndexStore.Stem(CutsceneCatalog.StoryArchive) + ".json") is not { } index)
                throw new InvalidDataException("The story pack is not in the index yet: open the setup and click Build index.");
            List<(long Offset, long Size)> banks;
            // it finds the banks too when their list is missing
            lock (soundLock)
            {
                CutsceneTracks(cancel);
                string pack = CutsceneCatalog.StoryArchive;
                banks = IndexStore.Find(AudioBankIndex.FileName(pack)) is { } table ? AudioBankIndex.Load(table)
                    : AudioBankIndex.Scan(ResolveGameArchive(pack), (d, t) => progress?.Invoke("Finding the audio banks...", d / (float)t), cancel);
            }
            EnsureCutscenes();
            var lines = MissionSpeech.Scan(ResolveGameArchive(CutsceneCatalog.StoryArchive), ArchiveIndex.Load(index), banks,
                cutscenes.SelectMany(c => c.Clips).Select(Cutscenes.ClipModel).Distinct(), progress, cancel);
            try { MissionSpeech.Save(Path.Combine(IndexStore.Folder, file), lines); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return speech = lines;
        }
    }

    public Audio LoadSpeech(SpeechLine line) => MissionSpeech.Open(ResolveGameArchive(CutsceneCatalog.StoryArchive), line);
}
