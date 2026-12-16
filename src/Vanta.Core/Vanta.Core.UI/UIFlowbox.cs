using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIFlowbox : UIControl
{
	public UIFlowDirection FlowDirection;

	public HashSet<UIControl> FlowBlockers;

	public bool FlowFillChildren = true;

	public bool FlowUpdateDesignSize = true;

	public Vector2 FlowSpacing;

	public void AddFlow(UIControl control)
	{
		Add(control);
		DoFlowLayout();
	}

	public void AddFlowBlocker(UIControl control)
	{
		if (FlowBlockers == null)
		{
			FlowBlockers = new HashSet<UIControl>();
		}
		FlowBlockers.Add(control);
		Add(control);
		DoFlowLayout();
	}

	public void RemoveFlow(UIControl control)
	{
		Remove(control);
		DoFlowLayout();
	}

	public void ClearFlow()
	{
		ClearChildren();
		DoFlowLayout();
	}

	public override void AnchorChildren()
	{
		DoFlowLayout();
	}

	public override void AnchorChild(UIControl c)
	{
	}

	public virtual void DoFlowLayout()
	{
		if (Children == null)
		{
			return;
		}
		bool flag = IsFlowReverse();
		float flowX = GetFlowX(in FlowSpacing);
		float flowY = GetFlowY(in FlowSpacing);
		float flowY2 = GetFlowY(in Size);
		float y = flowY2 - flowY * 2f;
		float num = flowX;
		for (int i = 0; i < Children.Count; i++)
		{
			UIControl uIControl = Children[i];
			if (uIControl == null || !uIControl.Visible)
			{
				continue;
			}
			bool num2 = FlowBlockers != null && FlowBlockers.Contains(uIControl);
			Vector2 fillSize = GetFlowVector(0f, y, 0f).XY();
			float flowX2 = GetFlowX(GetFlowSize(uIControl, fillSize));
			if (flag)
			{
				num += flowX2;
			}
			if (num2)
			{
				float flowX3 = GetFlowX(in uIControl.Position);
				num = Math.Max(num, flowX3 + flowX);
			}
			else
			{
				Vector3 flowVector = GetFlowVector(num, flowY);
				uIControl.SetPosition(flowVector);
				if (FlowFillChildren)
				{
					Vector3 flowVector2 = GetFlowVector(flowX2, y, 0f);
					uIControl.SetSize(flowVector2);
				}
			}
			if (!flag)
			{
				num += flowX2;
			}
			if (!num2)
			{
				num += flowX;
			}
		}
		Vector3 vector = GetFlowVector(num, flowY2, 0f);
		if (UseRounding)
		{
			vector = vector.Round();
		}
		if (FlowUpdateDesignSize)
		{
			DesignSize = vector;
		}
		Size = vector;
		if (Parent is UIFlowbox uIFlowbox)
		{
			uIFlowbox.DoFlowLayout();
		}
		if (Parent?.Parent is UIScrollbox uIScrollbox)
		{
			uIScrollbox.ResizeForChildren();
		}
	}

	protected virtual Vector2 GetFlowSize(UIControl child, Vector2 fillSize)
	{
		return child.Size.XY();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private bool IsFlowReverse()
	{
		UIFlowDirection flowDirection = FlowDirection;
		if (flowDirection == UIFlowDirection.BottomToTop || flowDirection == UIFlowDirection.RightToLeft)
		{
			return true;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private float GetFlowX(in Vector3 v)
	{
		return GetFlowX(new Vector2(v.X, v.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private float GetFlowX(in Vector2 v)
	{
		UIFlowDirection flowDirection = FlowDirection;
		if ((uint)flowDirection <= 1u || (uint)(flowDirection - 2) > 1u)
		{
			return v.Y;
		}
		return v.X;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private float GetFlowY(in Vector3 v)
	{
		return GetFlowY(new Vector2(v.X, v.Y));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private float GetFlowY(in Vector2 v)
	{
		UIFlowDirection flowDirection = FlowDirection;
		if ((uint)flowDirection <= 1u || (uint)(flowDirection - 2) > 1u)
		{
			return v.X;
		}
		return v.Y;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private Vector3 GetFlowVector(float x, float y, float z = -0.001f)
	{
		return FlowDirection switch
		{
			UIFlowDirection.BottomToTop => new Vector3(y, Size.Y - x, z), 
			UIFlowDirection.LeftToRight => new Vector3(x, y, z), 
			UIFlowDirection.RightToLeft => new Vector3(Size.X - x, y, z), 
			_ => new Vector3(y, x, z), 
		};
	}
}
