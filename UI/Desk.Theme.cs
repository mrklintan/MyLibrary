namespace MyLibrary.UI;
public partial class Desk
{

    AppTheme Palette => state.Dark ? AppTheme.Dark : AppTheme.Light;

    DialogResult ShowThemedDialog(Form dialog,Form owner){
        Palette.Apply(dialog);
        return dialog.ShowDialog(owner);
    }

    void ConfigureRibbon(){
        tree.DrawNode+=(_,e)=>{
            if(dropTarget!=null && e.Node==dropTarget){
                var label=dropTarget.Bounds;
                var row=Rectangle.FromLTRB(label.Left,label.Top,tree.ClientSize.Width,label.Bottom);
                if(row.Width<=1)return;
                using var fill=new SolidBrush(Palette.DropTarget);
                e.Graphics.FillRectangle(fill,row);
                using var outline=new Pen(Palette.SelectedText);
                e.Graphics.DrawRectangle(outline,row.X,row.Y,row.Width-1,row.Height-1);
                string hint=movingFolder!=null?"Flytta hit":$"+ {dragTracks.Length} {(dragTracks.Length==1?"fil":"filer")}";
                var flags=TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
                int badge=TextRenderer.MeasureText(hint,tree.Font).Width+8;
                row.Inflate(-3,0);
                if(row.Width>badge+48){
                    TextRenderer.DrawText(e.Graphics,hint,tree.Font,row,Palette.SelectedText,flags|TextFormatFlags.Right);
                    row.Width-=badge;
                }
                TextRenderer.DrawText(e.Graphics,dropTarget.Text,tree.Font,row,Palette.SelectedText,flags|TextFormatFlags.EndEllipsis);
                return;
            }
            if (!state.Dark || tree.Focused || e.Node==null || e.Node!=tree.SelectedNode) { e.DrawDefault=true; return; }
            using var brush=new SolidBrush(Palette.InactiveSelection);
            var bounds=e.Node.Bounds;
            e.Graphics.FillRectangle(brush,bounds);
            TextRenderer.DrawText(e.Graphics,e.Node.Text,tree.Font,bounds,Palette.SelectedText,
                TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter);
        };
        tree.GotFocus+=(_,_)=>tree.Invalidate();
        tree.LostFocus+=(_,_)=>tree.Invalidate();
        foreach(var combo in new[]{join,field,mode}){
            combo.FlatStyle=FlatStyle.Flat;
            combo.DrawMode=DrawMode.OwnerDrawFixed;
            combo.DrawItem+=(_,e)=>{
                if(e.Index<0)return;
                bool selected=e.State.HasFlag(DrawItemState.Selected)&&!e.State.HasFlag(DrawItemState.ComboBoxEdit);
                using var brush=new SolidBrush(selected?Palette.Selection:combo.BackColor);
                e.Graphics.FillRectangle(brush,e.Bounds);
                TextRenderer.DrawText(e.Graphics,combo.GetItemText(combo.Items[e.Index]),combo.Font,e.Bounds,
                    selected?Palette.SelectedText:combo.ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
                e.DrawFocusRectangle();
            };
        }
    }
    void ApplyMenuTheme(){
        tree.DrawMode=TreeViewDrawMode.OwnerDrawText;
        tree.Invalidate();
        foreach(var menu in new[]{fileMenu,folderMenu,columnMenu,savedMenu,hiddenRootsMenu,collectionMenu})StyleMenu(menu);
    }
    void StyleMenu(ContextMenuStrip menu)=>Palette.ApplyMenu(menu);
}
