using System;

namespace Vanta.Core.Engine;

/// <summary>Explicitly selected local emitter, independent of archive initialization.</summary>
public interface ILocalParticlePreviewProvider
{
    (PiecePack Pack, FileManager Manager, Func<Entity, Animator> Factory) ReadLocalParticle(string path);
}
