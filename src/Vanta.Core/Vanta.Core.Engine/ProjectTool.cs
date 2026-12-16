namespace Vanta.Core.Engine;

public abstract class ProjectTool
{
	public abstract string MenuText { get; }

	public abstract string Description { get; }

	public abstract void Run(Project project);
}
