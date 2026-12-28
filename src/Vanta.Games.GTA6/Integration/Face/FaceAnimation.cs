using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;

namespace Vanta.Games.GTA6.Integration.Face;

/// <summary>The head of a character, moved by its rig in the rest pose; the bones then carry it as usual.</summary>
public sealed class FaceMesh
{
    readonly MeshVertices _mesh;
    readonly FaceFollowers _followers;
    readonly int[] _weld;    // vertex -> place shared by the vertices of one point
    readonly int[] _places;  // place -> one of its vertices
    readonly int[] _triangles; // of places, only those that can move
    readonly int[] _chin;    // vertices
    readonly Vector3 _chinRest;
    readonly Vector3[] _rest, _restNormals;

    public FaceVertices Vertices { get; }
    public IReadOnlyList<Vector3> RestPositions => _rest;

    FaceMesh(Mesh mesh, MeshVertices v, FaceVertices vertices, IEnumerable<Mesh> all)
    {
        _mesh = v;
        Vertices = vertices;
        _rest = new Vector3[v.Count];
        _weld = new int[v.Count];
        var place = new Dictionary<(Vector3, int), int>(); // the closed lips touch: same position, other point
        var first = new List<int>();
        for (int i = 0; i < v.Count; i++)
        {
            _rest[i] = v.Position(i);
            var key = (_rest[i], vertices.Point[i]);
            if (!place.TryGetValue(key, out _weld[i])) { place[key] = _weld[i] = first.Count; first.Add(i); }
        }
        _places = first.ToArray();
        var ix = v.Indices;
        var moving = new List<int>();
        for (int i = 0; i + 2 < ix.Length; i += 3)
            if (vertices.Point[ix[i]] >= 0 || vertices.Point[ix[i + 1]] >= 0 || vertices.Point[ix[i + 2]] >= 0)
                for (int k = 0; k < 3; k++) moving.Add(_weld[ix[i + k]]);
        _triangles = moving.ToArray();
        _restNormals = Normals(Array.ConvertAll(_places, i => _rest[i]));
        _followers = new FaceFollowers(all, mesh, _rest, vertices);
        _chin = _followers.Hinge is not { } h ? Array.Empty<int>() : Enumerable.Range(0, _rest.Length).Where(i => vertices.Point[i] >= 0
            && _rest[i] - h is { X: > -0.02f and < 0.02f, Y: < -0.08f, Z: < -0.065f and > -0.1f }).ToArray();
        _chinRest = _chin.Length == 0 ? default : _chin.Aggregate(Vector3.Zero, (s, i) => s + _rest[i]) / _chin.Length;
    }

    static IEnumerable<Mesh> Meshes(Piece piece) => piece?.AllModels?.SelectMany(m => m?.Meshes ?? Array.Empty<Mesh>()) ?? Array.Empty<Mesh>();

    /// <summary>
    /// A character with its own copy of the meshes an expression changes. Several people of a scene can wear one model,
    /// and the model stays open after the scene: neither may take over somebody's expression.
    /// </summary>
    public static Piece Own(Piece piece)
    {
        var copies = new Dictionary<Mesh, Mesh>();
        return piece.WithMeshes(mesh =>
        {
            if (mesh.VertexData == null || FaceFollowers.IsHeadHair(mesh)) return mesh;
            if (copies.TryGetValue(mesh, out var copy)) return copy;
            copy = mesh.Clone();
            copy.VertexData = (byte[])mesh.VertexData.Clone();
            return copies[mesh] = copy;
        });
    }

    /// <summary>The head among the meshes of a character, or null.</summary>
    public static FaceMesh Find(Piece piece, FacePoints points)
    {
        var all = Meshes(piece).Distinct().ToList();
        foreach (var mesh in all)
        {
            if (mesh == null || mesh.VertexCount < 1000 || MeshVertices.Of(mesh) is not { } v) continue;
            var uv = new Vector2[v.Count];
            for (int i = 0; i < uv.Length; i++) uv[i] = v.Uv(i);
            if (points.Match(uv) is not { } vertices) continue;
            return new FaceMesh(mesh, v, vertices, all);
        }
        return null;
    }

    Vector3[] Normals(Vector3[] places)
    {
        var sum = new Vector3[places.Length];
        for (int i = 0; i < _triangles.Length; i += 3)
        {
            int a = _triangles[i], b = _triangles[i + 1], c = _triangles[i + 2];
            var n = Vector3.Cross(places[b] - places[a], places[c] - places[a]);
            sum[a] += n; sum[b] += n; sum[c] += n;
        }
        for (int i = 0; i < sum.Length; i++) sum[i] = sum[i].LengthSquared() > 1e-20f ? Vector3.Normalize(sum[i]) : Vector3.Zero;
        return sum;
    }

    /// <summary>Moves the face: <paramref name="offsets"/> by face point (null = rest pose), and the turn of each eye.</summary>
    public void Apply(Vector3[] offsets, Quaternion leftEye, Quaternion rightEye)
    {
        Vector3 Offset(int v) => Vertices.Point[v] is var p && (p < 0 || offsets == null) ? Vector3.Zero : offsets[p];
        var place = new Vector3[_places.Length];
        for (int i = 0; i < place.Length; i++) place[i] = _rest[_places[i]] + Offset(_places[i]);
        var normal = Normals(place);
        for (int v = 0; v < _rest.Length; v++)
        {
            int w = _weld[v];
            if (_restNormals[w] == Vector3.Zero) continue; // no moving triangle touches it
            _mesh.SetPosition(v, place[w]);
            var turned = _mesh.Normal(v) + normal[w] - _restNormals[w];
            _mesh.SetNormal(v, turned.LengthSquared() > 1e-8f ? Vector3.Normalize(turned) : _mesh.Normal(v));
        }
        _mesh.Changed();
        var jaw = Matrix4x4.Identity;
        if (_chin.Length > 0 && offsets != null)
            jaw = FacePose.JawFrom(_followers.Hinge.Value, _chinRest, _chinRest + _chin.Aggregate(Vector3.Zero, (s, v) => s + Offset(v)) / _chin.Length);
        _followers.Apply(new FacePose(jaw, leftEye, rightEye), Offset);
    }
}

/// <summary>A clip's facial expressions on one character.</summary>
public sealed class FaceAnimation
{
    /// <summary>joaat of face_l_eye and face_r_eye: where each eye looks.</summary>
    const uint LeftEye = 0x64495675, RightEye = 0x1dd10849;

    readonly FaceRig _rig;
    readonly FaceMesh _mesh;
    readonly List<(ClipTrack Track, int[] Inputs)> _controls = new();

    /// <summary>Controls of the clip that the rig takes, and how many the clip has.</summary>
    public int Controls => _controls.Count;
    public int ClipControls { get; }

    public FaceAnimation(ClipDictionary dictionary, Clip clip, FaceRig rig, FaceMesh mesh)
    {
        _rig = rig;
        _mesh = mesh;
        var tracks = ClipSampling.GetFaceTracks(dictionary, clip);
        ClipControls = tracks.Count;
        foreach (var t in tracks)
            if (rig.Layout.Inputs.TryGetValue((t.Bone, t.Kind), out var inputs)) _controls.Add((t, inputs));
    }

    /// <summary>The control values at a time of the clip, in the order the rig takes them.</summary>
    public float[] InputsAt(float time)
    {
        var x = new float[_rig.Layout.InputCount];
        foreach (var (track, inputs) in _controls)
        {
            var v = ClipSampling.Sample(track, time, false);
            for (int c = 0; c < inputs.Length; c++) x[inputs[c]] = v[c];
        }
        return x;
    }

    /// <summary>Clips hold 30 keys a second: a face is worked out no more often than that, and not at all while paused.</summary>
    const float Step = 1f / 30f;

    float _shown = float.NaN;

    public void Apply(float time)
    {
        if (MathF.Abs(time - _shown) < Step * 0.95f) return;
        _shown = time;
        var x = InputsAt(time);
        Quaternion Eye(uint control) => _rig.Layout.Inputs.TryGetValue((control, FaceLayout.ControlKind), out var i) && i.Length == 2
            ? FacePose.Gaze(x[i[0]], x[i[1]]) : Quaternion.Identity;
        _mesh.Apply(_rig.Evaluate(x), Eye(LeftEye), Eye(RightEye));
    }
}
