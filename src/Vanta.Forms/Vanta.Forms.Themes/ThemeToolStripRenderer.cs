using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Vanta.Forms.Controls;

namespace Vanta.Forms.Themes;

public class ThemeToolStripRenderer : ToolStripProfessionalRenderer
{
	private static Rectangle[] baseSizeGripRectangles = new Rectangle[10]
	{
		new Rectangle(6, 0, 1, 1),
		new Rectangle(6, 2, 1, 1),
		new Rectangle(6, 4, 1, 1),
		new Rectangle(6, 6, 1, 1),
		new Rectangle(4, 2, 1, 1),
		new Rectangle(4, 4, 1, 1),
		new Rectangle(4, 6, 1, 1),
		new Rectangle(2, 4, 1, 1),
		new Rectangle(2, 6, 1, 1),
		new Rectangle(0, 6, 1, 1)
	};

	private const int GRIP_PADDING = 4;

	private SolidBrush _statusGripBrush;

	private SolidBrush _statusGripAccentBrush;

	private SolidBrush _toolBarBrush;

	private SolidBrush _toolBarGripBrush;

	private Pen _toolBarBorderPen;

	private ThemeColorTable _table;

	private Theme _theme;

	public bool UseGlassOnMenuStrip { get; set; }

	public ThemeToolStripRenderer(Theme theme)
		: base(new ThemeColorTable(theme))
	{
		_table = (ThemeColorTable)ColorTable;
		_theme = theme;
		RoundedEdges = false;
		_statusGripBrush = new SolidBrush(theme.StatusGrip);
		_statusGripAccentBrush = new SolidBrush(theme.StatusGripAccent);
		_toolBarBrush = new SolidBrush(theme.ToolbarBack);
		_toolBarGripBrush = new SolidBrush(theme.ToolbarGrip);
		_toolBarBorderPen = new Pen(theme.ToolbarBorder);
		UseGlassOnMenuStrip = false;
	}

	protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
	{
		if (!e.Item.Enabled)
		{
			return;
		}
		bool flag = e.Item.Owner is MenuStrip;
		if (flag && e.Item.Pressed)
		{
			base.OnRenderMenuItemBackground(e);
		}
		else if (e.Item.Selected)
		{
			Rectangle contentRectangle = e.Item.ContentRectangle;
			Rectangle rect = (flag ? new Rectangle(contentRectangle.X + 2, contentRectangle.Y - 2, contentRectangle.Width - 5, contentRectangle.Height + 3) : new Rectangle(contentRectangle.X, contentRectangle.Y - 1, contentRectangle.Width, contentRectangle.Height + 1));
			Color menuItemBorder = ColorTable.MenuItemBorder;
			Color brushBegin;
			Color brushEnd;
			if (flag)
			{
				brushBegin = ColorTable.MenuItemSelectedGradientBegin;
				brushEnd = ColorTable.MenuItemSelectedGradientEnd;
			}
			else
			{
				brushBegin = ColorTable.MenuItemSelected;
				brushEnd = Color.Empty;
			}
			DrawRectangle(e.Graphics, rect, brushBegin, brushEnd, menuItemBorder, UseGlassOnMenuStrip);
		}
	}

	protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
	{
		if (!(e.ToolStrip is StatusStrip))
		{
			if (e.ToolStrip is MenuStrip)
			{
				base.OnRenderToolStripBorder(e);
				return;
			}
			if (e.ToolStrip is ToolStripDropDown)
			{
				base.OnRenderToolStripBorder(e);
				return;
			}
			Rectangle clientRectangle = e.ToolStrip.ClientRectangle;
			e.Graphics.DrawRectangle(_toolBarBorderPen, new Rectangle(clientRectangle.Location, new Size(clientRectangle.Width - 1, clientRectangle.Height - 1)));
		}
	}

	protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
	{
		if (e.ToolStrip is StatusStrip)
		{
			base.OnRenderToolStripBackground(e);
		}
		else if (e.ToolStrip is MenuStrip)
		{
			base.OnRenderToolStripBackground(e);
		}
		else if (e.ToolStrip is ToolStripDropDown)
		{
			base.OnRenderToolStripBackground(e);
		}
		else
		{
			e.Graphics.FillRectangle(_toolBarBrush, e.ToolStrip.ClientRectangle);
		}
	}

	protected override void OnRenderStatusStripSizingGrip(ToolStripRenderEventArgs e)
	{
		Graphics graphics = e.Graphics;
		if (!(e.ToolStrip is StatusStrip { SizeGripBounds: { Width: not 0, Height: not 0 } sizeGripBounds } statusStrip))
		{
			return;
		}
		Rectangle[] array = new Rectangle[baseSizeGripRectangles.Length];
		Rectangle[] array2 = new Rectangle[baseSizeGripRectangles.Length];
		for (int i = 0; i < baseSizeGripRectangles.Length; i++)
		{
			Rectangle rectangle = baseSizeGripRectangles[i];
			if (statusStrip.RightToLeft == RightToLeft.Yes)
			{
				rectangle.X = sizeGripBounds.Width - rectangle.X - rectangle.Width;
			}
			rectangle.Offset(sizeGripBounds.X, sizeGripBounds.Bottom - 12);
			array2[i] = rectangle;
			if (statusStrip.RightToLeft == RightToLeft.Yes)
			{
				rectangle.Offset(1, -1);
			}
			else
			{
				rectangle.Offset(-1, -1);
			}
			array[i] = rectangle;
		}
		graphics.FillRectangles(_statusGripAccentBrush, array);
		graphics.FillRectangles(_statusGripBrush, array2);
	}

	protected override void OnRenderGrip(ToolStripGripRenderEventArgs e)
	{
		Graphics graphics = e.Graphics;
		Rectangle gripBounds = e.GripBounds;
		ToolStrip toolStrip = e.ToolStrip;
		bool flag = e.ToolStrip.RightToLeft == RightToLeft.Yes;
		int num = ((toolStrip.Orientation == Orientation.Horizontal) ? gripBounds.Height : gripBounds.Width);
		int num2 = ((toolStrip.Orientation == Orientation.Horizontal) ? gripBounds.Width : gripBounds.Height);
		int num3 = (num - 8) / 4;
		if (num3 <= 0)
		{
			return;
		}
		num3++;
		int num4 = ((toolStrip is MenuStrip) ? 2 : 0);
		Rectangle[] array = new Rectangle[num3];
		int num5 = 5 + num4;
		int num6 = num2 / 2;
		for (int i = 0; i < num3; i++)
		{
			array[i] = ((toolStrip.Orientation == Orientation.Horizontal) ? new Rectangle(num6, num5, 1, 1) : new Rectangle(num5, num6, 1, 1));
			num5 += 4;
		}
		int num7 = (flag ? 2 : (-2));
		if (flag)
		{
			for (int j = 0; j < num3; j++)
			{
				array[j].Offset(-num7, 0);
			}
		}
		Brush toolBarGripBrush = _toolBarGripBrush;
		for (int k = 0; k < num3 - 1; k++)
		{
			graphics.FillRectangle(toolBarGripBrush, array[k]);
		}
		for (int l = 0; l < num3; l++)
		{
			array[l].Offset(num7, -2);
		}
		graphics.FillRectangles(toolBarGripBrush, array);
		for (int m = 0; m < num3; m++)
		{
			array[m].Offset(-2 * num7, 0);
		}
		graphics.FillRectangles(toolBarGripBrush, array);
	}

	protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
	{
		if (e.Item is ToolStripButton { Enabled: not false } toolStripButton)
		{
			if (!toolStripButton.Selected && !toolStripButton.Checked)
			{
				return;
			}
			Rectangle rect = new Rectangle(0, 0, toolStripButton.Width - 1, toolStripButton.Height - 1);
			Color penColor;
			Color brushBegin;
			Color brushMiddle;
			Color brushEnd;
			if (toolStripButton.Checked)
			{
				if (toolStripButton.Selected)
				{
					penColor = _table.ButtonCheckedHoveredBorder;
					brushBegin = _table.ButtonCheckedHoveredBackground;
					brushMiddle = _table.ButtonCheckedHoveredBackground;
					brushEnd = _table.ButtonCheckedHoveredBackground;
				}
				else
				{
					penColor = _table.ButtonCheckedBorder;
					brushBegin = ColorTable.ButtonCheckedGradientBegin;
					brushMiddle = ColorTable.ButtonCheckedGradientMiddle;
					brushEnd = ColorTable.ButtonCheckedGradientEnd;
				}
			}
			else if (toolStripButton.Pressed)
			{
				penColor = ColorTable.ButtonPressedBorder;
				brushBegin = ColorTable.ButtonPressedGradientBegin;
				brushMiddle = ColorTable.ButtonPressedGradientMiddle;
				brushEnd = ColorTable.ButtonPressedGradientEnd;
			}
			else
			{
				penColor = ColorTable.ButtonSelectedBorder;
				brushBegin = ColorTable.ButtonSelectedGradientBegin;
				brushMiddle = ColorTable.ButtonSelectedGradientMiddle;
				brushEnd = ColorTable.ButtonSelectedGradientEnd;
			}
			DrawRectangle(e.Graphics, rect, brushBegin, brushMiddle, brushEnd, penColor, glass: false);
		}
		else
		{
			base.OnRenderButtonBackground(e);
		}
	}

	protected override void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e)
	{
		if (e.Item is ToolStripSplitButtonFix { Checked: not false } toolStripSplitButtonFix)
		{
			Rectangle rect = new Rectangle(0, 0, toolStripSplitButtonFix.Width, toolStripSplitButtonFix.Height);
			Color penColor;
			Color brushBegin;
			Color brushMiddle;
			Color brushEnd;
			if (toolStripSplitButtonFix.Checked)
			{
				if (toolStripSplitButtonFix.Selected)
				{
					penColor = _table.ButtonCheckedHoveredBorder;
					brushBegin = _table.ButtonCheckedHoveredBackground;
					brushMiddle = _table.ButtonCheckedHoveredBackground;
					brushEnd = _table.ButtonCheckedHoveredBackground;
				}
				else
				{
					penColor = _table.ButtonCheckedBorder;
					brushBegin = ColorTable.ButtonCheckedGradientBegin;
					brushMiddle = ColorTable.ButtonCheckedGradientMiddle;
					brushEnd = ColorTable.ButtonCheckedGradientEnd;
				}
			}
			else if (toolStripSplitButtonFix.Pressed)
			{
				penColor = ColorTable.ButtonPressedBorder;
				brushBegin = ColorTable.ButtonPressedGradientBegin;
				brushMiddle = ColorTable.ButtonPressedGradientMiddle;
				brushEnd = ColorTable.ButtonPressedGradientEnd;
			}
			else
			{
				penColor = ColorTable.ButtonSelectedBorder;
				brushBegin = ColorTable.ButtonSelectedGradientBegin;
				brushMiddle = ColorTable.ButtonSelectedGradientMiddle;
				brushEnd = ColorTable.ButtonSelectedGradientEnd;
			}
			DrawRectangle(e.Graphics, rect, brushBegin, brushMiddle, brushEnd, penColor, glass: false);
			DrawArrow(new ToolStripArrowRenderEventArgs(e.Graphics, toolStripSplitButtonFix, toolStripSplitButtonFix.DropDownButtonBounds, _theme.MenuText, ArrowDirection.Down));
		}
		else
		{
			base.OnRenderSplitButtonBackground(e);
		}
	}

	protected override void Initialize(ToolStrip toolStrip)
	{
		base.Initialize(toolStrip);
		toolStrip.GripMargin = new Padding(toolStrip.GripMargin.All + 1);
	}

	protected override void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs e)
	{
		base.OnRenderOverflowButtonBackground(e);
	}

	protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
	{
		e.ArrowColor = e.Item == null || e.Item.Enabled ? _theme.MenuText : _theme.MenuTextDisabled;
		base.OnRenderArrow(e);
	}

	protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
	{
		if (_theme.IsNative)
		{
			base.OnRenderItemCheck(e);
			return;
		}
		Rectangle r = e.ImageRectangle;
		using var fill = new SolidBrush(_theme.PopupCheckBack);
		e.Graphics.FillRectangle(fill, Rectangle.Inflate(r, 2, 2));
		if (e.Item.Image != null) return;
		using var pen = new Pen(_theme.SelectionFore, 1.6f);
		var smoothing = e.Graphics.SmoothingMode;
		e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
		e.Graphics.DrawLines(pen, new[]
		{
			new PointF(r.X + r.Width * 0.2f, r.Y + r.Height * 0.52f),
			new PointF(r.X + r.Width * 0.42f, r.Y + r.Height * 0.74f),
			new PointF(r.X + r.Width * 0.82f, r.Y + r.Height * 0.28f),
		});
		e.Graphics.SmoothingMode = smoothing;
	}

	protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
	{
		Color black = Color.Black;
		ToolStrip toolStrip = e.ToolStrip;
		if (toolStrip is StatusStrip)
		{
			black = ((!e.Item.Selected) ? _theme.StatusText : _theme.MenuTextHovered);
		}
		else if (toolStrip is MenuStrip)
		{
			ToolStripButton toolStripButton = e.Item as ToolStripButton;
			bool flag = toolStripButton?.Checked ?? false;
			if (e.Item.Enabled)
			{
				if (toolStripButton != null && toolStripButton.Pressed)
				{
					black = _theme.MenuTextPressed;
				}
				else if (e.Item.Selected & flag)
				{
					black = _theme.MenuTextCheckedHovered;
				}
				else if (e.Item.Selected)
				{
					black = _theme.MenuTextHovered;
				}
				else
				{
					black = ((!flag) ? _theme.MenuText : _theme.MenuTextChecked);
				}
			}
			else
			{
				black = _theme.MenuTextDisabled;
			}
		}
		else if (!(toolStrip is ToolStripDropDown))
		{
			black = (e.Item.Enabled ? _theme.MenuText : _theme.MenuTextDisabled);
		}
		else
		{
			ToolStripButton toolStripButton2 = e.Item as ToolStripButton;
			bool flag2 = toolStripButton2?.Checked ?? false;
			if (e.Item.Enabled)
			{
				if (toolStripButton2 != null && toolStripButton2.Pressed)
				{
					black = _theme.MenuTextPressed;
				}
				else if (e.Item.Selected & flag2)
				{
					black = _theme.MenuTextCheckedHovered;
				}
				else if (e.Item.Selected)
				{
					black = _theme.MenuTextHovered;
				}
				else
				{
					black = ((!flag2) ? _theme.MenuText : _theme.MenuTextChecked);
				}
			}
			else
			{
				black = _theme.MenuTextDisabled;
			}
		}
		TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, black, e.TextFormat);
	}

	private static void DrawRectangle(Graphics graphics, Rectangle rect, Color brushBegin, Color brushMiddle, Color brushEnd, Color penColor, bool glass)
	{
		RectangleF rectangleF = new RectangleF(rect.X, rect.Y, rect.Width, (float)rect.Height / 2f);
		RectangleF rectangle = new RectangleF(rect.X, (float)rect.Y + (float)rect.Height / 2f, rect.Width, (float)rect.Height / 2f);
		if (brushMiddle.IsEmpty && brushEnd.IsEmpty)
		{
			graphics.FillRectangle(new SolidBrush(brushBegin), rect);
		}
		if (brushMiddle.IsEmpty)
		{
			SafelyDrawLinearGradient(rect, brushBegin, brushEnd, LinearGradientMode.Vertical, graphics);
		}
		else
		{
			SafelyDrawLinearGradientF(rectangleF, brushBegin, brushMiddle, LinearGradientMode.Vertical, graphics);
			SafelyDrawLinearGradientF(rectangle, brushMiddle, brushEnd, LinearGradientMode.Vertical, graphics);
		}
		if (glass)
		{
			Brush brush = new SolidBrush(Color.FromArgb(120, Color.White));
			graphics.FillRectangle(brush, rectangleF);
		}
		if (penColor.A > 0)
		{
			graphics.DrawRectangle(new Pen(penColor), rect);
		}
	}

	private static void DrawRectangle(Graphics graphics, Rectangle rect, Color brushBegin, Color brushEnd, Color penColor, bool glass)
	{
		DrawRectangle(graphics, rect, brushBegin, Color.Empty, brushEnd, penColor, glass);
	}

	private static void DrawRectangle(Graphics graphics, Rectangle rect, Color brush, Color penColor, bool glass)
	{
		DrawRectangle(graphics, rect, brush, Color.Empty, Color.Empty, penColor, glass);
	}

	private static void FillRoundRectangle(Graphics graphics, Brush brush, Rectangle rect, int radius)
	{
		float x = Convert.ToSingle(rect.X);
		float y = Convert.ToSingle(rect.Y);
		float width = Convert.ToSingle(rect.Width);
		float height = Convert.ToSingle(rect.Height);
		float radius2 = Convert.ToSingle(radius);
		FillRoundRectangle(graphics, brush, x, y, width, height, radius2);
	}

	private static void FillRoundRectangle(Graphics graphics, Brush brush, float x, float y, float width, float height, float radius)
	{
		GraphicsPath roundedRect = GetRoundedRect(new RectangleF(x, y, width, height), radius);
		graphics.FillPath(brush, roundedRect);
	}

	private static void DrawRoundRectangle(Graphics graphics, Pen pen, Rectangle rect, int radius)
	{
		float x = Convert.ToSingle(rect.X);
		float y = Convert.ToSingle(rect.Y);
		float width = Convert.ToSingle(rect.Width);
		float height = Convert.ToSingle(rect.Height);
		float radius2 = Convert.ToSingle(radius);
		DrawRoundRectangle(graphics, pen, x, y, width, height, radius2);
	}

	private static void DrawRoundRectangle(Graphics graphics, Pen pen, float x, float y, float width, float height, float radius)
	{
		GraphicsPath roundedRect = GetRoundedRect(new RectangleF(x, y, width, height), radius);
		graphics.DrawPath(pen, roundedRect);
	}

	private static GraphicsPath GetRoundedRect(RectangleF baseRect, float radius)
	{
		if (radius <= 0f)
		{
			GraphicsPath graphicsPath = new GraphicsPath();
			graphicsPath.AddRectangle(baseRect);
			graphicsPath.CloseFigure();
			return graphicsPath;
		}
		if ((double)radius >= (double)Math.Min(baseRect.Width, baseRect.Height) / 2.0)
		{
			return GetCapsule(baseRect);
		}
		float num = radius * 2f;
		RectangleF rect = new RectangleF(size: new SizeF(num, num), location: baseRect.Location);
		GraphicsPath graphicsPath2 = new GraphicsPath();
		graphicsPath2.AddArc(rect, 180f, 90f);
		rect.X = baseRect.Right - num;
		graphicsPath2.AddArc(rect, 270f, 90f);
		rect.Y = baseRect.Bottom - num;
		graphicsPath2.AddArc(rect, 0f, 90f);
		rect.X = baseRect.Left;
		graphicsPath2.AddArc(rect, 90f, 90f);
		graphicsPath2.CloseFigure();
		return graphicsPath2;
	}

	private static GraphicsPath GetCapsule(RectangleF baseRect)
	{
		GraphicsPath graphicsPath = new GraphicsPath();
		try
		{
			if (baseRect.Width > baseRect.Height)
			{
				float height = baseRect.Height;
				SizeF size = new SizeF(height, height);
				RectangleF rect = new RectangleF(baseRect.Location, size);
				graphicsPath.AddArc(rect, 90f, 180f);
				rect.X = baseRect.Right - height;
				graphicsPath.AddArc(rect, 270f, 180f);
			}
			else if (baseRect.Width < baseRect.Height)
			{
				float width = baseRect.Width;
				SizeF size = new SizeF(width, width);
				RectangleF rect2 = new RectangleF(baseRect.Location, size);
				graphicsPath.AddArc(rect2, 180f, 180f);
				rect2.Y = baseRect.Bottom - width;
				graphicsPath.AddArc(rect2, 0f, 180f);
			}
			else
			{
				graphicsPath.AddEllipse(baseRect);
			}
		}
		catch
		{
			graphicsPath.AddEllipse(baseRect);
		}
		finally
		{
			graphicsPath.CloseFigure();
		}
		return graphicsPath;
	}

	private static void SafelyDrawLinearGradient(Rectangle rectangle, Color startColor, Color endColor, LinearGradientMode mode, Graphics graphics, Blend blend = null)
	{
		if (rectangle.Width <= 0 || rectangle.Height <= 0)
		{
			return;
		}
		using LinearGradientBrush linearGradientBrush = new LinearGradientBrush(rectangle, startColor, endColor, mode);
		if (blend != null)
		{
			linearGradientBrush.Blend = blend;
		}
		graphics.FillRectangle(linearGradientBrush, rectangle);
	}

	private static void SafelyDrawLinearGradientF(RectangleF rectangle, Color startColor, Color endColor, LinearGradientMode mode, Graphics graphics)
	{
		if (rectangle.Width > 0f && rectangle.Height > 0f)
		{
			using (LinearGradientBrush brush = new LinearGradientBrush(rectangle, startColor, endColor, mode))
			{
				graphics.FillRectangle(brush, rectangle);
			}
		}
	}
}
