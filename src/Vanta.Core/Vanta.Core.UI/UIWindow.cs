using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIWindow : UISizebox
{
	public class WindowAnimation : UIAnim
	{
		public UIWindow Window;

		public bool Close;

		public bool Closed;

		public bool Maximise;

		public bool Minimise;

		public bool MinRestore;

		public bool MaxRestore;

		public bool BarShift;

		public Vector3 MaximiseStartPos;

		public Vector3 MaximiseStartSize;

		public Vector3 MinimiseStartPos;

		public Vector3 MinimiseStartSize;

		public Vector3 MinimisePos;

		public Vector3 BarShiftPos;

		public List<UIWindow> MinimisedList;

		public float FocusAnimSpeed = 5f;

		public float FocusAnimVal;

		public float FocusOnAlpha = 1f;

		public float FocusOffAlpha = 0.8f;

		public float HoverAnimSpeed = 5f;

		public float HoverAnimVal;

		public float HoverOnAlphaAdd = 0.1f;

		public bool IsActive
		{
			get
			{
				if (!Close && !Maximise && !Minimise && !MinRestore && !MaxRestore)
				{
					return BarShift;
				}
				return true;
			}
		}

		public WindowAnimation(UIWindow window, float speed = 5f)
			: base(window, speed)
		{
			Window = window;
		}

		public override void Update()
		{
			FocusAnimVal = CalcNewValue(Window.Focused, FocusAnimVal, FocusAnimSpeed);
			HoverAnimVal = CalcNewValue(Window.Hovered, HoverAnimVal, HoverAnimSpeed);
			Window.Alpha = FloatUtil.Saturate(FloatUtil.Lerp(FocusOffAlpha, FocusOnAlpha, FocusAnimVal) + HoverOnAlphaAdd * HoverAnimVal);
			if (Close)
			{
				CloseProc();
			}
			else if (Maximise)
			{
				MaximiseProc();
			}
			else if (Minimise)
			{
				MinimiseProc();
			}
			else if (MinRestore)
			{
				MinRestoreProc();
			}
			else if (MaxRestore)
			{
				MaxRestoreProc();
			}
			else if (BarShift)
			{
				BarShiftProc();
			}
		}

		private void CloseProc()
		{
			UpdateValue(input: true);
			Window.Alpha *= FloatUtil.Saturate(1f - Value);
			if (Value >= 1f && !Closed)
			{
				Value = 0f;
				Close = false;
				Closed = true;
				Window.Canvas?.RemoveLater(Window);
			}
		}

		private void MaximiseProc()
		{
			UpdateValue(input: true);
			Vector3 maximiseStartPos = MaximiseStartPos;
			Vector3 maximiseStartSize = MaximiseStartSize;
			Vector3 zero = Vector3.Zero;
			Vector3 maximiseSize = GetMaximiseSize();
			Vector3 position = Vector3.Lerp(maximiseStartPos, zero, Value);
			Vector3 size = Vector3.Lerp(maximiseStartSize, maximiseSize, Value);
			Window.SetPosition(position);
			Window.SetSize(size);
			if (Value >= 1f)
			{
				Value = 0f;
				Maximise = false;
				Window.Maximised = true;
			}
		}

		private void MinimiseProc()
		{
			UpdateValue(input: true);
			Vector3 minimiseStartPos = MinimiseStartPos;
			Vector3 minimiseStartSize = MinimiseStartSize;
			Vector3 minimisePos = GetMinimisePos();
			Vector3 minimiseSize = GetMinimiseSize();
			Vector3 position = Vector3.Lerp(minimiseStartPos, minimisePos, Value);
			Vector3 size = Vector3.Lerp(minimiseStartSize, minimiseSize, Value);
			MinimisePos = minimisePos;
			Window.Position = position;
			Window.Size = size;
			float num = size.X - Window.BorderWidth * 2f - 16f;
			if (Value >= 1f)
			{
				Value = 0f;
				Minimise = false;
				Window.Minimised = true;
				Window.CloseButton.Visible = false;
				Window.SetPosition(minimisePos);
				num += 16f;
			}
			Window.TitleText.SetDesignSize(num, Window.TitleHeight);
		}

		private void MinRestoreProc()
		{
			UpdateValue(input: true);
			Window.CloseButton.Visible = true;
			Vector3 minimisePos = MinimisePos;
			Vector3 minimiseSize = GetMinimiseSize();
			Vector3 minimiseStartPos = MinimiseStartPos;
			Vector3 minimiseStartSize = MinimiseStartSize;
			Vector3 position = Vector3.Lerp(minimisePos, minimiseStartPos, Value);
			Vector3 size = Vector3.Lerp(minimiseSize, minimiseStartSize, Value);
			Window.Position = position;
			Window.Size = size;
			float num = size.X - Window.BorderWidth * 2f;
			if (Value >= 1f)
			{
				Value = 0f;
				MinRestore = false;
				Window.Minimised = false;
				Window.SetPosition(minimiseStartPos);
				Window.SetSize(minimiseStartSize);
				num -= 16f;
				AdjustAllMinimisedWindows();
			}
			Window.TitleText.SetDesignSize(num, Window.TitleHeight);
		}

		private void MaxRestoreProc()
		{
			UpdateValue(input: true);
			Window.CloseButton.Visible = true;
			Vector3 zero = Vector3.Zero;
			Vector3 maximiseSize = GetMaximiseSize();
			Vector3 maximiseStartPos = MaximiseStartPos;
			Vector3 maximiseStartSize = MaximiseStartSize;
			Vector3 position = Vector3.Lerp(zero, maximiseStartPos, Value);
			Vector3 size = Vector3.Lerp(maximiseSize, maximiseStartSize, Value);
			Window.SetPosition(position);
			Window.SetSize(size);
			if (Value >= 1f)
			{
				Value = 0f;
				MaxRestore = false;
				Window.Maximised = false;
			}
		}

		private void BarShiftProc()
		{
			UpdateValue(input: true);
			Vector3 position = Vector3.Lerp(MinimisePos, BarShiftPos, Value);
			Window.Position = position;
			if (Value >= 1f)
			{
				Value = 0f;
				BarShift = false;
				MinimisePos = BarShiftPos;
			}
		}

		private Vector3 GetMinimisePos()
		{
			List<UIControl> list = Window?.Parent?.Children;
			if (list == null)
			{
				return Vector3.Zero;
			}
			Vector3 size = Window.Parent.Size;
			Vector3 vector = GetMinimiseSize() + new Vector3(1f, 1f, 0f);
			int num = 0;
			foreach (UIControl item in list)
			{
				if (item is UIWindow { Minimised: not false })
				{
					num++;
				}
			}
			int num2 = Math.Max(1, (int)((size.X - vector.X) / vector.X));
			float x = (float)(num % num2) * vector.X;
			float y = (float)(num / num2) * vector.Y;
			return new Vector3(x, y, 0f);
		}

		private Vector3 GetMinimiseSize()
		{
			return new Vector3(100f, Window.TitleHeight + Window.BorderWidth, 0f);
		}

		private Vector3 GetMaximiseSize()
		{
			if (Window == null)
			{
				return new Vector3(100f, 100f, 0f);
			}
			return Window.Parent?.Size ?? Window.Size;
		}

		private void AdjustAllMinimisedWindows()
		{
			List<UIControl> list = Window?.Parent?.Children;
			if (list == null)
			{
				return;
			}
			if (MinimisedList == null)
			{
				MinimisedList = new List<UIWindow>();
			}
			foreach (UIControl item in list)
			{
				if (item is UIWindow { Minimised: not false } uIWindow)
				{
					MinimisedList.Add(uIWindow);
				}
			}
			MinimisedList.Sort((UIWindow a, UIWindow b) => (a.Position.Y != b.Position.Y) ? a.Position.Y.CompareTo(b.Position.Y) : a.Position.X.CompareTo(b.Position.X));
			Vector3 size = Window.Parent.Size;
			Vector3 vector = GetMinimiseSize() + new Vector3(1f, 1f, 0f);
			int num = Math.Max(1, (int)((size.X - vector.X) / vector.X));
			for (int num2 = 0; num2 < MinimisedList.Count; num2++)
			{
				float x = (float)(num2 % num) * vector.X;
				float y = (float)(num2 / num) * vector.Y;
				Vector3 barShiftPos = new Vector3(x, y, 0f);
				WindowAnimation windowAnim = MinimisedList[num2].WindowAnim;
				windowAnim.BarShiftPos = barShiftPos;
				windowAnim.BarShift = true;
			}
			MinimisedList.Clear();
		}
	}

	public UIText TitleText;

	public UIControl ContentArea;

	public UIButton CloseButton;

	public float BorderWidth = 3f;

	public float TitleHeight = 20f;

	public bool MinimiseOnClose = true;

	public bool Minimised;

	public bool Maximised;

	public WindowAnimation WindowAnim;

	public static Setting WindowColourSetting = Settings.Register("UI.WindowColour", SettingType.Vector4, new Vector4(1f, 1f, 1f, 0.9f), requireRestart: true);

	public UIWindow(string title, float w = 400f, float h = 450f, bool canClose = true, bool minimiseOnClose = true)
	{
		float num = BorderWidth * 2f;
		SetDesignSize(w, h);
		DrawBacking = true;
		BackColour = new ColourF(WindowColourSetting.GetVector4());
		ForeColour = ColourF.Black;
		BringToFrontOnFocus = true;
		ClipChildren = true;
		MinimiseOnClose = minimiseOnClose;
		HandleSizeTop = BorderWidth;
		TitleText = new UIText(title);
		TitleText.SetDesignPosition(BorderWidth, 2f);
		TitleText.SetDesignSize(w - num - (float)(canClose ? 16 : 0), TitleHeight);
		TitleText.ForeColour = ColourF.Black;
		TitleText.ClipChildren = true;
		TitleText.TextAlign = UITextAlign.Left;
		TitleText.TextThresholds = new Vector2(0.3f, 0.7f);
		TitleText.Text = title;
		TitleText.Font = UIFont.SmallFont;
		TitleText.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		Add(TitleText);
		ContentArea = new UIControl();
		ContentArea.SetDesignPosition(BorderWidth, BorderWidth + TitleHeight);
		ContentArea.SetDesignSize(w - num, h - num - TitleHeight);
		ContentArea.Anchor = UIAnchor.All;
		ContentArea.BackColour = new ColourF(0f, 0f, 0f, 0.75f);
		ContentArea.DrawBacking = true;
		ContentArea.ClipChildren = true;
		Add(ContentArea);
		if (canClose)
		{
			float num2 = BorderWidth + 1f;
			CloseButton = new UIButton(MinimiseOnClose ? UIIcons.MinimiseButton.Default : UIIcons.CloseButton.Default, UITextureMode.DistanceField);
			CloseButton.Anchor = UIAnchor.Right | UIAnchor.Top;
			CloseButton.SetDesignPosition(w - CloseButton.Size.X - num2, num2);
			CloseButton.ClickAnimColour.OffColour = new ColourF(0f, 0f, 0f, 0.5f);
			CloseButton.ClickAnimColour.OnColour = new ColourF(0f, 0f, 0f, 0.7f);
			CloseButton.OnClick += CloseButton_OnClick;
			Add(CloseButton);
		}
		WindowAnim = new WindowAnimation(this);
		SetAnims(WindowAnim);
	}

	public void AddContent(UIControl control)
	{
		ContentArea.Add(control);
	}

	public void AddContent(IEnumerable<UIControl> controls)
	{
		ContentArea.Add(controls);
	}

	public void RemoveContent(UIControl control)
	{
		ContentArea.Remove(control);
	}

	public void RemoveContent(IEnumerable<UIControl> controls)
	{
		ContentArea.Remove(controls);
	}

	public void ClearContent()
	{
		ContentArea.ClearChildren();
	}

	public override void AnchorChildren()
	{
		if (!Minimised && (WindowAnim == null || !WindowAnim.Minimise))
		{
			base.AnchorChildren();
		}
	}

	public override void MouseDown(int button, int clicks)
	{
		base.MouseDown(button, clicks);
		if (clicks != 2)
		{
			return;
		}
		UIControl parent = Parent;
		if (parent == null)
		{
			return;
		}
		Vector3 size = parent.Size;
		Vector3 maximumSize = MaximumSize;
		if (size.X > maximumSize.X || size.Y > maximumSize.Y)
		{
			return;
		}
		Vector2 clientMousePosition = GetClientMousePosition();
		if (!(clientMousePosition.X <= HandleSizeLeft) && !(clientMousePosition.X >= Size.X - HandleSizeRight) && !(clientMousePosition.Y <= HandleSizeTop) && !(clientMousePosition.Y >= TitleHeight) && !Minimised && !WindowAnim.Minimise && !WindowAnim.MinRestore)
		{
			if (Maximised || WindowAnim.Maximise || WindowAnim.MaxRestore)
			{
				WindowAnim.MaxRestore = true;
				return;
			}
			WindowAnim.MaximiseStartPos = Position;
			WindowAnim.MaximiseStartSize = Size;
			WindowAnim.Maximise = true;
		}
	}

	public override void DragBegin()
	{
		if (Minimised || WindowAnim.Minimise || WindowAnim.MinRestore)
		{
			WindowAnim.MinRestore = true;
			Dragging = false;
		}
		else if (Maximised || WindowAnim.Maximise || WindowAnim.MaxRestore)
		{
			Dragging = false;
		}
		else
		{
			base.DragBegin();
		}
	}

	public override void DragEnd()
	{
		if (!Minimised && !Maximised)
		{
			base.DragEnd();
		}
	}

	public override void RenderThreadSync()
	{
		ResizeSyncBlocker = Minimised || Maximised;
		base.RenderThreadSync();
		if (WindowAnim.IsActive || Minimised || Resizing != UIAnchor.None)
		{
			return;
		}
		if (Maximised)
		{
			Vector3 vector = ((Parent != null) ? Parent.Size : new Vector3(1920f, 1080f, 1f));
			if (Size != vector)
			{
				SetSize(vector);
			}
		}
		else
		{
			TryFillParentIfRequired();
		}
	}

	public void Show(UIControl parent, bool focus = false)
	{
		if (parent != null && Parent == null)
		{
			WindowAnim.Close = false;
			WindowAnim.Closed = false;
			parent.Add(this);
			if (focus)
			{
				Focus();
			}
		}
	}

	public void Close(bool animate = true)
	{
		if (!Minimised && !WindowAnim.Minimise && !WindowAnim.MinRestore && !WindowAnim.MaxRestore && !WindowAnim.Close)
		{
			if (!animate)
			{
				WindowAnim.Value = 1f;
			}
			WindowAnim.MinimiseStartPos = Position;
			WindowAnim.MinimiseStartSize = Size;
			if (MinimiseOnClose)
			{
				WindowAnim.Minimise = true;
			}
			else
			{
				WindowAnim.Close = true;
			}
		}
	}

	public void Minimise(bool animate = true)
	{
		if (!Minimised && !WindowAnim.Minimise && !WindowAnim.MinRestore && !WindowAnim.MaxRestore && !WindowAnim.Close)
		{
			if (!animate)
			{
				WindowAnim.Value = 1f;
			}
			WindowAnim.MinimiseStartPos = Position;
			WindowAnim.MinimiseStartSize = Size;
			WindowAnim.Minimise = true;
		}
	}

	public void Maximise(bool animate = true)
	{
		if (!Maximised && !WindowAnim.Maximise && !WindowAnim.MinRestore && !WindowAnim.MaxRestore && !WindowAnim.Close)
		{
			if (!animate)
			{
				WindowAnim.Value = 1f;
			}
			WindowAnim.MaximiseStartPos = Position;
			WindowAnim.MaximiseStartSize = Size;
			WindowAnim.Maximise = true;
		}
	}

	public void SetTitle(string title)
	{
		TitleText?.SetText(title);
	}

	private void CloseButton_OnClick(UIControl control, int button)
	{
		Close();
	}
}
