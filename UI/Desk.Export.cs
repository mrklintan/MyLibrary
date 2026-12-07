using MyLibrary.App;

namespace MyLibrary.UI;

public partial class Desk
{
    void AddExportMenu(ContextMenuStrip menu,Func<(long Id,string Name)> selection,bool saved)
    {
        var item=new ToolStripMenuItem("Exportera"){Tag="\uEDE1"};
        menu.Items.Add(item);
        foreach(var (label,format) in new[]{("M3U-spellista…",ExportFormat.M3u),("CSV med taggar…",ExportFormat.Csv),("Kopiera till mapp…",ExportFormat.Copy)}){
            item.DropDownItems.Add(label,null,(_,_)=>TryCommand(()=>{
                var (id,name)=selection();
                ExportLibrary(id,name,saved,format);
            }));
        }
    }

    void ExportLibrary(long id,string name,bool saved,ExportFormat format)
    {
        string destination;
        if(format==ExportFormat.Copy){
            using var picker=new FolderBrowserDialog{Description="Kopiera alla filer direkt till vald mapp",UseDescriptionForTitle=true};
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            destination=picker.SelectedPath;
        }else{
            string ext=format==ExportFormat.M3u?"m3u":"csv";
            string safe=string.Concat(name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c));
            using var picker=new SaveFileDialog{Filter=$"{ext.ToUpperInvariant()} (*.{ext})|*.{ext}",DefaultExt=ext,
                FileName=safe+"."+ext,OverwritePrompt=true};
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            destination=picker.FileName;
        }
        using var dialog=new Form{Text="Exporterar "+name,Font=Font,
            StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,ControlBox=false,
            ClientSize=new Size(440,70),Padding=new Padding(14),ShowInTaskbar=false};
        dialog.Controls.Add(new ProgressBar{Dock=DockStyle.Fill,Style=ProgressBarStyle.Marquee});
        LibraryExport.Result? result=null;
        Exception? error=null;
        bool done=false;
        dialog.FormClosing+=(_,e)=>e.Cancel=!done;
        dialog.Shown+=async (_,_)=>{
            try{result=await Task.Run(()=>LibraryExport.Run(db,id,saved,format,destination));}
            catch(Exception ex){error=ex;}
            finally{done=true;dialog.Close();}
        };
        ShowThemedDialog(dialog,this);
        if(error!=null)throw new IOException("Exporten misslyckades. "+error.Message,error);
        if(result!=null && ShowExportResult(result,format,destination))OpenInQuickPlay(destination);
    }

    bool ShowExportResult(LibraryExport.Result result,ExportFormat format,string destination)
    {
        status.Text=$"Exporterade {result.Exported:N0} filer till {destination}.";
        string message=status.Text;
        if(result.Skipped>0)message+=$"\n{result.Skipped:N0} överhoppade.\n\n{result.FirstIssue}";
        if(format==ExportFormat.M3u)
            return MessageBox.Show(this,message+"\n\nVill du öppna spellistan i QuickPlay?","M3U-export klar",
                MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;
        if(result.Skipped>0)MessageBox.Show(this,message,"Export",MessageBoxButtons.OK,MessageBoxIcon.Information);
        return false;
    }
}
