using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Core.Editor;

public class EditorHighlightCache
{
	public SimpleCache<Vector4, SimpleCache<EditorSelectionItem, Entity>> Outlines = new SimpleCache<Vector4, SimpleCache<EditorSelectionItem, Entity>>();

	public SimpleCache<Vector4, SimpleCache<EditorSelectionItem, Entity>> Parts = new SimpleCache<Vector4, SimpleCache<EditorSelectionItem, Entity>>();

	public void BeginFrame()
	{
		Outlines.BeginFrame();
		Parts.BeginFrame();
		if (Outlines.Previous.Count > 0)
		{
			foreach (KeyValuePair<Vector4, SimpleCache<EditorSelectionItem, Entity>> previou in Outlines.Previous)
			{
				previou.Value.BeginFrame();
			}
		}
		if (Parts.Previous.Count <= 0)
		{
			return;
		}
		foreach (KeyValuePair<Vector4, SimpleCache<EditorSelectionItem, Entity>> previou2 in Parts.Previous)
		{
			previou2.Value.BeginFrame();
		}
	}

	public SimpleCache<EditorSelectionItem, Entity> GetOutlineCache(in Vector4 colour)
	{
		Outlines.TryGet(in colour, out var val);
		if (val == null)
		{
			val = new SimpleCache<EditorSelectionItem, Entity>();
			Outlines.Create(in colour, in val);
		}
		return val;
	}

	public SimpleCache<EditorSelectionItem, Entity> GetPartCache(in Vector4 colour)
	{
		Parts.TryGet(in colour, out var val);
		if (val == null)
		{
			val = new SimpleCache<EditorSelectionItem, Entity>();
			Parts.Create(in colour, in val);
		}
		return val;
	}
}
