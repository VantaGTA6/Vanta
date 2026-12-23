using System.Collections.Generic;

namespace Vanta.Core.Engine;

/// <summary>A game that can list its weapon models and assemble one from its parts and attachments. GTA VI: Rpf9FileManager.</summary>
public interface IWeaponProvider
{
    /// <summary>Why weapons cannot be listed (no archive with weapon models yet), or null when they can.</summary>
    string WeaponsUnavailableReason { get; }

    IReadOnlyList<WeaponListItem> ListWeapons();

    WeaponSession OpenWeapon(string model);
}

/// <summary>One row of the weapon list: model name, class label, how many own parts it has and how many LODs exist.</summary>
public sealed record WeaponListItem(string Model, string Class, int Parts, int Lods);

/// <summary>A socket of the open weapon (a mount bone of a model in place) and the part on it.</summary>
public sealed class WeaponSocketView
{
    /// <summary>Unique key (bone name, <c>#2</c> ... for repeats).</summary>
    public string Key { get; init; } = "";
    /// <summary>The model that exposes the socket.</summary>
    public string Owner { get; init; } = "";
    /// <summary>Parts that fit, best first (the weapon's own parts, then shared attachments).</summary>
    public IReadOnlyList<string> Candidates { get; init; } = new List<string>();
    /// <summary>The chosen part, or "" for none.</summary>
    public string Chosen { get; set; } = "";
    public string Notes { get; set; } = "";
}

/// <summary>An open weapon: the sockets met in the last build, the part on each, build and export.</summary>
public abstract class WeaponSession
{
    public abstract string Model { get; }
    public abstract string Class { get; }
    /// <summary>LODs present (1-3: _hi, _mid, base).</summary>
    public abstract int Lods { get; }
    /// <summary>Sockets of the last build, in build order (a part's own sockets follow it).</summary>
    public abstract IReadOnlyList<WeaponSocketView> Sockets { get; }
    /// <summary>Every part and attachment that could go on this weapon, for a manual mount.</summary>
    public abstract IReadOnlyList<string> AllParts { get; }

    public int Lod { get; set; }
    /// <summary>Keep the base's placeholder shell even when parts are mounted.</summary>
    public bool KeepShell { get; set; }

    /// <summary>Put <paramref name="part"/> (or "" for none) on a socket; the next build applies it.</summary>
    public abstract void Choose(string socketKey, string part);

    /// <summary>Back to the default parts (each socket: the weapon's own first part that fits it exactly).</summary>
    public abstract void ResetChoices();

    /// <summary>Words to look for in clip dictionary names (the weapon's make, class ...).</summary>
    public abstract IReadOnlyList<string> ClipHints { get; }

    /// <summary>Assemble with the current choices. Report: what went where, plus warnings.</summary>
    public abstract (PiecePack Pack, string Report) Build();

    /// <summary>Write &lt;folder&gt;/&lt;model&gt;/&lt;model&gt;.glb (rigged to the merged skeleton, textures beside it). Returns a report.</summary>
    public abstract string Export(string folder);
}
