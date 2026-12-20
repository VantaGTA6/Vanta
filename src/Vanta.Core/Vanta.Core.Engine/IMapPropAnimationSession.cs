using Vanta.Core.Editor;

namespace Vanta.Core.Engine;

/// <summary>
/// Map sessions that can play a placed prop's own animation (fans, doors, pumps) in the editor view.
/// Playback is a preview only: nothing is written to the map project.
/// </summary>
public interface IMapPropAnimationSession
{
	/// <summary>Number of props playing or paused.</summary>
	int PropAnimationCount { get; }

	/// <summary>
	/// For the selected object: start its animation, or pause / resume it when it already has one.
	/// Returns a short status for the user; throws <see cref="System.InvalidOperationException"/> with the reason when
	/// the selection has no animation.
	/// </summary>
	string TogglePropAnimation(EditorScene editor);

	/// <summary>Stop every prop animation and show the props as placed.</summary>
	void StopPropAnimations();
}
