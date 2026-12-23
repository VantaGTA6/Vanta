#nullable enable
using System.Collections.Generic;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Particles;

/// <summary>
/// Names of keyframed particle properties. A property id is the joaat of the lower-cased
/// "&lt;class&gt;:m_&lt;member&gt;KFP"; the table below lists the members known per class. Two colour ids do not
/// resolve to any tried name and are named by what their values hold (RGBA over life, the min and max bound).
/// </summary>
public static class ParticlePropertyNames
{
    public const uint ColourRgbaMin = 0xE7851995, ColourRgbaMax = 0xC1444D14;

    static readonly Dictionary<uint, string> Names = Build();

    static Dictionary<uint, string> Build()
    {
        var names = new Dictionary<uint, string>();
        void Add(string owner, string members)
        {
            foreach (string m in members.Split(' '))
            {
                string n = $"{owner}:m_{m}KFP";
                names[NameHash.Joaat(n)] = n;
            }
        }
        Add("ptxEffectRule", "colourTintMin colourTintMax zoomScalar dataSphere dataCapsule");
        Add("ptxEmitterRule", "spawnRateOverTime spawnRateOverDist particleLife playbackRateScalar speedScalar sizeScalar accnScalar " +
            "dampeningScalar matrixWeightScalar inheritVelocity");
        foreach (string d in new[] { "ptxCreationDomain", "ptxTargetDomain", "ptxAttractorDomain" })
            Add(d, "position rotation sizeOuter sizeInner normalPosition normalVelocity");
        Add("ptxu_Acceleration", "xyzMin xyzMax");
        Add("ptxu_AnimateTexture", "animRate");
        Add("ptxu_Attractor", "strength");
        Add("ptxu_CameraEvolution", "evolution");
        Add("ptxu_CloudVolume", "rgbTintMin rgbTintMax densityRange scaleMin scaleMax rotationMin rotationMax noisePhaseMin noisePhaseMax noiseAmplitude");
        Add("ptxu_Collision", "bounciness bounceDirVar");
        Add("ptxu_Colour", "rgbaMin rgbaMax emissiveIntensity");
        Add("ptxu_Dampening", "xyzMin xyzMax");
        Add("ptxu_Decal", "dimensions alpha");
        Add("ptxu_FogVolume", "rgbTintMin rgbTintMax densityRange scaleMin scaleMax rotationMin rotationMax");
        Add("ptxu_Light", "rgbMin rgbMax intensity range coronaRgbMin coronaRgbMax coronaIntensity coronaSize coronaFlare");
        Add("ptxu_MatrixWeight", "mtxWeight");
        Add("ptxu_Noise", "posNoiseMin posNoiseMax velNoiseMin velNoiseMax");
        Add("ptxu_Rotation", "initialAngleMin initialAngleMax angleMin angleMax");
        Add("ptxu_Size", "whdMin whdMax tblrScalar tblrVelScalar");
        Add("ptxu_UvDistortion", "strengthA strengthB");
        Add("ptxu_Velocity", "angle");
        Add("ptxu_Wind", "influence");
        Add("ptxu_ZCull", "height fadeDist");
        Add("ptxd_Trail", "texInfo");
        names.TryAdd(ColourRgbaMin, "ptxu_Colour:m_rgbaMin (RGBA over life)");
        names.TryAdd(ColourRgbaMax, "ptxu_Colour:m_rgbaMax (RGBA over life)");
        return names;
    }

    /// <summary>The property's name, or its hash as "0x" and eight hex digits.</summary>
    public static string Name(uint hash) => Names.TryGetValue(hash, out var n) ? n : $"0x{hash:X8}";

    public static bool IsKnown(uint hash) => Names.ContainsKey(hash);

    public static uint Hash(string owner, string member) => NameHash.Joaat($"{owner}:m_{member}KFP");
}
