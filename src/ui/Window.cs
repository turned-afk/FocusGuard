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

[assembly: System.Reflection.AssemblyVersion("1.5.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.5.0")]

partial class Window:AppForm{
    static Color Hex(string code){return ColorTranslator.FromHtml("#"+code);}
    static readonly Color bg=Hex("101119"),ink=Hex("F5F5FC"),muted=Hex("B6B8CD");
    static readonly Color[] accent={Hex("7BE7D3"),Hex("B3A6FF"),Hex("FFB98E")};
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
        foreach(var option in preferences)option.Visible=transition==0&&page==2&&InGroup(option);
        visible=visible&&page==0;
        health.Visible=visible;week.Visible=transition==0&&page==1;
        foreach(var b in actions)b.Visible=visible;
    }
    void ReleaseFrames(){
        if(presetsFrame!=null)presetsFrame.Dispose();
        if(statsFrame!=null)statsFrame.Dispose();
        presetsFrame=statsFrame=null;
    }
    Bitmap RenderPage(int target){
        var b=new Bitmap(ClientSize.Width,ClientSize.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(b)){
            g.Clear(bg);g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            Transform(g);if(target==2)PaintOptions(g);else PaintContent(g,new Rectangle(0,0,904,493),target==1);g.ResetTransform();
            foreach(Control c in Controls){
                var button=c as ActionButton;
                if(button==null||button.Top<Y(contentTop)||(button==week)!=(target==1)||preferences.Contains(button)!=(target==2)||target==2&&!InGroup(button))continue;
                var state=g.Save();
                g.TranslateTransform(button.Left,button.Top);
                g.SetClip(button.ClientRectangle);
                button.PaintFace(g);
                g.Restore(state);
            }
        }
        return b;
    }
    float phase;
    void PaintMotion(Graphics g){
        var area=new Rectangle(0,Y(contentTop),ClientSize.Width,ClientSize.Height-Y(contentTop));
        var state=g.Save();
        g.SetClip(area,CombineMode.Intersect);
        float opacity=Math.Abs(2f*phase-1f);
        opacity=opacity*opacity*(3f-2f*opacity);
        g.DrawImageUnscaled(phase<.5f?presetsFrame:statsFrame,0,0);
        using(var veil=new SolidBrush(Color.FromArgb((int)Math.Round(255*(1-opacity)),bg)))
            g.FillRectangle(veil,area);
        g.Restore(state);
    }
    void EnterPage(int old){
        if(!Preferences.Motion||!SystemInformation.IsMenuAnimationEnabled){FinishPage();return;}
        presetsFrame=RenderPage(old);statsFrame=RenderPage(page);
        fromMarker=marker;phase=0;transition=Stopwatch.GetTimestamp();
        ShowActions(false);Animate();
    }
    void MovePage(double ms){
        double t=Math.Min(1,ms/300);
        phase=(float)t;
        marker=fromMarker+(page-fromMarker)*(float)(t*t*(3-2*t));
        if(t>=1){transition=0;marker=page;ReleaseFrames();ShowActions(page==0);}
        Invalidate(ScreenBox(new Rectangle(0,63,904,430)));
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
        marker=page;phase=1;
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
        float step=Preferences.Motion&&SystemInformation.IsMenuAnimationEnabled?(float)(1-Math.Exp(-20.0*(now-lastFrame)/Stopwatch.Frequency)):1f;
        lastFrame=now;
        bool busy=false;
        if(transition!=0){
            MovePage(1000.0*(now-transition)/Stopwatch.Frequency);
            busy=transition!=0;
        }
        for(int i=0;i<3;i++)if(Ease(ref glow[i],i==over?1:0,step)){
            Invalidate(ScreenBox(new Rectangle(20+i*290,86,283,345)));busy=true;
        }
        foreach(Control control in Controls){
            var b=control as ActionButton;
            if(b!=null)busy|=b.Step(step);
        }
        if(!busy)pending=false;
    }
    void Track(){if(page!=0)return;
        Point q=LocalPoint(PointToClient(Cursor.Position));int next=-1;
        for(int i=0;i<3;i++)if(new Rectangle(22+i*290,88,278,340).Contains(q))next=i;
        if(next!=over){over=next;Animate();}
    }
    internal class ActionButton:Button{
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
                if(!Preferences.Motion||!SystemInformation.IsMenuAnimationEnabled){Step(1);return;}
                if(!localPending){localLast=Stopwatch.GetTimestamp();LocalFrame();}
            }
        }
        internal bool Switch;float travel;
        public bool Step(float step){
            bool changed=Ease(ref light,Enabled&&(hover||Focused&&ShowFocusCues)?1:0,step);
            if(Switch)changed|=Ease(ref travel,Header?0:1,step);
            changed|=Ease(ref depth,pressed?1:0,Math.Min(1,step*2));
            if(changed)Invalidate();return changed;
        }
        protected override void OnPaint(PaintEventArgs e){
            PaintFace(e.Graphics);
        }
        internal void PaintFace(Graphics g){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var back=new SolidBrush(object.Equals(Tag,"stepper")?Mix(bg,Tint,22f/255):Parent is Window&&(!Header&&!object.Equals(Tag,"category")||object.Equals(Tag,"option"))?Hex("191B26"):Parent==null?bg:Parent.BackColor))g.FillRectangle(back,ClientRectangle);
            if(Switch){
                int h=Height*2/3,w=h*2,x=(Width-w)/2,y=(Height-h)/2;
                using(var path=Round(new Rectangle(x,y,w,h),h/2))
                using(var trackBrush=new SolidBrush(Mix(Hex("474C62"),Mint,travel))){
                    g.FillPath(trackBrush,path);
                    if(Focused&&ShowFocusCues)g.DrawPath(Pens.White,path);
                }
                using(var knob=new SolidBrush(Mix(ink,bg,travel)))g.FillEllipse(knob,x+3+(int)(h*travel),y+3,h-6,h-6);
                return;
            }
            int inset=(int)Math.Round(depth*Px(2));
            var rect=new Rectangle(1+inset,1+inset,Width-3-inset*2,Height-3-inset*2);
            Color fill=Header?Mix(Hex("1E2030"),Hex("30364A"),light):Locked?Hex("282C3E"):Mix(Tint,Color.White,.14f*light);
            using(var path=Round(rect,Px(12)))
            using(var brush=new SolidBrush(Mix(fill,bg,depth*.14f))){
                g.FillPath(brush,path);
                if(Header)using(var pen=new Pen(Mix(Hex("373B51"),Tint,light)))g.DrawPath(pen,path);
            }
            int dy=(int)Math.Round(depth);
            var bounds=ClientRectangle;bounds.Y+=dy;
            if(Header&&Tag==null){
                bounds.X+=Px(13);bounds.Width-=Px(13);
                using(var pen=new Pen(Tint,1.8f*Zoom)){
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    for(int i=0;i<3;i++){
                        int y=Height/2-Px(6)+i*Px(6)+dy;
                        g.DrawLine(pen,Px(16),y,Px(17),y);g.DrawLine(pen,Px(22),y,Px(32-(i==2?4:0)),y);
                    }
                }
            }
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            TextRenderer.DrawText(g,Text,Font,bounds,!Enabled&&Header?muted:object.Equals(Tag,"status")?Tint:Header?Mix(ink,Tint,light):Locked?Tint:bg,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.PreserveGraphicsTranslateTransform|TextFormatFlags.PreserveGraphicsClipping);
            if(Focused&&ShowFocusCues)using(var ring=Round(new Rectangle(4,4,Width-9,Height-9),10))
                using(var edge=new Pen(Header?Tint:bg))g.DrawPath(edge,ring);
        }
    }



    public Window(){
        Text="FocusGuard";BackColor=bg;DoubleBuffered=true;
        ClientSize=new Size(904,493);FormBorderStyle=FormBorderStyle.Sizable;
        StartPosition=FormStartPosition.CenterScreen;MaximizeBox=true;
        for(int i=0;i<3;i++){
            int mode=i;
            var button=new ActionButton{Tint=accent[i],Bounds=new Rectangle(42+i*290,355,238,49),Cursor=Cursors.Hand,Font=new Font(AppForm.Face,15,FontStyle.Bold,GraphicsUnit.Pixel)};
            button.Click+=(s,e)=>Change(mode);actions[i]=button;Controls.Add(button);
        }

        MouseMove+=(s,e)=>Track();MouseLeave+=(s,e)=>Track();
        VisibleChanged+=(s,e)=>{if(!Visible){CancelMotion();}else{Track();Animate();}};
        Disposed+=(s,e)=>CancelMotion();
        library=new ActionButton{Header=true,Tag="library",Tint=accent[0],Text="Мои пресеты",Bounds=new Rectangle(266,23,180,42),Cursor=Cursors.Hand,Font=new Font(AppForm.Face,14,FontStyle.Bold,GraphicsUnit.Pixel)};
        library.Click+=(s,e)=>{
            try{using(var f=new Library{Icon=Icon})f.ShowDialog(this);}
            catch(Exception err){AppForm.Notice(this,err.Message,"FocusGuard");}
            RefreshState();
        };
        Controls.Add(library);
        SetupOptions();SetupTabs();SetupLayout();
        Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized)BeginInvoke((Action)(()=>{if(!IsDisposed && WindowState==FormWindowState.Minimized)Hide();}));};
        tick.Interval=1000;tick.Tick+=(s,e)=>{CheckHealth(false);if(page==2)return;if(narrow){Invalidate();return;}if(statsPage)Invalidate(ScreenBox(new Rectangle(22,80,860,405)));else {Invalidate(ScreenBox(new Rectangle(22,245,860,100)));if(Preset.Current!=null)Invalidate(ScreenBox(new Rectangle(326,440,556,42)));}};
        VisibleChanged+=(s,e)=>RefreshState();
        FormClosed+=(s,e)=>{tick.Dispose();if(!Modes.Any)Application.ExitThread();};
        RefreshState();
    }
    ActionButton library;
    static string[] labels={"Выбрать задержку","Выбрать время","Выбрать время"};
    public void RefreshState(){
        for(int i=0;i<3;i++){
            var b=(ActionButton)actions[i];
            b.Locked=Modes.Active(i)&&!(i==0&&Modes.Delay!=0);b.Enabled=!b.Locked;
            b.Text=i==0&&Modes.Delay!=0?(Modes.Pending?"Отменить запрос":"Запросить отключение"):b.Locked?"Включено":labels[i];
        }
        tick.Enabled=Visible&&Modes.Any;CheckHealth(false);Invalidate();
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
            var cancel=ButtonFor("Отмена",new Rectangle(180,203,140,38),Mint,true);cancel.DialogResult=DialogResult.Cancel;
            cancel.FlatAppearance.BorderSize=0;Controls.Add(cancel);CancelButton=cancel;ActiveControl=cancel;
        }
    }
    void Change(int i){
        int delay=0;
        if(i==0&&Modes.Delay!=0){
            bool cancel=Modes.Pending;
            if(!cancel)using(var ask=new Confirmation(0,Modes.Delay,true){Icon=Icon})
                if(ask.ShowDialog(this)!=DialogResult.OK)return;
            try{Modes.RequestStop(cancel);Program.Wake();Popup.Push("Фильтр 18+",cancel?"Запрос отменён":"Отключение через "+Modes.Delay+" ч");RefreshState();}
            catch(Exception err){AppForm.Notice(this,err.Message,"FocusGuard");}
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
            if(i==1)Modes.FocusMinutes=dialog.SelectedMinutes;else if(i==2)Modes.Minutes=dialog.SelectedMinutes;
            BlockPage.Goals[i]=System.Text.RegularExpressions.Regex.Replace(dialog.Goal.Text.Trim(),@"\p{C}","");
        }
        try{Modes.Start(i,delay);Program.Wake();if(i!=0)try{ClockPrefs.Write(ClockPrefs.Quick);}catch(Exception err){AppForm.Notice(this,err.Message);}Popup.Push(Modes.Names[i],"Режим включён");}catch(Exception ex){BlockPage.Goals[i]="";AppForm.Notice(this,ex.Message,"FocusGuard");}
        RefreshState();
    }
    static void LabelAt(Graphics g,string value,int x,int y,int size,Color color,bool bold=false){
        using(var font=new Font(AppForm.Face,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))g.DrawString(value,font,brush,x,y);
    }
    static void CardSurface(Graphics g,int x,int i,Color c,float hover,bool on){
        var rect=new Rectangle(x,88,278,340);
        using(var path=Round(rect,21)){
            using(var baseFill=new SolidBrush(Hex("191B26")))g.FillPath(baseFill,path);
            if(g.ClipBounds.Top<220){
                var state=g.Save();
                g.SetClip(path,CombineMode.Intersect);
                g.SetClip(new Rectangle(x,88,279,80),CombineMode.Intersect);
                using(var wash=new LinearGradientBrush(new Rectangle(x,86,278,96),Mix(bg,c,on?.58f:.21f),Hex("191B26"),90f))
                    g.FillRectangle(wash,x,88,278,92);
                for(int n=0;n<21;n++){
                    float d=n%4==0?2:1;
                    using(var dot=new SolidBrush(Color.FromArgb(80+n*7,ink)))
                        g.FillEllipse(dot,x+76+(n*113+i*41)%198,94+(n*n*31+i*11)%42,d,d);
                }
                int sun=x+203+i*9;
                for(int r=36;r>=12;r-=6)
                    using(var halo=new SolidBrush(Color.FromArgb(r==12?238:17,c)))g.FillEllipse(halo,sun-r,120-r,r*2,r*2);
                for(int layer=0;layer<3;layer++){
                    int y=134+layer*11;
                    using(var ridge=new GraphicsPath()){
                        ridge.StartFigure();
                        ridge.AddLine(x-1,182,x-1,y);
                        if(i==1){
                            for(int k=0;k<14;k++)ridge.AddLine(x+k*22-1,y+(int)(11*Math.Sin(k*1.7+layer*3)),x+k*22+21,y+(int)(11*Math.Sin((k+1)*1.7+layer*3)));
                        }else{
                            ridge.AddBezier(x-1,y,x+103,y-29+layer*17,x+155,y+40-layer*17,x+279,y-10+layer*3);
                        }
                        ridge.AddLine(x+279,182,x-1,182);
                        ridge.CloseFigure();
                        Color tone=Mix(Hex("191B26"),c,(2-layer)*(.14f+.04f*hover));
                        using(var b=new SolidBrush(tone)){
                            g.FillPath(b,ridge);
                            if(i==0 && layer==2)for(int k=0;k<19;k++){
                                int t=x+158+k*7,h=6+(k*19)%13+k/2;
                                g.FillPolygon(b,new[]{new Point(t-6,160),new Point(t,160-h),new Point(t+6,160)});
                            }
                        }
                    }
                }
                g.Restore(state);
            }
            using(var border=new Pen(on?c:Mix(Hex("323649"),c,.53f*hover),on?2:1))g.DrawPath(border,path);
        }
    }
    static string[] line1={"Закрывает сайты для взрослых","Блокирует игры, лаунчеры,","Оставляет рабочие сайты,"};
    static string[] line2={"и адреса из твоего списка.","Discord и выбранные программы.","включает фокус и фильтр 18+."};
    static string[] idle={"Бессрочно","1 мин — 24 часа","1 мин — 24 часа"};
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        Transform(g);
        if(narrow){PaintNarrow(g);return;}
        var clip=Rectangle.Ceiling(g.ClipBounds);
        if(clip.Left<300&&clip.Top<65){
        Brand.Draw(g,23,23,41);
        LabelAt(g,"FocusGuard",72,23,26,ink,true);
        }
        using(var rail=new Pen(accent[0],3)){
            rail.StartCap=rail.EndCap=LineCap.Round;
            float x=501+137*marker;
            g.DrawLine(rail,x,65,x+72,65);
        }
        if(clip.Bottom<80)return;
        if(transition!=0&&presetsFrame!=null){g.ResetTransform();PaintMotion(g);return;}
        if(page==2)PaintOptions(g);else PaintContent(g,clip,statsPage);
    }
    void PaintNarrow(Graphics g){
        Brand.Draw(g,21,19,37);LabelAt(g,"FocusGuard",64,22,20,ink,true);
        using(var rail=new Pen(Mint,3))g.DrawLine(rail,231,61,295,61);
        for(int i=0;i<3;i++){
            int y=81+i*144;bool on=Modes.Active(i);var tone=accent[i];
            using(var path=Round(new Rectangle(20,y,600,130),18))
            using(var fill=new SolidBrush(Mix(Hex("191B26"),tone,on?.09f:0)))
            using(var edge=new Pen(on?tone:Hex("323649"))){g.FillPath(fill,path);g.DrawPath(edge,path);}
            LabelAt(g,Modes.Names[i],40,y+14,21,ink,true);
            LabelAt(g,line1[i],40,y+53,15,muted);LabelAt(g,line2[i],40,y+75,15,muted);
            LabelAt(g,on?Modes.Left(i):idle[i],356,y+10,20,tone,true);
            LabelAt(g,on&&(i!=0||Modes.Pending||Modes.Delay==0)?"До "+Modes.End[i].ToLocalTime().ToString("dd.MM   HH:mm"):on?"Фильтр включён":"",357,y+41,13,muted);
        }
        using(var f=new Font(Face,14*scale,FontStyle.Regular,GraphicsUnit.Pixel))
            TextRenderer.DrawText(g,Preset.Current==null?"":Preset.Summary(),f,ScreenBox(new Rectangle(21,574,598,26)),muted,TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
    }
    void PaintContent(Graphics g,Rectangle clip,bool stats){
        if(stats){PaintStats(g);return;}
        for(int i=0;i<3;i++){
            if(!clip.IntersectsWith(new Rectangle(20+i*290,86,283,345)))continue;
            int x=22+290*i;bool on=Modes.Active(i);Color c=accent[i];
            CardSurface(g,x,i,c,glow[i],on);
            using(var iconBox=Round(new Rectangle(x+19,107,44,44),14))
            using(var circle=new SolidBrush(Color.FromArgb(205+(int)(25*glow[i]),bg)))g.FillPath(circle,iconBox);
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
            LabelAt(g,Modes.Names[i],x+17,164,23,ink,true);
            using(var rule=new Pen(Hex("303344")))g.DrawLine(rule,x+21,254,x+257,254);
            if(i==0&&Modes.Pending){
                LabelAt(g,"Вы запросили отключение.",x+18,200,15,muted);
                LabelAt(g,"Фильтр отключится через",x+18,221,15,muted);
            }else if(on&&BlockPage.Goals[i].Length>0){
                LabelAt(g,"Текущая задача",x+18,200,14,muted);
                using(var font=new Font(AppForm.Face,15*scale,FontStyle.Bold,GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g,BlockPage.Goals[i],font,ScreenBox(new Rectangle(x+18,221,242,22)),ink,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
            }else{
            LabelAt(g,line1[i],x+18,200,15,muted);LabelAt(g,line2[i],x+18,221,15,muted);}
            LabelAt(g,on?Modes.Left(i):idle[i],x+17,264,22,c,true);
            LabelAt(g,i==0&&Modes.Delay!=0&&!Modes.Pending?"Задержка отключения "+Modes.Delay+" ч":on?"До "+Modes.End[i].ToLocalTime().ToString("dd.MM.yyyy  ·  HH:mm:ss"):i==0?"Задержка отключения 24–72 ч":i==2?"Список сайтов перед стартом":"Настрой длительность",x+18,298,14,muted);
            if(on&&(i!=0||Modes.Delay==0||Modes.Pending))using(var p=new Pen(Hex("36435A"),3)){
                g.DrawLine(p,x+21,328,x+257,328);
                if(on){p.Color=c;double total=i==0?(Modes.Delay!=0?Modes.Delay*60:20160):i==1?Modes.FocusMinutes:Modes.Minutes;
                    g.DrawLine(p,x+21,328,x+21+(float)(236*Math.Max(0,Math.Min(1,1-(Modes.End[i]-DateTime.UtcNow).TotalMinutes/total))),328);}
            }
        }
        g.ResetTransform();
        var note=global::Focus.Error!=""?global::Focus.Error:Preset.Current!=null?Preset.Summary():"Пресеты хранятся на этом компьютере";
        if(string.IsNullOrEmpty(note))note=Modes.Any?"Проверка компонентов выполняется локально":"Включи режим или выбери свой пресет";
        using(var f=new Font(AppForm.Face,14*scale,FontStyle.Regular,GraphicsUnit.Pixel))
        TextRenderer.DrawText(g,note,f,ScreenBox(new Rectangle(326,440,556,42)),muted,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
    }
}

class Program{
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern int RegisterApplicationRestart(string args,int flags);
    static System.Windows.Forms.Timer expiry;
    public static void Wake(){if(expiry!=null){expiry.Interval=500;expiry.Start();}}
    static Window win;
    internal static void RestoreWindow(Window form){
        form.Show();
        form.WindowState=FormWindowState.Normal;
        form.BringToFront();
        form.Activate();
    }
    static void Show(){
        if(win==null||win.IsDisposed){win=new Window();win.Show();}
        RestoreWindow(win);
    }
    internal static string Request(int port,string request,bool check=false){
        using(var c=new TcpClient("127.0.0.1",port)){
            c.ReceiveTimeout=6000;
            var io=c.GetStream();var bytes=Encoding.ASCII.GetBytes(request+" HTTP/1.1\r\n"+(check?"X-FocusGuard-Check: 1\r\n":"")+"Host: localhost\r\n\r\n");
            io.Write(bytes,0,bytes.Length);
            return new StreamReader(io).ReadToEnd();
        }
    }
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] static void Main(string[] args){
        SetProcessDPIAware();
        Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
        #if TEST
        if(args.Length>0 && args[0]=="/verify-focus"){Checks.Run();return;}
        #endif
        bool first;
        using(var installed=File.Exists("installed.ini")?new Mutex(false,@"Local\FocusGuard.Installed"):null)
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\FocusGuard.Show",out first)){
            if(!first){signal.Set();return;}
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(Directory.Exists("data"))Directory.SetCurrentDirectory("data");
            RegisterApplicationRestart("/background",0);
            try{Preferences.Load();ClockPrefs.Load();}catch(Exception ex){AppForm.Notice(ex.Message);}
            bool bg=args.Length>0&&args[0]=="/background";
            try{Blacklist.Load();}catch(Exception err){AppForm.Notice(err.Message,"Чёрный список");}
            bool retry=false;
            Stats.Load();
            Application.ApplicationExit+=(s,e)=>Stats.Update(true);
            try{Modes.Load();}catch(Exception err){AppForm.Notice(err.Message,"Восстановление FocusGuard");bg=false;retry=true;}
            if(bg&&!Modes.Any&&!retry)return;
            expiry=new System.Windows.Forms.Timer{Interval=1000};
            expiry.Tick+=(s,e)=>{
                try{
                    bool changed=Modes.Expire();
                    if(changed)Popup.Push("Сессия завершена","Время ограничения истекло.");
                    if(!retry && Filter.Active && (Modes.StandardWeb || Preset.Web))Filter.RefreshRoute();
                    if(retry){Modes.Apply();retry=false;changed=true;}
                    if(changed){
                        if(!Modes.Any)expiry.Stop();
                        if(win!=null&&!win.IsDisposed)win.RefreshState();
                        else if(!Modes.Any){if(Preferences.Alerts){var closing=new System.Windows.Forms.Timer{Interval=3700};closing.Tick+=(sender,eventArgs)=>{closing.Dispose();if(!Modes.Any&&(win==null||win.IsDisposed))Application.ExitThread();};closing.Start();}else Application.ExitThread();}
                    }
                    double next=Preset.Current==null?60000:(Preset.End-DateTime.UtcNow).TotalMilliseconds;
                    foreach(var end in Modes.End)if(end!=DateTime.MinValue)next=Math.Min(next,(end-DateTime.UtcNow).TotalMilliseconds);
                    expiry.Interval=(int)Math.Max(100,Math.Min(10000,next));
                }catch(Exception err){if(!retry)AppForm.Notice(err.Message,"FocusGuard");retry=true;expiry.Interval=30000;}
            };
            if(Modes.Any||retry)expiry.Start();
            using(var dispatch=new Control()){
                var handle=dispatch.Handle;
                var wait=ThreadPool.RegisterWaitForSingleObject(signal,(o,t)=>{if(!dispatch.IsDisposed)dispatch.BeginInvoke((Action)Show);},null,Timeout.Infinite,false);
                if(!bg)Show();
                using(var tray=new NotifyIcon{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),Text="FocusGuard",Visible=true})
                using(var pulse=new System.Windows.Forms.Timer{Interval=1000})
                using(var menu=new TrayMenu()){
                    tray.ContextMenuStrip=menu;
                    tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Show();};
                    menu.Items.Add("Открыть FocusGuard",null,(s,e)=>Show());
                    menu.Items.Add("Проверить защиту",null,(s,e)=>{Show();win.CheckHealth(true);});
                    var site=menu.Items.Add("");
                    var game=menu.Items.Add("");
                    var custom=menu.Items.Add("");custom.Enabled=false;
                    var reset=menu.Items.Add("");site.Tag=0;game.Tag=1;reset.Tag=2;site.Enabled=game.Enabled=reset.Enabled=false;
                    menu.Items.Add(new ToolStripSeparator());
                    var quit=menu.Items.Add("Выйти",null,(s,e)=>{if(!Modes.Any)Application.ExitThread();});
                    Action refreshMenu=()=>{
                        custom.Visible=Preset.Current!=null;custom.Text=Preset.Summary();
                        site.Text=Modes.Summary(0);
                        game.Text=Modes.Summary(1);reset.Text=Modes.Summary(2);
                        quit.Enabled=!Modes.Any;
                    };
                    menu.Opening+=(s,e)=>refreshMenu();
                    menu.Opened+=(s,e)=>{pulse.Enabled=Modes.Any;};
                    menu.Closed+=(s,e)=>pulse.Stop();
                    pulse.Tick+=(s,e)=>{refreshMenu();menu.Invalidate();if(!Modes.Any)pulse.Stop();};
                    try{Application.Run();}finally{Stats.Update(true);}
                }
                wait.Unregister(null);
            }
        }
    }
}
