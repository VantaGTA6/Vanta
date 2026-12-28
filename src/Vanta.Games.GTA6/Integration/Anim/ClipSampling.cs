using System;
using System.Collections.Generic;
using System.Linq;

namespace Vanta.Games.GTA6.Integration.Anim;

public static class ClipSampling
{
    static readonly float[] Identity = { 0f, 0f, 0f, 1f };

    /// <summary>
    /// Tracks de osso de um clipe na linha de tempo do clipe (segundos de 0 a duracao). Cada janela contribui com os frames
    /// da animacao dentro de [start, end]; com (osso, tipo) repetido, a primeira vence. Mover (osso 0) e floats ficam de fora.
    /// </summary>
    public static List<ClipTrack> GetClipTracks(ClipDictionary d, Clip c) =>
        Tracks(d, c, t => t.Bone != 0 && t.Value != TrackValueType.Float);

    /// <summary>The face controls of a clip on its timeline: <see cref="ClipTrack.Bone"/> is the control's hash.</summary>
    public static List<ClipTrack> GetFaceTracks(ClipDictionary d, Clip c) => Tracks(d, c, t => t.Kind == Face.FaceLayout.ControlKind);

    static List<ClipTrack> Tracks(ClipDictionary d, Clip c, Func<AnimTrack, bool> wanted)
    {
        var res = new List<ClipTrack>();
        // (osso, tipo) -> (indice da track, offset da secao que a preencheu por ultimo)
        var seen = new Dictionary<(uint, uint), (int Index, float Off)>();
        foreach (var bd in c.Bindings)
        {
            var a = d.Animations[bd.Animation];
            var keys = WindowKeys(a, bd, c.Duration);
            if (keys.Count == 0) continue;
            foreach (var tr in a.Tracks)
            {
                if (!wanted(tr) || tr.Frames.Count < a.Frames) continue;
                float[] Value(int f) => f < tr.Frames.Count ? tr.Frames[f] : new[] { 0f, 0f, 0f, 1f };
                if (seen.TryGetValue((tr.Bone, tr.Kind), out var s))
                {
                    if (s.Off == bd.Offset) continue; // na mesma secao a primeira janela vence
                    seen[(tr.Bone, tr.Kind)] = (s.Index, bd.Offset); // uma secao seguinte continua a track
                    var t = res[s.Index];
                    foreach (var (f, ct) in keys)
                        if (t.Times.Count == 0 || ct > t.Times[^1]) { t.Times.Add(ct); t.Values.Add(Value(f)); }
                }
                else
                {
                    seen[(tr.Bone, tr.Kind)] = (res.Count, bd.Offset);
                    var t = new ClipTrack { Bone = tr.Bone, Kind = tr.Kind };
                    foreach (var (f, ct) in keys) { t.Times.Add(ct); t.Values.Add(Value(f)); }
                    res.Add(t);
                }
            }
        }
        return res;
    }

    /// <summary>(frame, tempo do clipe) dos frames da animacao dentro da janela de uma binding.</summary>
    static List<(int Frame, float Time)> WindowKeys(Animation a, Binding bd, float clipDuration)
    {
        var keys = new List<(int, float)>();
        if (a.Frames < 1) return keys;
        float dt = a.Frames > 1 ? a.Duration / (a.Frames - 1) : 0f;
        float rate = MathF.Abs(bd.Rate) > 1e-6f ? bd.Rate : 1.0f;
        float eps = 1e-3f * MathF.Max(dt, 1e-3f);
        for (int f = 0; f < a.Frames; f++)
        {
            float t = f * dt;
            if (t + eps < bd.Start || t - eps > bd.End) continue;
            float ct = Math.Clamp(bd.Offset + (t - bd.Start) / rate, 0f, MathF.Max(clipDuration, 0f));
            if (keys.Count == 0 || ct > keys[^1].Item2) keys.Add((f, ct));
        }
        return keys;
    }

    /// <summary>Movimento proprio do clipe sobre o chao: translacao e rotacao absolutas do mover na linha de tempo do clipe.</summary>
    public static List<ClipTrack> GetClipMover(ClipDictionary d, Clip c)
    {
        var res = new List<ClipTrack>();
        float? filled = null;
        foreach (var bd in c.Bindings)
        {
            if (filled == bd.Offset) continue;
            var a = d.Animations[bd.Animation];
            var keys = WindowKeys(a, bd, c.Duration);
            var movers = a.Tracks.Where(t => t.Bone == 0 && (t.Kind == TrackKind.MoverTranslation || t.Kind == TrackKind.MoverRotation) && t.Frames.Count >= a.Frames).ToList();
            if (keys.Count == 0 || movers.Count == 0) continue;
            filled = bd.Offset;
            foreach (var tr in movers)
            {
                var t = res.FirstOrDefault(x => x.Kind == tr.Kind);
                if (t == null) { t = new ClipTrack { Bone = 0, Kind = tr.Kind }; res.Add(t); }
                foreach (var (f, ct) in keys)
                    if (t.Times.Count == 0 || ct > t.Times[^1]) { t.Times.Add(ct); t.Values.Add(tr.Frames[f]); }
            }
        }
        return res;
    }

    /// <summary>Todas as tracks de um clipe (mover e float incluidos), para contagem de cobertura: (osso, tipo, valor) unicos por (osso, tipo).</summary>
    public static List<(uint Bone, uint Kind, TrackValueType Value)> AllTracks(ClipDictionary d, Clip c)
    {
        var v = c.Bindings.SelectMany(bd => d.Animations[bd.Animation].Tracks.Select(t => (t.Bone, t.Kind, t.Value)))
            .OrderBy(x => x.Bone).ThenBy(x => x.Kind).ToList(); // OrderBy e estavel; dedup abaixo mantem o primeiro
        var res = new List<(uint, uint, TrackValueType)>();
        foreach (var x in v)
            if (res.Count == 0 || res[^1].Item1 != x.Bone || res[^1].Item2 != x.Kind) res.Add(x);
        return res;
    }

    /// <summary>Interpola linearmente uma track em <paramref name="t"/> (quaternion pelo caminho curto, sem normalizar).</summary>
    public static float[] Sample(ClipTrack tr, float t, bool quat)
    {
        int n = Math.Min(tr.Times.Count, tr.Values.Count);
        if (n == 0) return (float[])Identity.Clone();
        int i = 0; // partition_point(x <= t)
        while (i < n && tr.Times[i] <= t) i++;
        if (i == 0) return tr.Values[0];
        if (i >= n) return tr.Values[n - 1];
        var a = tr.Values[i - 1];
        var b = tr.Values[i];
        float k = Math.Clamp((t - tr.Times[i - 1]) / MathF.Max(tr.Times[i] - tr.Times[i - 1], 1e-9f), 0f, 1f);
        float sign = quat && a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3] < 0f ? -1f : 1f;
        var r = new float[4];
        for (int c = 0; c < 4; c++) r[c] = a[c] + (b[c] * sign - a[c]) * k;
        return r;
    }

    static float[] Norm(float[] q)
    {
        float l = MathF.Sqrt(q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3]);
        return l > 1e-9f ? new[] { q[0] / l, q[1] / l, q[2] / l, q[3] / l } : (float[])Identity.Clone();
    }

    static float[] Mul(float[] a, float[] b) => new[]
    {
        a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1],
        a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0],
        a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3],
        a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2],
    };

    /// <summary>Mover no tempo t relativo ao inicio do clipe: translacao (no referencial do inicio) e rotacao (x, y, z, w). Identidade sem tracks de mover.</summary>
    public static (float[] Translation, float[] Rotation) MoverAt(IReadOnlyList<ClipTrack> mover, float t)
    {
        var tr = mover.FirstOrDefault(m => m.Kind == TrackKind.MoverTranslation);
        var ro = mover.FirstOrDefault(m => m.Kind == TrackKind.MoverRotation);
        float[] p0 = new float[4], p1 = new float[4];
        if (tr != null) { p0 = Sample(tr, 0f, false); p1 = Sample(tr, t, false); }
        float[] q0 = (float[])Identity.Clone(), q1 = (float[])Identity.Clone();
        if (ro != null) { q0 = Norm(Sample(ro, 0f, true)); q1 = Norm(Sample(ro, t, true)); }
        var inv0 = new[] { -q0[0], -q0[1], -q0[2], q0[3] };
        var d = new[] { p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2], 0f };
        var r = Mul(Mul(inv0, d), new[] { -inv0[0], -inv0[1], -inv0[2], inv0[3] });
        return (new[] { r[0], r[1], r[2] }, Norm(Mul(inv0, q1)));
    }
}
