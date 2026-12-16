using System.Numerics;

namespace Vanta.Core.Engine;

public sealed record InteriorEntitySet(string Hash, int EntityCount, string ExampleModel);

public sealed record InteriorPreview(int Id, string Name, float Distance, string SelectedSet, InteriorEntitySet[] EntitySets)
{
    public string[] AuthoredSets { get; init; }
    public string[] SelectedSets { get; init; } =
        SelectedSet == null ? null : SelectedSet.Length == 0 ? [] : [SelectedSet];
}

public interface IInteriorPreviewSession
{
    InteriorPreview[] FindInteriorPreviews(Vector3 position);
    // Null restores the session default. An empty hash shows only base entities.
    void SetInteriorPreview(int id, string setHash);
    // Null restores the default. An empty array shows only base entities.
    void SetInteriorPreviewGroups(int id, string[] setHashes);
}
