using Vanta.Forms.Themes;
using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;

namespace Vanta;

public partial class MainForm
{
    private sealed record InteriorOption(InteriorPreview Preview)
    {
        public override string ToString() => string.Format(CultureInfo.CurrentCulture, "{0} · {1:F0} m · #{2}",
            Preview.Name, Preview.Distance, Preview.Id);
    }

    private sealed record InteriorGroupOption(string Hash, string Label)
    {
        public override string ToString() => Label;
    }

    private async Task PreviewInteriorsAsync(MapEditorState state)
    {
        var previews = await UseMapSessionAsync(state, (session, editor) =>
        {
            if (session is not IInteriorPreviewSession interiors || editor.CurrentPlayer?.Camera is not { } camera)
                return Array.Empty<InteriorPreview>();
            return interiors.FindInteriorPreviews(camera.Position);
        });
        if (previews.Length == 0)
        {
            MessageBox.Show(this, Lang.T("Nenhum interior com grupos opcionais está próximo da câmera."), Lang.T("Estados de interiores"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new Form
        {
            Text = "Estados de interiores", ClientSize = new Size(570, 345), AutoScaleMode = AutoScaleMode.Font,
            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            ShowIcon = false, ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false
        };
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1 };
        var interior = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Interior" };
        var mode = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Modo de prévia" };
        mode.Items.AddRange(["Estado padrão desta sessão", "Somente entidades base", "Grupos selecionados"]);
        var groups = new CheckedListBox
        {
            Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false, AccessibleName = "Grupos opcionais",
        };
        mode.SelectedIndexChanged += (_, _) => groups.Enabled = mode.SelectedIndex == 2;
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true };
        var apply = new Button { Text = "Aplicar", DialogResult = DialogResult.OK, AutoSize = true };
        var rooms = new Button { Text = "Salas e portais...", AutoSize = true };
        rooms.Click += async (_, _) => await OpenInteriorViewerAsync(state, ((InteriorOption)interior.SelectedItem).Preview);

        interior.Items.AddRange(previews.Select(p => new InteriorOption(p)).ToArray());
        interior.SelectedIndexChanged += (_, _) =>
        {
            var preview = ((InteriorOption)interior.SelectedItem).Preview;
            groups.Items.Clear();
            var displayedSets = preview.SelectedSets ?? preview.AuthoredSets;
            foreach (var group in preview.EntitySets)
            {
                bool isAuthored = preview.AuthoredSets?.Contains(group.Hash, StringComparer.OrdinalIgnoreCase) == true;
                string label = $"{group.ExampleModel} · {group.EntityCount} · {group.Hash}";
                if (isAuthored)
                    label += " · Padrão";
                groups.Items.Add(new InteriorGroupOption(group.Hash, label),
                    displayedSets?.Contains(group.Hash, StringComparer.OrdinalIgnoreCase) == true);
            }
            mode.SelectedIndex = preview.SelectedSets == null ? 0 : preview.SelectedSets.Length == 0 ? 1 : 2;
        };
        interior.SelectedIndex = 0;
        buttons.Controls.AddRange([cancel, apply, rooms]);
        body.Controls.Add(new Label { Text = "Interior próximo da câmera", AutoSize = true });
        body.Controls.Add(interior);
        body.Controls.Add(new Label { Text = "Estado exibido nesta sessão", AutoSize = true });
        body.Controls.Add(mode);
        body.Controls.Add(groups);
        body.Controls.Add(buttons);
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        dialog.Controls.Add(body);
        dialog.AcceptButton = apply;
        dialog.CancelButton = cancel;
        Theme.Apply(dialog);
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var selected = ((InteriorOption)interior.SelectedItem).Preview;
        string[] selectedHashes = mode.SelectedIndex switch
        {
            0 => null,
            1 => Array.Empty<string>(),
            _ => groups.CheckedItems.Cast<InteriorGroupOption>().Select(group => group.Hash).ToArray(),
        };
        await UseMapSessionAsync(state, (session, _) =>
        {
            ((IInteriorPreviewSession)session).SetInteriorPreviewGroups(selected.Id, selectedHashes);
            return true;
        });
        UpdateStatus("Prévia do interior atualizada.");
    }

    /// <summary>Opens the interior viewer (rooms, portals, entity sets) on the interior's map file.</summary>
    private async Task OpenInteriorViewerAsync(MapEditorState state, InteriorPreview preview)
    {
        var manager = await UseMapSessionAsync(state, (session, _) => (session as IInteriorPreviewSession)?.InteriorFileManager);
        if (manager is not IInteriorProvider provider || string.IsNullOrEmpty(preview.Location))
        {
            MessageBox.Show(this, Lang.T("Este interior não tem um arquivo de mapa conhecido."), Lang.T("Salas e portais"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        new Vanta.Forms.Explorer.InteriorViewerForm(provider, manager, null, preview.Location).Show(this);
    }
}
