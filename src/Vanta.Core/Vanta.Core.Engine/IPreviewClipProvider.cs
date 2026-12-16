using System;

namespace Vanta.Core.Engine;

/// <summary>Optional game-plugin support for an explicitly selected local preview clip.</summary>
public interface IPreviewClipProvider
{
    Func<Entity, Animator> ReadPreviewClip(Piece piece, string localPath);
}

/// <summary>Optional metadata for a validated local clip; factory creates a fresh preview instance.</summary>
public sealed record PreviewClipInfo(string Name, float Duration, Func<Entity, Animator> CreateAnimator);

public interface IPreviewClipSetProvider : IPreviewClipProvider
{
    PreviewClipInfo ReadPreviewClipInfo(Piece piece, string localPath);
}
