using System;
using System.Collections.Generic;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UITileBrowser : UIControl
{
	public UITextEdit SearchBox;

	public UIDropdown TileSizeDropdown;

	public UITileGrid ResultsBox;

	public UIText ResultsLabel;

	public UITextEdit SelectedItemNameText;

	public UIText LoadingText;

	public int TileSize = 100;

	public string[] TileSizeOptions = new string[7] { "50px", "75px", "90px", "100px", "150px", "200px", "300px" };

	public List<UIItem> Tiles = new List<UIItem>();

	public UIItem SelectedTile => ResultsBox.SelectedItem;

	public event UIControlEventHandler OnSelectedTileChanged;

	public UITileBrowser(float w = 400f, float h = 450f, float topOffset = 0f)
	{
		SetDesignSize(w, h);
		SearchBox = new UITextEdit();
		SearchBox.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		SearchBox.SetDesignSize(185f, 20f);
		SearchBox.SetDesignPosition(10f, 10f + topOffset);
		SearchBox.SetTextChangedDelay(0.5f);
		SearchBox.OnTextChangedDelayed += SearchBox_OnTextChangedDelayed;
		Add(SearchBox);
		ResultsLabel = new UIText("", autosize: true);
		ResultsLabel.SetDesignPosition(203f, 11f + topOffset);
		ResultsLabel.Anchor = UIAnchor.Right | UIAnchor.Top;
		Add(ResultsLabel);
		TileSizeDropdown = new UIDropdown(typable: true);
		TileSizeDropdown.SetDesignSize(70f, 20f);
		TileSizeDropdown.SetDesignPosition(w - 80f, 10f + topOffset);
		TileSizeDropdown.Anchor = UIAnchor.Right | UIAnchor.Top;
		UIDropdown tileSizeDropdown = TileSizeDropdown;
		object[] tileSizeOptions = TileSizeOptions;
		tileSizeDropdown.AddItems(tileSizeOptions);
		TileSizeDropdown.SelectItem("100px");
		TileSizeDropdown.OnSelectedItemChanged += TileSizeDropdown_OnSelectedItemChanged;
		Add(TileSizeDropdown);
		ResultsBox = new UITileGrid();
		ResultsBox.SetDesignSize(w - 20f, h - (80f + topOffset));
		ResultsBox.SetDesignPosition(10f, 40f + topOffset);
		ResultsBox.Anchor = UIAnchor.All;
		ResultsBox.DrawBacking = true;
		ResultsBox.BackColour = new ColourF(0f, 0f, 0f, 0.2f);
		ResultsBox.OnSelectedItemChanged += ResultsBox_OnSelectedItemChanged;
		ResultsBox.OnDragBegin += ResultsBox_OnDragBegin;
		ResultsBox.OnDragContinue += ResultsBox_OnDragContinue;
		ResultsBox.OnDragEnd += ResultsBox_OnDragEnd;
		Add(ResultsBox);
		SelectedItemNameText = new UITextEdit();
		SelectedItemNameText.SetDesignSize(w - 20f, 20f);
		SelectedItemNameText.SetDesignPosition(10f, h - 30f);
		SelectedItemNameText.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Bottom;
		Add(SelectedItemNameText);
		LoadingText = new UIText("Loading...", autosize: true);
		LoadingText.SetDesignPosition(30f, 60f + topOffset);
		LoadingText.Visible = false;
		Add(LoadingText);
	}

	public void SetTileSize(int size)
	{
		string selectedText = $"{size}px";
		TileSizeDropdown.SetSelectedText(selectedText);
	}

	private void SearchBox_OnTextChangedDelayed(UIControl control)
	{
		ResultsBox.SelectItem(null);
		SearchTextChanged();
	}

	protected virtual void SearchTextChanged()
	{
		Search();
	}

	/// <summary>What the search found, for a list that shows only part of it.</summary>
	protected virtual int ResultCount => ResultsBox.TileCount;

	private void TileSizeDropdown_OnSelectedItemChanged(UIControl control)
	{
		string text = TileSizeDropdown.SelectedText;
		if (string.IsNullOrEmpty(text))
		{
			text = "100px";
		}
		if (text.EndsWith("px", StringComparison.InvariantCultureIgnoreCase))
		{
			text = text.Substring(0, text.Length - 2);
		}
		int.TryParse(text, out var result);
		if (result <= 0)
		{
			result = 100;
		}
		if (result > 512)
		{
			result = 512;
		}
		TileSize = result;
		if (ResultsBox.SetTileSize(new Vector2I(result)))
		{
			TileSizeChanged();
		}
	}

	private void ResultsBox_OnSelectedItemChanged(UIControl control)
	{
		if (ResultsBox.SelectedItem is UIViewTile uIViewTile)
		{
			SelectedItemNameText.SetText(uIViewTile.Name);
		}
		if (OnSelectedTileChanged != null)
		{
			OnSelectedTileChanged(this);
		}
	}

	private void ResultsBox_OnDragBegin(UIControl control)
	{
		DragBegin();
	}

	private void ResultsBox_OnDragContinue(UIControl control)
	{
		DragContinue();
	}

	private void ResultsBox_OnDragEnd(UIControl control)
	{
		DragEnd();
	}

	protected void Search()
	{
		string text = SearchBox.Text?.Trim();
		string.IsNullOrEmpty(text);
		HideLoadingText();
		ResultsBox.ClearTiles();
		ResultsBox.ScrollToTop();
		foreach (UIItem tile in Tiles)
		{
			if (SearchMatch(tile, text))
			{
				tile.Index = ResultsBox.TileCount;
				ResultsBox.AddTile(tile);
			}
		}
		ResultsBox.LayoutTiles();
		ResultsLabel.SetText($"{ResultCount} result{((ResultCount == 1) ? "" : "s")}");
	}

	protected virtual bool SearchMatch(UIItem tile, string term)
	{
		if (string.IsNullOrEmpty(term))
		{
			return true;
		}
		if (tile is UIViewTile uIViewTile)
		{
			if (string.IsNullOrEmpty(uIViewTile.Name))
			{
				return false;
			}
			return uIViewTile.Name.Contains(term, StringComparison.InvariantCultureIgnoreCase);
		}
		return true;
	}

	protected virtual void BuildTiles()
	{
		Tiles.Clear();
	}

	protected virtual void TileSizeChanged()
	{
		RefreshTiles();
	}

	public void RefreshTiles()
	{
		BuildTiles();
		Search();
	}

	public void ShowLoadingText()
	{
		ResultsBox.ClearTiles();
		ResultsBox.LayoutTiles();
		ResultsBox.ScrollToTop();
		ResultsLabel.SetText("Loading...");
		LoadingText.Visible = true;
	}

	public void HideLoadingText()
	{
		LoadingText.Visible = false;
	}
}
