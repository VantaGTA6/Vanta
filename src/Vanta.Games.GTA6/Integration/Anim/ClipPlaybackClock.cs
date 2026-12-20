using System;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>Playback time of a clip: speed, loop and the ends. Pure, so the player and the tests share it.</summary>
public static class ClipPlaybackClock
{
    /// <summary>
    /// Time after <paramref name="elapsed"/> seconds at <paramref name="speed"/>. Looping wraps into [0, duration);
    /// otherwise the time stops at the end it reached and <c>Playing</c> turns false.
    /// </summary>
    public static (double Time, bool Playing) Advance(double time, double elapsed, float speed, bool loop, float duration, bool playing)
    {
        double d = float.IsFinite(duration) && duration > 0 ? duration : 0;
        if (!double.IsFinite(time)) time = 0;
        if (d == 0) return (0, false);
        if (!playing || !double.IsFinite(elapsed) || elapsed <= 0 || !float.IsFinite(speed) || speed == 0)
            return (Math.Clamp(time, 0, d), playing);
        double t = time + elapsed * speed;
        if (loop)
        {
            t %= d;
            if (t < 0) t += d;
            return (t, true);
        }
        if (t >= d) return (d, false);
        if (t <= 0) return (0, false);
        return (t, true);
    }

    /// <summary>Key times for sampling a clip at <paramref name="fps"/>: 0, 1/fps, ... and the exact duration last.</summary>
    public static float[] SampleTimes(float duration, float fps)
    {
        if (!float.IsFinite(duration) || duration <= 0) return new[] { 0f };
        if (!float.IsFinite(fps) || fps <= 0) fps = 30f;
        int n = (int)Math.Floor(duration * fps + 1e-4);
        var times = new float[n + (n / fps < duration - 1e-4f ? 2 : 1)];
        for (int i = 0; i <= n; i++) times[i] = Math.Min(i / fps, duration);
        times[^1] = duration;
        return times;
    }
}
