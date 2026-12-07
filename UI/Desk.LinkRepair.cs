using MyLibrary.Data;

namespace MyLibrary.UI;

public partial class Desk
{
    void OpenLinkRepair(long node,string? initialPath=null)
    {
        using var form=new Form{Text="Reparera döda länkar",Font=Font,StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(870,600),MinimumSize=new Size(620,520)};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new(12),ColumnCount=1,RowCount=10};
        layout.ColumnStyles.Add(new(SizeType.Percent,100));
        void Row(Control control,RowStyle style){
            int row=layout.RowStyles.Count;
            layout.RowStyles.Add(style);
            layout.Controls.Add(control,0,row);
        }
        void Caption(string text)=>Row(new Label{Text=text,AutoSize=true},new(SizeType.AutoSize));
        ComboBox Choice()=>new ThemedComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};
        var missing=Choice();var library=Choice();
        var roots=db.Paths("roots");
        foreach(var root in roots)library.Items.Add($"{state.RootNames.GetValueOrDefault(root,Path.GetFileName(root))}  —  {root}");
        if(roots.Count>0)library.SelectedIndex=Math.Max(0,roots.IndexOf(state.RepairRoot));
        var fields=new CheckedListBox{Dock=DockStyle.Fill,MultiColumn=true,ColumnWidth=142,CheckOnClick=true,
            IntegralHeight=false};
        foreach(string field in Library.RepairFields)fields.Items.Add(field,state.RepairFields.Contains(field));
        var standard=Choice();standard.Items.AddRange(["Artist + Titel","Titel + Album","Eget val"]);standard.SelectedIndex=state.RepairFields.ToHashSet().SetEquals(["Artist","Titel"])?0:state.RepairFields.ToHashSet().SetEquals(["Titel","Album"])?1:2;
        var matches=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,HorizontalScrollbar=true,
            IntegralHeight=false};
        var hint=new Label{AutoSize=true};
        var bar=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};
        var preview=new Button{Text="Förhandsgranska",AutoSize=true};
        var apply=new Button{Text="Reparera markerade",AutoSize=true,Enabled=false};
        var close=new Button{Text="Stäng",AutoSize=true,DialogResult=DialogResult.Cancel};
        bar.Controls.AddRange([preview,apply,close]);form.CancelButton=close;
        Caption("Död länk");Row(missing,new(SizeType.AutoSize));
        Caption("Sök i fysiskt bibliotek");Row(library,new(SizeType.AutoSize));
        Caption("Matcha alla valda fält");Row(standard,new(SizeType.AutoSize));
        Row(fields,new(SizeType.Absolute,100));Row(hint,new(SizeType.AutoSize));
        Row(matches,new(SizeType.Percent,100));Row(bar,new(SizeType.AutoSize));form.Controls.Add(layout);
        int revision=0;
        bool preset=false;
        void ClearPreview(){
            revision++;matches.Items.Clear();apply.Enabled=false;
            preview.Enabled=missing.SelectedItem!=null && library.SelectedIndex>=0;
            hint.Text=missing.SelectedItem==null?"Inga döda länkar i mappen eller dess undermappar.":"Förhandsgranska för att hitta ersättningsfiler.";
        }
        void LoadLinks(){
            missing.Items.Clear();missing.Items.AddRange(db.MissingLinks(node).ToArray());
            if(missing.Items.Count>0)missing.SelectedIndex=0;
            ClearPreview();
        }
        fields.ItemCheck+=(_,_)=>{if(!preset)standard.SelectedIndex=2;ClearPreview();};
        standard.SelectedIndexChanged+=(_,_)=>{
            if(standard.SelectedIndex==2)return;
            preset=true;
            try{
                for(int i=0;i<fields.Items.Count;i++){
                    string field=(string)fields.Items[i];
                    fields.SetItemChecked(i,field=="Titel" || field==(standard.SelectedIndex==0?"Artist":"Album"));
                }
            }finally{preset=false;}
            ClearPreview();
        };
        missing.SelectedIndexChanged+=(_,_)=>ClearPreview();
        library.SelectedIndexChanged+=(_,_)=>ClearPreview();
        string[] Fields()=>fields.CheckedItems.Cast<string>().ToArray();
        matches.ItemCheck+=(_,e)=>apply.Enabled=matches.CheckedIndices.Cast<int>().Any(i=>i!=e.Index) || e.NewValue==CheckState.Checked;
        preview.Click+=async (_,_)=>{
            if(missing.SelectedItem is not Library.MissingLink link || library.SelectedIndex<0)return;
            ClearPreview();int version=revision;string root=roots[library.SelectedIndex];var selected=Fields();
            try{
                hint.Text="Söker…";
                var found=await Task.Run(()=>db.RepairCandidates(link,root,selected));
                if(form.IsDisposed || version!=revision)return;
                matches.Items.AddRange(found.ToArray());
                if(found.Count==1)matches.SetItemChecked(0,true);
                if(found.Count>0){matches.SelectedIndex=0;matches.Focus();}
                hint.Text=found.Count==0?"Inga träffar. Prova andra fält eller ett annat bibliotek.":$"{found.Count} träffar. Markera ersättningsfiler med mellanslag.";
            }catch(Exception ex){if(!form.IsDisposed && version==revision)hint.Text=ex.Message;}
        };
        apply.Click+=(_,_)=>{
            if(missing.SelectedItem is not Library.MissingLink link)return;
            try{
                db.RepairLink(link,roots[library.SelectedIndex],Fields(),matches.CheckedItems.Cast<string>().ToArray());
                LoadLinks();
            }catch(Exception ex){ClearPreview();hint.Text=ex.Message;}
        };
        LoadLinks();
        if(initialPath!=null){
            var item=missing.Items.Cast<Library.MissingLink>().FirstOrDefault(l=>StringComparer.OrdinalIgnoreCase.Equals(l.Path,initialPath));
            if(item!=null)missing.SelectedItem=item;
        }
        ShowThemedDialog(form,this);
        state.RepairFields=Fields();if(library.SelectedIndex>=0)state.RepairRoot=roots[library.SelectedIndex];
        ReloadFolderView();
    }
}
