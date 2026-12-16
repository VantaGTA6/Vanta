using Vanta.Core.Engine;
using Vanta.Core.Physics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

public class BuildEntity : Entity
{
	public BuildSystem BuildSystem;

	public BuildNode[] AllNodes;

	public BuildBoxNode[] BoxNodes;

	public BuildDrawNode[] DrawNodes;

	public bool IsEmpty
	{
		get
		{
			if (BoxNodes != null)
			{
				return false;
			}
			if (DrawNodes != null)
			{
				return false;
			}
			return true;
		}
	}

	public BuildEntity(BuildSystem bs)
	{
		BuildSystem = bs;
		Name = "BuildEntity";
	}

	public BuildBoxNode CreateBoxNode(float boxSize)
	{
		BuildBoxNode item = new BuildBoxNode(this, boxSize);
		item.Index = BoxNodes?.Length ?? 0;
		ArrayUtil.Append(ref BoxNodes, in item);
		ref BuildNode[] allNodes = ref AllNodes;
		BuildNode item2 = item;
		ArrayUtil.Append(ref allNodes, in item2);
		return item;
	}

	public void DeleteBoxNode(BuildBoxNode b)
	{
		ref BuildNode[] allNodes = ref AllNodes;
		BuildNode item = b;
		ArrayUtil.Delete(ref allNodes, in item);
		ArrayUtil.Delete(ref BoxNodes, in b);
		if (BoxNodes == null)
		{
			return;
		}
		for (int i = 0; i < BoxNodes.Length; i++)
		{
			BuildBoxNode buildBoxNode = BoxNodes[i];
			if (buildBoxNode != null)
			{
				buildBoxNode.Index = i;
			}
		}
	}

	public BuildDrawNode CreateDrawNode()
	{
		BuildDrawNode item = new BuildDrawNode(this);
		item.Index = DrawNodes?.Length ?? 0;
		ArrayUtil.Append(ref DrawNodes, in item);
		ref BuildNode[] allNodes = ref AllNodes;
		BuildNode item2 = item;
		ArrayUtil.Append(ref allNodes, in item2);
		return item;
	}

	public void DeleteDrawNode(BuildDrawNode d)
	{
		ref BuildNode[] allNodes = ref AllNodes;
		BuildNode item = d;
		ArrayUtil.Delete(ref allNodes, in item);
		ArrayUtil.Delete(ref DrawNodes, in d);
		if (DrawNodes == null)
		{
			return;
		}
		for (int i = 0; i < DrawNodes.Length; i++)
		{
			BuildDrawNode buildDrawNode = DrawNodes[i];
			if (buildDrawNode != null)
			{
				buildDrawNode.Index = i;
			}
		}
	}

	public void EnsurePiece()
	{
		bool flag = Piece == null;
		int num = 0;
		if (AllNodes != null)
		{
			BuildNode[] allNodes = AllNodes;
			foreach (BuildNode buildNode in allNodes)
			{
				if (buildNode != null)
				{
					if (buildNode.HasChanged)
					{
						buildNode.EnsureGeometry();
						flag = true;
					}
					if (buildNode.FinalModel != null)
					{
						num++;
					}
				}
			}
		}
		if (!flag)
		{
			return;
		}
		if (num == 0)
		{
			Piece = null;
			return;
		}
		Model[] array = new Model[num];
		num = 0;
		Collider collider = null;
		if (AllNodes != null)
		{
			BuildNode[] allNodes = AllNodes;
			foreach (BuildNode buildNode2 in allNodes)
			{
				if (buildNode2 != null)
				{
					if (buildNode2.FinalModel != null)
					{
						array[num] = buildNode2.FinalModel;
						num++;
					}
					if (buildNode2.Collider != null)
					{
						collider = buildNode2.Collider;
					}
				}
			}
		}
		Piece = new Piece("Build", array);
		Piece.ImmediateLoad = true;
		Piece.Collider = collider;
		UpdateBounds();
	}

	public override void UpdateBounds()
	{
		base.UpdateBounds();
		if (AllNodes != null)
		{
			BuildNode[] allNodes = AllNodes;
			for (int i = 0; i < allNodes.Length; i++)
			{
				allNodes[i]?.UpdateWorldTransform();
			}
		}
	}
}
