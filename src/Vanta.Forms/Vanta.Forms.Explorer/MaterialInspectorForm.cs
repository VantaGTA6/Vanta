using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Themes;

namespace Vanta.Forms.Explorer;

public sealed class MaterialInspectorForm : Form
{
    private readonly DataGridView grid = new();
    private readonly Button preview = new() { Text = "Visualizar textura", AutoSize = true, Enabled = false };
    private readonly Label status = new() { AutoSize = true, Padding = new Padding(8) };

    public MaterialInspectorForm(ExploreForm explorer, FileManager manager, GameArchiveFileInfo file,
        MaterialInspectionRow[] rows, bool previewInputs = false)
    {
        Text = file.Name + (previewInputs ? " - Entradas do preview (CPU) - Vanta" : " - Material Inspector - Vanta");
        Size = new Size(1200, 520);
        MinimumSize = new Size(640, 300);
        StartPosition = FormStartPosition.CenterScreen;
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells;
        foreach (var label in previewInputs
            ? new[] {"Malha #", "Shader Vanta", "Slot", "Malha", "Textura", "Peca", "Tamanho", "Formato", "Estado"}
            : new[] {"Material", "Shader", "Parametro", "Papel", "Hash", "Origem", "Tamanho", "Formato", "Estado"})
            grid.Columns.Add(label, label);
        bool showMember = !previewInputs && Array.Exists(rows, r => !string.IsNullOrEmpty(r.DrawableMember));
        // Append to preserve the existing status-column contract.
        if (showMember) grid.Columns.Add("DrawableMember", "Membro YDD");
        foreach (var row in rows)
        {
            int i = grid.Rows.Add(row.Material, row.Effect, row.Parameter, row.Role, row.Hash, row.Source,
                row.Size, row.Format, row.Status);
            grid.Rows[i].Tag = row;
            if (showMember) grid.Rows[i].Cells[9].Value = row.DrawableMember;
        }
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6) };
        toolbar.Controls.Add(preview);
        var validate = new Button { Text = "Validar texturas", AutoSize = true };
        toolbar.Controls.Add(validate);
        validate.Click += (_, _) =>
        {
            int passed = 0, unavailable = 0, failed = 0, skipped = 0;
            // Source references can share a hash; validate each unique source once.
            var cache = new Dictionary<(string, string, string), TextureInspectionValidation.Result>();
            try
            {
                UseWaitCursor = true;
                foreach (DataGridViewRow cellRow in grid.Rows)
                {
                    if (cellRow.Tag is not MaterialInspectionRow row) continue;
                    // Embedded pixels may be member-local; do not share validation across members.
                    var key = (row.Hash, row.Source, row.DrawableMember);
                    if (previewInputs || !cache.TryGetValue(key, out var result))
                    {
                        result = TextureInspectionValidation.Check(row);
                        if (!previewInputs) cache[key] = result;
                    }
                    cellRow.Cells[8].Value = result.State;
                    cellRow.Cells[8].ToolTipText = result.Detail;
                    switch (result.State)
                    {
                        case "Mip 0 decoded": passed++; break;
                        case "Unavailable": unavailable++; break;
                        case "Not checked": skipped++; break;
                        default: failed++; break;
                    }
                }
                status.Text = $"Mip 0: {passed} OK / {unavailable} indisponiveis / {failed} falhas / {skipped} nao testadas";
            }
            finally { UseWaitCursor = false; }
        };
        if (previewInputs)
        {
            var upload = new Button { Text = "Testar upload D3D11", AutoSize = true };
            toolbar.Controls.Add(upload);
            upload.Click += (_, _) =>
            {
                try
                {
                    UseWaitCursor = true;
                    using var probe = new Vanta.Core.Rendering.TextureUploadInspection();
                    int passed = 0, unavailable = 0, failed = 0, skipped = 0;
                    foreach (DataGridViewRow cellRow in grid.Rows)
                    {
                        if (cellRow.Tag is not MaterialInspectionRow row) continue;
                        var result = probe.Check(row);
                        cellRow.Cells[8].Value = result.State;
                        cellRow.Cells[8].ToolTipText = result.Detail;
                        switch (result.State)
                        {
                            case "D3D11 upload OK": passed++; break;
                            case "Unavailable": unavailable++; break;
                            case "Not checked": skipped++; break;
                            default: failed++; break;
                        }
                    }
                    status.Text = $"D3D11: {passed} OK / {unavailable} vazios / {failed} falhas / {skipped} nao testados. Sem teste de desenho.";
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "D3D11 upload", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                finally { UseWaitCursor = false; }
            };
        }
        if (!previewInputs)
        {
            var inspect = new Button { Text = "Entradas do preview (CPU)", AutoSize = true };
            toolbar.Controls.Add(inspect);
            inspect.Click += (_, _) =>
            {
                try
                {
                    UseWaitCursor = true;
                    var pack = manager.LoadPiecePack(file, loadDependencies: true);
                    var inputs = PreviewTextureInspection.Describe(pack);
                    new MaterialInspectorForm(explorer, manager, file, inputs, previewInputs: true).Show(this);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Material Inspector", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                finally { UseWaitCursor = false; }
            };
        }
        toolbar.Controls.Add(status);
        status.Text = previewInputs
            ? $"{rows.Length} slots preparados. Nao confirma upload ou uso pela GPU."
            : rows.Length == 0 ? "Nenhum material decodificado." :
                $"{rows.Length} referencias. Indexada nao significa vinculada ao renderizador.";
        Controls.Add(grid);
        Controls.Add(toolbar);
        MaterialInspectionRow Selected() => grid.CurrentRow?.Tag as MaterialInspectionRow;
        grid.SelectionChanged += (_, _) => preview.Enabled = Selected()?.LoadTexture != null;
        void OpenTexture()
        {
            var row = Selected();
            if (row?.LoadTexture == null) return;
            try
            {
                var texture = row.LoadTexture();
                if (texture == null)
                {
                    grid.CurrentRow.Cells[8].Value = "Falha de decodificacao";
                    return;
                }
                grid.CurrentRow.Cells[8].Value = "Decodificada (vinculo nao testado)";
                var pack = new TexturePack();
                pack.BuildFromTextureList(new List<Texture> { texture });
                var viewer = new TextureForm(explorer, inspectionOnly: true);
                viewer.Show(this);
                try
                {
                    viewer.LoadTexturePack(pack, manager, file.Name + (string.IsNullOrEmpty(row.DrawableMember) ? "" : " / " + row.DrawableMember) + " / " + row.Parameter);
                }
                catch (Exception ex)
                {
                    viewer.Dispose();
                    grid.CurrentRow.Cells[8].Value = "Decodificada; erro de visualizacao";
                    MessageBox.Show(this, ex.Message, "Material Inspector", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception e)
            {
                grid.CurrentRow.Cells[8].Value = "Falha de decodificacao";
                MessageBox.Show(this, e.Message, "Material Inspector", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        preview.Click += (_, _) => OpenTexture();
        grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) OpenTexture(); };
        preview.Enabled = Selected()?.LoadTexture != null;
        Theme.Apply(this);
        // DataGridView cell styles do not inherit the theme's background automatically.
        var theme = Theme.GetTheme();
        grid.EnableHeadersVisualStyles = false;
        grid.BackgroundColor = theme.WindowBack;
        grid.GridColor = theme.ButtonBorder;
        grid.DefaultCellStyle.BackColor = theme.WindowBack;
        grid.DefaultCellStyle.ForeColor = theme.Fore;
        grid.DefaultCellStyle.SelectionBackColor = SystemColors.Highlight;
        grid.DefaultCellStyle.SelectionForeColor = SystemColors.HighlightText;
        grid.ColumnHeadersDefaultCellStyle.BackColor = theme.Back;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = theme.Fore;
        grid.RowHeadersDefaultCellStyle.BackColor = theme.Back;
        grid.RowHeadersDefaultCellStyle.ForeColor = theme.Fore;
        grid.RowHeadersVisible = false;
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
    }
}
