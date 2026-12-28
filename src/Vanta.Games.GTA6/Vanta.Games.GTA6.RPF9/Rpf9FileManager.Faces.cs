using System;
using System.IO;
using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Anim;
using Vanta.Games.GTA6.Integration.Face;
using Vanta.Games.GTA6.Integration.Index;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>Facial expressions of the people of a cutscene.</summary>
public partial class Rpf9FileManager
{
    readonly object faceLock = new();
    readonly ConditionalWeakTable<PiecePack, string> wardrobes = new();
    FaceLibrary faces;

    /// <summary>Keeps which wardrobe (<c>packs.rpf@offset</c>) a character was dressed from: it names the character's face.</summary>
    internal void RememberWardrobe(PiecePack pack, string resource) => wardrobes.AddOrUpdate(pack, resource ?? "");

    FaceLibrary Faces()
    {
        lock (faceLock)
            return faces ??= FaceLibrary.Open(ResolveGameArchive("packs.rpf"),
                IndexStore.Find("packs.json") ?? throw new FileNotFoundException("packs.json is not in the archive index."));
    }

    /// <summary>A person whose face can move without moving that of others who wear the same model.</summary>
    static (PiecePack Pack, Piece Piece) OwnFace(PiecePack pack, Piece piece)
    {
        if (pack?.Pieces?.Count != 1 || piece == null) return (pack, piece); // refused with a reason by the preview
        var own = FaceMesh.Own(piece);
        return (new PiecePack(pack.FileInfo)
        {
            Piece = own, Pieces = new() { [System.Linq.Enumerable.First(pack.Pieces.Keys)] = own }, NamedDrawableDictionary = pack.NamedDrawableDictionary,
        }, own);
    }

    /// <summary>Adds the expressions of <paramref name="face"/> to a body preview. Without them the body still plays, and the note says why.</summary>
    NativeClipPreview WithFace(NativeClipPreview preview, ClipDictionary d, Clip face, PiecePack person)
    {
        NativeClipPreview Without(string why) => preview with { Report = preview.Report + why + Environment.NewLine, FaceNote = why };
        if (Cutscenes.Actor(d, face).Kind == CutsceneActorKind.Creature) return Without("The faces of animals do not move yet.");
        var mesh = FaceMesh.Find(preview.Pack.Piece, FacePoints.Default);
        if (mesh == null) return Without("The face does not move: this head has another mesh.");
        FaceRig rig;
        try { rig = Faces().RigOf(wardrobes.TryGetValue(person, out var w) ? w : "", mesh.Vertices, mesh.RestPositions); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { return Without("The face does not move: " + ex.Message); }
        if (rig == null) return Without("The face does not move: the game files hold no expressions made for this head.");
        var animation = new FaceAnimation(d, face, rig, mesh);
        if (animation.Controls == 0) return Without("The face does not move: its clip has no known control.");
        var body = preview.Clip.CreateAnimator;
        return preview with
        {
            Clip = preview.Clip with
            {
                CreateAnimator = e =>
                {
                    var animator = body(e);
                    if (animator is ClipPlayerAnimator p) { p.Face = animation; animation.Apply(0f); }
                    return animator;
                },
            },
            Report = preview.Report + $"Face: {animation.Controls} of {animation.ClipControls} controls." + Environment.NewLine,
        };
    }
}
