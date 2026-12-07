using System.Data;
using MyLibrary.App;
using MyLibrary.Data;

namespace MyLibrary.UI;

public partial class Desk
{
    void ReviewDuplicateGroup(long view,long group)
    {
        using var dialog=new Form{Text="Granska dubletter",Font=Font,
            ClientSize=new(1040,530),MinimumSize=new(540,300),StartPosition=FormStartPosition.CenterParent};
        if(!state.DuplicateBounds.IsEmpty){dialog.StartPosition=FormStartPosition.Manual;dialog.Bounds=VisibleBounds(state.DuplicateBounds);}
        if(state.DuplicateMaximized)dialog.WindowState=FormWindowState.Maximized;
        var files=new ListView{View=View.Details,FullRowSelect=true,HideSelection=false,MultiSelect=false,AllowColumnReorder=true,
            Dock=DockStyle.Fill};
        DataTable ReadRows()=>db.Query(Library.BuildQuery("",true,[],viewId:view,groups:true,fileDetails:true));
        DataTable rows=ReadRows();
        var first=new[]{"Markering","Filnamn","Artist","Titel","Album","Storlek","Längd","Ändrad","Sökväg"};
        var names=first.Concat(rows.Columns.Cast<DataColumn>().Select(c=>c.ColumnName)).Distinct().ToArray();
        var hiddenWidths=new Dictionary<string,int>();
        foreach(var name in names){
            int width=name switch{"Filnamn"=>210,"Sökväg"=>420,"Titel"=>170,"Artist" or "Album" or "Ändrad"=>135,_=>95};
            files.Columns.Add(name,name,width);
        }
        foreach(var col in state.DuplicateColumns.OrderBy(c=>c.Position)){
            var name=col.Name=="Byte"?"Storlek":col.Name;
            if(files.Columns[name] is not {} header)continue;
            header.Width=Math.Max(25,col.Width);header.DisplayIndex=Math.Clamp(col.Position,0,files.Columns.Count-1);
            if(col.Hidden){hiddenWidths[name]=header.Width;header.Width=0;}
        }
        files.ColumnWidthChanging+=(_,e)=>{
            if(hiddenWidths.ContainsKey(files.Columns[e.ColumnIndex].Text)){e.Cancel=true;e.NewWidth=0;}
        };
        using var chooser=new ContextMenuStrip();
        using var headerMenu=new DuplicateHeader(location=>{
            while(chooser.Items.Count>0)chooser.Items[0].Dispose();
            foreach(var header in files.Columns.Cast<ColumnHeader>().OrderBy(c=>c.DisplayIndex)){
                string name=header.Text;
                var entry=AddCommand(chooser,name,()=>{
                    if(hiddenWidths.Remove(name,out int width))header.Width=width;
                    else{hiddenWidths[name]=Math.Max(25,header.Width);header.Width=0;}
                });
                entry.Checked=!hiddenWidths.ContainsKey(name);
                entry.Enabled=!entry.Checked || files.Columns.Count-hiddenWidths.Count>1;
            }
            StyleMenu(chooser);chooser.Show(location);
        });
        files.HandleCreated+=(_,_)=>headerMenu.Attach(files);
        files.HandleDestroyed+=(_,_)=>headerMenu.Dispose();
        string sortName="";bool descending=false;
        files.ColumnClick+=(_,e)=>{
            string name=files.Columns[e.Column].Text;
            descending=name==sortName && !descending;sortName=name;
            files.ListViewItemSorter=new DuplicateColumnComparer(name,descending);
        };
        var path=new TextBox{Dock=DockStyle.Fill,ReadOnly=true};
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};
        Button Action(string text)=>new(){Text=text,AutoSize=true,FlatStyle=FlatStyle.Flat};
        var listen=Action("Lyssna");var search=Action("Sök och markera…");var undo=Action("Ångra markering");
        var recycle=Action("Till papperskorgen…");var close=Action("Stäng");
        var total=new Label{AutoSize=true,Margin=new(8)};
        actions.Controls.AddRange([listen,search,undo,recycle,close,total]);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new(10),ColumnCount=1,RowCount=3};
        layout.ColumnStyles.Add(new(SizeType.Percent,100));layout.RowStyles.Add(new(SizeType.Percent,100));
        layout.RowStyles.Add(new(SizeType.AutoSize));layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.Controls.Add(files,0,0);layout.Controls.Add(path,0,1);layout.Controls.Add(actions,0,2);dialog.Controls.Add(layout);

        var savedMarks=db.ReviewMarks(view).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var marks=new DuplicateMarks(savedMarks);
        // Keep the red marking visible even when the native selection highlight is active.
        files.OwnerDraw=true;
        files.DrawColumnHeader+=(_,e)=>e.DrawDefault=true;
        files.DrawItem+=(_,e)=>{if(files.View!=View.Details)e.DrawDefault=true;};
        files.DrawSubItem+=(_,e)=>{
            if(e.Item==null || e.SubItem==null || !marks.Contains(FileOf(e.Item))){e.DrawDefault=true;return;}
            using var background=new SolidBrush(e.Item.Selected?Palette.MarkedSelection:e.Item.BackColor);
            e.Graphics.FillRectangle(background,e.Bounds);
            TextRenderer.DrawText(e.Graphics,e.SubItem.Text,files.Font,e.Bounds,Palette.SelectedText,
                TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            if(e.Item.Focused && e.ColumnIndex==0)ControlPaint.DrawFocusRectangle(e.Graphics,e.Bounds,Palette.SelectedText,Palette.MarkedSelection);
        };

        ListViewItem? Selected()=>files.SelectedItems.Count==1?files.SelectedItems[0]:null;
        static string FileOf(ListViewItem item)=>(string)((DataRow)item.Tag!)["Sökväg"];
        void UpdateActions(){
            var item=Selected();path.Text=item==null?"":FileOf(item);
            listen.Enabled=item!=null; recycle.Enabled=item!=null || marks.Count>0;
            recycle.Text=marks.Count>0?$"Till papperskorgen ({marks.Count})…":"Till papperskorgen…";
            undo.Enabled=marks.CanUndo;
            total.Text=$"{files.Groups.Count} grupper · {marks.Count} markerade";
        }
        void PaintMarks(){
            files.BeginUpdate();
            try{foreach(ListViewItem item in files.Items){
                bool red=marks.Contains(FileOf(item));
                item.Text=red?"● Markerad":"";
                item.BackColor=red?Palette.Marked:Palette.Surface;
                item.ForeColor=red?Palette.SelectedText:Palette.Text;
            }}finally{files.EndUpdate();}
            UpdateActions();
        }
        void LoadRows(bool refresh=true){
            if(refresh)rows=ReadRows();
            files.BeginUpdate();
            try{
                files.Items.Clear();files.Groups.Clear();
                foreach(var single in rows.AsEnumerable().GroupBy(r=>r.Field<long>("Dublettgrupp"))
                    .Where(g=>g.Count()==1).Select(g=>g.First()).ToList())rows.Rows.Remove(single);
                foreach(var copies in rows.AsEnumerable().GroupBy(r=>r.Field<long>("Dublettgrupp"))){
                    var block=new ListViewGroup($"Grupp {copies.Key}   ·   {copies.Count()} filer");
                    files.Groups.Add(block);
                    foreach(var row in copies){
                        var cells=names.Select(name=>name=="Markering"?"":row[name] is long number
                            ?MediaColumns.Format(name,number):row[name].ToString()??"").ToArray();
                        var item=new ListViewItem(cells,block){Tag=row};
                        files.Items.Add(item);
                    }
                }
                marks.Reconcile(files.Items.Cast<ListViewItem>().Select(FileOf));
            }finally{files.EndUpdate();}
            PaintMarks();
        }
        void Toggle(){if(Selected() is {} item){string p=FileOf(item);marks.Apply([p],!marks.Contains(p));PaintMarks();}}
        long[] FullGroups()=>rows.AsEnumerable().GroupBy(r=>r.Field<long>("Dublettgrupp"))
            .Where(g=>g.All(r=>marks.Contains((string)r["Sökväg"]))).Select(g=>g.Key).Order().ToArray();
        static string Warning(long[] groups)=>groups.Length==1
            ? $"Alla filer i grupp {groups[0]} är markerade."
            : $"Alla filer i grupperna {string.Join(", ",groups)} är markerade.";
        void Search(bool add){
            var before=FullGroups();
            SearchDuplicateMarks(dialog,rows,marks,add);
            PaintMarks();
            var newlyFull=FullGroups().Except(before).ToArray();
            if(newlyFull.Length>0)
                MessageBox.Show(dialog,Warning(newlyFull),"Helt markerade grupper",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            files.Focus();
        }
        void Undo(){marks.Undo();PaintMarks();}
        void Recycle(){
            var chosen=marks.Count>0?files.Items.Cast<ListViewItem>().Where(i=>marks.Contains(FileOf(i))).ToArray():
                Selected() is {} selected?[selected]:Array.Empty<ListViewItem>();
            if(chosen.Length==0)return;
            var complete=FullGroups();
            string question=chosen.Length==1?FileOf(chosen[0]):$"{chosen.Length} markerade filer i {chosen.Select(i=>i.Group).Distinct().Count()} grupper";
            if(MessageBox.Show(dialog,$"Flytta till papperskorgen?\n\n{question}",dialog.Text,MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            if(complete.Length>0 && MessageBox.Show(dialog,
                Warning(complete)+"\n\nVill du flytta även den sista kopian i varje sådan grupp till papperskorgen?",
                "Bekräfta flytt av hela grupper",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            var batch=chosen.Select(item=>{
                var row=(DataRow)item.Tag!;
                var file=new Library.DuplicateFile(FileOf(item),(string)row["Artist"],(string)row["Titel"],
                    (string)row["Album"],row.Field<long>("Storlek"),row.Field<long>("Ändrad"));
                return (Group:row.Field<long>("Dublettgrupp"),File:file);
            }).ToArray();
            var paths=batch.Select(entry=>entry.File.Path).ToArray();
            using var progress=new RecycleProgress(dialog,paths,(index,owner)=>{
                var entry=batch[index];
                db.RecycleDuplicate(view,entry.Group,entry.File,p=>RecycleBin.Send(p,owner));
            });
            ShowThemedDialog(progress,dialog);
            if(lastChange is {} change && paths.Take(progress.Completed).Contains(change.Path,StringComparer.OrdinalIgnoreCase)){
                lastChange=null;change.Dispose();
            }
            BuildTree();ReloadFolderView();LoadRows();
            if(progress.Error is {} error)MessageBox.Show(dialog,$"{progress.Completed} av {paths.Length} filer flyttades.\n{error.Message}",dialog.Text);
        }
        listen.Click+=(_,_)=>{if(Selected() is {} item)TryCommand(()=>OpenFile(FileOf(item)));};
        search.Click+=(_,_)=>Search(true);undo.Click+=(_,_)=>Undo();recycle.Click+=(_,_)=>TryCommand(Recycle);
        files.DoubleClick+=(_,_)=>listen.PerformClick();files.SelectedIndexChanged+=(_,_)=>UpdateActions();
        files.KeyDown+=(_,e)=>{
            switch(e.KeyData){
                case Keys.Enter:listen.PerformClick();break;
                case Keys.Space:Toggle();break;
                case Keys.Delete:recycle.PerformClick();break;
                case Keys.Control|Keys.Z:Undo();break;
                case Keys.Add:files.BeginInvoke(()=>Search(true));break;
                case Keys.Subtract:files.BeginInvoke(()=>Search(false));break;
                default:return;
            }
            e.SuppressKeyPress=true;
        };
        files.KeyPress+=(_,e)=>{if(e.KeyChar is '+' or '-'){e.Handled=true;bool add=e.KeyChar=='+';files.BeginInvoke(()=>Search(add));}};
        using var menu=new ContextMenuStrip();
        ToolStripMenuItem Entry(string title,string glyph,string shortcut,Action run){
            var entry=AddCommand(menu,title,glyph,run);entry.ShortcutKeyDisplayString=shortcut;return entry;
        }
        var play=Entry("Lyssna","\uE768","Enter",()=>listen.PerformClick());
        var explorer=Entry("Visa i Utforskaren","\uE838","",()=>{if(Selected() is {} i)ShellFile.Reveal(FileOf(i));});
        menu.Items.Add(new ToolStripSeparator());
        var toggle=Entry("Markera fil","\uE73E","Space",Toggle);
        Entry("Sök och lägg till markeringar…","\uE710","+",()=>Search(true));
        Entry("Sök och ta bort markeringar…","\uE738","−",()=>Search(false));
        var undoItem=Entry("Ångra markering","\uE7A7","Ctrl+Z",Undo);
        menu.Items.Add(new ToolStripSeparator());
        var trash=Entry("Flytta till papperskorgen…","\uE74D","Delete",Recycle);
        files.MouseDown+=(_,e)=>{if(e.Button==MouseButtons.Right){
            var hit=files.GetItemAt(e.X,e.Y);files.SelectedItems.Clear();if(hit!=null){hit.Selected=true;hit.Focused=true;}
        }};
        menu.Opening+=(_,_)=>{
            var item=Selected();play.Enabled=explorer.Enabled=toggle.Enabled=item!=null;
            toggle.Text=item!=null && marks.Contains(FileOf(item))?"Avmarkera fil":"Markera fil";
            undoItem.Enabled=marks.CanUndo;trash.Enabled=recycle.Enabled;
            trash.Text=marks.Count>0?$"Flytta {marks.Count} markerade till papperskorgen…":"Flytta vald fil till papperskorgen…";
        };
        StyleMenu(menu);files.ContextMenuStrip=menu;
        close.DialogResult=DialogResult.Cancel;dialog.CancelButton=close;
        dialog.Shown+=(_,_)=>{
            var active=files.Items.Cast<ListViewItem>().FirstOrDefault(i=>((DataRow)i.Tag!).Field<long>("Dublettgrupp")==group)
                ??files.Items.Cast<ListViewItem>().FirstOrDefault();
            if(active!=null){active.Selected=true;active.Focused=true;active.EnsureVisible();}files.Focus();
        };
        dialog.FormClosing+=(_,e)=>{
            if(!savedMarks.SetEquals(marks.Paths)){
                try{db.SaveReviewMarks(view,marks.Paths);}
                catch(Microsoft.Data.Sqlite.SqliteException ex){
                    e.Cancel=true;dialog.DialogResult=DialogResult.None;
                    MessageBox.Show(dialog,"Markeringarna kunde inte sparas. De finns kvar i fönstret.\n"+ex.Message,
                        "Granska dubletter",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    return;
                }
            }
            state.DuplicateColumns=files.Columns.Cast<ColumnHeader>().Select(c=>new ColumnState(c.Text,hiddenWidths.GetValueOrDefault(c.Text,c.Width),c.DisplayIndex,hiddenWidths.ContainsKey(c.Text))).ToList();
            state.DuplicateMaximized=dialog.WindowState==FormWindowState.Maximized;
            state.DuplicateBounds=dialog.WindowState==FormWindowState.Normal?dialog.Bounds:dialog.RestoreBounds;
            state.Save(settingsPath);
        };
        LoadRows(false);ShowThemedDialog(dialog,this);
    }
}
