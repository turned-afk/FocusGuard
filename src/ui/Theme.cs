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
            using(var background=Graphics.FromImage(b)){background.Clear(BackColor);OnPaint(new PaintEventArgs(background,ClientRectangle));}
            foreach(Control c in Controls)if(c.Visible)using(var a=new Bitmap(c.Width,c.Height)){
                c.DrawToBitmap(a,c.ClientRectangle);
                using(var g=Graphics.FromImage(b))g.DrawImageUnscaled(a,c.Location);
            }
            b.Save(PreviewName+".png");
        }
        Close();
    }
#endif
    internal static readonly Color Field=Color.FromArgb(31,34,48);
    internal static readonly Color Mint=Color.FromArgb(123,231,211);
    internal static readonly Color Violet=Color.FromArgb(179,166,255);
    internal static readonly Color Peach=Color.FromArgb(255,185,142);
    internal static Window.ActionButton ButtonFor(string caption,Rectangle bounds,Color tint,bool secondary=false){
        return new Window.ActionButton{Text=caption,Bounds=bounds,Tint=tint,Header=secondary,Tag="dialog",Cursor=Cursors.Hand,
            Font=new Font(Face,14,FontStyle.Bold,GraphicsUnit.Pixel)};
    }
    internal void FieldBox(Control input,Rectangle bounds){
        var host=new Panel{Bounds=bounds,BackColor=BackColor};
        input.Font=Font;input.BackColor=Field;input.ForeColor=ForeColor;
        var list=input as ListBox;
        if(list!=null){list.BorderStyle=BorderStyle.None;list.IntegralHeight=false;}
        var num=input as NumericUpDown;
        if(num!=null)num.BorderStyle=BorderStyle.None;
        var text=input as TextBox;
        if(text!=null)text.BorderStyle=BorderStyle.None;
        input.Bounds=new Rectangle(11,9,bounds.Width-22,bounds.Height-18);
        if(text!=null && text.Multiline){int line=TextRenderer.MeasureText("Ag",Font,Size.Empty,TextFormatFlags.NoPadding).Height;input.Height=input.Height/line*line;input.Top=(bounds.Height-input.Height)/2;}
        input.HandleCreated+=(s,e)=>SetWindowTheme(input.Handle,"DarkMode_Explorer",null);
        input.GotFocus+=(s,e)=>host.Invalidate();input.LostFocus+=(s,e)=>host.Invalidate();
        host.Paint+=(s,e)=>{
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(var path=Window.Round(new Rectangle(0,0,host.Width-1,host.Height-1),12))
            using(var brush=new SolidBrush(Field))
            using(var pen=new Pen(input.ContainsFocus?Mint:Color.FromArgb(51,55,75))){
                g.FillPath(brush,path);g.DrawPath(pen,path);
            }
        };
        host.Controls.Add(input);Controls.Add(host);
    }
    internal static DialogResult Notice(string message,string title="FocusGuard"){return Notice(null,message,title);}
    internal static DialogResult Notice(Form owner,string message,string title="FocusGuard",bool confirm=false,string accept="Удалить"){
        using(var f=new AppForm{Text=title,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
            StartPosition=owner==null?FormStartPosition.CenterScreen:FormStartPosition.CenterParent}){
            int h=Math.Max(54,Math.Min(290,TextRenderer.MeasureText(message,f.Font,new Size(386,0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+12));
            f.ClientSize=new Size(440,h+149);
            f.BackColor=Color.FromArgb(25,27,38);
            f.Paint+=(s,e)=>Brand.Draw(e.Graphics,Px(23),Px(20),Px(32));
            f.Controls.Add(new Label{Text=title=="FocusGuard"?(confirm?"Подтверждение":"Обрати внимание"):title,UseMnemonic=false,
                Font=new Font(Face,17,FontStyle.Bold,GraphicsUnit.Pixel),ForeColor=Peach,Bounds=new Rectangle(66,23,350,34)});
            var area=new Panel{Bounds=new Rectangle(24,70,392,h),AutoScroll=true};
            area.Controls.Add(new Label{Text=message,AutoSize=true,MaximumSize=new Size(370,0),UseMnemonic=false});
            f.Controls.Add(area);
            var ok=ButtonFor(confirm?accept:"Понятно",new Rectangle(264,h+86,152,42),confirm?Peach:Mint);
            ok.DialogResult=confirm?DialogResult.Yes:DialogResult.OK;f.Controls.Add(ok);f.AcceptButton=ok;
            if(confirm){
                var cancel=ButtonFor("Отмена",new Rectangle(24,h+86,138,42),Mint,true);
                cancel.DialogResult=DialogResult.Cancel;f.Controls.Add(cancel);f.CancelButton=cancel;f.ActiveControl=cancel;f.AcceptButton=cancel;
            }
            return owner==null?f.ShowDialog():f.ShowDialog(owner);
        }
    }
    internal static readonly float Zoom=ReadScale();
    static float ReadScale(){
        using(var g=Graphics.FromHwnd(IntPtr.Zero)){
            var area=Screen.PrimaryScreen.WorkingArea;
            return Math.Max(1f,Math.Min(g.DpiX/96f,Math.Min((area.Width-24)/904f,(area.Height-54)/522f)));
        }
    }
    internal static int Px(int v){return (int)Math.Round(v*Zoom);}
    internal static Rectangle Pixels(Rectangle r){return Rectangle.FromLTRB(Px(r.Left),Px(r.Top),Px(r.Right),Px(r.Bottom));}
    internal static Point Logical(Point pt){return new Point((int)(pt.X/Zoom),(int)(pt.Y/Zoom));}
    readonly System.Collections.Generic.List<Font> scaledFonts=new System.Collections.Generic.List<Font>();
    void ResizeTree(Control c){
        var bounds=c.Bounds;
        var list=c as ListBox;
        int line=list==null?0:list.ItemHeight;
        if(!(c is NumericUpDown))foreach(Control child in c.Controls)ResizeTree(child);
        var original=c.Font;
        var font=new Font(Face,original.Size*Zoom,original.Style,GraphicsUnit.Pixel);
        scaledFonts.Add(font);c.Font=font;
        if(list!=null&&list.DrawMode==DrawMode.OwnerDrawFixed)list.ItemHeight=Px(line);
        if(c!=this)c.Bounds=Pixels(bounds);
        if(c.MaximumSize.Width>0)c.MaximumSize=new Size(Px(c.MaximumSize.Width),Px(c.MaximumSize.Height));
    }
    bool sized;
    protected override void OnLoad(EventArgs e){
        if(!sized && Zoom!=1f){
            sized=true;
            var size=ClientSize;
            SuspendLayout();
            ResizeTree(this);
            ClientSize=new Size(Px(size.Width),Px(size.Height));
            ResumeLayout(true);
            if(StartPosition==FormStartPosition.CenterParent)CenterToParent();
            if(StartPosition==FormStartPosition.CenterScreen)CenterToScreen();
        }
        base.OnLoad(e);
    }
    protected override void Dispose(bool disposing){
        base.Dispose(disposing);
        if(disposing){foreach(var font in scaledFonts)font.Dispose();scaledFonts.Clear();}
    }
    public AppForm(){AutoScaleMode=AutoScaleMode.None;Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);BackColor=Color.FromArgb(16,17,25);ForeColor=Color.WhiteSmoke;Font=new Font(Face,14,FontStyle.Regular,GraphicsUnit.Pixel);}
    public static void Frame(IntPtr h){
        int dark=1,rounded=2,title=0x191110;
        DwmSetWindowAttribute(h,20,ref dark,4);
        DwmSetWindowAttribute(h,33,ref rounded,4);
        DwmSetWindowAttribute(h,35,ref title,4);
    }
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Frame(Handle);}
}
class TrayMenu:ContextMenuStrip {
    static readonly Color panel=Color.FromArgb(25,27,38),dim=Color.FromArgb(166,173,196);
    static int P(int n){return AppForm.Px(n);}
    public TrayMenu(){
        ShowImageMargin=false;BackColor=panel;ForeColor=Color.WhiteSmoke;
        Font=new Font(AppForm.Face,P(14),FontStyle.Regular,GraphicsUnit.Pixel);
        Renderer=new DarkRenderer();Padding=new Padding(P(6));
        MinimumSize=new Size(P(342),0);MaximumSize=new Size(P(342),0);
    }
    protected override void OnItemAdded(ToolStripItemEventArgs e){
        base.OnItemAdded(e);
        e.Item.AutoSize=false;
        e.Item.Size=new Size(P(328),P(e.Item is ToolStripSeparator?11:Items.Count==1?50:39));
    }
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);AppForm.Frame(Handle);}
    class DarkRenderer:ToolStripRenderer {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(panel);}
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if(e.Item.Selected&&e.Item.Enabled)
                using(var path=Window.Round(new Rectangle(0,0,e.Item.Width-1,e.Item.Height-1),P(10)))
                using(var b=new SolidBrush(Color.FromArgb(48,52,72)))g.FillPath(b,path);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
            var g=e.Graphics;var item=e.Item;int w=item.Width,h=item.Height;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int mode=item.Tag is int?(int)item.Tag:-1;
            bool open=item.Owner.Items.IndexOf(item)==0,exit=item.Text=="Выйти";
            Color tint=mode==1?AppForm.Violet:mode==2?AppForm.Peach:AppForm.Mint;
            var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
            var text=new Rectangle(P(43),0,w-P(58),h);
            if(open){
                Brand.Draw(g,P(9),(h-P(26))/2,P(26));
                using(var font=new Font(AppForm.Face,P(15),FontStyle.Bold,GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g,item.Text,font,text,Color.WhiteSmoke,flags);
                using(var pen=new Pen(dim,P(2)))g.DrawLines(pen,new[]{new Point(w-P(20),h/2-P(5)),new Point(w-P(15),h/2),new Point(w-P(20),h/2+P(5))});
                return;
            }
            if(exit){
                var tone=item.Enabled?AppForm.Peach:dim;
                using(var pen=new Pen(tone,P(2))){
                    g.DrawArc(pen,P(15),h/2-P(7),P(14),P(14),-55,290);
                    g.DrawLine(pen,P(22),h/2-P(10),P(22),h/2);
                }
                TextRenderer.DrawText(g,item.Text,e.TextFont,text,tone,flags);
                if(!item.Enabled)TextRenderer.DrawText(g,"Идёт сессия",e.TextFont,text,dim,flags|TextFormatFlags.Right);
                return;
            }
            bool active=mode<0||Modes.Active(mode);
            using(var dot=new SolidBrush(active?tint:Color.FromArgb(90,97,122)))g.FillEllipse(dot,P(18),h/2-P(4),P(8),P(8));
            if(mode<0){TextRenderer.DrawText(g,item.Text,e.TextFont,text,tint,flags);return;}
            string status=!active?"Выкл":mode==0&&Modes.Delay!=0&&!Modes.Pending?"Бессрочно":(mode==0&&Modes.Pending?"Ещё ":"")+Modes.Left(mode);
            TextRenderer.DrawText(g,Modes.Names[mode],e.TextFont,text,Color.WhiteSmoke,flags);
            TextRenderer.DrawText(g,status,e.TextFont,text,active?tint:dim,flags|TextFormatFlags.Right);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
            using(var p=new Pen(Color.FromArgb(52,56,76)))e.Graphics.DrawLine(p,P(12),e.Item.Height/2,e.Item.Width-P(12),e.Item.Height/2);
        }
    }
}
public static class Brand {
    public static void Draw(System.Drawing.Graphics g,float x,float y,float size){
        var state=g.Save();
        g.TranslateTransform(x,y);g.ScaleTransform(size/64f,size/64f);
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
            path.AddArc(1,1,32,32,180,90);path.AddArc(31,1,32,32,270,90);
            path.AddArc(31,31,32,32,0,90);path.AddArc(1,31,32,32,90,90);path.CloseFigure();
            using(var b=new System.Drawing.Drawing2D.LinearGradientBrush(new System.Drawing.Rectangle(0,0,64,64),System.Drawing.Color.FromArgb(153,255,225),System.Drawing.Color.FromArgb(109,139,255),58f))g.FillPath(b,path);
        }
        using(var b=new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(14,18,36))){
            g.FillPolygon(b,new System.Drawing.Point[]{new System.Drawing.Point(15,16),new System.Drawing.Point(51,16),new System.Drawing.Point(44,25),new System.Drawing.Point(25,25),new System.Drawing.Point(25,45),new System.Drawing.Point(15,51)});
            g.FillPolygon(b,new System.Drawing.Point[]{new System.Drawing.Point(29,30),new System.Drawing.Point(43,30),new System.Drawing.Point(36,39),new System.Drawing.Point(29,39)});
        }
        g.Restore(state);
    }
}
