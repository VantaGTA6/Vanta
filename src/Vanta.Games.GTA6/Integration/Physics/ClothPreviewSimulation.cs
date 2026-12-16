#nullable enable
using System;
using System.Collections.Generic;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Physics;

/// <summary>Fixed-step preview with explicitly chosen constraints and optional authored inverse masses.</summary>
internal sealed class ClothPreviewSimulation
{
    internal const float TimeStep = 1f / 120f;
    private const int ProjectionPasses = 12;
    private const float VelocityRetention = 0.99f;

    private readonly Vector3[] _positions;
    private readonly Vector3[] _previous;
    private readonly bool[] _pinned;
    private readonly (int A, int B, float RestLength, float ShareA, float ShareB)[] _constraints;
    private readonly Vector3 _stepAcceleration;
    private readonly CurtainCollider[] _colliders;
    internal int Contacts { get; private set; }

    internal ReadOnlySpan<Vector3> Positions => _positions;

    internal ClothPreviewSimulation(ClothSet source, IReadOnlyList<int> pinnedParticles,
        IReadOnlyList<int> constraintIndices, Vector3 acceleration, CurtainCollider[]? colliders = null, bool useAuthoredMass = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(pinnedParticles);
        ArgumentNullException.ThrowIfNull(constraintIndices);
        if (!IsFinite(acceleration))
            throw new ArgumentOutOfRangeException(nameof(acceleration));
        if (source.Particles.Count == 0)
            throw new ArgumentException("The cloth must contain at least one particle.", nameof(source));

        _positions = new Vector3[source.Particles.Count];
        _pinned = new bool[_positions.Length];
        var inverseMass = new float[_positions.Length];
        _colliders = colliders ?? Array.Empty<CurtainCollider>();
        _stepAcceleration = acceleration * (TimeStep * TimeStep);
        for (int i = 0; i < _positions.Length; i++)
        {
            var particle = source.Particles[i];
            if (particle is not { Length: >= 3 })
                throw new ArgumentException($"Particle {i} has no position.", nameof(source));
            var position = new Vector3(particle[0], particle[1], particle[2]);
            if (!IsFinite(position))
                throw new ArgumentException($"Particle {i} has a non-finite position.", nameof(source));
            _positions[i] = position;
            if (useAuthoredMass && (particle.Length < 4 || !float.IsFinite(particle[3]) || particle[3] < 0f))
                throw new ArgumentException($"Particle {i} has no valid inverse mass.", nameof(source));
            inverseMass[i] = useAuthoredMass ? particle[3] : 1f;
            _pinned[i] = inverseMass[i] == 0f;
        }
        _previous = (Vector3[])_positions.Clone();

        foreach (int index in pinnedParticles)
        {
            if ((uint)index >= (uint)_pinned.Length)
                throw new ArgumentOutOfRangeException(nameof(pinnedParticles), $"Particle index {index} is out of range.");
            _pinned[index] = true;
            inverseMass[index] = 0f;
        }

        _constraints = new (int, int, float, float, float)[constraintIndices.Count];
        var selected = new HashSet<int>();
        for (int i = 0; i < constraintIndices.Count; i++)
        {
            int index = constraintIndices[i];
            if ((uint)index >= (uint)source.Edges.Count)
                throw new ArgumentOutOfRangeException(nameof(constraintIndices), $"Constraint index {index} is out of range.");
            if (!selected.Add(index))
                throw new ArgumentException($"Constraint index {index} is repeated.", nameof(constraintIndices));

            var edge = source.Edges[index];
            if (edge.A >= _positions.Length || edge.B >= _positions.Length || edge.A == edge.B ||
                !float.IsFinite(edge.Rest) || edge.Rest <= 0f)
                throw new ArgumentException($"Constraint {index} is not a valid distance constraint.", nameof(constraintIndices));
            float a = inverseMass[edge.A], b = inverseMass[edge.B];
            double sum = (double)a + b;
            _constraints[i] = sum > 0
                ? (edge.A, edge.B, edge.Rest, (float)(a / sum), (float)(b / sum))
                : (edge.A, edge.B, edge.Rest, 0f, 0f);
        }
    }

    /// <summary>Move an explicitly pinned particle with a kinematic attachment.</summary>
    internal void SetPinnedPosition(int index, Vector3 position)
    {
        if ((uint)index >= (uint)_pinned.Length || !_pinned[index] || !IsFinite(position))
            throw new ArgumentException("Invalid moving cloth pin.");
        _positions[index] = _previous[index] = position;
    }

    internal void Step()
    {
        for (int i = 0; i < _positions.Length; i++)
        {
            if (_pinned[i])
                continue;
            var position = _positions[i];
            _positions[i] = position + VelocityRetention * (position - _previous[i]) + _stepAcceleration;
            _previous[i] = position;
        }

        // Preserve the caller's order for Gauss-Seidel projection.
        for (int pass = 0; pass < ProjectionPasses; pass++)
        {
            foreach (var (a, b, rest, shareA, shareB) in _constraints)
            {
                if (shareA == 0f && shareB == 0f)
                    continue;
                var separation = _positions[b] - _positions[a];
                float distance = separation.Length();
                if (distance <= 1e-8f)
                    continue;
                var correction = separation * (1f - rest / distance);
                if (shareA > 0f)
                    _positions[a] += correction * shareA;
                if (shareB > 0f)
                    _positions[b] -= correction * shareB;
            }
            if (_colliders.Length != 0)
                for (int i = 0; i < _positions.Length; i++)
                {
                    if (_pinned[i])
                        continue;
                    foreach (var collider in _colliders)
                        if (collider.Project(ref _positions[i]))
                            Contacts++;
                }
        }
    }

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
