using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration;

/// <summary>
/// Contrato de uma feature integrada (nomes, materiais, mapa, peds...). Cada feature expõe uma classe pública que implementa
/// esta interface em Vanta.Games.GTA6.Integration.&lt;Feature&gt;. O integrador chama Register uma vez,
/// depois que o Rpf9FileManager foi criado.
/// </summary>
public interface IGta6Integration
{
    /// <summary>Nome curto da feature (igual ao nome da pasta e do namespace).</summary>
    string Name { get; }

    /// <summary>Liga a feature ao gerenciador de arquivos. Não pode lançar exceção por falta de dados opcionais.</summary>
    void Register(Rpf9FileManager manager);
}
