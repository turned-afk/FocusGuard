using System;
using System.Drawing;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class AppForm:Form {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int id,ref int value,int size);
    static readonly PrivateFontCollection fonts=new PrivateFontCollection();
    [DllImport("gdi32.dll")] static extern IntPtr AddFontMemResourceEx(IntPtr data,int size,IntPtr reserved,ref uint count);
    public static readonly FontFamily Face=LoadFace();
    static FontFamily LoadFace(){
        using(var s=typeof(AppForm).Assembly.GetManifestResourceStream("Manrope.ttf"))
        using(var reader=new System.IO.BinaryReader(s)){
            var bytes=reader.ReadBytes((int)s.Length);
            var p=Marshal.AllocCoTaskMem(bytes.Length);
            Marshal.Copy(bytes,0,p,bytes.Length);
            uint count=0;
            AddFontMemResourceEx(p,bytes.Length,IntPtr.Zero,ref count);
            fonts.AddMemoryFont(p,bytes.Length);
            return fonts.Families[0];
        }
    }
    [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr h,string name,string list);
    protected override void OnControlAdded(ControlEventArgs e){
        base.OnControlAdded(e);
        var c=e.Control;
        if(c is TextBoxBase||c is ListBox||c is NumericUpDown){
            EventHandler dark=(sender,args)=>SetWindowTheme(c.Handle,"DarkMode_Explorer",null);
            c.HandleCreated+=dark;
            if(c.IsHandleCreated)dark(null,null);
        }
    }
#if TEST
    public static string PreviewName;
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        if(PreviewName==null)return;
        using(var b=new Bitmap(ClientSize.Width,ClientSize.Height)){
            using(var background=Graphics.FromImage(b))background.Clear(BackColor);
            foreach(Control c in Controls)if(c.Visible)using(var a=new Bitmap(c.Width,c.Height)){
                c.DrawToBitmap(a,c.ClientRectangle);
                using(var g=Graphics.FromImage(b))g.DrawImageUnscaled(a,c.Location);
            }
            b.Save(PreviewName+".png");
        }
        Close();
    }
#endif
    public AppForm(){Font=new Font(Face,14,FontStyle.Regular,GraphicsUnit.Pixel);}
    public static void Frame(IntPtr h){
        int dark=1,rounded=2,title=0x1F1510;
        DwmSetWindowAttribute(h,20,ref dark,4);
        DwmSetWindowAttribute(h,33,ref rounded,4);
        DwmSetWindowAttribute(h,35,ref title,4);
    }
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Frame(Handle);}
}
class TrayMenu:ContextMenuStrip {
    static readonly Color panel=Color.FromArgb(22,30,44);
    public TrayMenu(){
        ShowImageMargin=false;BackColor=panel;ForeColor=Color.WhiteSmoke;
        Font=new Font(AppForm.Face,14,FontStyle.Regular,GraphicsUnit.Pixel);
        Renderer=new DarkRenderer();Padding=new Padding(5);
    }
    protected override void OnItemAdded(ToolStripItemEventArgs e){
        base.OnItemAdded(e);
        if(!(e.Item is ToolStripSeparator))e.Item.Padding=new Padding(10,7,10,7);
    }
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);AppForm.Frame(Handle);}
    class DarkRenderer:ToolStripRenderer {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(panel);}
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            if(e.Item.Selected&&e.Item.Enabled)using(var b=new SolidBrush(Color.FromArgb(40,57,75)))e.Graphics.FillRectangle(b,new Rectangle(Point.Empty,e.Item.Size));
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
            e.TextColor=!e.Item.Enabled?Color.FromArgb(169,185,204):e.Item.Selected?Color.FromArgb(121,235,201):Color.WhiteSmoke;
            TextRenderer.DrawText(e.Graphics,e.Text,e.TextFont,e.TextRectangle,e.TextColor,e.TextFormat);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
            using(var p=new Pen(Color.FromArgb(56,69,87)))e.Graphics.DrawLine(p,8,3,e.Item.Width-8,3);
        }
    }
}
