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

    /// <summary>Assemble with the current choices. Report: what was fitted where, plus warnings.</summary>
    public abstract (PiecePack Pack, string Report) Build();

    /// <summary>Write &lt;folder&gt;/&lt;model&gt;/&lt;model&gt;.glb (rigged to the vehicle skeleton, textures beside it). Returns a report.</summary>
    public abstract string Export(string folder);
}
