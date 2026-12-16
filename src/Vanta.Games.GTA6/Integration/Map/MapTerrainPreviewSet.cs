using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.Shaders;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>Project-owned, locked previews. Scene owner only; never placement edits.</summary>
internal sealed class MapTerrainPreviewSet
{
    private sealed record Entry(string Path, Entity Entity, TerrainWorldPageBinding Binding);

    private readonly Level _level;
    private List<Entry> _entries = [];
    private string[] _savedPaths = [];

    public MapTerrainPreviewSet(Level level) => _level = level;

    public string[] Paths => _entries.Select(entry => entry.Path).ToArray();
    public bool IsDirty => !_entries.Select(entry => entry.Path).SequenceEqual(_savedPaths, StringComparer.OrdinalIgnoreCase);
    public void MarkSaved() => _savedPaths = Paths;

    public void Add(string path, AuthoredTerrainDocument document, DefaultShader shader = null)
    {
        path = MapEditProject.ResolveTerrainPath(path, Environment.CurrentDirectory);
        if (_entries.Any(entry => string.Equals(path, entry.Path, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Esta prévia de terreno já pertence ao projeto.");
        if (_entries.Count >= MapEditProject.MaxTerrainPreviews)
            throw new InvalidOperationException("O projeto atingiu seu limite de 64 prévias de terreno.");
        _entries.Add(Attach(path, document, shader));
    }

    // Stage all new bindings before touching any existing entity. On budget or attachment failure,
    // discard the staged previews; the old project and its saved status are left untouched.
    public void Replace(IEnumerable<string> paths, DefaultShader shader = null)
    {
        var documents = paths.Select(path => (Path: path, Document: AuthoredTerrainDocument.Load(path))).ToArray();
        var pending = new List<Entry>();
        try
        {
            foreach (var entry in documents)
                pending.Add(Attach(entry.Path, entry.Document, shader));
        }
        catch
        {
            foreach (var entry in pending)
                Detach(entry);
            throw;
        }

        foreach (var entry in _entries)
            Detach(entry);
        _entries = pending;
        MarkSaved();
    }

    public int Clear()
    {
        int count = _entries.Count;
        foreach (var entry in _entries)
            Detach(entry);
        _entries.Clear();
        return count;
    }

    private Entry Attach(string path, AuthoredTerrainDocument document, DefaultShader shader)
    {
        ArgumentNullException.ThrowIfNull(document);
        var (entity, binding) = document.Attach(_level, shader);
        return new Entry(path, entity, binding);
    }

    private void Detach(Entry entry)
    {
        _level.RenderData?.UnregisterAuthoredTerrainPages(entry.Binding);
        if (_level.Entities.Contains(entry.Entity))
            _level.Remove(entry.Entity);
    }
}
