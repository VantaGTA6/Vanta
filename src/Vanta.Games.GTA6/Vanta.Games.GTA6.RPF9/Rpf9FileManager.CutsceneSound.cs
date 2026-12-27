using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Audio;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>The sound of a cutscene: its part of the finished track the story pack has for the whole cutscene.</summary>
public partial class Rpf9FileManager
{
    readonly object soundLock = new();
    Dictionary<uint, CutsceneSounds.Track> cutsceneTracks;
    (string Cutscene, (AwcPcm Left, AwcPcm Right, AwcPcm Voice) Track, Dictionary<string, List<CutsceneSounds.Place>> Places) lastSound;

    /// <summary>Where the tracks are: the list in the index folder, or found in the story pack once (about a minute) and kept there.</summary>
    Dictionary<uint, CutsceneSounds.Track> CutsceneTracks(CancellationToken cancel)
    {
        if (cutsceneTracks != null) return cutsceneTracks;
        const string pack = CutsceneCatalog.StoryArchive;
        static bool Unreadable(Exception ex) => ex is IOException or InvalidDataException or System.Text.Json.JsonException or FormatException or InvalidOperationException or KeyNotFoundException;
        if (IndexStore.Find(CutsceneSounds.FileName()) is { } known)
            try { return cutsceneTracks = CutsceneSounds.Load(known); }
            catch (Exception ex) when (Unreadable(ex)) { }
        string archive = ResolveGameArchive(pack);
        List<(long Offset, long Size)> banks = null;
        if (IndexStore.Find(AudioBankIndex.FileName(pack)) is { } table)
            try { banks = AudioBankIndex.Load(table); }
            catch (Exception ex) when (Unreadable(ex)) { }
        void Keep(string file, Action<string> save)
        {
            try { save(Path.Combine(IndexStore.Folder, file)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        if (banks == null)
        {
            banks = AudioBankIndex.Scan(archive, null, cancel);
            Keep(AudioBankIndex.FileName(pack), p => AudioBankIndex.Save(p, pack, banks));
        }
        var tracks = CutsceneSounds.Scan(archive, banks, cancel);
        Keep(CutsceneSounds.FileName(), p => CutsceneSounds.Save(p, tracks));
        return cutsceneTracks = tracks;
    }

    public CutsceneSound ReadCutsceneSound(string scene, CancellationToken cancel)
    {
        lock (soundLock)
        {
            var tracks = CutsceneTracks(cancel);
            string cutscene = CutsceneSounds.CutsceneOf(tracks, scene);
            if (cutscene == null) return new CutsceneSound(null, "The game files have no sound for this scene.");
            string PartOf(string name) => CutsceneCatalog.ParseDictName(name)!.Value.Scene[cutscene.Length..];
            var all = CutsceneLineList();
            if (lastSound.Cutscene != cutscene)
            {
                EnsureCutscenes();
                var pieces = new Dictionary<string, List<CutsceneLines.Piece>>();
                foreach (var c in cutscenes)
                    if (CutsceneSounds.CutsceneOf(tracks, c.Name) == cutscene && all.TryGetValue(NameHash.Joaat(cutscene + PartOf(c.Name)), out var own)) pieces.TryAdd(PartOf(c.Name), own);
                var track = CutsceneSounds.Read(ResolveGameArchive(CutsceneCatalog.StoryArchive), CutsceneSounds.Find(tracks, cutscene), cutscene);
                cancel.ThrowIfCancellationRequested();
                var places = CutsceneSounds.Arrange(CutsceneSounds.Numbered(pieces), CutsceneSounds.Loudness(track.Voice ?? track.Left), track.Left.Frames / (float)CutsceneSounds.Rate, cancel);
                lastSound = (cutscene, track, places);
            }
            string part = PartOf(scene);
            if (!lastSound.Places.TryGetValue(part, out var at) || CutsceneSounds.Fits(at) == false) return new CutsceneSound(null, "The game files do not say which stretch of the sound belongs to this scene.");
            bool known = CutsceneSounds.Fits(at) == true || lastSound.Places.Count == 1;
            return new CutsceneSound(CutsceneSounds.Mix(lastSound.Track, at), known ? "" : "Nobody speaks here, so the stretch of the sound is a guess.");
        }
    }
}
