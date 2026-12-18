using MyLibrary.Data;
using MyLibrary.Shell.Theme;
using SW=System.Windows;
using C=System.Windows.Controls;
using Ui=Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

internal sealed partial class BatchEditWindow
{
    void AddTag()
    {
        var dialog=new Ui.FluentWindow{Title=UiText.Current["BatchNew"],Width=450,MinWidth=350,MinHeight=315,Height=335};
        var name=new C.TextBox();
        var value=new C.TextBox();
        SW.Automation.AutomationProperties.SetName(name,UiText.Current["BatchName"]);
        SW.Automation.AutomationProperties.SetName(value,UiText.Current["Value"]);
        var message=DialogFrame.ErrorLine();
        var add=DialogFrame.Primary(UiText.Current["Add"]);
        DialogFrame.Compose(dialog,new C.StackPanel{Children={
            DialogFrame.Caption(UiText.Current["BatchName"]),name,
            DialogFrame.Caption(UiText.Current["Value"]),value,message
        }},true,add,DialogFrame.Secondary(UiText.Current["Cancel"],true));
        dialog.Loaded+=(_,_)=>name.Focus();
        add.Click+=(_,_)=>{
            string key=name.Text.Trim();
            if(key.Length==0 || string.IsNullOrWhiteSpace(value.Text)){
                message.Text=UiText.Current["BatchBlank"];
                return;
            }
            if(key.Equals("EnergyLevel",StringComparison.OrdinalIgnoreCase) ||
                rows.Any(r=>r.Key.Frame=="TXXX" && r.Key.Name.Equals(key,StringComparison.OrdinalIgnoreCase))){
                message.Text=UiText.Current["NameAlreadyInUseChooseAnother"];
                return;
            }
            dialog.DialogResult=true;
        };
        if(WindowTheme.ShowDialog(dialog,new SW.Interop.WindowInteropHelper(this).Handle,dark)!=true)return;
        var field=new BatchSummary(new(new(name.Text.Trim(),"TXXX"),BatchFieldType.Text),"",0);
        selection=selection with{Fields=[..selection.Fields,field]};
        var row=new Row(field,RefreshPlan);
        int index=rows.FindIndex(r=>UiText.DisplayCulture.CompareInfo.Compare(Label(r.Key),Label(row.Key),System.Globalization.CompareOptions.IgnoreCase)>0);
        if(index<0)index=rows.Count;
        rows.Insert(index,row);
        list.Children.Insert(index,row.View);
        search.Clear();
        row.Value.Text=value.Text;
        row.Check.IsChecked=true;
        list.UpdateLayout();
        row.View.BringIntoView();
        row.Value.Focus();row.Value.SelectAll();
    }

    static string Problem(BatchKey key,BatchProblem problem)
    {
        string resource=problem switch{
            BatchProblem.InvalidNumber when key.Name=="Energi"=>"BatchEnergy",
            BatchProblem.InvalidNumber when key.Name=="År"=>"BatchYear",
            BatchProblem.InvalidNumber=>"BatchNumber",
            BatchProblem.AboveTotal=>"BatchTotal",
            BatchProblem.EmptyPart=>"BatchPart",
            _=>"BatchInvalid"
        };
        return UiText.Format(resource,Label(key));
    }
}
