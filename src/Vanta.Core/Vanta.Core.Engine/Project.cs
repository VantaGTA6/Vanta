using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class Project
{
	public ProjectManager ProjectMan;

	public List<string> ErrorList = new List<string>();

	public List<ProjectItem> Items = new List<ProjectItem>();

	public string Name { get; internal set; }

	public string Game { get; internal set; }

	public string Path { get; internal set; }

	public string File { get; internal set; }

	public void AddItem(ProjectItem item)
	{
		Items.Add(item);
	}

	public void RemoveItem(ProjectItem item)
	{
		Items.Remove(item);
	}

	public void AddError(string error)
	{
		ErrorList.Add(error);
	}

	public ProjectItem FindItem(string file)
	{
		if (string.IsNullOrEmpty(file))
		{
			return null;
		}
		if (!file.Contains(':'))
		{
			string fileName = System.IO.Path.GetFileName(file);
			_ = fileName != file;
			foreach (ProjectItem item in Items)
			{
				string text = item?.FilePath;
				if (!string.IsNullOrEmpty(text))
				{
					string fileName2 = System.IO.Path.GetFileName(text);
					if (fileName.Equals(fileName2, StringComparison.OrdinalIgnoreCase))
					{
						return item;
					}
				}
			}
		}
		else
		{
			foreach (ProjectItem item2 in Items)
			{
				if (file.Equals(item2?.FilePath, StringComparison.OrdinalIgnoreCase))
				{
					return item2;
				}
			}
		}
		return null;
	}

	public bool ContainsItem(ProjectItem item)
	{
		return Items.Contains(item);
	}
}
