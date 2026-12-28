using System.Collections.Generic;

namespace Vanta.Core.Engine;

/// <summary>One clip of a native clip dictionary, as listed by <see cref="INativeClipProvider"/>.</summary>
/// <param name="Index">Position in the dictionary's clip list (the id passed back to the provider).</param>
/// <param name="Hash">Stored clip key.</param>
/// <param name="Name">Short clip name (no <c>pack:/</c> prefix or <c>.clip</c> suffix).</param>
/// <param name="Duration">Seconds.</param>
/// <param name="Bones">Distinct animated bones (bone rotation / translation / scale tracks).</param>
/// <param name="Tracks">All tracks of the clip, mover and float tracks included.</param>
/// <param name="Complete">False when part of the clip lives in another (section) dictionary that is not loaded.</param>
public sealed record NativeClipSummary(int Index, uint Hash, string Name, float Duration, int Bones, int Tracks, bool Complete);

/// <summary>A decoded native clip dictionary.</summary>
public sealed record NativeClipDictionaryInfo(string Name, string Source, IReadOnlyList<NativeClipSummary> Clips);

/// <summary>
/// How a clip's bone tracks meet a target skeleton. Information for the user, never a proof of a native
/// clip-to-model link: the user picks the target explicitly.
/// </summary>
public sealed record ClipTargetMatch(int ClipBones, int MatchedBones, int SkeletonBones, string Note)
{
	public float Coverage => ClipBones > 0 ? (float)MatchedBones / ClipBones : 0f;
}

/// <summary>A clip ready to play: the animator factory and the pack to show (single piece).</summary>
public sealed record NativeClipPreview(PreviewClipInfo Clip, PiecePack Pack, string Report)
{
	/// <summary>False when the clip holds every bone of the target still (weapon clips mostly drive named controls instead).</summary>
	public bool MovesBones { get; init; } = true;

	/// <summary>Why a person's expressions are not shown, or null.</summary>
	public string FaceNote { get; init; }
}

/// <summary>A clip named after a model (map props: fans, doors, pumps), found by <see cref="INativeClipProvider.FindModelClips"/>.</summary>
public sealed record NativeModelClip(GameArchiveFileInfo Dictionary, int ClipIndex, string ClipName, string DictionaryName);

/// <summary>Game plugin support for native clip dictionaries (list, decode, play on an explicit target, export).</summary>
public interface INativeClipProvider
{
	/// <summary>True for an archive entry that holds a clip dictionary.</summary>
	bool IsClipDictionary(GameArchiveFileInfo file);

	/// <summary>Every clip dictionary entry of the loaded archives.</summary>
	IReadOnlyList<GameArchiveFileInfo> ListClipDictionaries();

	NativeClipDictionaryInfo ReadClipDictionary(GameArchiveFileInfo file);

	/// <summary>Coverage of the clip's bone tracks on <paramref name="target"/>'s skeleton.</summary>
	ClipTargetMatch MatchClip(GameArchiveFileInfo dictionary, int clipIndex, Piece target);

	/// <summary>
	/// Player for the clip on <paramref name="target"/> (a piece of <paramref name="targetPack"/>); throws when nothing
	/// of the clip applies. The result may carry a fresh pack to show instead (the same model, rebuilt so its skinned
	/// meshes follow the bones).
	/// </summary>
	NativeClipPreview CreateNativePreview(GameArchiveFileInfo dictionary, int clipIndex, PiecePack targetPack, Piece target);

	/// <summary>Write the target model with the clip as a glTF animation; returns a short report.</summary>
	string ExportAnimatedGlb(GameArchiveFileInfo dictionary, int clipIndex, PiecePack targetPack, Piece target, string folder);

	/// <summary>Clips whose name is the model's name (the game's own model-to-clip convention for animated props).</summary>
	IReadOnlyList<NativeModelClip> FindModelClips(string modelName) => System.Array.Empty<NativeModelClip>();
}

/// <summary>Optional playback settings of a preview animator.</summary>
public interface IAnimationPlaybackControl
{
	/// <summary>Playback rate; 1 = real time. Negative plays backwards.</summary>
	float Speed { get; set; }

	/// <summary>Wrap at the ends (true) or stop there (false).</summary>
	bool Loop { get; set; }

	float Duration { get; }
}

/// <summary>An animator that can drive a second entity drawing its skeleton's bones.</summary>
public interface IBoneOverlayAnimator
{
	/// <summary>A new entity with one marker per bone, posed by this animator from now on; null when not available.</summary>
	Entity CreateBoneOverlay();

	/// <summary>Stop posing the overlay (it was removed from the level).</summary>
	void ReleaseBoneOverlay();
}
