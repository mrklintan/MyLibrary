using MyLibrary.Data;

namespace MyLibrary.UI;

public partial class Desk
{
    void OpenGenreCleanup()=>OpenGenreCleanupFor("");
    void OpenGenreCleanupFor(string initialKey)
    {
        using var form=new Form{Text="Genre Cleanup",Font=Font,WindowState=FormWindowState.Maximized,
            MinimumSize=new Size(780,440),StartPosition=FormStartPosition.CenterParent};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(12),ColumnCount=2,RowCount=4};
        layout.ColumnStyles.Add(new(SizeType.Percent,25));layout.ColumnStyles.Add(new(SizeType.Percent,75));
        foreach(var row in new[]{new RowStyle(SizeType.AutoSize),new RowStyle(SizeType.Percent,100),
            new RowStyle(SizeType.AutoSize),new RowStyle(SizeType.AutoSize)})layout.RowStyles.Add(row);
        form.Controls.Add(layout);
        var sourceHeader=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
        sourceHeader.Controls.Add(new Label{Text="Källgenrer · antal låtar",AutoSize=true},0,0);
        var filter=new TextBox{Dock=DockStyle.Top,PlaceholderText="Filtrera källgenrer…",AccessibleName="Filtrera källgenrer"};
        sourceHeader.Controls.Add(filter,0,1);
        layout.Controls.Add(sourceHeader,0,0);
        var source=new ListBox{Dock=DockStyle.Fill,SelectionMode=SelectionMode.MultiExtended,IntegralHeight=false,
            FormattingEnabled=true,HorizontalScrollbar=true};
        layout.Controls.Add(source,0,1);
        var target=new ThemedComboBox{Width=260,DropDownStyle=ComboBoxStyle.DropDown,AutoCompleteMode=AutoCompleteMode.Suggest,
            AutoCompleteSource=AutoCompleteSource.ListItems,
            DrawMode=DrawMode.OwnerDrawFixed};
        var toolbar=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};
        var preview=new Button{Text="Förhandsgranska",AutoSize=true};
        var quotes=new CheckBox{Text="Visa med citat",AutoSize=true,Checked=true};
        toolbar.Controls.AddRange([new Label{Text="Målgenre",AutoSize=true,Margin=new Padding(3,7,3,3)},target,preview,quotes]);
        var scope=SourcePicker(initialKey);scope.Width=260;
        toolbar.Controls.AddRange([new Label{Text="Källa",AutoSize=true,Margin=new Padding(8,7,3,3)},scope]);
        layout.Controls.Add(toolbar,1,0);
        var list=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
            RowHeadersVisible=false,AutoGenerateColumns=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode=DataGridViewSelectionMode.FullRowSelect,EnableHeadersVisualStyles=false};
        foreach(var (prop,title,weight) in new[]{("Artist","Artist",14),("Title","Titel",19),("Before","Genre före",16),
            ("After","Genre efter",16),("Path","Sökväg",35)})
            list.Columns.Add(new DataGridViewTextBoxColumn{DataPropertyName=prop,HeaderText=title,FillWeight=weight});
        layout.Controls.Add(list,1,1);
        var hint=new Label{AutoSize=true,Text="Läser genrer…"};
        layout.Controls.Add(hint,0,2);layout.SetColumnSpan(hint,2);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};
        var apply=new Button{Text="Verkställ",AutoSize=true};
        form.AcceptButton=apply;
        var undo=new Button{Text="Förhandsgranska ångring",AutoSize=true};
        var cancel=new Button{Text="Avbryt",AutoSize=true,Enabled=false};
        var progress=new ProgressBar{Width=200,Minimum=0};
        actions.Controls.AddRange([apply,undo,cancel,progress]);layout.Controls.Add(actions,0,3);layout.SetColumnSpan(actions,2);

        List<Library.GenreTrack> tracks=[];
        List<Library.GenreCount> genres=[];
        Dictionary<string,int> targetCounts=[];
        Dictionary<string,Library.GenreCount> suggestions=[];
        string DisplayGenre(string name)=>quotes.Checked?"\""+name.Replace("\"","\"\"")+"\"":name;
        string CountLabel(Library.GenreCount g)=>$"{DisplayGenre(g.Name)} ({g.Count:N0})";
        target.DrawItem+=(_,e)=>{
            if(e.Index<0 || target.Items[e.Index] is not string name)return;
            bool selected=e.State.HasFlag(DrawItemState.Selected);
            using var background=new SolidBrush(selected?Palette.Selection:target.BackColor);
            e.Graphics.FillRectangle(background,e.Bounds);
            var color=selected?Palette.SelectedText:target.ForeColor;
            var flags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix;
            string count=$"({targetCounts[name]:N0})";
            var nameBounds=e.Bounds;
            nameBounds.Width=Math.Max(0,nameBounds.Width-TextRenderer.MeasureText(e.Graphics,count,target.Font).Width);
            TextRenderer.DrawText(e.Graphics,DisplayGenre(name),target.Font,nameBounds,color,flags|TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics,count,target.Font,e.Bounds,color,flags|TextFormatFlags.Right);
            e.DrawFocusRectangle();
        };
        source.Format+=(_,e)=>{
            if(e.ListItem is Library.GenreCount g)
                e.Value=suggestions.TryGetValue(g.Name,out var match)?$"{CountLabel(g)} → {CountLabel(match)}":CountLabel(g);
        };
        list.CellFormatting+=(_,e)=>{
            if(quotes.Checked && list.Columns[e.ColumnIndex].DataPropertyName is "Before" or "After" && e.Value is string value){
                e.Value=string.Join(" / ",value.Split(" / ",StringSplitOptions.None).Select(DisplayGenre));
                e.FormattingApplied=true;
            }
        };
        List<Library.GenreChange> plan=[],history=[];
        bool busy=true,undoing=false,updated=false,formatting=false;
        quotes.CheckedChanged+=(_,_)=>{
            var selected=source.SelectedIndices.Cast<int>().ToArray();
            var items=source.Items.Cast<object>().ToArray();
            int top=source.TopIndex;
            formatting=true;source.BeginUpdate();
            try{
                source.Items.Clear();source.Items.AddRange(items);
                foreach(int index in selected)source.SetSelected(index,true);
                if(top>=0 && top<items.Length)source.TopIndex=top;
            }finally{source.EndUpdate();formatting=false;}
            list.Invalidate();
        };
        CancellationTokenSource? cancellation=null;
        void Buttons(){
            scope.Enabled=filter.Enabled=source.Enabled=target.Enabled=!busy;
            preview.Enabled=!busy && source.SelectedIndices.Count>0 && target.Text.Trim().Length>0;
            apply.Enabled=!busy && plan.Count>0;undo.Enabled=!busy && history.Count>0;
            cancel.Enabled=cancellation!=null;
        }
        void ResetPreview(){
            plan=[];list.DataSource=null;undoing=false;apply.Text="Verkställ";progress.Value=0;
            hint.Text="Välj källgenrer och målgenre för att förhandsgranska låtarna.";Buttons();
        }
        void FilterSources(){
            source.BeginUpdate();
            try{
                source.Items.Clear();
                source.Items.AddRange(genres.Where(g=>g.Name.Contains(filter.Text,StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(g=>suggestions.ContainsKey(g.Name)).ToArray());
            }finally{source.EndUpdate();}
        }
        filter.TextChanged+=(_,_)=>{
            FilterSources();
            target.Text="";
            ResetPreview();
        };
        async Task RefreshGenres(){
            var selection=((ToolSource)scope.SelectedItem!).Query();
            var data=await Task.Run(()=>{
                var rows=db.GenreTracks(selection);
                var counts=Library.GenreCounts(rows);
                return (rows,counts,Library.GenreSuggestions(counts),db.PreviewGenreUndo(selection));
            });
            (tracks,genres,suggestions,history)=data;
            FilterSources();target.BeginUpdate();
            try{
                target.Items.Clear();
                targetCounts=genres.Where(g=>g.Name==g.Name.Trim()).ToDictionary(g=>g.Name,g=>g.Count);
                target.Items.AddRange(targetCounts.Keys.OrderBy(name=>name,
                    StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("sv-SE"),true)).ToArray());
                target.Text="";
            }finally{target.EndUpdate();}
        }
        void ShowPlan(List<Library.GenreChange> changes,bool isUndo){
            plan=changes;undoing=isUndo;list.DataSource=plan;
            hint.Text=$"{plan.Count:N0} {(plan.Count==1?"låt":"låtar")} i förhandsvisningen.";
            apply.Text=isUndo?"Ångra visade ändringar":"Verkställ";Buttons();
            if(isUndo && apply.Enabled)apply.Focus();
            else source.Focus();
        }
        void SuggestTarget(){
            if(source.SelectedItems.Count==1 && source.SelectedItem is Library.GenreCount genre)
                target.Text=suggestions.GetValueOrDefault(genre.Name)?.Name??"";
        }
        source.SelectedIndexChanged+=(_,_)=>{
            if(busy || formatting)return;
            ResetPreview();
            SuggestTarget();
        };
        target.TextChanged+=(_,_)=>{if(!busy)ResetPreview();};
        void RestoreRow(int row,int top){
            if(row<0 || source.Items.Count==0)return;
            source.TopIndex=Math.Clamp(top,0,source.Items.Count-1);
            source.SelectedIndex=Math.Min(row,source.Items.Count-1);
            SuggestTarget();
        }
        void ShowUpdated(List<string> notices){
            string details=string.Join(Environment.NewLine,notices.Take(10));
            if(notices.Count>10)details+=$"\n… och ytterligare {notices.Count-10} filer.";
            MessageBox.Show(form,details+"\n\nGenrelistan har uppdaterats.","Genre Cleanup – uppdaterad genrelista",
                MessageBoxButtons.OK,MessageBoxIcon.Information,MessageBoxDefaultButton.Button1);
        }
        preview.Click+=async (_,_)=>{
            if(busy)return;
            int row=source.SelectedIndex,top=source.TopIndex;
            var names=source.SelectedItems.Cast<Library.GenreCount>().Select(g=>g.Name).ToArray();
            string destination=target.Text;
            busy=true;ResetPreview();
            try{
                var affected=Library.GenreSources(tracks,names);
                var changes=Library.PreviewGenres(affected,names,destination);
                var notices=await Task.Run(()=>db.CheckGenreFiles(affected,force:changes.Count==0));
                if(notices.Count>0){
                    updated=true;await RefreshGenres();RestoreRow(row,top);
                    ShowUpdated(notices);
                }else{
                    ShowPlan(changes,false);
                    if(changes.Count==0)hint.Text="De valda låtarna har redan målgenren.";
                }
            }catch(Exception ex){hint.Text=ex.Message;}
            finally{busy=false;Buttons();source.Focus();}
        };
        source.MouseDown+=(_,e)=>{
            if(e.Clicks==2 && e.Button==MouseButtons.Left && source.IndexFromPoint(e.Location)>=0)preview.PerformClick();
        };
        bool enterHeld=false;
        source.PreviewKeyDown+=(_,e)=>{if(e.KeyData==Keys.Enter)e.IsInputKey=true;};
        source.KeyDown+=(_,e)=>{
            if(e.KeyData is Keys.Up or Keys.Down){
                ResetPreview();
                return; // Let the list move its selection.
            }
            if(e.KeyData!=Keys.Enter)return;
            e.SuppressKeyPress=true;
            if(enterHeld)return;
            enterHeld=true;
            (apply.Enabled?apply:preview).PerformClick();
        };
        source.KeyUp+=(_,e)=>{if(e.KeyCode==Keys.Enter)enterHeld=false;};
        source.LostFocus+=(_,_)=>enterHeld=false;
        list.KeyDown+=(_,e)=>{
            if(e.KeyData!=Keys.Enter)return;
            e.SuppressKeyPress=true;
            apply.PerformClick();
        };
        undo.Click+=(_,_)=>ShowPlan(history,true);
        cancel.Click+=(_,_)=>cancellation?.Cancel();
        form.FormClosing+=(_,e)=>{if(busy)e.Cancel=true;};
        async Task LoadSource(){
            busy=true;ResetPreview();history=[];tracks=[];genres=[];FilterSources();target.Items.Clear();target.Text="";
            try{await RefreshGenres();ResetPreview();}
            catch(Exception ex){hint.Text=ex.Message;}
            finally{busy=false;Buttons();}
        }
        scope.SelectedIndexChanged+=async (_,_)=>{if(!busy)await LoadSource();};
        form.Shown+=async (_,_)=>await LoadSource();
        apply.Click+=async (_,_)=>{
            if(busy || plan.Count==0)return;
            int resumeRow=undoing?-1:source.SelectedIndex;
            int topRow=source.TopIndex;
            busy=true;
            using var stopBatch=new CancellationTokenSource();cancellation=stopBatch;
            var changes=plan;string batch=Guid.NewGuid().ToString("N");
            string verb=undoing?"Ångrade":"Ändrade";
            progress.Value=0;progress.Maximum=changes.Count;Buttons();
            int completed=0,processed=0;
            var failures=new List<string>();
            IProgress<int> report=new Progress<int>(n=>{if(!form.IsDisposed && busy)progress.Value=Math.Min(n,progress.Maximum);});
            try{
                await Task.Run(()=>{
                    long next=0;
                    foreach(var change in changes){
                        if(stopBatch.IsCancellationRequested)break;
                        try{db.WriteGenreChange(change,batch);completed++;}
                        catch(Exception ex){
                            var track=new Library.GenreTrack(change.Path,change.Artist,change.Title,change.Before);
                            var notices=db.CheckGenreFiles([track],force:true);
                            failures.Add(notices.FirstOrDefault()??change.Path+" — "+ex.Message);
                        }
                        processed++;
                        if(Environment.TickCount64>=next){report.Report(processed);next=Environment.TickCount64+100;}
                    }
                });
                updated|=completed>0 || failures.Count>0;
                ResetPreview();
                await RefreshGenres();
                RestoreRow(resumeRow,topRow);
                progress.Value=processed;
                hint.Text=$"{verb} {completed:N0} av {changes.Count:N0} låtar. Fel: {failures.Count:N0}.";
                if(failures.Count>0)ShowUpdated(failures);
            }catch(Exception ex){hint.Text=ex.Message;}
            finally{
                busy=false;cancellation=null;Buttons();
                if(resumeRow>=0 && source.SelectedIndex>=0)source.Focus();
            }
        };
        Buttons();ShowThemedDialog(form,this);
        if(updated)ReloadFolderView();
    }
}
