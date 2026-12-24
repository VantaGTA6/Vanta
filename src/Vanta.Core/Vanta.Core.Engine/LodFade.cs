using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Vanta.Core.Engine;

/// <summary>
/// Dissolve between LOD levels instead of popping. A streaming level marks the entities it
/// adds and keeps the entities it drops for <see cref="Duration"/> seconds; the renderer turns
/// the resulting alpha into an MSAA sample mask, so an entity that fades in covers the low
/// samples of each pixel and one that fades out covers the high ones. The deferred lighting
/// pass averages the samples, which makes the two overlap as a cross-fade. Without MSAA (and in
/// shadow maps) the switch happens at the half-way point of the fade.
/// </summary>
public static class LodFade
{
	public static Setting Enabled = Settings.Register("Render.LodFade", SettingType.Bool, true,
		"Dissolve entities in and out when the streamed LOD set changes (needs MSAA for a smooth fade)");

	public static Setting Time = Settings.Register("Render.LodFadeTime", SettingType.Float, 0.5f,
		"Seconds a LOD dissolve takes");

	private static readonly long Origin = Stopwatch.GetTimestamp();

	public static double Now => Stopwatch.GetElapsedTime(Origin).TotalSeconds;

	public static float Duration => Math.Clamp(Time.GetFloat(), 0.05f, 5f);

	/// <summary>Entities drawn with a partial fade in the last rendered frame.</summary>
	public static int LastFrameFading;

	private static int fadingThisFrame;

	public static void NewFrame()
	{
		LastFrameFading = fadingThisFrame;
		fadingThisFrame = 0;
	}

	/// <summary>
	/// Current alpha of an entity for the frame being rendered. Starts a pending fade-in on the
	/// first call, so the fade begins when the entity's GPU data is ready rather than when the
	/// streaming thread selected it.
	/// </summary>
	public static float Alpha(Entity e, double now, out bool fadingOut)
	{
		fadingOut = false;
		double outStart = e.FadeOutStart;
		if (!double.IsNaN(outStart))
		{
			fadingOut = true;
			float a = (float)Math.Clamp(1.0 - (now - outStart) / Duration, 0.0, 1.0);
			if (a > 0f) fadingThisFrame++;
			return a;
		}
		if (e.FadeInPending)
		{
			e.FadeInPending = false;
			e.FadeInStart = now;
			fadingThisFrame++;
			return 0f;
		}
		double inStart = e.FadeInStart;
		if (double.IsNaN(inStart))
			return 1f;
		double t = (now - inStart) / Duration;
		if (t >= 1.0)
		{
			e.FadeInStart = double.NaN;
			return 1f;
		}
		fadingThisFrame++;
		return (float)Math.Max(t, 0.0);
	}

	/// <summary>
	/// True once an entity that left the scene has finished fading out. It can stay in the streamed
	/// set after that, until the next streaming pass, and neither it nor its lights may be drawn.
	/// </summary>
	public static bool IsGone(Entity e, double now) => now - e.FadeOutStart >= Duration; // false for NaN

	/// <summary>
	/// Sample mask for a partially faded entity, or 0 when it is fully visible. Returns false when
	/// the entity is not drawn at all this frame.
	/// </summary>
	public static bool SampleMask(float alpha, bool fadingOut, int samples, out uint mask)
	{
		mask = 0;
		if (alpha >= 1f)
			return true;
		if (samples <= 1)
			return fadingOut ? alpha > 0.5f : alpha >= 0.5f;
		int n = Math.Min(samples, 32);
		int covered = (int)MathF.Round(alpha * n);
		if (covered <= 0)
			return false;
		if (covered >= n)
			return true;
		uint all = n == 32 ? uint.MaxValue : (1u << n) - 1u;
		uint low = (1u << covered) - 1u;
		mask = fadingOut ? all & ~((1u << (n - covered)) - 1u) : low;
		return true;
	}

	/// <summary>
	/// Streaming-thread bookkeeping, called once per streaming iteration before the new set
	/// becomes active: entities that left the set are kept in it while they fade out, entities
	/// that joined it are marked to fade in.
	/// </summary>
	public sealed class Tracker
	{
		private readonly HashSet<Entity> fadingOut = new HashSet<Entity>();

		private readonly List<Entity> scratch = new List<Entity>();

		public int FadingOut => fadingOut.Count;

		public void Update(StreamingSet<Entity> set)
		{
			HashSet<Entity> current = set.CurrentSet;
			HashSet<Entity> previous = set.PreviousSet;
			if (!Enabled.GetBool())
			{
				foreach (Entity e in fadingOut)
					e.FadeOutStart = double.NaN;
				fadingOut.Clear();
				return;
			}
			double now = Now;
			double duration = Duration;
			// Entities that came back before their fade-out finished fade in from where they are.
			scratch.Clear();
			foreach (Entity e in fadingOut)
			{
				if (!current.Contains(e))
					continue;
				double left = Math.Clamp(1.0 - (now - e.FadeOutStart) / duration, 0.0, 1.0);
				e.FadeOutStart = double.NaN;
				e.FadeInPending = false;
				e.FadeInStart = now - left * duration;
				scratch.Add(e);
			}
			foreach (Entity e in scratch)
				fadingOut.Remove(e);
			// Entities the level dropped in this iteration start fading out.
			foreach (Entity e in previous)
			{
				if (!current.Contains(e) && !fadingOut.Contains(e))
				{
					e.FadeInPending = false;
					e.FadeInStart = double.NaN;
					e.FadeOutStart = now;
					fadingOut.Add(e);
				}
			}
			// Entities the level added in this iteration fade in once they are first drawn.
			foreach (Entity e in current)
			{
				if (!previous.Contains(e) && double.IsNaN(e.FadeOutStart))
				{
					e.FadeInPending = true;
					e.FadeInStart = double.NaN;
				}
			}
			// Keep fading entities in the set until their time is up.
			scratch.Clear();
			foreach (Entity e in fadingOut)
			{
				if (now - e.FadeOutStart < duration)
					current.Add(e);
				else
					scratch.Add(e);
			}
			foreach (Entity e in scratch)
			{
				e.FadeOutStart = double.NaN;
				fadingOut.Remove(e);
			}
		}

		public void Clear()
		{
			foreach (Entity e in fadingOut)
				e.FadeOutStart = double.NaN;
			fadingOut.Clear();
		}
	}
}
