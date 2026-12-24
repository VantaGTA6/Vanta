using Vanta.Forms.Themes;
using System;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;

namespace Vanta;

public partial class MainForm
{
	private async Task ExportSixMSceneAsync(MapEditorState state)
	{
		if (state.Session is not ISixMMapExportSession)
			throw new InvalidOperationException("O mapa ativo não oferece exportação para SixM.");
		var (baseChanges, scaled) = await UseMapSessionAsync(state, (session, _) => ((ISixMMapExportSession)session).CountSixMUnsupported());
		bool leaveOut = baseChanges + scaled > 0;
		if (leaveOut && MessageBox.Show(this,
				Lang.T($"O formato do SixM não guarda {baseChanges} alteração(ões) no mapa base e {scaled} objeto(s) com escala. Exportar sem isso?"),
				Lang.T("Exportar cena para SixM"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
			return;

		using var options = new Form
		{
			Text = "Exportar cena para SixM",
			FormBorderStyle = FormBorderStyle.FixedDialog,
			StartPosition = FormStartPosition.CenterParent,
			ClientSize = new(370, 165),
			MaximizeBox = false,
			MinimizeBox = false,
			ShowInTaskbar = false,
			AutoScaleMode = AutoScaleMode.Font
		};
		var fields = new TableLayoutPanel
		{
			Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 4
		};
		fields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		var worldId = new TextBox { Text = "meu-mapa", MaxLength = 64, Dock = DockStyle.Fill };
		var version = new TextBox { Text = "1.0.0", MaxLength = 32, Dock = DockStyle.Fill };
		fields.Controls.Add(new Label { Text = "ID do mundo", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
		fields.Controls.Add(worldId, 1, 0);
		fields.Controls.Add(new Label { Text = "Versão do pacote", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
		fields.Controls.Add(version, 1, 1);
		var spawn = new CheckBox { Text = "Incluir ponto de spawn na posição da câmera", AutoSize = true };
		fields.Controls.Add(spawn, 0, 2);
		fields.SetColumnSpan(spawn, 2);
		var actions = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
		var export = new Button { Text = "Exportar…", DialogResult = DialogResult.OK, AutoSize = true };
		var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
		actions.Controls.Add(export);
		actions.Controls.Add(cancel);
		fields.Controls.Add(actions, 0, 3);
		fields.SetColumnSpan(actions, 2);
		options.Controls.Add(fields);
		options.AcceptButton = export;
		options.CancelButton = cancel;
		Theme.Apply(options);
		if (options.ShowDialog(this) != DialogResult.OK)
			return;

		using var dialog = new SaveFileDialog
		{
			Title = Lang.T("Exportar cena de autoria SixM"),
			Filter = Lang.T("Cena de autoria SixM (*.sixm-scene.json)|*.sixm-scene.json"),
			DefaultExt = "sixm-scene.json",
			SupportMultiDottedExtensions = true,
			AddExtension = true,
			RestoreDirectory = true,
			FileName = "mapa.sixm-scene.json"
		};
		if (dialog.ShowDialog(this) != DialogResult.OK)
			return;

		string path = dialog.FileName;
		string id = worldId.Text.Trim();
		string packageVersion = version.Text.Trim();
		bool useCamera = spawn.Checked;
		int count = await UseMapSessionAsync(state, (session, editor) =>
		{
			Vector3? position = useCamera
				? editor.CurrentPlayer?.Camera?.Position ?? throw new InvalidOperationException("A câmera do mapa não está disponível.")
				: null;
			return ((ISixMMapExportSession)session).ExportSixMScene(path, id, packageVersion, position, leaveOut);
		});
		UpdateStatus($"Cena SixM exportada com {count} entidade(s). {Path.GetFileName(path)}");
	}
}
