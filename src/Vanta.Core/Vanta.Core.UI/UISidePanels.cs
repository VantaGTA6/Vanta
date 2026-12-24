using System;

namespace Vanta.Core.UI;

/// <summary>Widths of the panels on the left and right of the same viewport, so that a narrow one shows both side by side.</summary>
public static class UISidePanels
{
	/// <summary>Room for the vertical tabs of both panels and a gap between them.</summary>
	public const float TabsWidth = 2f * 29f + 6f;

	/// <summary>The panel the user resized last keeps its width; the other one gives way.</summary>
	public static UISizebox LastResized;

	/// <summary>
	/// Width of one panel. <paramref name="preferred"/> is what the user chose, <paramref name="other"/> the same for the panel
	/// on the other side (0 when it is hidden). No panel goes below its minimum.
	/// </summary>
	public static float Width(float viewport, float preferred, float minimum, float other, float otherMinimum, bool keeps)
	{
		float room = viewport - TabsWidth;
		if (other > 0f)
			room -= keeps ? otherMinimum : Math.Clamp(other, otherMinimum, MathF.Max(otherMinimum, room - minimum));
		return Math.Clamp(preferred, minimum, MathF.Max(minimum, room));
	}

	/// <summary>Applies <see cref="Width"/> to a panel; returns whether its size changed.</summary>
	public static bool Fit(UISizebox panel, UISizebox other, bool rightPanelKeeps)
	{
		if (panel.Parent == null || panel.SizeState == null)
			return false;
		if (panel.Resizing != UIAnchor.None)
			LastResized = panel;
		bool shown = other is { Parent: not null, SizeState: not null };
		bool keeps = LastResized == panel || (LastResized != other && rightPanelKeeps);
		float width = Width(panel.Parent.Size.X, panel.SizeState.GetVector2().X, panel.MinimumSize.X,
			shown ? other.SizeState.GetVector2().X : 0f, shown ? other.MinimumSize.X : 0f, keeps);
		if (MathF.Abs(width - panel.Size.X) < 0.5f)
			return false;
		var size = panel.Size;
		size.X = width;
		panel.SetSize(size);
		// What the drag asked for beyond the room there is would come back when the window grows.
		if (panel.Resizing != UIAnchor.None)
			panel.SaveSizeState();
		return true;
	}
}
