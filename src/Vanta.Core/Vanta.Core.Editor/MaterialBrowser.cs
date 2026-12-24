using System.Collections.Generic;
using System.Linq;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

/// <summary>The textures of the selected object.</summary>
public class MaterialBrowser : UITileBrowser
{
	private const string EmptyText = "Select an object to see its textures";

	public EditorScene Editor;

	private readonly UIText EmptyLabel;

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
		SelectedItemNameText.SetText(texture == null ? "" : $"{texture.Name}   {texture.Width} x {texture.Height}   {texture.Format}");
	}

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
