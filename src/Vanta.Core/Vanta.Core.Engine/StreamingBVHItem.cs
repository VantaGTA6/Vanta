using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public interface StreamingBVHItem
{
	BoundingBox StreamingBox { get; }
}
