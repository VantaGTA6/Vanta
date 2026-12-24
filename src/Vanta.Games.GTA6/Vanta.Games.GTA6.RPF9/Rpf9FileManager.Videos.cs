#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Video;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>The videos of movies.rpf for the Explorer's video section.</summary>
public partial class Rpf9FileManager : IVideoProvider
{
	const string MoviesArchive = "movies.rpf";

	IReadOnlyList<VideoItem>? _videos;

	public string? VideosUnavailableReason => string.IsNullOrEmpty(Folder) || !File.Exists(Path.Combine(Folder, MoviesArchive)) ? $"{MoviesArchive} is not in the game folder" : null;

	FileStream OpenMovies() => new(Path.Combine(Folder, MoviesArchive), FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1);

	public IReadOnlyList<VideoItem> Videos(Action<long, long>? progress = null)
	{
		if (_videos != null) return _videos;
		using var s = OpenMovies();
		return _videos = BinkFiles.Scan(s, MoviesArchive, progress);
	}

	public void SaveVideo(VideoItem video, string path, Action<long, long>? progress = null, CancellationToken cancel = default)
	{
		using var s = OpenMovies();
		BinkFiles.Save(s, video, path, progress, cancel);
	}
}
