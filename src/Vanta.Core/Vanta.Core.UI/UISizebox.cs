using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UISizebox : UIControl
{
	public float HandleSizeTop = 6f;

	public float HandleSizeLeft = 6f;

	public float HandleSizeRight = 6f;

	public float HandleSizeBottom = 6f;

	public float HandleOffsetTop;

	public float HandleOffsetLeft;

	public bool CanMove = true;

	public bool CanResize = true;

	public bool FillHorizontal;

	public bool FillVertical;

	public UIAnchor AllowedResizeDirs = UIAnchor.All;

	public UIAnchor Resizing;

	public Vector3 ResizeStartPos;

	public Vector3 ResizeStartSize;

	public Vector3 MinimumSize = new Vector3(100f, 30f, 0f);

	public Vector3 MaximumSize = new Vector3(100000f, 100000f, 0f);

	protected bool ResizeSyncBlocker;

	public Setting SizeState;

	public event UIControlEventHandler OnUserResized;

	public UISizebox()
	{
		CanFocus = true;
		CanDrag = true;
		NeedsRenderSync = true;
	}

	public override void DragBegin()
	{
		base.DragBegin();
		if (CanResize)
		{
			Resizing = GetMouseResizeDir();
			ResizeStartPos = DragPosition;
			ResizeStartSize = Size;
			DragNoLimit = Resizing != UIAnchor.None;
		}
	}

	public override void DragEnd()
	{
		base.DragEnd();
		if (CanResize)
		{
			Resizing = UIAnchor.None;
			DragNoLimit = false;
		}
	}

	public override void RenderThreadSync()
	{
		MouseCursor = InputMouseCursor.Default;
		if (CanResize && !ResizeSyncBlocker)
		{
			if (Resizing != UIAnchor.None)
			{
				Vector3 dragPosition = DragPosition;
				Vector3 vector = ((Parent != null) ? Parent.Size : new Vector3(1920f, 1080f, 1f));
				Vector3 vector2 = dragPosition - ResizeStartPos;
				Vector3 size = Size;
				Vector3 position = Position;
				bool flag = (Resizing & UIAnchor.Left) != 0;
				bool flag2 = (Resizing & UIAnchor.Right) != 0;
				bool flag3 = (Resizing & UIAnchor.Top) != 0;
				bool flag4 = (Resizing & UIAnchor.Bottom) != 0;
				position.X = (flag ? Math.Max(dragPosition.X, 0f) : position.X);
				position.Y = (flag3 ? Math.Max(dragPosition.Y, 0f) : position.Y);
				if (flag)
				{
					size.X = ResizeStartSize.X - vector2.X - (position.X - dragPosition.X);
				}
				if (flag2)
				{
					size.X = ResizeStartSize.X + vector2.X;
				}
				if (flag3)
				{
					size.Y = ResizeStartSize.Y - vector2.Y - (position.Y - dragPosition.Y);
				}
				if (flag4)
				{
					size.Y = ResizeStartSize.Y + vector2.Y;
				}
				Vector3 vector3 = size;
				Vector3 value = Vector3.Min(MaximumSize, vector - position);
				size = Vector3.Min(size, value);
				size = Vector3.Max(size, MinimumSize);
				Vector3 vector4 = size - vector3;
				if (flag)
				{
					position.X -= vector4.X;
				}
				if (flag3)
				{
					position.Y -= vector4.Y;
				}
				SetSize(size);
				SetPosition(position);
				UpdateDesignPosition();
				UserResized();
				SaveSizeState();
				DesignSizeOverrideX |= flag | flag2;
				DesignSizeOverrideY |= flag3 | flag4;
				DragPosition = Position;
				FillHorizontal = size.X == vector.X;
				FillVertical = size.Y == vector.Y;
			}
			if (Resizing != UIAnchor.None || Hovered)
			{
				UIAnchor uIAnchor = (Dragging ? Resizing : GetMouseResizeDir());
				bool flag5 = (uIAnchor & UIAnchor.Left) != 0;
				bool flag6 = (uIAnchor & UIAnchor.Right) != 0;
				bool flag7 = (uIAnchor & UIAnchor.Top) != 0;
				bool flag8 = (uIAnchor & UIAnchor.Bottom) != 0;
				if ((flag5 & flag7) || (flag6 & flag8))
				{
					MouseCursor = InputMouseCursor.SizeNWSE;
				}
				else if ((flag5 & flag8) || (flag6 & flag7))
				{
					MouseCursor = InputMouseCursor.SizeNESW;
				}
				else if (flag5 | flag6)
				{
					MouseCursor = InputMouseCursor.SizeWE;
				}
				else if (flag7 | flag8)
				{
					MouseCursor = InputMouseCursor.SizeNS;
				}
			}
		}
		if (!CanMove)
		{
			Dragging = false;
		}
		base.RenderThreadSync();
	}

	protected void TryFillParentIfRequired()
	{
		if (FillHorizontal || FillVertical)
		{
			Vector3 vector = ((Parent != null) ? Parent.Size : new Vector3(1000f));
			Vector3 size;
			Vector3 vector2 = (size = Size);
			if (FillHorizontal)
			{
				size.X = vector.X;
			}
			if (FillVertical)
			{
				size.Y = vector.Y;
			}
			if (vector2 != size)
			{
				SetSize(size);
			}
		}
	}

	protected virtual UIAnchor GetMouseResizeDir()
	{
		UIAnchor uIAnchor = UIAnchor.None;
		Vector2 clientMousePosition = GetClientMousePosition();
		if (clientMousePosition.X >= HandleOffsetLeft && clientMousePosition.X <= HandleSizeLeft + HandleOffsetLeft)
		{
			uIAnchor |= UIAnchor.Left & AllowedResizeDirs;
		}
		if (clientMousePosition.X >= Size.X - HandleSizeRight)
		{
			uIAnchor |= UIAnchor.Right & AllowedResizeDirs;
		}
		if (clientMousePosition.Y >= HandleOffsetTop && clientMousePosition.Y <= HandleSizeTop + HandleOffsetTop)
		{
			uIAnchor |= UIAnchor.Top & AllowedResizeDirs;
		}
		if (clientMousePosition.Y >= Size.Y - HandleSizeBottom)
		{
			uIAnchor |= UIAnchor.Bottom & AllowedResizeDirs;
		}
		return uIAnchor;
	}

	public virtual void UserResized()
	{
		if (OnUserResized != null)
		{
			OnUserResized(this);
		}
	}

	public void SaveSizeState()
	{
		if (SizeState != null)
		{
			SizeState.Set(Size.XY());
		}
	}

	public void LoadSizeState(Setting sizeState, bool loadWidth, bool loadHeight)
	{
		SizeState = sizeState;
		if (SizeState != null)
		{
			Vector2 vector = SizeState.GetVector2();
			SetSize(new Vector3(loadWidth ? vector.X : Size.X, loadHeight ? vector.Y : Size.Y, Size.Z));
		}
	}

	public void LoadSizeState(string settingID, bool loadWidth, bool loadHeight)
	{
		Setting sizeState = Settings.Register(settingID, SettingType.Vector2, Size.XY());
		LoadSizeState(sizeState, loadWidth, loadHeight);
	}
}
