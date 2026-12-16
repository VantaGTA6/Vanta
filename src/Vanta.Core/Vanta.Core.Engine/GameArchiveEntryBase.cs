using System.ComponentModel;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public abstract class GameArchiveEntryBase : GameArchiveEntry
{
	private string _Name;

	private string _NameLower;

	private string _ShortName;

	private string _ShortNameLower;

	private string _Path;

	private string _PathLower;

	private JenkHash _NameHash;

	private JenkHash _ShortNameHash;

	public GameArchive Archive { get; set; }

	public GameArchiveDirectory Parent { get; set; }

	public string Name
	{
		get
		{
			return _Name;
		}
		set
		{
			_Name = value;
			_NameLower = null;
			_ShortName = null;
			_ShortNameLower = null;
		}
	}

	public string Path
	{
		get
		{
			return _Path;
		}
		set
		{
			_Path = value;
			_PathLower = null;
		}
	}

	public string NameLower
	{
		get
		{
			if (_NameLower == null)
			{
				_NameLower = Name?.ToLowerInvariant();
			}
			return _NameLower;
		}
	}

	public string PathLower
	{
		get
		{
			if (_PathLower == null)
			{
				_PathLower = Path?.ToLowerInvariant();
			}
			return _PathLower;
		}
	}

	public string ShortName
	{
		get
		{
			if (_ShortName == null && Name != null)
			{
				int num = Name.LastIndexOf('.');
				if (num > 0)
				{
					_ShortName = Name.Substring(0, num);
				}
				else
				{
					_ShortName = Name;
				}
			}
			return _ShortName;
		}
	}

	public string ShortNameLower
	{
		get
		{
			if (_ShortNameLower == null && NameLower != null)
			{
				int num = NameLower.LastIndexOf('.');
				if (num > 0)
				{
					_ShortNameLower = NameLower.Substring(0, num);
				}
				else
				{
					_ShortNameLower = NameLower;
				}
			}
			return _ShortNameLower;
		}
	}

	public virtual string Attributes => "";

	public long Size { get; set; }

	public JenkHash NameHash
	{
		get
		{
			if ((uint)_NameHash == 0 && !string.IsNullOrEmpty(NameLower))
			{
				_NameHash = JenkHash.GenHash(NameLower);
			}
			return _NameHash;
		}
		set
		{
			_NameHash = value;
		}
	}

	public JenkHash ShortNameHash
	{
		get
		{
			if ((uint)_ShortNameHash == 0 && !string.IsNullOrEmpty(ShortNameLower))
			{
				_ShortNameHash = JenkHash.GenHash(ShortNameLower);
			}
			return _ShortNameHash;
		}
		set
		{
			_ShortNameHash = value;
		}
	}

	public override string ToString()
	{
		return Path;
	}
}
