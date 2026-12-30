using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Threading;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;

partial class Window:AppForm{
    static Color Hex(string code){return ColorTranslator.FromHtml("#"+code);}
    static readonly Color bg=Hex("10151F"),ink=Hex("F3F6FB"),muted=Hex("B4BFD1");
    static readonly Color[] accent={Hex("72EBC8"),Hex("C1AAFF"),Hex("FFB884")};
    readonly Button[] actions=new Button[3];
    readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer();
    internal static GraphicsPath Round(Rectangle r,int radius){
        var path=new GraphicsPath();
        int d=radius*2;
        path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    static Color Mix(Color a,Color b,float t){
        return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
    }
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    bool pending;
    int generation;
    long transition,lastFrame;
    float marker,fromMarker;
    readonly float[] glow=new float[3];
    int over=-1;
    Bitmap presetsFrame,statsFrame;
    const int contentTop=76;
    void ShowActions(bool visible){
        library.Visible=visible;
        foreach(var b in actions)b.Visible=visible;
    }
    void ReleaseFrames(){
        if(presetsFrame!=null)presetsFrame.Dispose();
        if(statsFrame!=null)statsFrame.Dispose();
        presetsFrame=statsFrame=null;
    }
    Bitmap RenderPage(bool stats){
        var b=new Bitmap(ClientSize.Width,ClientSize.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(b)){
            g.Clear(bg);g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            PaintContent(g,ClientRectangle,stats);
            if(!stats)foreach(Control c in Controls){
                var button=c as ActionButton;
                if(button==null||button.Top<contentTop)continue;
                var state=g.Save();
                g.TranslateTransform(button.Left,button.Top);
                g.SetClip(button.ClientRectangle);
                button.PaintFace(g);
                g.Restore(state);
            }
        }
        return b;
    }
    float phase,fromPhase;
    void PaintMotion(Graphics g){
        var area=new Rectangle(0,contentTop,ClientSize.Width,ClientSize.Height-contentTop);
        var state=g.Save();
        g.SetClip(area,CombineMode.Intersect);
        float opacity=Math.Abs(2f*phase-1f);
        opacity=opacity*opacity*(3f-2f*opacity);
        g.DrawImageUnscaled(phase<.5f?presetsFrame:statsFrame,0,0);
        using(var veil=new SolidBrush(Color.FromArgb((int)Math.Round(255*(1-opacity)),bg)))
            g.FillRectangle(veil,area);
        g.Restore(state);
    }
    void EnterPage(){
        if(presetsFrame==null){
            presetsFrame=RenderPage(false);statsFrame=RenderPage(true);
            ShowActions(false);
        }
        fromMarker=marker;fromPhase=phase;
        transition=Stopwatch.GetTimestamp();
        if(!SystemInformation.IsMenuAnimationEnabled){FinishPage();return;}
        Animate();
    }
    void MovePage(double ms){
        double t=Math.Min(1,ms/(300*Math.Max(.12,Math.Abs((statsPage?1:0)-fromPhase))));
        phase=fromPhase+((statsPage?1:0)-fromPhase)*(float)t;
        float progress=(float)(t*t*(3-2*t));
        marker=fromMarker+((statsPage?1:0)-fromMarker)*progress;
        if(t>=1){transition=0;phase=marker=statsPage?1:0;ReleaseFrames();ShowActions(!statsPage);}
        Invalidate(new Rectangle(0,63,ClientSize.Width,ClientSize.Height-63));
    }
    internal void FinishPage(){MovePage(330);}
#if TEST
    internal void VerifyMotion(){
        SelectPage(true);
        if(transition!=0){
            MovePage(150);
            if(marker<.45f||marker>.55f||actions[0].Visible)throw new Exception("motion midpoint");
            using(var picture=new Bitmap(Width,Height)){DrawToBitmap(picture,ClientRectangle);if(picture.GetPixel(70,170).ToArgb()!=bg.ToArgb())throw new Exception("fade midpoint");picture.Save("motion.png");}
            SelectPage(false);MovePage(65);SelectPage(true);
        }
        FinishPage();
        if(actions[0].Visible||statsFrame!=null)throw new Exception("stats transition");
        SelectPage(false);FinishPage();
        if(!actions[0].Visible||presetsFrame!=null)throw new Exception("presets transition");
    }
#endif
    void CancelMotion(){
        generation++;pending=false;transition=0;ReleaseFrames();if(!IsDisposed&&!Disposing)ShowActions(!statsPage);
        phase=marker=statsPage?1:0;
        Array.Clear(glow,0,3);over=-1;
    }
    void Animate(){
        if(!Visible||pending||IsDisposed||!IsHandleCreated)return;
        pending=true;
        int id=generation;
        lastFrame=Stopwatch.GetTimestamp();
        QueueFrame(id);
    }
    void QueueFrame(int id){
        // Wait off the UI thread, with at most one frame outstanding.
        ThreadPool.QueueUserWorkItem(delegate{
            long start=Stopwatch.GetTimestamp();
            if(DwmFlush()!=0||Stopwatch.GetTimestamp()-start<Stopwatch.Frequency/500)
                Thread.Sleep(16);
            try{
                BeginInvoke((Action)delegate{
                    if(id!=generation||IsDisposed)return;
                    Frame();
                    if(pending&&id==generation)QueueFrame(id);
                });
            }catch(InvalidOperationException){}
        });
    }
    static bool Ease(ref float value,float target,float step){
        if(value==target)return false;
        value+=(target-value)*step;
        if(Math.Abs(value-target)<.008f)value=target;
        return true;
    }
    void Frame(){
        long now=Stopwatch.GetTimestamp();
        float step=SystemInformation.IsMenuAnimationEnabled?(float)(1-Math.Exp(-20.0*(now-lastFrame)/Stopwatch.Frequency)):1f;
        lastFrame=now;
        bool busy=false;
        if(transition!=0){
            MovePage(1000.0*(now-transition)/Stopwatch.Frequency);
            busy=transition!=0;
        }
        for(int i=0;i<3;i++)if(Ease(ref glow[i],i==over?1:0,step)){
            Invalidate(new Rectangle(20+i*290,86,283,345));busy=true;
        }
        foreach(Control control in Controls){
            var b=control as ActionButton;
            if(b!=null)busy|=b.Step(step);
        }
        if(!busy)pending=false;
    }
    void Track(){if(statsPage)return;
        Point q=PointToClient(Cursor.Position);int next=-1;
        for(int i=0;i<3;i++)if(new Rectangle(22+i*290,88,278,340).Contains(q))next=i;
        if(next!=over){over=next;Animate();}
    }
    class ActionButton:Button{
        public bool Locked,Header;
        public Color Tint;
        bool hover,pressed;
        float light,depth;
        public ActionButton(){
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;DoubleBuffered=true;
            MouseEnter+=(s,e)=>{hover=true;UpdateMotion();};
            MouseLeave+=(s,e)=>{hover=false;pressed=false;UpdateMotion();};
            MouseDown+=(s,e)=>{pressed=e.Button==MouseButtons.Left;UpdateMotion();};
            MouseUp+=(s,e)=>{pressed=false;UpdateMotion();};
            MouseCaptureChanged+=(s,e)=>{if(!Capture){pressed=false;UpdateMotion();}};
            GotFocus+=(s,e)=>UpdateMotion();LostFocus+=(s,e)=>UpdateMotion();
            EnabledChanged+=(s,e)=>{if(!Enabled)hover=pressed=false;UpdateMotion();};
        }
        bool localPending;
        long localLast;
        void LocalFrame(){
            localPending=true;
            ThreadPool.QueueUserWorkItem(delegate{
                long start=Stopwatch.GetTimestamp();
                if(DwmFlush()!=0||Stopwatch.GetTimestamp()-start<Stopwatch.Frequency/500)Thread.Sleep(16);
                try{
                    BeginInvoke((Action)delegate{
                        localPending=false;
                        if(IsDisposed||!Visible)return;
                        long now=Stopwatch.GetTimestamp();
                        float step=(float)(1-Math.Exp(-24.0*(now-localLast)/Stopwatch.Frequency));
                        localLast=now;
                        if(Step(step))LocalFrame();
                    });
                }catch(InvalidOperationException){}
            });
        }
        void UpdateMotion(){
            var w=Parent as Window;
            if(w!=null&&w.Visible){w.Track();w.Animate();}
            else if(w==null&&IsHandleCreated&&Visible&&!IsDisposed){
                if(!SystemInformation.IsMenuAnimationEnabled){Step(1);return;}
                if(!localPending){localLast=Stopwatch.GetTimestamp();LocalFrame();}
            }
        }
        public bool Step(float step){
            bool changed=Ease(ref light,Enabled&&(hover||Focused&&ShowFocusCues)?1:0,step);
            changed|=Ease(ref depth,pressed?1:0,Math.Min(1,step*2));
            if(changed)Invalidate();return changed;
        }
        protected override void OnPaint(PaintEventArgs e){
            PaintFace(e.Graphics);
        }
        internal void PaintFace(Graphics g){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var back=new SolidBrush(Parent is Window&&!Header?Hex("191F2C"):Parent==null?bg:Parent.BackColor))g.FillRectangle(back,ClientRectangle);
            int inset=(int)Math.Round(depth*2);
            var rect=new Rectangle(1+inset,1+inset,Width-3-inset*2,Height-3-inset*2);
            Color fill=Header?Mix(Hex("192231"),Hex("214440"),light):Locked?Hex("28364A"):Mix(Tint,Color.White,.14f*light);
            using(var path=Round(rect,Header?14:13))
            using(var brush=new SolidBrush(Mix(fill,bg,depth*.14f))){
                g.FillPath(brush,path);
                if(Header)using(var pen=new Pen(Mix(Hex("344153"),Tint,light)))g.DrawPath(pen,path);
            }
            int dy=(int)Math.Round(depth);
            var bounds=ClientRectangle;bounds.Y+=dy;
            if(Header&&Tag==null){
                bounds.X+=13;
                using(var pen=new Pen(Tint,1.8f)){
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    for(int i=0;i<3;i++){
                        int y=Height/2-6+i*6+dy;
                        g.DrawLine(pen,20,y,21,y);g.DrawLine(pen,26,y,36-(i==2?4:0),y);
                    }
                }
            }
            TextRenderer.DrawText(g,Text,Font,bounds,Header?Mix(ink,Tint,light):Locked?Tint:bg,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.PreserveGraphicsTranslateTransform|TextFormatFlags.PreserveGraphicsClipping);
            if(Focused&&ShowFocusCues)using(var ring=Round(new Rectangle(4,4,Width-9,Height-9),10))
                using(var edge=new Pen(Header?Tint:bg))g.DrawPath(edge,ring);
        }
    }



    public Window(){
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="FocusGuard";BackColor=bg;DoubleBuffered=true;
        ClientSize=new Size(904,493);FormBorderStyle=FormBorderStyle.FixedSingle;
        StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;
        for(int i=0;i<3;i++){
            int mode=i;
            var button=new ActionButton{Tint=accent[i],Bounds=new Rectangle(42+i*290,355,238,49),Cursor=Cursors.Hand,Font=new Font(AppForm.Face,15,FontStyle.Bold,GraphicsUnit.Pixel)};
            button.Click+=(s,e)=>Change(mode);actions[i]=button;Controls.Add(button);
        }

        MouseMove+=(s,e)=>Track();MouseLeave+=(s,e)=>Track();
        VisibleChanged+=(s,e)=>{if(!Visible){CancelMotion();}else{Track();Animate();}};
        Disposed+=(s,e)=>CancelMotion();
        var edit=new ActionButton{Header=true,Tint=accent[0],Text="Чёрный список",Bounds=new Rectangle(691,21,191,46),Font=new Font(AppForm.Face,15,FontStyle.Bold,GraphicsUnit.Pixel),Cursor=Cursors.Hand};
        library=new ActionButton{Header=true,Tag="library",Tint=accent[0],Text="+  Мои пресеты",Bounds=new Rectangle(22,440,169,42),Cursor=Cursors.Hand,Font=new Font(AppForm.Face,14,FontStyle.Bold,GraphicsUnit.Pixel)};
        library.Click+=(s,e)=>{
            try{using(var f=new Library{Icon=Icon})f.ShowDialog(this);}
            catch(Exception err){MessageBox.Show(this,err.Message,"FocusGuard");}
            RefreshState();
        };
        Controls.Add(library);
        edit.Click+=(s,e)=>Blacklist.Edit(this);Controls.Add(edit);SetupTabs();
        Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized)Hide();};
        tick.Interval=1000;tick.Tick+=(s,e)=>{if(statsPage)Invalidate(new Rectangle(22,80,860,405));else {Invalidate(new Rectangle(22,245,860,100));if(Preset.Current!=null)Invalidate(new Rectangle(208,440,666,42));}};
        VisibleChanged+=(s,e)=>RefreshState();
        FormClosed+=(s,e)=>{tick.Dispose();if(!Modes.Any)Application.ExitThread();};
        RefreshState();
    }
    ActionButton library;
    static string[] labels={"Выбрать задержку","Включить на 12 часов","Выбрать время"};
    public void RefreshState(){
        for(int i=0;i<3;i++){
            var b=(ActionButton)actions[i];
            b.Locked=Modes.Active(i)&&!(i==0&&Modes.Delay!=0);b.Enabled=!b.Locked;
            b.Text=i==0&&Modes.Delay!=0?(Modes.Pending?"Отменить запрос":"Запросить отключение"):b.Locked?"Включено":labels[i];
        }
        tick.Enabled=Visible&&Modes.Any;Invalidate();
    }
    internal class DurationPicker:AppForm {
        public int Hours;
        public DurationPicker(){
            Text="FocusGuard";BackColor=bg;ForeColor=ink;ClientSize=new Size(500,265);
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            StartPosition=FormStartPosition.CenterParent;
            Controls.Add(new Label{Text="Фильтр 18+",Bounds=new Rectangle(25,18,450,42),Font=new Font(AppForm.Face,25,FontStyle.Bold,GraphicsUnit.Pixel)});
            Controls.Add(new Label{Text="Фильтр работает бессрочно.",Bounds=new Rectangle(27,65,448,27),ForeColor=muted});
            Controls.Add(new Label{Text="Сколько ждать после запроса на отключение?",Bounds=new Rectangle(27,97,450,28),ForeColor=muted});
            for(int j=1;j<4;j++){
                int hours=j*24;
                var b=new ActionButton{Tint=accent[0],Header=true,Tag="duration",Text=hours+" ч",Cursor=Cursors.Hand,
                    Bounds=new Rectangle(26+(j-1)*153,136,142,48),
                    Font=new Font(AppForm.Face,15,FontStyle.Bold,GraphicsUnit.Pixel)};
                b.Click+=(s,e)=>{Hours=hours;DialogResult=DialogResult.OK;};Controls.Add(b);
            }
            var cancel=new Button{Text="Отмена",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(180,203,140,38),FlatStyle=FlatStyle.Flat,ForeColor=muted};
            cancel.FlatAppearance.BorderSize=0;Controls.Add(cancel);CancelButton=cancel;ActiveControl=cancel;
        }
    }
    void Change(int i){
        int delay=0;
        if(i==0&&Modes.Delay!=0){
            bool cancel=Modes.Pending;
            if(!cancel)using(var ask=new Confirmation(0,Modes.Delay,true){Icon=Icon})
                if(ask.ShowDialog(this)!=DialogResult.OK)return;
            try{Modes.RequestStop(cancel);Program.Wake();RefreshState();}
            catch(Exception err){MessageBox.Show(this,err.Message,"FocusGuard");}
            return;
        }
        if(i==0&&!Modes.Active(0))using(var picker=new DurationPicker{Icon=Icon}){
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            delay=picker.Hours;
        }
        if(Modes.Active(i)||i==2&&!Modes.Setup(this))return;
        using(var dialog=new Confirmation(i,delay)){
            dialog.Icon=Icon;
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            BlockPage.Goals[i]=System.Text.RegularExpressions.Regex.Replace(dialog.Goal.Text.Trim(),@"\p{C}","");
        }
        try{Modes.Start(i,delay);Program.Wake();}catch(Exception ex){BlockPage.Goals[i]="";MessageBox.Show(this,ex.Message,"FocusGuard");}
        RefreshState();
    }
    static void LabelAt(Graphics g,string value,int x,int y,int size,Color color,bool bold=false){
        using(var font=new Font(AppForm.Face,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))g.DrawString(value,font,brush,x,y);
    }
    static void CardSurface(Graphics g,int x,int i,Color c,float hover,bool on){
        var rect=new Rectangle(x,88,278,340);
        using(var path=Round(rect,21)){
            using(var baseFill=new SolidBrush(Hex("191F2C")))g.FillPath(baseFill,path);
            if(g.ClipBounds.Top<220){
                var state=g.Save();
                g.SetClip(path,CombineMode.Intersect);
                using(var wash=new LinearGradientBrush(new Rectangle(x,87,278,130),Color.FromArgb((on?40:23)+(int)(12*hover),c),Color.FromArgb(0,c),90f))
                    g.FillRectangle(wash,x,88,278,128);
                for(int n=0;n<17;n++){
                    float a=n*5.8f;
                    using(var line=new Pen(Color.FromArgb(25+(int)(48*Math.Sin(n*Math.PI/17))+(int)(22*hover),c),1f)){
                        if(i==0)g.DrawBezier(line,x+95+a,76,x+124+a,157,x+177+a,52+a*.9f,x+307,164-a*.54f);
                        if(i==1)g.DrawEllipse(line,x+120+a*1.35f,45+a*.17f,182-a*.83f,121-a*.53f);
                        if(i==2)g.DrawBezier(line,x+85+a,74,x+185+a*.65f,229-a,x+220,15+a,x+302,104+a*.62f);
                    }
                }
                g.Restore(state);
            }
            using(var border=new Pen(on?c:Mix(Hex("303949"),c,.53f*hover)))g.DrawPath(border,path);
        }
    }
    static string[] line1={"Закрывает сайты для взрослых","Блокирует игры, лаунчеры,","Оставляет рабочие сайты,"};
    static string[] line2={"и адреса из твоего списка.","Discord и выбранные программы.","включает фокус и фильтр 18+."};
    static string[] idle={"Бессрочно","12 часов","1 мин — 24 часа"};
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        if(e.ClipRectangle.Left<300&&e.ClipRectangle.Top<65){
        using(var pen=new Pen(accent[0],4)){g.DrawArc(pen,28,28,30,30,135,270);g.DrawLine(pen,43,43,61,43);}
        LabelAt(g,"FocusGuard",70,22,28,ink,true);
        }
        using(var rail=new Pen(accent[0],3)){
            rail.StartCap=rail.EndCap=LineCap.Round;
            float x=350+130*marker;
            g.DrawLine(rail,x,65,x+72,65);
        }
        if(e.ClipRectangle.Bottom<80)return;
        if(transition!=0&&presetsFrame!=null){PaintMotion(g);return;}
        PaintContent(g,e.ClipRectangle,statsPage);
    }
    void PaintContent(Graphics g,Rectangle clip,bool stats){
        if(stats){PaintStats(g);return;}
        for(int i=0;i<3;i++){
            if(!clip.IntersectsWith(new Rectangle(20+i*290,86,283,345)))continue;
            int x=22+290*i;bool on=Modes.Active(i);Color c=accent[i];
            CardSurface(g,x,i,c,glow[i],on);
            using(var iconBox=Round(new Rectangle(x+19,107,44,44),14))
            using(var circle=new SolidBrush(Color.FromArgb(28+(int)(25*glow[i]),c)))g.FillPath(circle,iconBox);
            using(var p=new Pen(c,2)){
                p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;
                if(i==0)g.DrawPolygon(p,new Point[]{new Point(x+41,117),new Point(x+51,121),new Point(x+50,134),new Point(x+41,141),new Point(x+32,134),new Point(x+31,121)});
                if(i==1){g.DrawEllipse(p,x+30,118,22,22);g.DrawEllipse(p,x+36,124,10,10);g.DrawLine(p,x+41,129,x+54,116);}
                if(i==2){g.DrawArc(p,x+30,118,22,22,-55,315);g.DrawLines(p,new[]{new Point(x+45,113),new Point(x+46,120),new Point(x+39,121)});}
            }
            if(on){
                using(var pill=Round(new Rectangle(x+73,116,94,26),13))
                using(var chip=new SolidBrush(Mix(bg,c,.13f)))g.FillPath(chip,pill);
                using(var dot=new SolidBrush(c))g.FillEllipse(dot,x+83,126,6,6);
                LabelAt(g,i==2?"Активна":"Активен",x+93,120,13,c,true);
            }
            LabelAt(g,Modes.Names[i],x+17,160,24,ink,true);
            if(i==0&&Modes.Pending){
                LabelAt(g,"Вы запросили отключение.",x+18,200,15,muted);
                LabelAt(g,"Фильтр отключится через",x+18,221,15,muted);
            }else if(on&&BlockPage.Goals[i].Length>0){
                LabelAt(g,"Текущая задача",x+18,200,14,muted);
                using(var font=new Font(AppForm.Face,15,FontStyle.Bold,GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g,BlockPage.Goals[i],font,new Rectangle(x+18,221,242,22),ink,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
            }else{
            LabelAt(g,line1[i],x+18,200,15,muted);LabelAt(g,line2[i],x+18,221,15,muted);}
            LabelAt(g,on?Modes.Left(i):idle[i],x+17,259,24,c,true);
            LabelAt(g,i==0&&Modes.Delay!=0&&!Modes.Pending?"Задержка отключения "+Modes.Delay+" ч":on?"До "+Modes.End[i].ToLocalTime().ToString("dd.MM.yyyy  ·  HH:mm:ss"):i==0?"Задержка отключения 24–72 ч":i==2?"Список сайтов перед стартом":"Фиксированная сессия",x+18,295,14,muted);
            if(on&&(i!=0||Modes.Delay==0||Modes.Pending))using(var p=new Pen(Hex("36435A"),3)){
                g.DrawLine(p,x+21,328,x+257,328);
                if(on){p.Color=c;double total=i==0?(Modes.Delay!=0?Modes.Delay*60:20160):i==1?720:Modes.Minutes;
                    g.DrawLine(p,x+21,328,x+21+(float)(236*Math.Max(0,Math.Min(1,1-(Modes.End[i]-DateTime.UtcNow).TotalMinutes/total))),328);}
            }
        }
        g.ResetTransform();
        var note=global::Focus.Error!=""?global::Focus.Error:Preset.Current!=null?Preset.Summary():"Пресеты хранятся на этом компьютере";
        using(var f=new Font(AppForm.Face,14,FontStyle.Regular,GraphicsUnit.Pixel))
        TextRenderer.DrawText(g,note,f,new Rectangle(208,440,666,42),muted,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
    }
}

class Program{
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern int RegisterApplicationRestart(string args,int flags);
    static System.Windows.Forms.Timer expiry;
    public static void Wake(){if(expiry!=null){expiry.Interval=500;expiry.Start();}}
    static Window win;
    static void Show(){
        if(win==null||win.IsDisposed){win=new Window();win.Show();}
        win.WindowState=FormWindowState.Normal;win.Show();win.Activate();
    }
#if TEST
    internal static string Request(int port,string request){
        using(var c=new TcpClient("127.0.0.1",port)){
            c.ReceiveTimeout=6000;
            var io=c.GetStream();var bytes=Encoding.ASCII.GetBytes(request+" HTTP/1.1\r\nHost: localhost\r\n\r\n");
            io.Write(bytes,0,bytes.Length);
            return new StreamReader(io).ReadToEnd();
        }
    }
#endif
    [STAThread] static void Main(string[] args){
        Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
        #if TEST
        if(args.Length>0 && args[0]=="/verify-focus"){Checks.Run();return;}
        #endif
        bool first;
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\FocusGuard.Show",out first)){
            if(!first){signal.Set();return;}
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(Directory.Exists("data"))Directory.SetCurrentDirectory("data");
            RegisterApplicationRestart("/background",0);
            bool bg=args.Length>0&&args[0]=="/background";
            try{Blacklist.Load();}catch(Exception err){MessageBox.Show(err.Message,"Чёрный список");}
            bool retry=false;
            Stats.Load();
            Application.ApplicationExit+=(s,e)=>Stats.Update(true);
            try{Modes.Load();}catch(Exception err){MessageBox.Show(err.Message,"Восстановление FocusGuard");bg=false;retry=true;}
            if(bg&&!Modes.Any&&!retry)return;
            expiry=new System.Windows.Forms.Timer{Interval=1000};
            expiry.Tick+=(s,e)=>{
                try{
                    bool changed=Modes.Expire();
                    if(retry){Modes.Apply();retry=false;changed=true;}
                    if(changed){
                        if(!Modes.Any)expiry.Stop();
                        if(win!=null&&!win.IsDisposed)win.RefreshState();
                        else if(!Modes.Any)Application.ExitThread();
                    }
                    double next=Preset.Current==null?60000:(Preset.End-DateTime.UtcNow).TotalMilliseconds;
                    foreach(var end in Modes.End)if(end!=DateTime.MinValue)next=Math.Min(next,(end-DateTime.UtcNow).TotalMilliseconds);
                    expiry.Interval=(int)Math.Max(100,Math.Min(10000,next));
                }catch(Exception err){if(!retry)MessageBox.Show(err.Message,"FocusGuard");retry=true;expiry.Interval=30000;}
            };
            if(Modes.Any||retry)expiry.Start();
            using(var dispatch=new Control()){
                var handle=dispatch.Handle;
                var wait=ThreadPool.RegisterWaitForSingleObject(signal,(o,t)=>{if(!dispatch.IsDisposed)dispatch.BeginInvoke((Action)Show);},null,Timeout.Infinite,false);
                if(!bg)Show();
                using(var tray=new NotifyIcon{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),Text="FocusGuard",Visible=true})
                using(var menu=new TrayMenu()){
                    tray.ContextMenuStrip=menu;
                    tray.DoubleClick+=(s,e)=>Show();
                    menu.Items.Add("Открыть FocusGuard",null,(s,e)=>Show());
                    var site=menu.Items.Add("");
                    var game=menu.Items.Add("");
                    var custom=menu.Items.Add("");custom.Enabled=false;
                    var reset=menu.Items.Add("");site.Enabled=game.Enabled=reset.Enabled=false;
                    menu.Items.Add(new ToolStripSeparator());
                    var quit=menu.Items.Add("Выйти",null,(s,e)=>{if(!Modes.Any)Application.ExitThread();});
                    menu.Opening+=(s,e)=>{
                        custom.Visible=Preset.Current!=null;custom.Text=Preset.Summary();
                        site.Text=Modes.Summary(0);
                        game.Text=Modes.Summary(1);reset.Text=Modes.Summary(2);
                        quit.Enabled=!Modes.Any;
                    };
                    try{Application.Run();}finally{Stats.Update(true);}
                }
                wait.Unregister(null);
            }
        }
    }
}
