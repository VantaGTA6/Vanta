using System;
using System.Collections.Generic;

namespace Vanta.Core.Engine;

/// <summary>A game that can list its vehicle models and assemble one (body + wheels + tuning parts). GTA VI: Rpf9FileManager.</summary>
public interface IVehicleProvider
{
    /// <summary>Why vehicles cannot be listed (no model index, no archive), or null when they can.</summary>
    string VehiclesUnavailableReason { get; }

    IReadOnlyList<VehicleListItem> ListVehicles();

    VehicleSession OpenVehicle(string model);
}

/// <summary>One row of the vehicle list: model name, how many tuning parts are named after it and how many LODs exist.</summary>
public sealed record VehicleListItem(string Model, int Parts, int Lods);

/// <summary>A tuning part of the open vehicle as the panel shows and edits it.</summary>
public sealed class VehiclePartView
{
    public string Name { get; init; } = "";
    /// <summary>Part kind from its name: bonnet, bumf, spoiler ...</summary>
    public string Kind { get; init; } = "";
    public bool Enabled { get; set; }
    /// <summary>Mount bone chosen by the user, or "" for automatic.</summary>
    public string MountBone { get; set; } = "";
    /// <summary>What the last build did with it (mount, fit score, what it replaced).</summary>
    public string Notes { get; set; } = "";
    /// <summary>True for a part the vehicle's configuration fits (its mount comes from the game data).</summary>
    public bool FromData { get; init; }
    /// <summary>Body bones the part hides (comma separated; game data), "" for none.</summary>
    public string Hides { get; set; } = "";
}

/// <summary>A colour to pick: its name and its value (0xAARRGGBB).</summary>
public sealed record VehicleColourChoice(string Name, uint Argb);

/// <summary>A paint preset of the vehicle (its game colours): primary body paint and the optional other colours.</summary>
public sealed record VehiclePaintPreset(string Name, uint Primary, uint? Secondary = null, uint? Pearl = null, uint? Wheel = null);

/// <summary>Paint chosen by the user (0xAARRGGBB); null = the vehicle's own colour.</summary>
public sealed class VehiclePaintSettings
{
    /// <summary>Body paint.</summary>
    public uint? Primary { get; set; }
    /// <summary>The other painted parts (trim paints).</summary>
    public uint? Secondary { get; set; }
    /// <summary>Pearlescent highlight mixed into the body paint.</summary>
    public uint? Pearl { get; set; }
    /// <summary>Painted parts of the rims.</summary>
    public uint? Wheel { get; set; }

    public void Clear() { Primary = Secondary = Pearl = Wheel = null; }
}

/// <summary>Moving parts and lights of the preview.</summary>
public sealed class VehicleEffects
{
    public bool Lights { get; set; }
    public bool Brakes { get; set; }
    public bool Indicators { get; set; }
    public bool Sirens { get; set; }
    public bool DoorsOpen { get; set; }
    public bool BonnetOpen { get; set; }
    public bool BootOpen { get; set; }
    public bool WheelsSpin { get; set; }
    /// <summary>Steering of the front wheels, -1 (left) to 1 (right).</summary>
    public float Steer { get; set; }
}

/// <summary>An open vehicle: body, wheel choice, tuning parts and build/export.</summary>
public abstract class VehicleSession
{
    public abstract string Model { get; }
    /// <summary>LODs present for the body (1-3: _hi, _mid, base).</summary>
    public abstract int Lods { get; }
    /// <summary>Rim models to choose from (style groups flattened, "style/name").</summary>
    public abstract IReadOnlyList<string> Rims { get; }
    public abstract IReadOnlyList<string> Tyres { get; }
    public abstract IReadOnlyList<VehiclePartView> Parts { get; }
    /// <summary>Bones a part can be mounted on (for the panel's mount column).</summary>
    public abstract IReadOnlyList<string> MountBones { get; }

    /// <summary>LOD to assemble (0 = highest).</summary>
    public int Lod { get; set; }
    public bool ShowBody { get; set; } = true;
    public bool ShowWheels { get; set; } = true;
    /// <summary>Index into <see cref="Rims"/>; -1 = no rim.</summary>
    public int Rim { get; set; } = -1;
    /// <summary>Index into <see cref="Tyres"/>; -1 = no tyre.</summary>
    public int Tyre { get; set; } = -1;

    /// <summary>The vehicle's configurations from the game data (empty when there is none).</summary>
    public virtual IReadOnlyList<string> Configurations => Array.Empty<string>();
    /// <summary>Index into <see cref="Configurations"/>; setting it applies that configuration's rims, tyres and parts. -1 = none.</summary>
    public virtual int Configuration { get; set; } = -1;

    /// <summary>Paint chosen by the user.</summary>
    public VehiclePaintSettings Paint { get; } = new();
    /// <summary>Colours to pick from (the game's named colours and this vehicle's paints).</summary>
    public virtual IReadOnlyList<VehicleColourChoice> Colours => Array.Empty<VehicleColourChoice>();
    /// <summary>The vehicle's paint presets.</summary>
    public virtual IReadOnlyList<VehiclePaintPreset> PaintPresets => Array.Empty<VehiclePaintPreset>();

    /// <summary>Liveries (wraps and sticker sets) of the vehicle.</summary>
    public virtual IReadOnlyList<string> Liveries => Array.Empty<string>();
    /// <summary>Index into <see cref="Liveries"/>; -1 = none.</summary>
    public int Livery { get; set; } = -1;

    /// <summary>True when the vehicle has number plates.</summary>
    public virtual bool HasPlates => false;
    /// <summary>Plate designs to choose from.</summary>
    public virtual IReadOnlyList<string> Plates => Array.Empty<string>();
    /// <summary>Index into <see cref="Plates"/>; -1 = the plate models' own placeholder.</summary>
    public int Plate { get; set; } = -1;
    /// <summary>Plate text (A-Z, 0-9, space; "" = the vehicle's sample text).</summary>
    public string PlateText { get; set; } = "";

    /// <summary>Lights, sirens and moving parts of the preview.</summary>
    public VehicleEffects Effects { get; } = new();
    /// <summary>True when the vehicle has siren lights.</summary>
    public virtual bool HasSirens => false;
    /// <summary>True when <see cref="CreateAnimator"/> gives the preview lights and moving parts.</summary>
    public virtual bool CanAnimate => false;
    /// <summary>An animator for the preview entity of the last <see cref="Build"/> (lights, doors, wheels), or null.</summary>
    public virtual Animator CreateAnimator(Entity target) => null;
    /// <summary>A WAV loop of the vehicle's siren, or null.</summary>
    public virtual byte[] SirenSound() => null;

    /// <summary>Assemble with the current choices. Report: what was fitted where, plus warnings.</summary>
    public abstract (PiecePack Pack, string Report) Build();

    /// <summary>Write &lt;folder&gt;/&lt;model&gt;/&lt;model&gt;.glb (rigged to the vehicle skeleton, textures beside it). Returns a report.</summary>
    public abstract string Export(string folder);
}
