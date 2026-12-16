namespace Vanta.Core.Engine;

public class Animator
{
	public Entity Target;

	public Entity[] Targets;

	public double CurrentTime;

	public float ElapsedTime;

	public bool Playing = true;

	public virtual void Update(float elapsed)
	{
		ElapsedTime = elapsed;
		if (Playing)
		{
			CurrentTime += elapsed;
		}
	}
}
