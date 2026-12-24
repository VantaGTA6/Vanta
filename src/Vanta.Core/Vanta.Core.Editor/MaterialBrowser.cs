using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.UI;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

/// <summary>The textures of the selected object.</summary>
public class MaterialBrowser : UITileBrowser
{
	private const string EmptyText = "Select an object to see its textures";

	public EditorScene Editor;

	private readonly UIText EmptyLabel;

	private readonly UIButton SaveButton;

	private readonly UIButton SaveAllButton;

	private Piece Piece;

	public MaterialBrowser(Player player, float w = 400f, float h = 450f)
		: base(w, h)
	{
		Editor = player.GetEditor();
		NeedsUpdate = true;
		EmptyLabel = new UIText(EmptyText, autosize: true);
		EmptyLabel.SetDesignPosition(20f, 50f);
		Add(EmptyLabel);
		OnSelectedTileChanged += _ => ShowDetails();

		// A row of buttons below the details.
		ResultsBox.SetDesignSize(w - 20f, h - 115f);
		SelectedItemNameText.SetDesignPosition(10f, h - 65f);
		SaveButton = CreateSaveButton("Save PNG...", 140f, h, SaveSelected);
		SaveAllButton = CreateSaveButton("Save all...", 10f, h, SaveAll);
	}

	private UIButton CreateSaveButton(string text, float x, float h, Action action)
	{
		var button = new UIButton(text);
		button.SetDesignSize(120f, 25f);
		button.SetDesignPosition(x, h - 35f);
		button.Anchor = UIAnchor.Left | UIAnchor.Bottom;
		button.Visible = false;
		button.OnClick += (_, _) => action();
		Add(button);
		return button;
	}

	public override void Update()
	{
		// The model of a selected object can change after the selection: detail levels, loading.
		var items = Editor?.CurrentSelection?.Items;
		Piece piece = items is { Length: > 0 } ? items[0].Entity?.Piece : null;
		if (piece != Piece)
		{
			Piece = piece;
			RefreshTiles();
			ShowDetails();
		}
		base.Update();
	}

	protected override void BuildTiles()
	{
		base.BuildTiles();
		foreach (Texture texture in TexturesOf(Piece))
			Tiles.Add(new TextureTile(texture, TileSize));
		EmptyLabel.Visible = Tiles.Count == 0;
		SaveAllButton.Visible = Tiles.Count > 0;
	}

	/// <summary>Each texture once, in the order the meshes use them.</summary>
	public static List<Texture> TexturesOf(Piece piece)
	{
		var meshes = new List<Mesh>();
		piece?.GetAllMeshes(meshes);
		return meshes.SelectMany(m => m?.Textures ?? []).Where(t => t is { Width: > 0 }).Distinct().ToList();
	}

	private void ShowDetails()
	{
		Texture texture = (SelectedTile as TextureTile)?.Texture;
		SaveButton.Visible = texture != null;
		SelectedItemNameText.SetText(texture == null ? "" : $"{texture.Name}   {texture.Width} x {texture.Height}   {texture.Format}");
	}

	private void SaveSelected()
	{
		if ((SelectedTile as TextureTile)?.Texture is not { } texture)
			return;
		Commands.TryExecuteTask("SaveFile", [T("Save texture"), "PNG|*.png", FileStem(texture) + ".png"], path =>
		{
			if (!string.IsNullOrEmpty(path))
				SaveAndShow([(texture, path)]);
		});
	}

	private void SaveAll()
	{
		var textures = Tiles.OfType<TextureTile>().Select(tile => tile.Texture).ToList();
		if (textures.Count == 0)
			return;
		Commands.TryExecuteTask("ChooseFolder", [T("Folder for the textures")], folder =>
		{
			if (!string.IsNullOrEmpty(folder))
				SaveAndShow(FilesFor(textures, folder));
		});
	}

	/// <summary>A .png in the folder for each texture; textures that share a name get a number.</summary>
	public static List<(Texture Texture, string Path)> FilesFor(IEnumerable<Texture> textures, string folder)
	{
		var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var files = new List<(Texture, string)>();
		foreach (Texture texture in textures)
		{
			string stem = FileStem(texture), name = stem;
			for (int n = 2; !used.Add(name); n++)
				name = $"{stem}_{n}";
			files.Add((texture, Path.Combine(folder, name + ".png")));
		}
		return files;
	}

	private static string FileStem(Texture texture)
	{
		string name = string.IsNullOrWhiteSpace(texture.Name) ? "texture" : texture.Name;
		foreach (char c in Path.GetInvalidFileNameChars())
			name = name.Replace(c, '_');
		return name;
	}

	/// <summary>Writes the largest size of each texture. One that cannot be written does not stop the others.</summary>
	public static (int Saved, string Error) Save(IReadOnlyList<(Texture Texture, string Path)> files, Action<int> progress = null)
	{
		int saved = 0;
		string error = null;
		for (int i = 0; i < files.Count; i++)
		{
			var (texture, path) = files[i];
			progress?.Invoke(i + 1);
			try
			{
				File.WriteAllBytes(path, TexturePng.FromTexture(texture));
				saved++;
			}
			catch (Exception ex)
			{
				error ??= ex.Message;
			}
		}
		return (saved, error);
	}

	private void SaveAndShow(List<(Texture Texture, string Path)> files)
	{
		var (saved, error) = Save(files, n => ShowText($"{T("Saving...")} {n} / {files.Count}"));
		ShowText(T(saved == 1 ? "1 texture saved" : $"{saved} textures saved") + (error == null ? "" : "   " + error));
	}

	private void ShowText(string text) => Canvas?.Invoke(() => SelectedItemNameText.SetText(text));

	private static string T(string text) => UIText.Translate?.Invoke(text) ?? text;

	private sealed class TextureTile : UIViewTile
	{
		public readonly Texture Texture;

		public TextureTile(Texture texture, int size)
			: base(null, size, size, texture.Name ?? "")
		{
			Texture = texture;
			Thumbnail.Texture = texture;
			Thumbnail.TextureMode = UITextureMode.RGBA;
		}
	}
}
