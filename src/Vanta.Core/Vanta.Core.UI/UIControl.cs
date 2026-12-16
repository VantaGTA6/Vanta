using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIControl
{
	public delegate void UIControlEventHandler(UIControl control);

	public delegate void UIControlMouseHandler(UIControl control, int button, int clicks);

	public delegate void UIControlClickHandler(UIControl control, int button);

	public delegate void UIControlScrollHandler(UIControl control, float value);

	public delegate void UIControlKeyHandler(UIControl control, in InputKeyStroke key);

	public UICanvas Canvas;

	public UIControl Parent;

	public List<UIControl> Children;

	public UIControl[] ChildrenArr;

	public UIControl[] KeepCachedArr;

	public Matrix4x4 Transform = Matrix4x4.Identity;

	public Matrix4x4 TransformInv = Matrix4x4.Identity;

	public bool UseTransform;

	public Vector3 Position;

	public Vector3 Size;

	public Vector3 DesignPosition;

	public Vector3 DesignSize;

	public bool DesignSizeOverrideX;

	public bool DesignSizeOverrideY;

	public UIAnchor Anchor;

	public bool ClipChildren;

	public bool ClipMouse = true;

	public bool UseRounding = true;

	public UITextureMode TextureMode;

	public Texture Texture;

	public Vector4 TextureUVOffsetScale = new Vector4(0f, 0f, 1f, 1f);

	public Vector2 TextureThreshMinMax = new Vector2(0.4f, 0.6f);

	public ColourF ForeColour;

	public ColourF BackColour;

	public ColourF GradColourX;

	public ColourF GradColourY;

	public bool NeedsChildrenArrUpdate;

	public bool NeedsChildChildrenArrUpdate;

	public bool NeedsUpdate;

	public bool NeedsRenderSync;

	public bool DrawBacking;

	public bool Visible = true;

	public bool Hovered;

	public bool Pressed;

	public bool Focused;

	public bool CanFocus;

	public bool CanScroll;

	public bool CanScrollWhenFocused;

	public bool BringToFrontOnFocus;

	public Vector3 Offset;

	public float Alpha = 1f;

	public UIAnim[] Anims;

	public bool CanDrag;

	public bool Dragging;

	public bool DragNoLimit;

	public bool DragImmediate;

	public Vector3 DragPosition;

	public InputMouseCursor MouseCursor;

	public bool CaptureKeyStrokes;

	public bool Loaded;

	public bool SortChildrenByOrder;

	public int SortOrder;

	public object Tag;

	public string ID;

	public Mesh Mesh;

	public event UIControlEventHandler OnLoad;

	public event UIControlMouseHandler OnMouseDown;

	public event UIControlMouseHandler OnMouseUp;

	public event UIControlClickHandler OnClick;

	public event UIControlScrollHandler OnScroll;

	public event UIControlEventHandler OnDragBegin;

	public event UIControlEventHandler OnDragContinue;

	public event UIControlEventHandler OnDragEnd;

	public event UIControlKeyHandler OnKeyStroke;

	public event UIControlEventHandler OnAddedToParent;

	public event UIControlEventHandler OnRemovedFromParent;

	public UIControl()
	{
	}

	public UIControl(float w, float h, float x, float y)
	{
		SetDesignSize(w, h);
		SetDesignPosition(x, y);
	}

	public UIControl(float w, float h, float x, float y, ColourF colour)
	{
		SetDesignSize(w, h);
		SetDesignPosition(x, y);
		DrawBacking = true;
		BackColour = colour;
	}

	public void SetPosition(Vector3 position)
	{
		if (UseRounding)
		{
			position = position.Round();
		}
		if (Position != position)
		{
			Position = position;
		}
	}

	public void SetSize(Vector3 size)
	{
		if (UseRounding)
		{
			size = size.Round();
		}
		if (Size != size)
		{
			Size = size;
			AnchorChildren();
		}
	}

	public void SetDesignPosition(float x, float y, float z = -0.001f)
	{
		SetDesignPosition(new Vector3(x, y, z));
	}

	public void SetDesignPosition(Vector3 position)
	{
		if (UseRounding)
		{
			position = position.Round();
		}
		DesignPosition = position;
		Position = position;
	}

	public void SetDesignSize(float x, float y, float z = 0f)
	{
		SetDesignSize(new Vector3(x, y, z));
	}

	public void SetDesignSize(Vector3 size)
	{
		if (UseRounding)
		{
			size = size.Round();
		}
		DesignSize = size;
		SetSize(size);
	}

	public void SetTransform(in Matrix4x4 t)
	{
		Transform = t;
		TransformInv = Matrix4x4Ext.Invert(in t);
		UseTransform = true;
	}

	public void SetRotationRad(float angle, in Vector2 rotationCenter)
	{
		if (angle == 0f)
		{
			SetTransform(Matrix4x4.Identity);
			UseTransform = false;
			return;
		}
		Vector3 vector = new Vector3(rotationCenter, 0f);
		Matrix4x4 matrix4x = Matrix4x4.CreateTranslation(-vector);
		matrix4x *= Matrix4x4.CreateRotationZ(angle);
		SetTransform(matrix4x * Matrix4x4.CreateTranslation(vector));
	}

	public void SetRotationDeg(float angle, in Vector2 rotationCenter)
	{
		SetRotationRad(FloatUtil.DegToRad(angle), in rotationCenter);
	}

	public void SetNeedsChildrenArrUpdate()
	{
		if (!NeedsChildrenArrUpdate)
		{
			NeedsChildrenArrUpdate = true;
			Parent?.SetNeedsChildChildrenUpdate();
		}
	}

	public void SetNeedsChildChildrenUpdate()
	{
		if (!NeedsChildChildrenArrUpdate)
		{
			NeedsChildChildrenArrUpdate = true;
			UIControl parent = Parent;
			while (parent != null && !parent.NeedsChildChildrenArrUpdate)
			{
				parent.NeedsChildChildrenArrUpdate = true;
				parent = parent.Parent;
			}
		}
	}

	public void SetNeedsRenderSync(bool needsRenderSync)
	{
		NeedsRenderSync = needsRenderSync;
		if (needsRenderSync)
		{
			UIControl parent = Parent;
			while (parent != null && !parent.NeedsRenderSync)
			{
				parent.NeedsRenderSync = true;
				parent = parent.Parent;
			}
		}
	}

	public void SetNeedsUpdate(bool needsUpdate)
	{
		NeedsUpdate = needsUpdate;
		if (needsUpdate)
		{
			UIControl parent = Parent;
			while (parent != null && !parent.NeedsUpdate)
			{
				parent.NeedsUpdate = true;
				parent = parent.Parent;
			}
		}
	}

	public void SetAnims(params UIAnim[] anims)
	{
		Anims = anims;
		if (anims != null)
		{
			SetNeedsRenderSync(needsRenderSync: true);
		}
	}

	public void AddAnims(params UIAnim[] anims)
	{
		if (Anims == null)
		{
			SetAnims(anims);
			return;
		}
		UIAnim[] array = new UIAnim[Anims.Length + anims.Length];
		Array.Copy(Anims, array, Anims.Length);
		Array.Copy(anims, 0, array, Anims.Length, anims.Length);
		SetAnims(array);
	}

	public void SetFocusedBubble(bool focused)
	{
		Focused = focused;
		if (Parent != null)
		{
			Parent.SetFocusedBubble(focused);
		}
		if (Focused && BringToFrontOnFocus)
		{
			BringToFront();
		}
	}

	private void SetCanvas(UICanvas canvas)
	{
		Canvas = canvas;
		if (Children != null)
		{
			for (int i = 0; i < Children.Count; i++)
			{
				Children[i].SetCanvas(canvas);
			}
		}
		if (!Loaded)
		{
			Load();
			Loaded = true;
		}
	}

	public void Add(UIControl child)
	{
		if (child != null)
		{
			if (Children == null)
			{
				Children = new List<UIControl>();
			}
			child.Parent = this;
			child.SetCanvas(Canvas);
			AnchorChild(child);
			Children.Add(child);
			SetNeedsChildrenArrUpdate();
			if (child.NeedsChildrenArrUpdate || child.NeedsChildChildrenArrUpdate)
			{
				SetNeedsChildChildrenUpdate();
			}
			if (child.NeedsUpdate)
			{
				SetNeedsUpdate(needsUpdate: true);
			}
			if (child.NeedsRenderSync)
			{
				SetNeedsRenderSync(needsRenderSync: true);
			}
			if (child.OnAddedToParent != null)
			{
				child.OnAddedToParent(this);
			}
		}
	}

	public void Add(IEnumerable<UIControl> children)
	{
		if (children == null)
		{
			return;
		}
		foreach (UIControl child in children)
		{
			Add(child);
		}
	}

	public void Remove(UIControl child)
	{
		if (child != null && Children != null)
		{
			Children.Remove(child);
			child.Unload();
			child.Parent = null;
			SetNeedsChildrenArrUpdate();
			if (child.OnRemovedFromParent != null)
			{
				child.OnRemovedFromParent(this);
			}
		}
	}

	public void Remove(IEnumerable<UIControl> children)
	{
		if (children == null)
		{
			return;
		}
		foreach (UIControl child in children)
		{
			Remove(child);
		}
	}

	public void ClearChildren()
	{
		if (Children != null)
		{
			for (int i = 0; i < Children.Count; i++)
			{
				UIControl uIControl = Children[i];
				uIControl.Unload();
				uIControl.Parent = null;
			}
			Children.Clear();
			SetNeedsChildrenArrUpdate();
		}
	}

	public void RecurseUpdateChildrenArr()
	{
		if (NeedsChildrenArrUpdate)
		{
			if (SortChildrenByOrder && Children != null)
			{
				Children.Sort((UIControl a, UIControl b) => a.SortOrder.CompareTo(b.SortOrder));
			}
			ChildrenArr = ((Children != null && Children.Count > 0) ? Children.ToArray() : null);
			NeedsChildrenArrUpdate = false;
		}
		if (!NeedsChildChildrenArrUpdate)
		{
			return;
		}
		if (Children != null)
		{
			for (int num = 0; num < Children.Count; num++)
			{
				Children[num].RecurseUpdateChildrenArr();
			}
		}
		NeedsChildChildrenArrUpdate = false;
	}

	public Vector3 ClientToCanvas(in Vector3 p)
	{
		Vector3 v = p;
		for (UIControl uIControl = this; uIControl != null; uIControl = uIControl.Parent)
		{
			if (uIControl.UseTransform)
			{
				v = uIControl.Transform.MultiplyW(in v);
			}
			v += uIControl.Position;
		}
		return v;
	}

	public Vector3 CanvasToClient(in Vector3 p)
	{
		Vector3 p2 = p;
		if (Parent != null)
		{
			p2 = Parent.CanvasToClient(in p2);
		}
		p2 -= Position;
		if (UseTransform)
		{
			p2 = TransformInv.MultiplyW(in p2);
		}
		return p2;
	}

	public Vector2 GetClientMousePosition()
	{
		return CanvasToClient(new Vector3(Canvas?.MousePosition ?? Vector2.Zero, 0f)).XY();
	}

	public Vector2 GetClientPosition(in Vector2 pos)
	{
		return CanvasToClient(new Vector3(pos, 0f)).XY();
	}

	public Vector2 GetCanvasPosition(in Vector2 pos = default(Vector2))
	{
		return ClientToCanvas(new Vector3(pos, 0f)).XY();
	}

	public virtual void Update()
	{
		if (Children == null)
		{
			return;
		}
		for (int i = 0; i < Children.Count; i++)
		{
			UIControl uIControl = Children[i];
			if (uIControl.NeedsUpdate)
			{
				uIControl.Update();
			}
		}
	}

	public virtual void RenderThreadSync()
	{
		if (CanDrag && Dragging && !DragImmediate)
		{
			DragPositionUpdate();
		}
		if (Anims != null)
		{
			for (int i = 0; i < Anims.Length; i++)
			{
				Anims[i].Update();
			}
		}
		if (Children == null)
		{
			return;
		}
		for (int j = 0; j < Children.Count; j++)
		{
			UIControl uIControl = Children[j];
			if (uIControl.NeedsRenderSync)
			{
				uIControl.RenderThreadSync();
			}
		}
	}

	public virtual void Load()
	{
		if (OnLoad != null)
		{
			OnLoad(this);
		}
	}

	public virtual void Unload()
	{
		Canvas = null;
		if (Children != null)
		{
			for (int i = 0; i < Children.Count; i++)
			{
				Children[i].Unload();
			}
		}
	}

	public virtual void MouseDown(int button, int clicks)
	{
		if (OnMouseDown != null)
		{
			OnMouseDown(this, button, clicks);
		}
	}

	public virtual void MouseUp(int button, int clicks)
	{
		if (OnMouseUp != null)
		{
			OnMouseUp(this, button, clicks);
		}
	}

	public virtual void Click(int button)
	{
		if (OnClick != null)
		{
			OnClick(this, button);
		}
	}

	public virtual void Scroll(float value)
	{
		if (OnScroll != null)
		{
			OnScroll(this, value);
		}
	}

	public virtual void DragBegin()
	{
		if (OnDragBegin != null)
		{
			OnDragBegin(this);
		}
	}

	public virtual void DragContinue()
	{
		if (OnDragContinue != null)
		{
			OnDragContinue(this);
		}
	}

	public virtual void DragEnd()
	{
		if (OnDragEnd != null)
		{
			OnDragEnd(this);
		}
	}

	public virtual void KeyStroke(in InputKeyStroke key)
	{
		if (OnKeyStroke != null)
		{
			OnKeyStroke(this, in key);
		}
	}

	public virtual void AnchorChildren()
	{
		if (Children != null)
		{
			for (int i = 0; i < Children.Count; i++)
			{
				AnchorChild(Children[i]);
			}
		}
	}

	public virtual void AnchorChild(UIControl c)
	{
		UIAnchor anchor = c.Anchor;
		switch (anchor)
		{
		case UIAnchor.None:
			return;
		case UIAnchor.Manual:
			c.AnchorManually();
			return;
		}
		Vector3 designPosition = c.DesignPosition;
		Vector3 designSize = c.DesignSize;
		Vector3 position = designPosition;
		Vector3 size = designSize;
		if ((anchor & UIAnchor.Left) != 0)
		{
			if ((anchor & UIAnchor.Right) != 0)
			{
				size.X = designSize.X + (Size.X - DesignSize.X);
			}
			else if ((anchor & UIAnchor.RightFrac) != 0)
			{
				size.X = designSize.X * (Size.X / DesignSize.X);
			}
		}
		else if ((anchor & UIAnchor.LeftFrac) != 0)
		{
			position.X = designPosition.X * (Size.X / DesignSize.X);
			if (UseRounding)
			{
				position.X = MathF.Round(position.X);
			}
			if ((anchor & UIAnchor.Right) != 0)
			{
				size.X = Size.X - (DesignSize.X - (designPosition.X + designSize.X)) - position.X;
			}
			else if ((anchor & UIAnchor.RightFrac) != 0)
			{
				size.X = designSize.X * (Size.X / DesignSize.X);
			}
		}
		else if ((anchor & UIAnchor.Right) != 0)
		{
			position.X = designPosition.X + (Size.X - DesignSize.X);
		}
		else if ((anchor & UIAnchor.RightFrac) != 0)
		{
			position.X = (position.X + c.Size.X) * (Size.X / DesignSize.X) - c.Size.X;
		}
		else
		{
			position.X = designPosition.X + (Size.X - DesignSize.X) * 0.5f;
		}
		if ((anchor & UIAnchor.Top) != 0)
		{
			if ((anchor & UIAnchor.Bottom) != 0)
			{
				size.Y = designSize.Y + (Size.Y - DesignSize.Y);
			}
			else if ((anchor & UIAnchor.BottomFrac) != 0)
			{
				size.Y = designSize.Y * (Size.Y / DesignSize.Y);
			}
		}
		else if ((anchor & UIAnchor.TopFrac) != 0)
		{
			position.Y = designPosition.Y * (Size.Y / DesignSize.Y);
			if (UseRounding)
			{
				position.Y = MathF.Round(position.Y);
			}
			if ((anchor & UIAnchor.Bottom) != 0)
			{
				size.Y = Size.Y - (DesignSize.Y - (designPosition.Y + designSize.Y)) - position.Y;
			}
			else if ((anchor & UIAnchor.BottomFrac) != 0)
			{
				size.Y = designSize.Y * (Size.Y / DesignSize.Y);
			}
		}
		else if ((anchor & UIAnchor.Bottom) != 0)
		{
			position.Y = designPosition.Y + (Size.Y - DesignSize.Y);
		}
		else if ((anchor & UIAnchor.BottomFrac) != 0)
		{
			position.Y = (position.Y + c.Size.Y) * (Size.Y / DesignSize.Y) - c.Size.Y;
		}
		else
		{
			position.Y = designPosition.Y + (Size.Y - DesignSize.Y) * 0.5f;
		}
		if (c.DesignSizeOverrideX)
		{
			size.X = c.Size.X;
		}
		if (c.DesignSizeOverrideY)
		{
			size.Y = c.Size.Y;
		}
		c.SetPosition(position);
		c.SetSize(size);
	}

	public virtual void AnchorManually()
	{
	}

	public void GetChildrenMinMax(out Vector3 min, out Vector3 max, bool useDesignLayouts = true)
	{
		if (Children == null || Children.Count == 0)
		{
			min = Vector3.Zero;
			max = Vector3.Zero;
			return;
		}
		min = new Vector3(float.MaxValue);
		max = new Vector3(float.MinValue);
		for (int i = 0; i < Children.Count; i++)
		{
			UIControl uIControl = Children[i];
			Vector3 vector = (useDesignLayouts ? uIControl.DesignPosition : uIControl.Position);
			Vector3 value = vector + (useDesignLayouts ? uIControl.DesignSize : uIControl.Size);
			min = Vector3.Min(min, vector);
			max = Vector3.Max(max, value);
		}
	}

	public void ResizeToFitChildren(bool useDesignLayouts = true)
	{
		if (Children != null && Children.Count != 0)
		{
			GetChildrenMinMax(out var _, out var max, useDesignLayouts);
			SetDesignSize(Vector3.Max(Vector3.Zero, max));
		}
	}

	public void UpdateDesignPosition()
	{
		if (Parent == null)
		{
			return;
		}
		UIAnchor anchor = Anchor;
		Vector3 vector = Position;
		Vector3 size = Size;
		Vector3 vector2 = Parent.DesignSize - Parent.Size;
		if ((anchor & UIAnchor.Left) == 0)
		{
			if ((anchor & UIAnchor.Right) != 0)
			{
				vector.X += vector2.X;
			}
			else if ((anchor & UIAnchor.LeftFrac) != 0)
			{
				vector.X *= Parent.DesignSize.X / Parent.Size.X;
			}
			else if ((anchor & UIAnchor.RightFrac) != 0)
			{
				vector.X = (vector.X + size.X) * (Parent.DesignSize.X / Parent.Size.X) - size.X;
			}
			else
			{
				vector.X += vector2.X * 0.5f;
			}
		}
		if ((anchor & UIAnchor.Top) == 0)
		{
			if ((anchor & UIAnchor.Bottom) != 0)
			{
				vector.Y += vector2.Y;
			}
			else if ((anchor & UIAnchor.TopFrac) != 0)
			{
				vector.Y *= Parent.DesignSize.Y / Parent.Size.Y;
			}
			else if ((anchor & UIAnchor.BottomFrac) != 0)
			{
				vector.Y = (vector.Y + size.Y) * (Parent.DesignSize.Y / Parent.Size.Y) - size.Y;
			}
			else
			{
				vector.Y += vector2.Y * 0.5f;
			}
		}
		if (UseRounding)
		{
			vector = vector.Round();
		}
		DesignPosition = vector;
	}

	public void DragPositionUpdate()
	{
		if (Position != DragPosition)
		{
			Position = DragPosition;
			UpdateDesignPosition();
		}
	}

	public void Focus()
	{
		Canvas?.SetFocus(this);
	}

	public void BringToFront()
	{
		if (Parent == null || Parent.Children == null)
		{
			return;
		}
		List<UIControl> children = Parent.Children;
		bool flag = false;
		for (int i = 0; i < children.Count; i++)
		{
			if (!flag)
			{
				if (children[i] == this)
				{
					flag = true;
				}
			}
			else
			{
				children[i - 1] = children[i];
			}
		}
		children[children.Count - 1] = this;
		Parent.SetNeedsChildrenArrUpdate();
	}

	public void SendToBack()
	{
		if (Parent == null || Parent.Children == null)
		{
			return;
		}
		List<UIControl> children = Parent.Children;
		bool flag = false;
		for (int num = children.Count - 1; num >= 0; num--)
		{
			if (!flag)
			{
				if (children[num] == this)
				{
					flag = true;
				}
			}
			else
			{
				children[num + 1] = children[num];
			}
		}
		children[0] = this;
		Parent.SetNeedsChildrenArrUpdate();
	}

	public void DebugHighlight()
	{
		DrawBacking = true;
		BackColour = new ColourF(1f, 0f, 0f, 1f);
	}
}
