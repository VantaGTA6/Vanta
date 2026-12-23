#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6;

/// <summary>How far the moving parts are: doors, bonnet and boot open (0..1), wheel turn (radians) and steering (-1..1).</summary>
public record struct VehicleMotionState(float Doors, float Bonnet, float Boot, float Spin, float Steer);

/// <summary>
/// Poses a vehicle skeleton (model space, RAGE axes: +Y forward, +Z up). Doors swing outward about the vertical axis
/// through their bone, the bonnet lifts its front and the boot its back about the cross axis, wheels roll about the axle
/// and the front ones steer. A bone's turn carries its children.
/// </summary>
public static class VehicleMotion
{
    public const float DoorAngle = 1.1f, BonnetAngle = 0.75f, BootAngle = 0.9f, SteerAngle = 0.6f;

    static bool IsDoor(string n) => n.StartsWith("door_dside") || n.StartsWith("door_pside");
    static bool IsWheel(string n) => n.StartsWith("wheel_") && n.Length <= 9;
    static bool IsFrontWheel(string n) => n is "wheel_lf" or "wheel_rf";

    /// <summary>True when the skeleton has any part this class moves.</summary>
    public static bool HasMovingParts(IEnumerable<string> bones) =>
        bones.Select(b => (b ?? "").ToLowerInvariant()).Any(n => IsDoor(n) || n is "bonnet" or "boot" || IsWheel(n));

    /// <summary>Model-space matrices of every bone for <paramref name="s"/>, from the rest ones (parents before children).</summary>
    public static Matrix4x4[] Pose(IReadOnlyList<string> names, IReadOnlyList<int> parents, IReadOnlyList<Matrix4x4> rest, VehicleMotionState s)
    {
        int n = names.Count;
        var delta = new Matrix4x4[n];
        var outp = new Matrix4x4[n];
        for (int i = 0; i < n; i++)
        {
            var name = (names[i] ?? "").ToLowerInvariant();
            var p = rest[i].Translation;
            Matrix4x4? turn = null;
            if (IsDoor(name) && s.Doors != 0) turn = Matrix4x4.CreateRotationZ(MathF.Sign(p.X == 0 ? (name.Contains("dside") ? -1 : 1) : p.X) * DoorAngle * s.Doors);
            else if (name == "bonnet" && s.Bonnet != 0) turn = Matrix4x4.CreateRotationX(BonnetAngle * s.Bonnet);
            else if (name == "boot" && s.Boot != 0) turn = Matrix4x4.CreateRotationX(-BootAngle * s.Boot);
            else if (IsWheel(name) && (s.Spin != 0 || s.Steer != 0))
            {
                var m = Matrix4x4.CreateRotationX(-s.Spin);
                if (IsFrontWheel(name) && s.Steer != 0) m *= Matrix4x4.CreateRotationZ(-SteerAngle * s.Steer);
                turn = m;
            }
            var own = turn is { } t ? Matrix4x4.CreateTranslation(-p) * t * Matrix4x4.CreateTranslation(p) : Matrix4x4.Identity;
            int parent = parents[i];
            delta[i] = parent >= 0 && parent < i ? own * delta[parent] : own;
            outp[i] = rest[i] * delta[i];
        }
        return outp;
    }
}

/// <summary>
/// Preview animator of a vehicle: eases doors, bonnet and boot toward the toggles, rolls and steers the wheels, and lights
/// the lamps (a colour picture on the lamp mesh with the shader's emissive multiplier) as the toggles and patterns say.
/// </summary>
public sealed class VehicleAnimator : Animator
{
    readonly VehicleEffects _effects;
    readonly Skeleton? _skeleton;
    readonly string[] _names = Array.Empty<string>();
    readonly int[] _parents = Array.Empty<int>();
    readonly Matrix4x4[] _rest = Array.Empty<Matrix4x4>();
    readonly List<(Mesh Mesh, VehicleLamp Lamp, Texture? Own, Texture Lit)> _lamps = new();
    readonly Func<ulong, LightAtlas?>? _atlas;
    float _doors, _bonnet, _boot, _spin;
    static readonly uint EmissiveHash = JenkHash.GenHash("EmissiveMult");

    /// <param name="lampsByShader">Lamps of the drawable the piece was built from, by shader index.</param>
    public VehicleAnimator(Entity target, VehicleEffects effects, Gta6DecodedDrawable drawable, IReadOnlyDictionary<int, VehicleLamp> lampsByShader,
        Func<ulong, LightAtlas?>? atlas)
    {
        Target = target;
        _effects = effects;
        _atlas = atlas;
        if (target.Piece?.Skeleton?.Bones is { Length: > 0 } bones)
        {
            target.CreateSkeletonInstance();
            _skeleton = target.Skeleton;
            var sb = _skeleton.Bones;
            _names = sb.Select(b => b.Name ?? "").ToArray();
            _parents = sb.Select(b => b.Parent?.Index ?? -1).ToArray();
            foreach (var b in sb) b.ResetAnimTransform();
            _rest = sb.Select(b => b.AnimTransform).ToArray();
        }
        var lit = new Dictionary<VehicleLamp, Texture>();
        foreach (var mesh in target.Piece?.AllModels.SelectMany(m => m.Meshes ?? Array.Empty<Mesh>()) ?? Enumerable.Empty<Mesh>())
        {
            if (mesh == null || mesh.Index < 0 || mesh.Index >= drawable.Geometries.Count) continue;
            var g = drawable.Geometries[mesh.Index];
            if (g.Name != mesh.Name || !lampsByShader.TryGetValue(g.ShaderIndex, out var lamp)) continue;
            if (!lit.TryGetValue(lamp, out var tex))
            {
                byte S(float l) { l = Math.Clamp(l, 0, 1); return (byte)((l <= 0.0031308f ? 12.92f * l : 1.055f * MathF.Pow(l, 1 / 2.4f) - 0.055f) * 255 + 0.5f); }
                var px = new byte[4 * 4 * 4];
                for (int i = 0; i < 16; i++) { px[i * 4] = S(lamp.Rgb.Z); px[i * 4 + 1] = S(lamp.Rgb.Y); px[i * 4 + 2] = S(lamp.Rgb.X); px[i * 4 + 3] = 255; }
                lit[lamp] = tex = Texture.Create($"lamp {lamp.Category}", 4, 4, TextureFormat.A8R8G8B8, px, false, TextureSamplerPreset.PointClamp);
            }
            mesh.EnsureTextures(1);
            _lamps.Add((mesh, lamp, mesh.Textures[0], tex));
        }
        Update(0);
    }

    static float Toward(float v, bool open, float dt) => Math.Clamp(v + (open ? dt : -dt) * 1.6f, 0, 1);
    static float Ease(float x) => x * x * (3 - 2 * x);

    public override void Update(float elapsed)
    {
        base.Update(float.IsFinite(elapsed) ? Math.Max(0, elapsed) : 0);
        float dt = ElapsedTime;
        _doors = Toward(_doors, _effects.DoorsOpen, dt);
        _bonnet = Toward(_bonnet, _effects.BonnetOpen, dt);
        _boot = Toward(_boot, _effects.BootOpen, dt);
        if (_effects.WheelsSpin) _spin = (_spin + dt * 6f) % (MathF.PI * 2);
        if (_skeleton != null && _names.Length > 0)
        {
            var pose = VehicleMotion.Pose(_names, _parents, _rest,
                new VehicleMotionState(Ease(_doors), Ease(_bonnet), Ease(_boot), _spin, Math.Clamp(_effects.Steer, -1, 1)));
            for (int i = 0; i < pose.Length; i++)
            {
                var bone = _skeleton.Bones[i];
                bone.AnimTransform = pose[i];
                Matrix4x4.Invert(pose[i], out bone.AnimTransformInv);
                bone.SkinTransform = bone.BindTransformInv * pose[i];
            }
            _skeleton.UpdateBoneTransforms(false);
            _skeleton.UpdateThisFrame = true;
        }
        foreach (var (mesh, lamp, own, lit) in _lamps)
        {
            float level = VehicleLights.Level(lamp, _effects, CurrentTime, _atlas);
            mesh.Textures[0] = level > 0.02f ? lit : own;
            mesh.ShaderInputs?.SetFloat(EmissiveHash, level > 0.02f ? lamp.Strength * level : 0f);
        }
    }
}
