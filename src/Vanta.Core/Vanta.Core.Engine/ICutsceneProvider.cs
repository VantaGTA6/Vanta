using System;
using System.Collections.Generic;
using System.Threading;

namespace Vanta.Core.Engine;

/// <summary>A cutscene of the story pack, as listed by <see cref="ICutsceneProvider"/>.</summary>
public sealed record CutsceneSummary(string Name, int Clips, int Sections);

/// <summary>One clip of a cutscene: who it animates (camera, man, woman, creature, vehicle, prop) and how much of it decodes.</summary>
/// <param name="Index">Clip index in the scene (the id passed back to the provider).</param>
/// <param name="Model">Model named by the clip (props: the prop model; people: the cast handle, such as lucia).</param>
public sealed record CutsceneActorSummary(int Index, string Clip, string Kind, string Model, bool Face, float Duration, int Bones, bool Complete);

/// <summary>A loaded cutscene (base dictionary with its sections joined).</summary>
public sealed record CutsceneDetails(string Name, string Source, IReadOnlyList<CutsceneActorSummary> Actors, string Note);

/// <summary>A spoken line: the seconds of the scene it is on screen, who says it (null when not known) and the text in each language (null when missing).</summary>
public sealed record CutsceneSubtitle(float Start, float End, string Speaker, string English, string Portuguese);

/// <summary>The sound of a scene from its first second (null when there is none) and what the user should know about it (empty: nothing).</summary>
public sealed record CutsceneSound(AudioSamples Samples, string Note);

/// <summary>Game plugin support for story cutscenes: list, load, play an actor's clip on an explicit target, export.</summary>
public interface ICutsceneProvider
{
	/// <summary>Where the cutscene list comes from, or why there is none.</summary>
	string CutsceneCatalogStatus { get; }

	/// <summary>The catalog file in use; set it to read another one (a <c>*.cutscenes.json</c>).</summary>
	string CutsceneCatalogPath { get; set; }

	IReadOnlyList<CutsceneSummary> ListCutscenes();

	CutsceneDetails ReadCutscene(string name);

	/// <summary>Plays one actor clip of the scene on <paramref name="target"/> (as <see cref="INativeClipProvider.CreateNativePreview"/>).</summary>
	NativeClipPreview CreateCutscenePreview(string scene, int actor, PiecePack targetPack, Piece target);

	/// <summary>The scene's length and its camera cuts, in the order they play.</summary>
	CutsceneTimeline ReadCutsceneTimeline(string scene);

	/// <summary>Where the scene puts an actor over time (its clip's own movement), or null when the clip does not say.</summary>
	CutscenePlacement GetCutscenePlacement(string scene, int actor);

	/// <summary>What is said in the scene and when; empty when nothing is. Slow the first time; not for the UI thread.</summary>
	IReadOnlyList<CutsceneSubtitle> ReadCutsceneLines(string scene);

	/// <summary>The sound of the scene: voices, effects and music together. Slow; not for the UI thread.</summary>
	CutsceneSound ReadCutsceneSound(string scene, CancellationToken cancel);

	/// <summary>Reads what the scenery of every scene needs, so that the first one shows sooner. Slow once; not for the UI thread.</summary>
	void PrepareCutsceneScenery();

	/// <summary>The rooms of the buildings around the scene, in its own space; empty when it happens in the open. Not for the UI thread.</summary>
	IReadOnlyList<IndoorSpace> ReadCutsceneRooms(string scene);

	/// <summary>
	/// Reads the map around the scene, nearest first: <paramref name="loaded"/> gets each group of objects, in the scene's
	/// space, with how many of how many are done. Returns a short report. Slow; not for the UI thread.
	/// </summary>
	string LoadCutsceneScenery(string scene, Action<IReadOnlyList<Entity>, int, int> loaded, CancellationToken cancel);

	/// <summary>Target model with the actor clip as an animated GLB; returns a short report.</summary>
	string ExportCutsceneGlb(string scene, int actor, PiecePack targetPack, Piece target, string folder);

	/// <summary>A camera clip as an animated glTF camera; returns the file path and a short report.</summary>
	string ExportCutsceneCamera(string scene, int actor, string folder);

	/// <summary>Archive entry of a model by name (to open a cutscene prop), or null.</summary>
	GameArchiveFileInfo FindModelEntry(string modelName);
}
