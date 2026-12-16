using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UITileGrid : UIScrollbox
{
	public List<UIItem> Tiles = new List<UIItem>();

	public Vector2I TileSize = new Vector2I(100, 100);

	public bool TilesChangedFlag;

	public int ScrollIndexMin;

	public int ScrollIndexMax;

	public bool IsHidden;

	public bool IsMoving;

	public UIItem HoveredItem;

	public UIItem SelectedItem;

	public ColourF SelectedItemBackColour = new ColourF(0.6f);

	public ColourF HoveredItemBackColour = UIListbox.HoverColour;

	public Action<UIItem> HiddenItemAction;

	public Action<UIItem> VisibleItemAction;

	public int TileCount => Tiles.Count;

	public event UIControlEventHandler OnSelectedItemChanged;

	public UITileGrid()
	{
		MinSliderSizeFraction = 0.1f;
		ContentAutoResize = false;
		ScrollBarV.ScrollIncrement = 100f;
	}

	public bool SetTileSize(Vector2I size)
	{
		if (TileSize == size)
		{
			return false;
		}
		TileSize = size;
		ScrollBarV.ScrollIncrement = size.Y;
		return true;
	}

	public override void DragBegin()
	{
		UIItem hoveredItem = GetHoveredItem();
		SelectItem(hoveredItem);
		base.DragBegin();
	}

	public override void AnchorChildren()
	{
		base.AnchorChildren();
		LayoutTiles();
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		if (IsHidden)
		{
			return;
		}
		UIItem item = (Hovered ? GetHoveredItem() : null);
		HoverItem(item);
		List<UIItem> tiles = Tiles;
		if (tiles == null)
		{
			return;
		}
		int count = tiles.Count;
		Vector3 size = Size;
		Vector3 vector = -ContentArea.Position;
		Vector3 vector2 = vector + size;
		int num = Math.Max(1, (int)(size.X / (float)TileSize.X));
		int num2 = (int)(vector.Y / (float)TileSize.Y);
		int num3 = (int)(vector2.Y / (float)TileSize.Y);
		int num4 = Math.Max(0, num2 * num);
		int num5 = Math.Max(0, num3 * num + num);
		IsMoving = num4 != ScrollIndexMin || num5 != ScrollIndexMax;
		if (IsMoving || TilesChangedFlag)
		{
			ClearContent();
			if (HiddenItemAction != null)
			{
				for (int i = ScrollIndexMin; i < num4 && i < count; i++)
				{
					HiddenItemAction(tiles[i]);
				}
				for (int j = num5 + 1; j <= ScrollIndexMax && j < count; j++)
				{
					HiddenItemAction(tiles[j]);
				}
			}
			ScrollIndexMin = num4;
			ScrollIndexMax = num5;
			for (int k = ScrollIndexMin; k < ScrollIndexMax && k < count; k++)
			{
				UIItem uIItem = tiles[k];
				AddContent(uIItem);
				int num6 = k / num;
				int num7 = k % num * TileSize.X;
				int num8 = num6 * TileSize.Y;
				uIItem.SetDesignPosition(num7, num8);
				UpdateItemBackColour(uIItem);
			}
			TilesChangedFlag = false;
			return;
		}
		for (int l = ScrollIndexMin; l < ScrollIndexMax && l < count; l++)
		{
			UIItem uIItem2 = tiles[l];
			if (VisibleItemAction != null)
			{
				VisibleItemAction(uIItem2);
			}
			UpdateItemBackColour(uIItem2);
		}
	}

	public void UpdateItemBackColour(UIItem i)
	{
		i.DrawBacking = i.Selected || i.ItemHovered;
		ref ColourF backColour = ref i.BackColour;
		ColourF colourF;
		if (i.Selected)
		{
			colourF = SelectedItemBackColour;
		}
		else
		{
			colourF = (i.ItemHovered ? HoveredItemBackColour : default(ColourF));
		}
		backColour = colourF;
	}

	public void ClearTiles()
	{
		if (HiddenItemAction != null)
		{
			foreach (UIItem tile in Tiles)
			{
				HiddenItemAction(tile);
			}
		}
		Tiles.Clear();
		SelectedItem = null;
		HoveredItem = null;
	}

	public void AddTile(UIItem t)
	{
		Tiles.Add(t);
	}

	public void LayoutTiles()
	{
		float x = Size.X;
		int num = Math.Max(1, (int)(x / (float)TileSize.X));
		int count = Tiles.Count;
		int num2 = (count / num + ((count % num != 0) ? 1 : 0)) * TileSize.Y;
		ContentArea.SetDesignSize(x, num2);
		UpdateScrollBars();
		UpdateContentPosition();
		TilesChangedFlag = true;
		if (SelectedItem != null)
		{
			int index = SelectedItem.Index;
			int num3 = index / num;
			int num4 = index % num;
			Vector2 min = new Vector2(num4 * TileSize.X, num3 * TileSize.Y);
			ScrollIntoView(in min, new Vector2(min.X + (float)TileSize.X, min.Y + (float)TileSize.Y));
		}
	}

	public void SelectItem(UIItem item, bool raiseevent = true)
	{
		if (SelectedItem != item)
		{
			if (SelectedItem != null)
			{
				SelectedItem.Selected = false;
			}
			if (item != null)
			{
				item.Selected = true;
			}
			SelectedItem = item;
			if (raiseevent && OnSelectedItemChanged != null)
			{
				OnSelectedItemChanged(this);
			}
		}
	}

	public void HoverItem(UIItem item)
	{
		if (HoveredItem != item)
		{
			if (HoveredItem != null)
			{
				HoveredItem.ItemHovered = false;
			}
			if (item != null)
			{
				item.ItemHovered = true;
			}
			HoveredItem = item;
		}
	}

	public UIItem GetHoveredItem()
	{
		Vector2 clientMousePosition = ContentArea.GetClientMousePosition();
		Vector3 size = Size;
		int num = Math.Max(1, (int)(size.X / (float)TileSize.X));
		int num2 = (int)(clientMousePosition.Y / (float)TileSize.Y);
		int num3 = (int)(clientMousePosition.X / (float)TileSize.X);
		if (num3 >= num)
		{
			return null;
		}
		int num4 = num2 * num + num3;
		if (num4 >= 0 && num4 < Tiles.Count)
		{
			return Tiles[num4];
		}
		return null;
	}
}
