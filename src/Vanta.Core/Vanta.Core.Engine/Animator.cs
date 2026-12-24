namespace Vanta.Core.Engine;

public class Animator
{
	public Entity Target;

	public Entity[] Targets;

	public double CurrentTime;

	public float ElapsedTime;

	public bool Playing = true;

	/// <summary>Called after a new pose is set, with the seconds since the last one.</summary>
	public System.Action<float> Posed;

	public virtual void Update(float elapsed)
	{
		ElapsedTime = elapsed;
		if (Playing)
		{
			CurrentTime += elapsed;
		}
	}
}
