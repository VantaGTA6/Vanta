using Vanta.Forms.Themes;
using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;

namespace Vanta;

public partial class MainForm
{
    private async Task LoadAuthoredTerrainAsync(MapEditorState state)
    {
        using var dialog=new OpenFileDialog
        {
            Title=Lang.T("Carregar prévia de terreno autoral"),
            Filter=Lang.T("Terreno autoral Vanta (*.vanta-terrain.json)|*.vanta-terrain.json"),
            CheckFileExists=true,Multiselect=false
        };
        if(dialog.ShowDialog(this)!=DialogResult.OK)return;
        string path=System.IO.Path.GetFullPath(dialog.FileName);
        var document=await Task.Run(()=>AuthoredTerrainDocument.Load(path));
        await UseMapSessionAsync(state,(session,editor)=>
        {
            if(session is not IMapAuthoredTerrainSession terrainProject)
                throw new InvalidOperationException("O mapa ativo não aceita prévias de terreno associadas ao projeto.");
            terrainProject.AddAuthoredTerrainPreview(path,document);
            return true;
        });
        UpdateStatus($"Prévia autoral {document.Name} carregada ({document.PageCount} páginas).");
    }

    private async Task RemoveAuthoredTerrainAsync(MapEditorState state)
    {
        int removed=await UseMapSessionAsync(state,(session,editor)=>
        {
            if(session is not IMapAuthoredTerrainSession terrainProject)return 0;
            return terrainProject.ClearAuthoredTerrainPreviews();
        });
        UpdateStatus($"{removed} prévia(s) de terreno removida(s).");
    }
}
