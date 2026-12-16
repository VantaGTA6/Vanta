using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Formats.Nif;

public class KeyQuaternion : Key<Quaternion>
{
	public KeyQuaternion(NifReader r, KeyType type)
	{
		time = r.ReadSingle();
		data = r.ReadVector4().ToQuaternion();
		if (type < KeyType.LINEAR_KEY || type > KeyType.TBC_KEY)
		{
			type = KeyType.LINEAR_KEY;
		}
		if (type == KeyType.TBC_KEY)
		{
			tension = r.ReadSingle();
			bias = r.ReadSingle();
			continuity = r.ReadSingle();
		}
	}
}
