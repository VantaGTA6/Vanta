namespace Vanta.Core.Engine;

/// <summary>Explicitly selected, self-contained local character; no archive lookup or initialization.</summary>
public interface ILocalPedPreviewProvider
{
    (PiecePack Pack, FileManager Manager) ReadLocalPed(string path);
}

/// <summary>One selectable variant of a single local clothing slot.</summary>
public sealed record LocalPedClothingVariant(string Name, PiecePack Pack);

public interface ILocalPedWardrobeProvider : ILocalPedPreviewProvider
{
    (PiecePack Pack, FileManager Manager, LocalPedClothingVariant[] Variants) ReadLocalPedWardrobe(string path);
}
