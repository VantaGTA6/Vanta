using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class AnimationClip : MetaNode
{
	public string Name;

	public Animation Animation;

	public AnimationClip[] Children;

	public float StartTime;

	public float EndTime;

	public float Speed = 1f;

	public float GetPlaybackTime(double currentTime)
	{
		double num = currentTime * (double)Speed;
		double num2 = EndTime - StartTime;
		double num3 = num % num2;
		return StartTime + (float)num3;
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
