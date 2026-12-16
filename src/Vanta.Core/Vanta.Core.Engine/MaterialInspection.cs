using System;

namespace Vanta.Core.Engine;

// Read-only source material inspection; indexed does not imply decoded or bound.
public sealed record MaterialInspectionRow(int Material, string Effect, string Parameter, string Role,
    string Hash, string Source, string Size, string Format, string Status, Func<Texture> LoadTexture)
{
    public uint? SourceDxgiFormat { get; init; }
    // Named dictionary member; null for the original single-drawable path.
    public string DrawableMember { get; init; }
}
