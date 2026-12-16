using System;
using System.Collections.Generic;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>
/// Papel de um slot de textura. Vem do NOME do parametro declarado pelo effect, nao do conteudo da textura.
/// Specular = "speculartex": mapa especular/rugosidade empacotado (o jogo nao tem parametro "roughness" nos
/// effects de pele/cabelo; `roughnessmap` existe em 1 effect). Sss so existe como `translucencytex`.
/// </summary>
public enum MaterialRole { Unknown, Albedo, Normal, Specular, Roughness, Sss, Emissive, TintPalette, Dirt, MaterialPack, Height, Mask, Other, SecondaryAlbedo }

public static class MaterialRoles
{
    internal const uint StandardDirtEffect = 0x512937B5u;
    internal const uint PropBatchDirtEffect = 0xFB0D7769u;
    internal static bool HasDirtBindings(uint effectHash) => effectHash is StandardDirtEffect or PropBatchDirtEffect;
    internal const uint StandardDirtSecondaryDiffuse = 0x0DF47048u;

    /// <summary>Classifica pelo nome (minusculo) do parametro ou da variavel de shader.</summary>
    public static MaterialRole Classify(string name)
    {
        if (string.IsNullOrEmpty(name)) return MaterialRole.Unknown;
        var n = name.ToLowerInvariant();
        if (n.Contains("translucency")) return MaterialRole.Sss;
        if (n.Contains("roughness")) return MaterialRole.Roughness;
        if (n.StartsWith("dirt")) return MaterialRole.Dirt;
        if (n.Contains("emissive")) return MaterialRole.Emissive;
        if (n.Contains("tintpalette") || n == "liquidtintpalette") return MaterialRole.TintPalette;
        if (n.Contains("mask") || n.Contains("control")) return MaterialRole.Mask;
        if (n.Contains("refraction")) return MaterialRole.Other;
        if (n.Contains("normal") || n.Contains("bump")) return MaterialRole.Normal;
        if (n.Contains("material")) return MaterialRole.MaterialPack;
        if (n.Contains("spec")) return MaterialRole.Specular;
        if (n.Contains("diffuse")) return MaterialRole.Albedo;
        if (n.Contains("height")) return MaterialRole.Height;
        return MaterialRole.Other;
    }

    public static MaterialRole Classify(TextureBinding t) =>
        t.Name is { } n ? Classify(n) : MaterialRole.Unknown;

    // Preferencia entre varios slots do mesmo papel: o parametro principal vence camadas, variantes e blends.
    static readonly string[] AlbedoPref = { "diffusetex", "diffusetexture", "lyr0diffusetex", "diffusetexture_layer0", "diffusetex2", "diffusetexanimatedblend" };
    static readonly string[] NormalPref = { "bumptex", "bumptexture", "normaltex", "normaltexture", "lyr0normaltex", "bumptexture_layer0", "tintbumptexture" };
    static readonly string[] SpecularPref = { "speculartex", "speculartexture", "speculartex2", "speculartexture2" };

    /// <summary>Posicao de cada papel principal; -1 se o effect nao declara (ou o drawable nao traz o parametro).</summary>
    public readonly record struct Slots(int Albedo, int Normal, int Specular, int Roughness, int Sss, int Emissive, int TintPalette);

    /// <summary>
    /// Slots no REGISTRO DO EFFECT (indice de registrador do shader, "slot" do dump). Isto NAO e a posicao na lista de
    /// parametros do drawable: em standard_decal_blend as duas ordens diferem. Para indexar ShaderSamplers use a sobrecarga
    /// com os hashes do registro.
    /// </summary>
    public static Slots Resolve(EffectBindings fx) => Resolve(fx, b => b.Slot);

    /// <summary>
    /// Posicoes na lista de parametros do drawable (a chave de <c>Gta6DecodedDrawable.ShaderSamplers</c>): acha cada papel pelo
    /// hash do parametro em <paramref name="recordParamHashes"/> (ver <see cref="ShaderRecordReader"/>).
    /// </summary>
    public static Slots Resolve(EffectBindings fx, IReadOnlyList<uint> recordParamHashes)
    {
        var list = new List<uint>(recordParamHashes);
        return Resolve(fx, b => list.IndexOf(b.ParamHash));
    }

    static Slots Resolve(EffectBindings fx, Func<TextureBinding, int> pos)
    {
        if (fx == null) return new Slots(-1, -1, -1, -1, -1, -1, -1);
        int P(MaterialRole role, string[] pref) => Pick(fx, role, pref) is { } b ? pos(b) : -1;
        return new Slots(
            P(MaterialRole.Albedo, AlbedoPref), P(MaterialRole.Normal, NormalPref),
            P(MaterialRole.Specular, SpecularPref), P(MaterialRole.Roughness, null),
            P(MaterialRole.Sss, null), P(MaterialRole.Emissive, null), P(MaterialRole.TintPalette, null));
    }

    static TextureBinding Pick(EffectBindings fx, MaterialRole role, string[] pref)
    {
        TextureBinding first = null, best = null;
        var bestRank = int.MaxValue;
        uint effectHash = string.Equals(fx.Name, "standard_dirt", StringComparison.OrdinalIgnoreCase)
            ? StandardDirtEffect : string.Equals(fx.Name, "prop_batch_dirt", StringComparison.OrdinalIgnoreCase) ? PropBatchDirtEffect : 0u;
        foreach (var t in fx.Textures)
        {
            if (Classify(effectHash, t.ParamHash, t) != role) continue;
            // Skip cubemaps (Dimension == 2) and texture arrays when resolving 2D Albedo/Normal slots
            if (role is MaterialRole.Albedo or MaterialRole.Normal && (t.Dimension == 2 || t.IsArray))
                continue;
            first ??= t;
            int i = pref == null ? -1 : Array.IndexOf(pref, t.Name?.ToLowerInvariant());
            if (i >= 0 && i < bestRank) { bestRank = i; best = t; }
        }
        return best ?? first;
    }

    internal static MaterialRole Classify(uint effectHash, uint parameterHash, TextureBinding binding) =>
        HasDirtBindings(effectHash) && parameterHash == StandardDirtSecondaryDiffuse
            ? MaterialRole.SecondaryAlbedo : Classify(binding?.Name);
}
