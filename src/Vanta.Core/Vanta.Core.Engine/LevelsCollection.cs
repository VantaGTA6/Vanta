using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Vanta.Core.Engine;

public class LevelsCollection : HashSet<Level>
{
	public Level[] Array;

	private ReaderWriterLockSlim Lock = new ReaderWriterLockSlim(LockRecursionPolicy.SupportsRecursion);

	public void AddLevel(Level l)
	{
		if (l == null)
		{
			return;
		}
		Lock.EnterWriteLock();
		try
		{
			if (Add(l))
			{
				Array = this.ToArray();
			}
		}
		finally
		{
			Lock.ExitWriteLock();
		}
	}

	public void RemoveLevel(Level l)
	{
		if (l == null)
		{
			return;
		}
		Lock.EnterWriteLock();
		try
		{
			if (Remove(l))
			{
				Array = ((Count == 0) ? null : this.ToArray());
			}
		}
		finally
		{
			Lock.ExitWriteLock();
		}
		l.Dispose();
	}

	public void AddRemLevels(IEnumerable<Level> add, IEnumerable<Level> rem)
	{
		if (add == null && rem == null)
		{
			return;
		}
		Lock.EnterWriteLock();
		try
		{
			bool flag = false;
			if (rem != null)
			{
				foreach (Level item in rem)
				{
					if (item != null && Remove(item))
					{
						flag = true;
					}
				}
			}
			if (add != null)
			{
				foreach (Level item2 in add)
				{
					if (item2 != null && Add(item2))
					{
						flag = true;
					}
				}
			}
			if (flag)
			{
				Array = ((Count == 0) ? null : this.ToArray());
			}
		}
		finally
		{
			Lock.ExitWriteLock();
		}
		if (rem == null)
		{
			return;
		}
		foreach (Level item3 in rem)
		{
			item3?.Dispose();
		}
	}

	public void ClearLevels()
	{
		Lock.EnterWriteLock();
		try
		{
			Clear();
			Level[] array = Array;
			if (array != null)
			{
				Level[] array2 = array;
				for (int i = 0; i < array2.Length; i++)
				{
					array2[i].Dispose();
				}
			}
			Array = null;
		}
		finally
		{
			Lock.ExitWriteLock();
		}
	}

	public void Update(float elapsed)
	{
		Level[] array = Array;
		if (array != null)
		{
			Level[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				array2[i].Update(elapsed);
			}
		}
	}

	public void ContentThread()
	{
		Level[] array = Array;
		if (array != null)
		{
			Level[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				array2[i].ContentThreadProc();
			}
		}
	}

	public void Dispose()
	{
		Lock.EnterWriteLock();
		try
		{
			Level[] array = Array;
			if (array != null)
			{
				Level[] array2 = array;
				for (int i = 0; i < array2.Length; i++)
				{
					array2[i].Dispose();
				}
			}
		}
		finally
		{
			Lock.ExitWriteLock();
		}
	}

	public void GetAllLevels(List<Level> levels)
	{
		Level[] array = Array;
		if (array != null)
		{
			Level[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				array2[i].GetAllLevels(levels);
			}
		}
	}

	public Level Find(Func<Level, bool> where)
	{
		if (where == null)
		{
			return null;
		}
		Level[] array = Array;
		if (array == null)
		{
			return null;
		}
		Level[] array2 = array;
		foreach (Level level in array2)
		{
			if (where(level))
			{
				return level;
			}
		}
		return null;
	}

	public void ForEach(Action<Level> action)
	{
		if (action == null)
		{
			return;
		}
		Level[] array = Array;
		if (array != null)
		{
			Level[] array2 = array;
			foreach (Level obj in array2)
			{
				action(obj);
			}
		}
	}

	public int RemoveEmpty()
	{
		Lock.EnterWriteLock();
		int num;
		try
		{
			num = RemoveWhere((Level l) => l.IsEmpty);
			if (num != 0)
			{
				Array = ((Count == 0) ? null : this.ToArray());
			}
		}
		finally
		{
			Lock.ExitWriteLock();
		}
		return num;
	}
}
