namespace MyLibrary.UI;

internal sealed class RecycleProgress : Form
{
    readonly string[] paths;
    readonly Action<int,nint> move;
    readonly Label current=new(){Dock=DockStyle.Fill,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
    readonly Label count=new(){AutoSize=true};
    readonly ProgressBar bar=new(){Dock=DockStyle.Fill,Minimum=0,Height=22};
    bool finished;
    public int Completed {get;private set;}
    public Exception? Error {get;private set;}

    public RecycleProgress(Form owner,string[] paths,Action<int,nint> move)
    {
        this.paths=paths;
        this.move=move;
        Text="Flyttar till papperskorgen";
        Font=owner.Font;BackColor=owner.BackColor;ForeColor=owner.ForeColor;
        FormBorderStyle=FormBorderStyle.FixedDialog;StartPosition=FormStartPosition.CenterParent;
        ShowInTaskbar=false;ControlBox=false;ClientSize=new(560,125);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new(12),ColumnCount=1,RowCount=3};
        layout.ColumnStyles.Add(new(SizeType.Percent,100));
        layout.RowStyles.Add(new(SizeType.Percent,100));
        layout.RowStyles.Add(new(SizeType.Absolute,30));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.Controls.Add(current,0,0);layout.Controls.Add(bar,0,1);layout.Controls.Add(count,0,2);Controls.Add(layout);
        bar.Maximum=paths.Length;
        Display(0);
    }

    void Display(int completed)
    {
        Completed=completed;
        bar.Value=completed;
        count.Text=$"{completed:N0} av {paths.Length:N0} filer flyttade";
        if(completed<paths.Length)current.Text=paths[completed];
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        nint ownerHandle=Handle;
        var worker=new Thread(()=>{
            Exception? failure=null;
            try{
                for(int i=0;i<paths.Length;i++){
                    move(i,ownerHandle);
                    int completed=i+1;
                    Invoke(()=>Display(completed));
                }
            }catch(Exception ex){failure=ex;}
            BeginInvoke(()=>{Error=failure;finished=true;Close();});
        }){IsBackground=true,Name="MyLibrary papperskorg"};
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if(!finished)e.Cancel=true;
        base.OnFormClosing(e);
    }
}
