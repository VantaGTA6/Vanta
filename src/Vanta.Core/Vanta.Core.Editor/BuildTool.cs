using Vanta.Core.Engine;

namespace Vanta.Core.Editor;

public abstract class BuildTool : PlayerTool
{
	public BuildSystem BuildSystem;

	public BuildTool(BuildSystem bs, string id, string name, string desc)
		: base(id, name, desc, null, null)
	{
		BuildSystem = bs;
		CanUseWhenMouseVisible = true;
	}

	public virtual void Reset()
	{
	}

	public override void Equip(Player player)
	{
		base.Equip(player);
		BuildSystem.CurrentTool = this;
	}

	public override void Unequip()
	{
		base.Unequip();
		BuildSystem.CurrentTool = null;
	}

	public override void Use(int type)
	{
	}

	public override void Stop(int type)
	{
	}

	public override void Reload(int type)
	{
	}

	public override void Update(float elapsed)
	{
	}

	public virtual void EditorUpdate(float elapsed)
	{
	}
}
