using System;
using System.Collections.Generic;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Anim;

// Portado de SixNG 9a248114, crates/sixng-core/src/anim.rs (GPL-3.0). Ver NOTICE.md.

/// <summary>Tipo de valor de uma track (0 = quaternion, 2 = vector3, o resto = float).</summary>
public enum TrackValueType { Quaternion, Vector3, Float }

/// <summary>Hashes (joaat do nome em minusculas) dos tipos de track.</summary>
public static class TrackKind
{
    public const uint Rotation = 0x98e1750c;          // bonerotation
    public const uint Translation = 0xf791a95f;       // bonetranslation
    public const uint MoverTranslation = 0x7e58c0a0;  // moverabsolutetranslation
    public const uint MoverRotation = 0x103ca38a;     // moverabsoluterotation
}

public sealed class AnimTrack
{
    /// <summary>joaat(nome do osso em minusculas); 0 = mover (root motion).</summary>
    public uint Bone;
    /// <summary>joaat do nome do tipo da track.</summary>
    public uint Kind;
    public TrackValueType Value;
    /// <summary>Valor por frame: xyzw (quaternion), xyz_ (vector3) ou x___ (float).</summary>
    public List<float[]> Frames = new();
}

public sealed class Animation
{
    public uint Hash;
    public string Name = "";
    public int Frames;
    public float Duration;
    public List<AnimTrack> Tracks = new();
}

/// <summary>Janela [Start, End] de uma animacao tocada a Rate: tempo do clipe = Offset + (t - Start) / Rate.</summary>
public sealed class Binding
{
    /// <summary>Indice em <see cref="ClipDictionary.Animations"/>.</summary>
    public int Animation;
    public float Start, End, Rate;
    /// <summary>Tempo do clipe em que a janela comeca: 0, salvo nas secoes seguintes de um clipe de cutscene.</summary>
    public float Offset;
}

/// <summary>Janela cuja animacao esta em outro dicionario (secao de cutscene); ver <see cref="ClipDictionary.Join"/>.</summary>
public sealed class PendingWindow
{
    public uint Animation;
    public float Start, End, Rate, Offset;
}

public sealed class Clip
{
    public uint Hash;
    /// <summary>Tipo do clipe (+0x10): 1 = animacoes; so esse e decodificado.</summary>
    public uint Kind;
    /// <summary>Como guardado (<c>pack:/nome.clip</c>).</summary>
    public string Name = "";
    public float Duration;
    public List<Binding> Bindings = new();
    public List<PendingWindow> Pending = new();
    public int Sections = 1;

    /// <summary>Nome sem o prefixo <c>pack:/</c> e o sufixo <c>.clip</c>.</summary>
    public string ShortName
    {
        get
        {
            int i = Name.LastIndexOfAny(new[] { '/', ':' });
            string n = i >= 0 ? Name[(i + 1)..] : Name;
            return n.EndsWith(".clip", StringComparison.Ordinal) ? n[..^5] : n;
        }
    }
}

/// <summary>Keyframes de uma track de osso na linha de tempo do clipe.</summary>
public sealed class ClipTrack
{
    public uint Bone;
    public uint Kind;
    public List<float> Times = new();
    public List<float[]> Values = new();
}

public sealed class ClipDictionary
{
    public string Name = "";
    public List<Clip> Clips = new();
    public List<Animation> Animations = new();

    /// <summary>Decodifica um dicionario de clipes a partir da pagina de sistema (+ paginas graficas coladas).</summary>
    public static ClipDictionary Parse(byte[] b) => ClipDictionaryParser.Parse(b);

    /// <summary>Une dicionarios de secao de cutscene (<c>cin@cena-N</c>) a este; devolve quantas janelas foram ligadas.</summary>
    public int Join(IEnumerable<ClipDictionary> sections)
    {
        int baseCount = Animations.Count;
        foreach (var s in sections) Animations.AddRange(s.Animations);
        var byHash = new Dictionary<uint, int>();
        for (int i = baseCount; i < Animations.Count; i++) byHash.TryAdd(Animations[i].Hash, i); // a primeira secao com a chave vence
        int joined = 0;
        foreach (var c in Clips)
        {
            var keep = new List<PendingWindow>();
            foreach (var p in c.Pending)
            {
                if (byHash.TryGetValue(p.Animation, out int a))
                {
                    c.Bindings.Add(new Binding { Animation = a, Start = p.Start, End = p.End, Rate = p.Rate, Offset = p.Offset });
                    joined++;
                }
                else keep.Add(p);
            }
            c.Pending = keep;
            c.Bindings = new List<Binding>(System.Linq.Enumerable.OrderBy(c.Bindings, x => x.Offset)); // estavel
        }
        return joined;
    }

    /// <summary>Clipe por nome curto (sem diferenciar maiusculas), nome completo ou hash hex.</summary>
    public Clip FindClip(string q)
    {
        string ql = q.ToLowerInvariant();
        bool hex = uint.TryParse(q.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? q[2..] : q,
            System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out uint h);
        uint jh = NameHash.Joaat(ql);
        foreach (var c in Clips)
            if (string.Equals(c.ShortName, ql, StringComparison.OrdinalIgnoreCase) || string.Equals(c.Name, ql, StringComparison.OrdinalIgnoreCase)
                || (hex && c.Hash == h) || c.Hash == jh)
                return c;
        return null;
    }
}
