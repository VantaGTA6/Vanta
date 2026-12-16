using System;

namespace Vanta.Core.Formats.Nif;

public class Key<T> where T : unmanaged
{
	public float time;

	public T data;

	public T forward_tangent;

	public T backward_tangent;

	public float tension;

	public float bias;

	public float continuity;

	public Key()
	{
	}

	public Key(NifReader r, Func<NifReader, T> readFunc, KeyType type)
	{
		time = r.ReadSingle();
		data = readFunc(r);
		if (type < KeyType.LINEAR_KEY || type > KeyType.TBC_KEY)
		{
			type = KeyType.LINEAR_KEY;
		}
		switch (type)
		{
		case KeyType.QUADRATIC_KEY:
			forward_tangent = readFunc(r);
			backward_tangent = readFunc(r);
			break;
		case KeyType.TBC_KEY:
			tension = r.ReadSingle();
			bias = r.ReadSingle();
			continuity = r.ReadSingle();
			break;
		}
	}
}
