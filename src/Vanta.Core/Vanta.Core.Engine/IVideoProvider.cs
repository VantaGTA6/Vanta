using System;
using System.Collections.Generic;

namespace Vanta.Core.Engine;

public sealed record VideoSound(uint Id, int SampleRate, bool Stereo);

/// <summary>A video inside a game archive.</summary>
public sealed record VideoItem(string Archive, long Offset, long Size, string Format, int Width, int Height, int Frames, double FrameRate, IReadOnlyList<VideoSound> Sound)
{
	public string Name => $"video_{Offset:x}_{Width}x{Height}.{(Format.StartsWith("KB2", StringComparison.Ordinal) ? "bk2" : "bik")}";
	public TimeSpan Length => TimeSpan.FromSeconds(FrameRate > 0 ? Frames / FrameRate : 0);
}

/// <summary>A game whose videos can be listed and saved as files. GTA VI: Rpf9FileManager.</summary>
public interface IVideoProvider
{
	string VideosUnavailableReason { get; }
	IReadOnlyList<VideoItem> Videos(Action<long, long> progress = null);
	void SaveVideo(VideoItem video, string path, Action<long, long> progress = null, System.Threading.CancellationToken cancel = default);
}
