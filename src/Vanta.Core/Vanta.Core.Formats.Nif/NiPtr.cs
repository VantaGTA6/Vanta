namespace Vanta.Core.Formats.Nif;

public class NiPtr<T> : NiPtrBase where T : NiObject
{
	public T Item;

	public override void Set(object obj)
	{
		Item = obj as T;
		if (Item == null)
		{
			_ = typeof(T).Name;
		}
	}

	public override string ToString()
	{
		return Item?.ToString() ?? ("(null) Ptr=" + Ptr);
	}
}
