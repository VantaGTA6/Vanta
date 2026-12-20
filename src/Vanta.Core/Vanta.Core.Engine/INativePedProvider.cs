using System;
using System.Collections.Generic;

namespace Vanta.Core.Engine;

/// <summary>A game that can list its native peds and assemble one from its outfit parts (GTA VI: Rpf9FileManager).</summary>
public interface INativePedProvider
{
    /// <summary>Why native peds cannot be listed (missing names or outfit index), or null when they can.</summary>
    string NativePedsUnavailableReason { get; }

    IReadOnlyList<NativePedListItem> ListNativePeds();

    NativePedSession OpenNativePed(string model);
}

/// <summary>One row of the ped list: model name, catalog group and how many outfits the game lists for it.</summary>
public sealed record NativePedListItem(string Model, string Group, int Outfits, int Drawables);

/// <summary>One selectable archive entry of a part (several when entries share the drawable's name).</summary>
public sealed record NativePedCandidateView(string ResourceId, string Label);

/// <summary>A part of the open outfit as the panel shows and edits it.</summary>
public sealed class NativePedPartView
{
    public string Slot { get; init; } = "";
    public string Drawable { get; init; } = "";
    /// <summary>Confirmed, Provisional, UserChosen, Ambiguous or Unresolved.</summary>
    public string Evidence { get; set; } = "";
    public string EvidenceText { get; set; } = "";
    public bool Strands { get; init; }
    public bool Enabled { get; set; } = true;
    public IReadOnlyList<NativePedCandidateView> Candidates { get; init; } = Array.Empty<NativePedCandidateView>();
    /// <summary>Index into <see cref="Candidates"/>, or -1 when none is chosen.</summary>
    public int ChosenCandidate { get; set; } = -1;
    /// <summary>Tint palette row to show; -1 = default. <see cref="TintRows"/> is 0 until the part is built.</summary>
    public int TintRow { get; set; } = -1;
    public int TintRows { get; set; }
    public string Notes { get; set; } = "";
}

/// <summary>An open native ped: its outfits, the parts of the current one, and build/export.</summary>
public abstract class NativePedSession
{
    public abstract string Model { get; }
    public abstract IReadOnlyList<string> Outfits { get; }
    /// <summary>Index into <see cref="Outfits"/>; setting it reloads <see cref="Parts"/>.</summary>
    public abstract int Outfit { get; set; }
    public abstract IReadOnlyList<NativePedPartView> Parts { get; }
    /// <summary>Notes on the look as a whole (unresolved items, parts not shown, outfit scale).</summary>
    public abstract string LookNotes { get; }
    /// <summary>LOD to assemble (0 = highest).</summary>
    public int Lod { get; set; }
    /// <summary>Strict identity: never load a part whose archive entry was chosen by a ranking (owner policy).</summary>
    public bool Strict { get; set; }

    /// <summary>Assemble the current outfit with the parts' current choices. Report: one line per part plus warnings.</summary>
    public abstract (PiecePack Pack, string Report) Build();

    /// <summary>Write &lt;folder&gt;/&lt;model&gt;/&lt;model&gt;.glb (+ .hair.glb when strand hair is found). Returns a report.</summary>
    public abstract string Export(string folder);

    /// <summary>
    /// Pose hook for an animation player: given the preview entity of the assembled ped, return an animator
    /// that drives its skeleton (bones are named as in the game; the rig is the union skeleton of the parts).
    /// Null = bind pose. The ped panel passes it to the preview window.
    /// </summary>
    public static Func<NativePedSession, Entity, Animator> PoseFactory { get; set; }
}
