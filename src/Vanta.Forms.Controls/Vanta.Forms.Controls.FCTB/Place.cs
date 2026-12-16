using System;

namespace Vanta.Forms.Controls.FCTB;

public struct Place(int iChar, int iLine) : IEquatable<Place>
{
	public int iChar = iChar;

	public int iLine = iLine;

	public static Place Empty => default;

	public void Offset(int dx, int dy)
	{
		iChar += dx;
		iLine += dy;
	}

	public bool Equals(Place other)
	{
		if (iChar == other.iChar)
		{
			return iLine == other.iLine;
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (obj is Place)
		{
			return Equals((Place)obj);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return iChar.GetHashCode() ^ iLine.GetHashCode();
	}

	public static bool operator !=(Place p1, Place p2)
	{
		return !p1.Equals(p2);
	}

	public static bool operator ==(Place p1, Place p2)
	{
		return p1.Equals(p2);
	}

	public static bool operator <(Place p1, Place p2)
	{
		if (p1.iLine < p2.iLine)
		{
			return true;
		}
		if (p1.iLine > p2.iLine)
		{
			return false;
		}
		if (p1.iChar < p2.iChar)
		{
			return true;
		}
		return false;
	}

	public static bool operator <=(Place p1, Place p2)
	{
		if (p1.Equals(p2))
		{
			return true;
		}
		if (p1.iLine < p2.iLine)
		{
			return true;
		}
		if (p1.iLine > p2.iLine)
		{
			return false;
		}
		if (p1.iChar < p2.iChar)
		{
			return true;
		}
		return false;
	}

	public static bool operator >(Place p1, Place p2)
	{
		if (p1.iLine > p2.iLine)
		{
			return true;
		}
		if (p1.iLine < p2.iLine)
		{
			return false;
		}
		if (p1.iChar > p2.iChar)
		{
			return true;
		}
		return false;
	}

	public static bool operator >=(Place p1, Place p2)
	{
		if (p1.Equals(p2))
		{
			return true;
		}
		if (p1.iLine > p2.iLine)
		{
			return true;
		}
		if (p1.iLine < p2.iLine)
		{
			return false;
		}
		if (p1.iChar > p2.iChar)
		{
			return true;
		}
		return false;
	}

	public static Place operator +(Place p1, Place p2)
	{
		return new Place(p1.iChar + p2.iChar, p1.iLine + p2.iLine);
	}

	public override string ToString()
	{
		return "(" + iChar + "," + iLine + ")";
	}
}
