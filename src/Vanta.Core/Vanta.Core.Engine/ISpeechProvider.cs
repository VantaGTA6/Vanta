using System;
using System.Collections.Generic;
using System.Threading;

namespace Vanta.Core.Engine;

/// <summary>A line spoken in the game: who says it (null when not known), in which mission, its text in each language (null when missing) and where its sound is.</summary>
/// <param name="Label">The game's own name of the text.</param>
/// <param name="Conversation">What is said together has the same number.</param>
/// <param name="Bank">Offset of the audio bank with the sound; <paramref name="BankSize"/> is 0 when the files have no sound for the line.</param>
/// <param name="Sound">Id of the sound in its bank.</param>
public sealed record SpeechLine(string Label, string Mission, string Speaker, uint Conversation, string English, string Portuguese, long Bank, int BankSize, uint Sound)
{
	public bool HasSound => BankSize > 0;
}

/// <summary>Game plugin support for the spoken lines of the missions.</summary>
public interface ISpeechProvider
{
	/// <summary>Every line, in the order of the game files. The first time takes about a minute; not for the UI thread.</summary>
	IReadOnlyList<SpeechLine> ReadSpeech(Action<string, float> progress, CancellationToken cancel);

	/// <summary>The sound of a line, named after its label; null when it has none.</summary>
	Audio LoadSpeech(SpeechLine line);
}
