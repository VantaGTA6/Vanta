namespace Vanta.Core.Engine;

/// <summary>Optional local character cloth playback, controlled exclusively by its preview.</summary>
public interface ILocalClothAnimator
{
    bool HasLocalCloth { get; }
    bool ClothEnabled { get; }
    void SetLocalClothEnabled(bool enabled);
}
