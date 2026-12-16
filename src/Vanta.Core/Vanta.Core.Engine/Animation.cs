using System;
using System.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class Animation : MetaNode
{
	public string Name;

	public int FrameCount;

	public float Duration;

	public bool Looping = true;

	public bool Interpolate = true;

	public virtual AnimationFramePosition GetFramePosition(float t)
	{
		AnimationFramePosition result = default;
		int num = (Looping ? (FrameCount - 1) : FrameCount);
		float num2 = t / Duration * (float)num;
		float num3 = (float)((double)num2 - Math.Floor(num2));
		result.Frame0 = (int)num2 % FrameCount;
		result.Frame1 = result.Frame0 + 1;
		result.Alpha1 = (Interpolate ? num3 : ((float)((num3 > 0.5f) ? 1 : 0)));
		result.Alpha0 = 1f - result.Alpha1;
		return result;
	}

	public virtual Vector4 Evaluate(in AnimationFramePosition frame, int track)
	{
		return Vector4.Zero;
	}

	public virtual void Read(MetaNodeReader reader)
	{
	}

	public virtual void Write(MetaNodeWriter writer)
	{
	}

	public override string ToString()
	{
		return Name;
	}
}
