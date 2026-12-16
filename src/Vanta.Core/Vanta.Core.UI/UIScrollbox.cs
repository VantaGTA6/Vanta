using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIScrollbox : UIControl
{
	public bool ScrollVertical = true;

	public bool ScrollHorizontal;

	public bool ScrollWheelEnabled = true;

	public bool ScrollDragEnabled;

	public bool ScrollDragNoLimit;

	public int ScrollDragMouseButton;

	public UIControl ContentArea;

	public UISlider ScrollBarV;

	public UISlider ScrollBarH;

	public float ScrollBarSize = 5f;

	public Vector2 ContentPadding;

	public bool ContentUpdateFlag;

	public bool ContentAutoResize = true;

	public bool ContentAutoCenter;

	public bool ContentUseDesignLayouts = true;

	public Vector2 ContentTargetPos;

	public float ScrollSmoothSpeed = 20f;

	public float MinSliderSizeFraction = 0.2f;

	private Vector2 ContentDragStart;

	private Vector2 ContentDragStartMouse;

	private bool ContentDragging;

	private Vector2 ContentTotalSize => ContentArea.Size.XY() + ContentPadding;

	public UIScrollbox(bool vertical = true, bool horizontal = false)
	{
		ScrollVertical = vertical;
		ScrollHorizontal = horizontal;
		CanFocus = true;
		CanScroll = true;
		ClipChildren = true;
		NeedsRenderSync = true;
		ContentArea = new UIControl();
		ContentArea.ClipMouse = false;
		ContentArea.SetDesignPosition(0f, 0f);
		ContentArea.OnScroll += ContentArea_OnScroll;
		Add(ContentArea);
		if (ScrollVertical)
		{
			ScrollBarV = new UISlider(vertical: true, buttons: false, showvalue: false);
			ScrollBarV.ReverseScroll = true;
			ScrollBarV.Value = 0f;
			ScrollBarV.SmallIncrement = 1f;
			ScrollBarV.LargeIncrement = 20f;
			ScrollBarV.ScrollIncrement = 20f;
			ScrollBarV.OnValueChanged += ScrollBarV_OnValueChanged;
			Add(ScrollBarV);
			ContentPadding.X = ScrollBarSize;
		}
		if (ScrollHorizontal)
		{
			ScrollBarH = new UISlider(vertical: false, buttons: false, showvalue: false);
			ScrollBarH.ReverseScroll = true;
			ScrollBarH.Value = 0f;
			ScrollBarH.SmallIncrement = 1f;
			ScrollBarH.LargeIncrement = 20f;
			ScrollBarH.ScrollIncrement = 20f;
			ScrollBarH.OnValueChanged += ScrollBarH_OnValueChanged;
			Add(ScrollBarH);
			ContentPadding.Y = ScrollBarSize;
		}
	}

	public void AddContent(UIControl control, bool resizeContent = false)
	{
		ContentArea.Add(control);
		if (resizeContent)
		{
			ResizeForChildren(forceContentResize: true);
		}
	}

	public void AddContent(IEnumerable<UIControl> controls, bool resizeContent = false)
	{
		ContentArea.Add(controls);
		if (resizeContent)
		{
			ResizeForChildren(forceContentResize: true);
		}
	}

	public void RemoveContent(UIControl control, bool resizeContent = false)
	{
		ContentArea.Remove(control);
		if (resizeContent)
		{
			ResizeForChildren(forceContentResize: true);
		}
	}

	public void RemoveContent(IEnumerable<UIControl> controls, bool resizeContent = false)
	{
		ContentArea.Remove(controls);
		if (resizeContent)
		{
			ResizeForChildren(forceContentResize: true);
		}
	}

	public void ClearContent()
	{
		ContentArea.ClearChildren();
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		if (ContentDragging)
		{
			Vector2 vector = ContentDragStart + Canvas.MousePosition;
			if (!ScrollDragNoLimit)
			{
				Vector2 vector2 = Vector2.Max(Vector2.Zero, ContentTotalSize - Size.XY());
				vector = Vector2.Min(vector, Vector2.Zero);
				vector = Vector2.Max(vector, -vector2);
			}
			UpdateContentPosition(vector, dontAnimate: true);
			UpdateScrollBarsFromContentPosition();
		}
		if (ContentUpdateFlag)
		{
			Vector2 contentTargetPos = ContentTargetPos;
			Vector2 value = ContentArea.DesignPosition.XY();
			float amount = FloatUtil.Saturate(ScrollSmoothSpeed * Canvas.ElapsedTime);
			Vector2 vector3 = Vector2.Lerp(value, contentTargetPos, amount);
			if ((vector3 - contentTargetPos).LengthSquared() < 1f)
			{
				vector3 = contentTargetPos;
			}
			ContentArea.SetDesignPosition(vector3.X, vector3.Y);
			ContentUpdateFlag = vector3 != contentTargetPos;
		}
	}

	public void UpdateScrollBars()
	{
		Vector2 vector = Size.XY();
		Vector2 vector2 = Vector2.Zero;
		Vector2 vector3 = Vector2.Max(Vector2.Zero, ContentTotalSize - vector);
		if (ScrollDragEnabled && ScrollDragNoLimit)
		{
			Vector2 vector4 = ContentArea.Position.XY();
			ContentArea.GetChildrenMinMax(out var min, out var _, ContentUseDesignLayouts);
			vector2 = Vector2.Min(vector2, -vector4);
			vector2 = Vector2.Min(vector2, min.XY());
			vector3 = Vector2.Max(vector3, -vector4);
			vector3 = Vector2.Max(vector3, vector2);
		}
		Vector2 value = Vector2.Max(vector3 - vector2, Vector2.Zero);
		Vector2 vector5 = (vector - Vector2.Min(value, vector * (1f - MinSliderSizeFraction))).Round();
		if (ScrollVertical)
		{
			ScrollBarV.Minimum = vector2.Y;
			ScrollBarV.Maximum = vector3.Y;
			ScrollBarV.SetSliderSize(ScrollBarSize, Size.Y, vector5.Y);
			ScrollBarV.SetDesignPosition(Size.X - ScrollBarSize, 0f);
			ScrollBarV.Visible = value.Y > 0f;
			if (!ScrollDragNoLimit)
			{
				if (ScrollBarV.Value < ScrollBarV.Minimum)
				{
					ScrollBarV.SetValue(ScrollBarV.Minimum);
				}
				if (ScrollBarV.Value > ScrollBarV.Maximum)
				{
					ScrollBarV.SetValue(ScrollBarV.Maximum);
				}
			}
		}
		if (!ScrollHorizontal)
		{
			return;
		}
		bool flag = ScrollVertical && value.Y > 0f;
		float length = Size.X - (flag ? ScrollBarSize : 0f);
		ScrollBarH.Minimum = vector2.X;
		ScrollBarH.Maximum = vector3.X;
		ScrollBarH.SetSliderSize(ScrollBarSize, length, vector5.X);
		ScrollBarH.SetDesignPosition(0f, Size.Y - ScrollBarSize);
		ScrollBarH.Visible = value.X > 0f;
		if (!ScrollDragNoLimit)
		{
			if (ScrollBarH.Value < ScrollBarH.Minimum)
			{
				ScrollBarH.SetValue(ScrollBarH.Minimum);
			}
			if (ScrollBarH.Value > ScrollBarH.Maximum)
			{
				ScrollBarH.SetValue(ScrollBarH.Maximum);
			}
		}
	}

	public void ResizeForChildren(bool forceContentResize = false, bool dontAnimate = false)
	{
		if (ContentAutoResize | forceContentResize)
		{
			ContentArea.ResizeToFitChildren(ContentUseDesignLayouts);
		}
		UpdateScrollBars();
		UpdateContentPosition(dontAnimate);
	}

	public override void AnchorChildren()
	{
		base.AnchorChildren();
		ResizeForChildren();
	}

	public void UpdateScrollBarsFromContentPosition()
	{
		Vector3 position = ContentArea.Position;
		if (ScrollVertical)
		{
			ScrollBarV.SetValue(0f - position.Y, raiseEvent: false);
		}
		if (ScrollHorizontal)
		{
			ScrollBarH.SetValue(0f - position.X, raiseEvent: false);
		}
		UpdateScrollBars();
	}

	public void UpdateContentPosition(bool dontAnimate = false)
	{
		Vector2 zero = Vector2.Zero;
		if (ScrollVertical)
		{
			if (ScrollBarV.Visible)
			{
				zero.Y = 0f - ScrollBarV.Value;
			}
			else if (ContentAutoCenter)
			{
				zero.Y = Size.Y * 0.5f - ContentArea.Size.Y * 0.5f;
			}
			else if (ScrollDragEnabled)
			{
				zero.Y = ContentArea.Position.Y;
			}
		}
		if (ScrollHorizontal)
		{
			if (ScrollBarH.Visible)
			{
				zero.X = 0f - ScrollBarH.Value;
			}
			else if (ContentAutoCenter)
			{
				zero.X = Size.X * 0.5f - ContentArea.Size.X * 0.5f;
			}
			else if (ScrollDragEnabled)
			{
				zero.X = ContentArea.Position.X;
			}
		}
		UpdateContentPosition(zero, dontAnimate);
	}

	public void UpdateContentPosition(Vector2 p, bool dontAnimate = false)
	{
		ContentTargetPos = (UseRounding ? p.Round() : p);
		if (dontAnimate)
		{
			ContentArea.SetDesignPosition(ContentTargetPos.X, ContentTargetPos.Y);
		}
		else
		{
			ContentUpdateFlag = true;
		}
	}

	public void ScrollIntoView(UIControl c)
	{
		if (c != null)
		{
			ScrollIntoView(c.Position.XY(), c.Position.XY() + c.Size.XY());
		}
	}

	public void ScrollIntoView(in Vector2 min, in Vector2 max)
	{
		Vector2 vector = Size.XY();
		Vector2 vector2 = min + ContentTargetPos;
		Vector2 vector3 = max + ContentTargetPos;
		Vector2 contentTargetPos = ContentTargetPos;
		if (ScrollVertical)
		{
			if (vector2.Y < 0f)
			{
				contentTargetPos.Y = 0f - min.Y;
			}
			else if (vector3.Y > vector.Y)
			{
				contentTargetPos.Y = vector.Y - max.Y;
			}
			if (contentTargetPos.Y != ContentTargetPos.Y)
			{
				ScrollBarV.SetValue(0f - contentTargetPos.Y);
			}
		}
		if (ScrollHorizontal)
		{
			if (vector2.X < 0f)
			{
				contentTargetPos.X = 0f - min.X;
			}
			else if (vector3.X > vector.X)
			{
				contentTargetPos.X = vector.X - max.X;
			}
			if (contentTargetPos.X != ContentTargetPos.X)
			{
				ScrollBarH.SetValue(0f - contentTargetPos.X);
			}
		}
	}

	public void ScrollToTop(bool animate = false)
	{
		if (animate)
		{
			ScrollIntoView(Vector2.Zero, Vector2.Zero);
			return;
		}
		UpdateContentPosition(Vector2.Zero, dontAnimate: true);
		UpdateScrollBarsFromContentPosition();
	}

	public override void Scroll(float value)
	{
		base.Scroll(value);
		if (ScrollWheelEnabled)
		{
			bool flag = (Canvas.KeyModifiers & InputKeys.Shift) != 0;
			if (ScrollVertical && !flag)
			{
				ScrollBarV.SliderTrack.Scroll(value);
			}
			else if (ScrollHorizontal)
			{
				ScrollBarH.SliderTrack.Scroll(value);
			}
		}
	}

	private void ScrollBarV_OnValueChanged(float value)
	{
		UpdateContentPosition();
	}

	private void ScrollBarH_OnValueChanged(float value)
	{
		UpdateContentPosition();
	}

	public void SetScrollIncrements(float i)
	{
		if (ScrollVertical)
		{
			ScrollBarV.LargeIncrement = i;
			ScrollBarV.ScrollIncrement = i;
		}
		if (ScrollHorizontal)
		{
			ScrollBarH.LargeIncrement = i;
			ScrollBarH.ScrollIncrement = i;
		}
	}

	private void ContentArea_OnScroll(UIControl control, float value)
	{
		Scroll(value);
	}

	public override void MouseDown(int button, int clicks)
	{
		base.MouseDown(button, clicks);
		if (ScrollDragEnabled && ScrollDragMouseButton == button)
		{
			ContentDragging = true;
			ContentDragStartMouse = Canvas.MousePosition;
			ContentDragStart = ContentArea.Position.XY() - ContentDragStartMouse;
		}
	}

	public override void MouseUp(int button, int clicks)
	{
		base.MouseUp(button, clicks);
		if (ScrollDragEnabled && ScrollDragMouseButton == button)
		{
			ContentDragging = false;
			UpdateScrollBars();
		}
	}

	public Vector2 GetContentDragDelta()
	{
		if (!ScrollDragEnabled)
		{
			return Vector2.Zero;
		}
		return Canvas.MousePosition - ContentDragStartMouse;
	}

	public Vector2 GetContentPosition(in Vector2 outerPos)
	{
		return outerPos - ContentArea.Position.XY();
	}
}
