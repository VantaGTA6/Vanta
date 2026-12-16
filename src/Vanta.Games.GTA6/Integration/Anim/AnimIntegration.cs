using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Anim;

/// <summary>
/// Feature 05 (animacao). Hoje so expoe os tipos; o leitor (<see cref="ClipDictionaryLoader"/>, <see cref="ClipDictionary"/>) e o
/// <see cref="ClipPlayer"/> sao chamados direto.
/// </summary>
public sealed class AnimIntegration : IGta6Integration
{
    public string Name => "Anim";
    public Rpf9FileManager Manager { get; private set; }

    public void Register(Rpf9FileManager manager) => Manager = manager;
}
