using System;

namespace Vanta.Core.Formats.Nif;

public class KeyGroup<T> where T : unmanaged
{
	public uint numKeys;

	public KeyType interpolation;

	public Key<T>[] keys;

	public KeyGroup(NifReader r, Func<NifReader, T> readFunc)
	{
		numKeys = r.ReadUInt32();
		if (numKeys != 0)
		{
			interpolation = (KeyType)r.ReadUInt32();
		}
		keys = new Key<T>[numKeys];
		for (int i = 0; i < numKeys; i++)
		{
			keys[i] = new Key<T>(r, readFunc, interpolation);
		}
	}
}
