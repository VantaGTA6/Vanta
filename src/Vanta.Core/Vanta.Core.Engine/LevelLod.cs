using System.Collections.Generic;

namespace Vanta.Core.Engine;

public class LevelLod : Level
{
	public List<Entity> RootEntities = new List<Entity>();

	public override bool IsEmpty
	{
		get
		{
			if (base.IsEmpty)
			{
				return RootEntities.Count == 0;
			}
			return false;
		}
	}

	public override void Clear()
	{
		base.Clear();
		RootEntities.Clear();
	}

	public override void Add(Entity e, bool temp = false)
	{
		base.Add(e, temp);
		if (e.ParentInParentLevel || e.ParentIndex < 0)
		{
			RootEntities.Add(e);
		}
	}

	public override void Remove(Entity e)
	{
		base.Remove(e);
		RootEntities.Remove(e);
	}

	public void SetParent(LevelLod parent)
	{
		if (LodParent == parent)
		{
			return;
		}
		LodParent = parent;
		foreach (Entity rootEntity in RootEntities)
		{
			if (!rootEntity.ParentInParentLevel)
			{
				continue;
			}
			int parentIndex = rootEntity.ParentIndex;
			if (parentIndex >= 0)
			{
				Entity entity = null;
				if (parent != null && parent.Entities != null && parentIndex < parent.Entities.Count)
				{
					(rootEntity.LodParent = parent.Entities[parentIndex])?.AddLodChild(rootEntity);
				}
			}
		}
	}
}
