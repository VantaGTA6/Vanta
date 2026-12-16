namespace Vanta.Core.Engine;

/// <summary>Explicit local prop preview, independent of archive initialization.</summary>
public interface ILocalPropPreviewProvider
{
    (PiecePack Pack, FileManager Manager) ReadLocalProp(string path);
}
