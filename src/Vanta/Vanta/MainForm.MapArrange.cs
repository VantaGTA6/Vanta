using Vanta.Forms;
using Vanta.Forms.Themes;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;

namespace Vanta;

/// <summary>More of the selected objects, the selected objects back to the original, and the panel with their numbers.</summary>
public partial class MainForm
{
	private static readonly Setting MapObjectPanelSetting = Settings.Register("Editor.MapObjectPanel", SettingType.Bool, true);

	private const string GhostHelp = "Clique esquerdo posiciona (repete), Q/E giram, Shift ignora o snap, clique direito encerra.";

	private ToolStripMenuItem mapMore;
	private ToolStripMenuItem mapRepeat;
	private ToolStripMenuItem mapRevert;
	private ToolStripMenuItem mapObjectPanel;

	private readonly List<ToolStripMenuItem> mapSelectNear = [];

	private ToolStripMenuItem BuildMapSelectMenu()
	{
		ToolStripMenuItem Near(string text, float radius, bool sameModel)
		{
			var item = MapItem(text, async state =>
			{
				int count = await ArrangeAsync(state, (session, editor) => session.SelectNear(editor, radius, sameModel));
				UpdateStatus($"{count} objeto(s) selecionados.");
			});
			mapSelectNear.Add(item);
			return item;
		}
		return MapSubMenu("Selecionar",
			MapItem("Uma área da tela", SelectMapAreaAsync, "Shift+arrastar"),
			new ToolStripSeparator(),
			Near("Iguais até 25 m", 25f, true),
			Near("Iguais até 100 m", 100f, true),
			Near("Todos os iguais carregados", float.PositiveInfinity, true),
			new ToolStripSeparator(),
			Near("Tudo até 5 m", 5f, false),
			Near("Tudo até 15 m", 15f, false),
			new ToolStripSeparator(),
			MapItem("Limpar seleção", _ => OnMapEditorThreadAsync(editor => { editor.ClearSelection(); return true; })));
	}

	private void ShowAreaSelected(int count) => UpdateStatus(count == 0
		? "Nenhum objeto inteiro nessa área." : $"{count} objeto(s) selecionados.");

	private async Task SelectMapAreaAsync(MapEditorState state)
	{
		await OnMapEditorThreadAsync(editor =>
		{
			editor.SetSelectEnabled(true);
			return editor.SelectTool.AreaNext = true;
		});
		UpdateStatus("Arraste com o botão direito em volta dos objetos. Ctrl soma à seleção.");
	}

	private void UpdateMapArrangeMenu(bool canEdit)
	{
		foreach (var item in mapSelectNear)
			item.Enabled = canEdit;
		mapMore.Enabled = mapRepeat.Enabled = mapRevert.Enabled = canEdit;
		bool panel = mapEditorState?.ObjectPanel == true;
		mapObjectPanel.Checked = panel;
		// The key N and the X of the panel open and close it too: whichever way, it comes back like this next time.
		if (watched && mapEditorState?.IsEditing == true && MapObjectPanelSetting.GetBool() != panel)
			MapObjectPanelSetting.Set(panel);
	}

	private Task ToggleMapObjectPanelAsync(MapEditorState state) => OnMapEditorThreadAsync(editor =>
	{
		editor.EditorUI?.Sidebar?.ToggleItemPanel();
		return true;
	});

	private Task<T> ArrangeAsync<T>(MapEditorState state, Func<IMapArrangeSession, Core.Editor.EditorScene, T> action) =>
		UseMapSessionAsync(state, (session, editor) => action(session as IMapArrangeSession
			?? throw new InvalidOperationException("O mapa ativo não oferece estas ferramentas de edição."), editor));

	private async Task PlaceMoreMapObjectsAsync(MapEditorState state)
	{
		bool started = await ArrangeAsync(state, (session, editor) => session.PlaceMore(editor));
		UpdateStatus(started ? GhostHelp : "Selecione um objeto editável primeiro.");
	}

	private async Task RevertMapSelectionAsync(MapEditorState state)
	{
		int count = await ArrangeAsync(state, (session, editor) => session.RevertSelection(editor));
		UpdateStatus(count == 0 ? "A seleção não tem o que voltar: não mudou, ou foi você que criou." : $"{count} objeto(s) de volta ao original.");
	}

	private async Task RepeatMapSelectionAsync(MapEditorState state)
	{
		var shape = await ArrangeAsync(state, (session, editor) => session.DescribeSelection(editor));
		if (shape == null)
		{
			UpdateStatus("Selecione um objeto editável primeiro.");
			return;
		}
		if (PromptMapRepeat(shape) is not { } repeat)
			return;
		int count = await ArrangeAsync(state, (session, editor) => session.Repeat(editor, repeat));
		UpdateStatus(count == 0 ? "Nenhum objeto editável foi alterado."
			: $"{count} objeto(s) criados e selecionados. End encosta todos no chão; Ctrl+Z desfaz.");
	}

	private MapRepeat PromptMapRepeat(MapSelectionShape shape)
	{
		using var dialog = new Form
		{
			Text = "Repetir em linha",
			AutoSize = true,
			AutoSizeMode = AutoSizeMode.GrowAndShrink,
			AutoScaleMode = AutoScaleMode.Font,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			StartPosition = FormStartPosition.CenterParent,
			ShowIcon = false,
			ShowInTaskbar = false,
			MinimizeBox = false,
			MaximizeBox = false
		};
		var body = new TableLayoutPanel { AutoSize = true, Padding = new Padding(12), ColumnCount = 2 };
		body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
		void Row(string text, Control input)
		{
			body.Controls.Add(new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 12, 6) });
			input.Dock = DockStyle.Fill;
			input.AccessibleName = text;
			body.Controls.Add(input);
		}
		var title = new Label { Text = shape.Name + (shape.Count > 1 ? $" + {shape.Count - 1}" : ""), AutoSize = true, Margin = new Padding(3, 0, 3, 8) };
		body.Controls.Add(title);
		body.SetColumnSpan(title, 2);
		var copies = new NumericUpDown { Minimum = 1, Maximum = MapArrange.MaxCopies, Value = 5 };
		var axis = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
		axis.Items.AddRange(["Seta vermelha (X)", "Seta verde (Y)", "Seta azul (Z)"]);
		var step = new NumericUpDown { Minimum = 0.01m, Maximum = 1000, DecimalPlaces = 2, Increment = 0.25m };
		var back = new CheckBox { Text = "Para o lado contrário da seta", AutoSize = true, Checked = shape.SideBack };
		var turn = new NumericUpDown { Minimum = -180, Maximum = 180, DecimalPlaces = 1, Increment = 5 };
		Row("Cópias", copies);
		Row("Direção", axis);
		body.Controls.Add(new Label());
		body.Controls.Add(back);
		Row("Distância entre elas (m)", step);
		Row("Girar cada uma (graus)", turn);
		// One right after the other until another distance is asked for.
		axis.SelectedIndexChanged += (_, _) =>
			step.Value = Math.Clamp(Math.Round((decimal)Math.Min(1000f, shape.Size[axis.SelectedIndex]), 2), step.Minimum, step.Maximum);
		axis.SelectedIndex = shape.SideAxis;
		var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, 8, 0, 0) };
		var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
		var create = new Button { Text = "Criar", DialogResult = DialogResult.OK, AutoSize = true };
		buttons.Controls.AddRange([cancel, create]);
		body.Controls.Add(buttons);
		body.SetColumnSpan(buttons, 2);
		dialog.Controls.Add(body);
		dialog.AcceptButton = create;
		dialog.CancelButton = cancel;
		dialog.ActiveControl = copies;
		Theme.Apply(dialog);
		return dialog.ShowDialog(this) != DialogResult.OK ? null
			: new MapRepeat((int)copies.Value, axis.SelectedIndex, (float)step.Value * (back.Checked ? -1f : 1f), (float)turn.Value);
	}
}
