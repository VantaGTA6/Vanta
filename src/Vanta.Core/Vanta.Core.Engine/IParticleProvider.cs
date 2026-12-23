using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;

namespace Vanta.Core.Engine;

/// <summary>A game that can list its particle effect dictionaries and play their effects. GTA VI: Rpf9FileManager.</summary>
public interface IParticleProvider
{
	/// <summary>Why particles cannot be listed (archives still loading, no data.rpf), or null when they can.</summary>
	string ParticlesUnavailableReason { get; }

	/// <summary>Dictionaries of the base game, and with <paramref name="includePacks"/> of the content packs too.</summary>
	IReadOnlyList<ParticleDictionaryItem> ListParticleDictionaries(bool includePacks, Action<string> progress, CancellationToken cancel);

	ParticleSession OpenParticleDictionary(ParticleDictionaryItem item);
}

/// <summary>One particle dictionary: its id (archive@offset), name, archive and the effects it holds.</summary>
public sealed record ParticleDictionaryItem(string Id, string Name, string Archive, IReadOnlyList<string> Effects);

/// <summary>An open dictionary: its effects, a description tree and the definition exports.</summary>
public abstract class ParticleSession
{
	public abstract string Name { get; }
	public abstract IReadOnlyList<string> Effects { get; }
	public abstract IReadOnlyList<string> Issues { get; }

	/// <summary>Definition as indented JSON: the whole dictionary, or one effect with the rules it uses.</summary>
	public abstract string ToJson(string effect);

	public abstract string ToXml(string effect);

	/// <summary>Start a player of <paramref name="effect"/> (textures load on the way).</summary>
	public abstract ParticlePlayer CreatePlayer(string effect, int seed);
}

/// <summary>Camera and frame options of the particle view (Z-up, degrees, metres).</summary>
public sealed class ParticleViewOptions
{
	public Vector3 Target { get; set; } = new Vector3(0, 0, 1);
	public float Yaw { get; set; } = 35;
	public float Pitch { get; set; } = 18;
	public float Distance { get; set; } = 6;
	public bool Grid { get; set; } = true;
	public bool Transparent { get; set; }
	/// <summary>0xRRGGBB.</summary>
	public uint Background { get; set; } = 0x2B2E33;
}

/// <summary>A playing effect: time control, rendering of the current frame and frame export.</summary>
public abstract class ParticlePlayer
{
	public abstract string Effect { get; }
	public abstract bool Loop { get; set; }
	public abstract float Speed { get; set; }
	/// <summary>Seconds since the start (all loops).</summary>
	public abstract float Time { get; }
	public abstract float LoopDuration { get; }
	public abstract int LiveParticles { get; }
	public abstract bool Finished { get; }
	/// <summary>Blend for every emitter: null = per particle rule (guessed), else "alpha" or "additive".</summary>
	public abstract string BlendOverride { get; set; }
	/// <summary>One line per emitter: emitter rule, particle rule, texture, frames, blend.</summary>
	public abstract IReadOnlyList<string> EmitterSummary { get; }

	public abstract void Restart();
	public abstract void Advance(float seconds);
	public abstract void Seek(float seconds);

	/// <summary>Camera placement that frames the first seconds of the effect.</summary>
	public abstract void Frame(ParticleViewOptions view);

	/// <summary>Draw the current frame into 32-bit pixels (one int per pixel, 0xAARRGGBB).</summary>
	public abstract void Render(ParticleViewOptions view, int width, int height, int[] pixels);

	/// <summary>PNG sequence and/or flipbook sheet from the effect's start; returns a short report.</summary>
	public abstract string ExportFrames(ParticleViewOptions view, string folder, int width, int height, float fps, int frames, bool sequence, bool sheet);
}
