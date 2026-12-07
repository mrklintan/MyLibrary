using System.Data;
using System.Text.RegularExpressions;
using MyLibrary.Search;

namespace MyLibrary.UI;

public partial class Desk
{
    void SearchDuplicateMarks(Form owner,DataTable rows,DuplicateMarks marks,bool add)
    {
        using var form=new Form{Text="Sök och markera dubletter",ClientSize=new(700,430),MinimumSize=new(530,350),
            StartPosition=FormStartPosition.CenterParent,Font=Font};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new(10),RowCount=5,ColumnCount=1};
        layout.ColumnStyles.Add(new(SizeType.Percent,100));
        foreach(var style in new[]{SizeType.AutoSize,SizeType.AutoSize,SizeType.AutoSize,SizeType.Percent,SizeType.AutoSize})
            layout.RowStyles.Add(new(style,style==SizeType.Percent?100:0));
        var options=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};
        var field=Choice(145,Engine.Fields.Keys.Concat(["Sökväg",DuplicateQuality.Lower,DuplicateQuality.Better]).ToArray());
        if(field.Items.Contains(state.DuplicateSearchField))field.SelectedItem=state.DuplicateSearchField;
        var mode=Choice(180,["Lägg till markering","Ta bort markering"]);mode.SelectedIndex=add?0:1;
        var regex=new CheckBox{Text="Regex",AutoSize=true,Checked=state.DuplicateSearchRegex};
        options.Controls.AddRange([field,mode,regex]);
        var input=new TextBox{Dock=DockStyle.Fill,PlaceholderText="Söktext eller reguljärt uttryck"};
        var count=new Label{AutoSize=true,Text="Förhandsgranska för att se vilka filer som ändras."};
        var preview=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true};
        var actions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};
        var find=new Button{Text="Förhandsgranska",AutoSize=true};
        var apply=new Button{Text="Verkställ",AutoSize=true,Enabled=false,DialogResult=DialogResult.OK};
        var cancel=new Button{Text="Avbryt",AutoSize=true,DialogResult=DialogResult.Cancel};
        actions.Controls.AddRange([find,apply,cancel]);
        layout.Controls.Add(options,0,0);layout.Controls.Add(input,0,1);layout.Controls.Add(count,0,2);
        layout.Controls.Add(preview,0,3);layout.Controls.Add(actions,0,4);form.Controls.Add(layout);
        List<string> matches=[];
        void InvalidatePreview(){matches.Clear();preview.Items.Clear();apply.Enabled=false;count.Text="Förhandsgranska för att se vilka filer som ändras.";form.AcceptButton=find;}
        bool Quality()=>field.Text is DuplicateQuality.Lower or DuplicateQuality.Better;
        input.Enabled=regex.Enabled=!Quality();
        using var stopped=new CancellationTokenSource();
        var token=stopped.Token;
        form.FormClosing+=(_,_)=>stopped.Cancel();
        input.TextChanged+=(_,_)=>InvalidatePreview();field.SelectedIndexChanged+=(_,_)=>{input.Enabled=regex.Enabled=!Quality();InvalidatePreview();};
        field.SelectionChangeCommitted+=(_,_)=>form.BeginInvoke(()=>{if(input.Enabled)input.Focus();else find.Focus();});
        mode.SelectedIndexChanged+=(_,_)=>InvalidatePreview();regex.CheckedChanged+=(_,_)=>InvalidatePreview();
        find.Click+=async (_,_)=>{
            InvalidatePreview();
            try{
                var quality=Quality();
                var better=field.Text==DuplicateQuality.Better;
                if(quality){options.Enabled=find.Enabled=false;count.Text="Jämför filer i varje grupp…";}
                var paths=quality?await Task.Run(()=>DuplicateQuality.Find(rows,better,token)):
                    DuplicateMarks.Find(rows,field.Text,input.Text,regex.Checked);
                if(stopped.IsCancellationRequested)return;
                matches=paths.Where(p=>marks.Contains(p)!=(mode.SelectedIndex==0)).ToList();
                preview.Items.AddRange(matches.ToArray());count.Text=$"{matches.Count} markeringar ändras.";
                apply.Enabled=matches.Count>0;
                if(apply.Enabled){form.AcceptButton=apply;apply.Focus();}
            }catch(ArgumentException ex){count.Text=ex.Message;}
             catch(RegexMatchTimeoutException){count.Text="Uttrycket tog för lång tid. Begränsa sökningen.";}
             catch(OperationCanceledException) when(stopped.IsCancellationRequested){}
             finally{if(!stopped.IsCancellationRequested){options.Enabled=find.Enabled=true;}}
        };
        form.AcceptButton=find;form.CancelButton=cancel;form.Shown+=(_,_)=>{if(input.Enabled)input.Focus();else find.Focus();};
        var result=ShowThemedDialog(form,owner);
        state.DuplicateSearchField=field.Text;
        state.DuplicateSearchRegex=regex.Checked;
        if(result==DialogResult.OK)marks.Apply(matches,mode.SelectedIndex==0);
    }
}
