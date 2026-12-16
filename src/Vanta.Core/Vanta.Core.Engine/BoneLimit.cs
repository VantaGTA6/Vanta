using System.Numerics;

namespace Vanta.Core.Engine;

public class BoneLimit : BaseObject
{
	public Matrix4x4 Min { get; set; }

	public Matrix4x4 Max { get; set; }
}
