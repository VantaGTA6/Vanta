using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Shaders;

namespace Vanta.Core.UI;

public class UICanvas : SceneView
{
	public Level Level;

	public Texture Texture;

	public Mesh OverlayMesh;

	public Entity OverlayEntity;

	public UIEntity ControlEntity;

	public UIControl Control;

	public float ControlScaling = 1f;

	public float ControlScalingInv = 1f;

	public float ElapsedTime;

	public double CurrentTime;

	public float Alpha = 1f;

	public Vector2 MousePosition;

	public Vector2 MouseDelta;

	public Vector2 MouseDragStart;

	public Vector2 MouseDragDelta;

	public Vector3 ControlDragStart;

	public List<UIControl> HoveredControls = new List<UIControl>();

	public UIControl FocusedControl;

	public UIControl PressedControl;

	public UIControl DraggedControl;

	public InputKeys KeyModifiers;

	public List<SceneView> AdditionalViews = new List<SceneView>();

	public ConcurrentQueue<Action> InvokeActions = new ConcurrentQueue<Action>();

	public UIToolTip AutoToolTip;

	public UICanvas(UIScene scene)
	{
		Scene = scene;
		RenderEveryFrame = true;
		Params.Type = SceneViewType.Texture;
		Params.Shading = SceneViewShading.Forward;
		Params.LodLevel = 0;
		Params.Order = 10000;
		Params.Width = 1920;
		Params.Height = 1080;
		Params.SampleCount = -1;
		Params.SampleQuality = -1;
		Level = new Level("UI Level");
		LocalProjection.Level = Level;
		Texture = new Texture
		{
			SourceView = this,
			Sampler = TextureSampler.PointClamp
		};
		OverlayMesh = OverlayShader.CreateFullScreenQuad(Texture, Alpha);
		OverlayEntity = new Entity(OverlayMesh);
		ControlScaling = UIScene.ScalingSetting.GetFloat();
		ControlScalingInv = 1f / ControlScaling;
		ControlEntity = new UIEntity(this);
		Control = new UIControl();
		Control.Canvas = this;
		Control.SetDesignSize(1920f, 1080f);
		Control.SortChildrenByOrder = true;
		AutoToolTip = new UIToolTip();
	}

	public override bool Update()
	{
		AdditionalViews.Clear();
		Action result;
		while (InvokeActions.TryDequeue(out result))
		{
			result();
		}
		Control.Update();
		Projections.Clear();
		Projections.Add(LocalProjection);
		LocalProjection.Entities.Clear();
		LocalProjection.Entities.Add(ControlEntity);
		return true;
	}

	public override bool RenderThreadSync()
	{
		Control.RecurseUpdateChildrenArr();
		Control.RenderThreadSync();
		OverlayMesh.ShaderInputs.SetFloat(691835170u, Alpha);
		return true;
	}

	public void SetSize(int w, int h)
	{
		if (Params.Width != w || Params.Height != h)
		{
			Params.Width = w;
			Params.Height = h;
			float num = (float)w * ControlScalingInv;
			float num2 = (float)h * ControlScalingInv;
			ref SceneViewProjectionParams reference = ref LocalProjection.Params;
			reference.ViewMatrix = Matrix4x4.Identity;
			reference.ViewInvMatrix = Matrix4x4.Identity;
			reference.ProjMatrix = Matrix4x4.CreateOrthographicOffCenter(0f, num, num2, 0f, -1000f, 1000f);
			reference.ProjInvMatrix = Matrix4x4Ext.Invert(in reference.ProjMatrix);
			reference.ViewProjMatrix = reference.ProjMatrix;
			reference.ViewProjInvMatrix = reference.ProjInvMatrix;
			reference.Position = Vector3.Zero;
			Control.SetSize(new Vector3(num, num2, 0f));
		}
	}

	public void SetTime(float elapsed, double current)
	{
		ElapsedTime = elapsed;
		CurrentTime = current;
	}

	public void ProcessInputs(InputManager input)
	{
		Vector2 vector = new Vector2(input.MouseX, input.MouseY) * ControlScalingInv;
		_ = vector != MousePosition;
		bool flag = input.IsButtonPressed("UIClick");
		bool flag2 = input.IsButtonJustPressed("UIClick");
		bool flag3 = input.IsButtonJustReleased("UIClick");
		bool mouseCursorVisible = input.MouseCursorVisible;
		MouseDelta = vector - MousePosition;
		MousePosition = vector;
		KeyModifiers = input.KeyModifiers;
		if (input.IsButtonJustPressed("ToggleUI"))
		{
			Control.Visible = !Control.Visible;
		}
		for (int i = 0; i < HoveredControls.Count; i++)
		{
			HoveredControls[i].Hovered = false;
		}
		HoveredControls.Clear();
		Ray ray = new Ray(new Vector3(MousePosition, -10f), Vector3.UnitZ);
		RecurseHoverCheck(Control, in ray);
		if (PressedControl != null)
		{
			PressedControl.Pressed = PressedControl.Hovered;
		}
		AutoToolTip.AutoToolTipUpdate(this);
		if (mouseCursorVisible)
		{
			if (!flag)
			{
				for (int j = 0; j < HoveredControls.Count; j++)
				{
					UIControl uIControl = HoveredControls[j];
					if (uIControl.CanFocus || uIControl.CanDrag)
					{
						input.MouseControlDisableThisFrame = true;
						break;
					}
				}
			}
			if (FocusedControl != null && FocusedControl.CaptureKeyStrokes)
			{
				input.KeyControlDisableThisFrame = true;
				for (int k = 0; k < input.KeyStrokes.Count; k++)
				{
					FocusedControl.KeyStroke(input.KeyStrokes[k]);
				}
			}
			if (flag2)
			{
				TryFocusHovered(allowreset: true);
				SetPressed(FocusedControl);
				BeginDrag();
				FocusedControl?.MouseDown(0, input.MouseClickCount);
			}
			if (flag3)
			{
				FocusedControl?.MouseUp(0, input.MouseClickCount);
				if (PressedControl != null && PressedControl.Hovered)
				{
					PressedControl.Click(0);
				}
				SetPressed(null);
				EndDrag();
			}
		}
		if (input.IsButtonJustPressed("UIActivate"))
		{
			SetPressed(FocusedControl);
		}
		if (input.IsButtonJustReleased("UIActivate"))
		{
			PressedControl?.Click(0);
			SetPressed(null);
		}
		if (input.IsButtonJustPressed("UISecondary") && mouseCursorVisible)
		{
			TryFocusHovered(allowreset: true);
			FocusedControl?.MouseDown(1, input.MouseClickCount);
		}
		if (input.IsButtonJustReleased("UISecondary") && mouseCursorVisible)
		{
			if (PressedControl != null && PressedControl.Hovered)
			{
				PressedControl.Click(1);
			}
			FocusedControl?.MouseUp(1, input.MouseClickCount);
		}
		if (input.IsButtonJustPressed("UILeft"))
		{
			TryFocusChange(-Vector2.UnitX);
		}
		if (input.IsButtonJustPressed("UIRight"))
		{
			TryFocusChange(Vector2.UnitX);
		}
		if (input.IsButtonJustPressed("UIDown"))
		{
			TryFocusChange(Vector2.UnitY);
		}
		if (input.IsButtonJustPressed("UIUp"))
		{
			TryFocusChange(-Vector2.UnitY);
		}
		if (input.IsButtonJustPressed("UICancel"))
		{
			SetFocus(null);
		}
		float num = InputManager.MouseWheelSensitivity.GetFloat() / 12f;
		float analogState = input.GetAnalogState("UIScrollUp");
		float analogState2 = input.GetAnalogState("UIScrollDown");
		float num2 = analogState - analogState2 + (float)input.MouseControlDisabledWheelDelta * num;
		if (num2 != 0f)
		{
			UIControl uIControl2 = null;
			for (int l = 0; l < HoveredControls.Count; l++)
			{
				UIControl uIControl3 = HoveredControls[l];
				if (uIControl3.CanScroll || (uIControl3.CanScrollWhenFocused && uIControl3.Focused))
				{
					uIControl2 = uIControl3;
				}
			}
			uIControl2?.Scroll(num2);
		}
		if (DraggedControl != null)
		{
			MouseDragDelta = MousePosition - MouseDragStart;
			Vector3 vector2 = ControlDragStart + new Vector3(MouseDragDelta, 0f);
			Vector3 vector3 = vector2 + DraggedControl.Size;
			Vector3 vector4 = ((DraggedControl.Parent != null) ? DraggedControl.Parent.Size : DraggedControl.Size);
			if (!DraggedControl.DragNoLimit)
			{
				if (vector2.X < 0f)
				{
					vector2.X = 0f;
				}
				if (vector2.Y < 0f)
				{
					vector2.Y = 0f;
				}
				if (vector3.X > vector4.X)
				{
					vector2.X = vector4.X - DraggedControl.Size.X;
				}
				if (vector3.Y > vector4.Y)
				{
					vector2.Y = vector4.Y - DraggedControl.Size.Y;
				}
			}
			DraggedControl.DragPosition = vector2;
			DraggedControl.DragContinue();
			if (DraggedControl.DragImmediate)
			{
				DraggedControl.DragPositionUpdate();
			}
			input.MouseControlDisableThisFrame = true;
			input.SetMouseCursorTypeThisFrame(DraggedControl.MouseCursor);
		}
		else
		{
			if (flag)
			{
				return;
			}
			InputMouseCursor inputMouseCursor = InputMouseCursor.Default;
			for (int m = 0; m < HoveredControls.Count; m++)
			{
				UIControl uIControl4 = HoveredControls[m];
				if (uIControl4.CanFocus || uIControl4.MouseCursor != InputMouseCursor.Default)
				{
					inputMouseCursor = uIControl4.MouseCursor;
				}
			}
			if (inputMouseCursor != InputMouseCursor.Default)
			{
				input.SetMouseCursorTypeThisFrame(inputMouseCursor);
			}
		}
	}

	public void SetPressed(UIControl c)
	{
		if (PressedControl != c)
		{
			if (PressedControl != null)
			{
				PressedControl.Pressed = false;
			}
			if (c != null)
			{
				c.Pressed = true;
			}
			PressedControl = c;
		}
	}

	public void SetFocus(UIControl c)
	{
		if (FocusedControl != c)
		{
			if (FocusedControl != null)
			{
				FocusedControl.SetFocusedBubble(focused: false);
			}
			c?.SetFocusedBubble(focused: true);
			FocusedControl = c;
		}
	}

	private void TryFocusHovered(bool allowreset)
	{
		UIControl uIControl = null;
		for (int i = 0; i < HoveredControls.Count; i++)
		{
			UIControl uIControl2 = HoveredControls[i];
			if (uIControl2.CanFocus)
			{
				uIControl = uIControl2;
			}
		}
		if ((uIControl != null) | allowreset)
		{
			SetFocus(uIControl);
		}
	}

	private void TryFocusChange(Vector2 dir)
	{
		List<UIControl> list = FocusedControl?.Parent?.Children;
		if (list == null)
		{
			return;
		}
		Vector3 vector = FocusedControl.Position + FocusedControl.Size * 0.5f;
		float num = float.MaxValue;
		UIControl uIControl = null;
		for (int i = 0; i < list.Count; i++)
		{
			UIControl uIControl2 = list[i];
			if (uIControl2 == FocusedControl || !uIControl2.CanFocus || !uIControl2.Visible)
			{
				continue;
			}
			Vector2 vector2 = (uIControl2.Position + uIControl2.Size * 0.5f - vector).XY();
			float num2 = vector2.Length();
			if (!(num2 > num))
			{
				Vector2 value = vector2 / Math.Max(num2, 1E-05f);
				if (!(Vector2.Dot(dir, value) < 0.5f))
				{
					num = num2;
					uIControl = uIControl2;
				}
			}
		}
		if (uIControl != null)
		{
			SetFocus(uIControl);
		}
	}

	private void RecurseHoverCheck(UIControl c, in Ray ray)
	{
		if (!c.Visible)
		{
			return;
		}
		Vector3 v = ray.Position - c.Position;
		Vector3 position = (c.UseTransform ? c.TransformInv.MultiplyW(in v) : v);
		Vector3 direction = (c.UseTransform ? c.TransformInv.MultiplyRot(in ray.Direction).GetSafeNormal(default(Vector3)) : ray.Direction);
		Ray ray2 = new Ray(position, direction);
		BoundingBox box = new BoundingBox(Vector3.Zero, c.Size);
		c.Hovered = ray2.Intersects(ref box);
		if (c.Hovered)
		{
			HoveredControls.Add(c);
		}
		if ((c.Hovered || !c.ClipMouse) && c.Children != null)
		{
			for (int i = 0; i < c.Children.Count; i++)
			{
				RecurseHoverCheck(c.Children[i], in ray2);
			}
		}
	}

	private void BeginDrag()
	{
		MouseDragStart = MousePosition;
		MouseDragDelta = Vector2.Zero;
		if (PressedControl != null)
		{
			ControlDragStart = PressedControl.Position;
			DraggedControl = PressedControl;
			DraggedControl.Dragging = true;
			DraggedControl.DragPosition = ControlDragStart;
			DraggedControl.DragBegin();
		}
	}

	private void EndDrag()
	{
		if (DraggedControl != null)
		{
			DraggedControl.Dragging = false;
			DraggedControl.DragEnd();
			DraggedControl = null;
		}
	}

	public void RemoveLater(UIControl c)
	{
		if (c != null)
		{
			Invoke(() =>
			{
				c.Parent?.Remove(c);
			});
		}
	}

	public void Invoke(Action a)
	{
		if (a != null)
		{
			InvokeActions.Enqueue(a);
		}
	}
}
