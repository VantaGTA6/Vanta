using System.Linq;
using System.Windows.Forms;

namespace Vanta.Forms.Explorer;

/// <summary>Keeps each label of a wrapping tool bar on the same line as the control it names.</summary>
public static class LabelledBar
{
	public static void KeepPairs(this FlowLayoutPanel bar)
	{
		var controls = bar.Controls.Cast<Control>().ToArray();
		var breaks = controls.Where(bar.GetFlowBreak).ToHashSet();
		bar.SuspendLayout();
		bar.Controls.Clear();
		for (int i = 0; i < controls.Length; i++)
		{
			if (controls[i] is not Label || i + 1 >= controls.Length || controls[i + 1] is Label)
			{
				bar.Controls.Add(controls[i]);
				bar.SetFlowBreak(controls[i], breaks.Contains(controls[i]));
				continue;
			}
			var pair = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
			pair.Controls.Add(controls[i]);
			pair.Controls.Add(controls[++i]);
			bar.Controls.Add(pair);
			bar.SetFlowBreak(pair, breaks.Contains(controls[i]));
		}
		bar.ResumeLayout(true);
	}
}
