using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public struct BaseCreateArgs
{
	public BaseCreateType Type;

	public Transform Transform;

	public DataBag2 Properties;

	public string AssetName;

	public object InstanceData;

	public int InstanceID;

	public BaseCreateArgs(in Transform transform, int instanceID = -1)
	{
		Type = default;
		Properties = null;
		AssetName = null;
		InstanceData = null;
		InstanceID = -1;
		Transform = transform;
		InstanceID = instanceID;
		Type.IsInstanced = instanceID >= 0;
	}
}
