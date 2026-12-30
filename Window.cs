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

class Window:Form{
    static Color Hex(string code){return ColorTranslator.FromHtml("#"+code);}
    static readonly Color bg=Hex("10151F"),ink=Hex("F3F6FB"),muted=Hex("ABBCD0");
    static readonly Color[] accent={Hex("7DE6C6"),Hex("BBA8FF"),Hex("FFC37E")};
    readonly Button[] actions=new Button[3];
    readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer();
    static GraphicsPath Round(Rectangle r,int radius){
        var path=new GraphicsPath();
        int d=radius*2;
        path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    static Color Mix(Color a,Color b,float t){
        return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
    }
    readonly System.Windows.Forms.Timer motion=new System.Windows.Forms.Timer{Interval=16};
    readonly float[] glow=new float[3];
    int over=-1;
    long lastFrame;
    void Animate(){
        if(!Visible||motion.Enabled)return;
        lastFrame=Stopwatch.GetTimestamp();motion.Start();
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
        for(int i=0;i<3;i++)if(Ease(ref glow[i],i==over?1:0,step)){
            Invalidate(new Rectangle(20+i*290,86,283,345));busy=true;
        }
        foreach(Control control in Controls){
            var b=control as ActionButton;
            if(b!=null)busy|=b.Step(step);
        }
        if(!busy)motion.Stop();
    }
    void Track(){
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
        void UpdateMotion(){
            var w=Parent as Window;
            if(w!=null&&w.Visible){w.Track();w.Animate();}
        }
        public bool Step(float step){
            bool changed=Ease(ref light,Enabled&&(hover||Focused&&ShowFocusCues)?1:0,step);
            changed|=Ease(ref depth,pressed?1:0,Math.Min(1,step*2));
            if(changed)Invalidate();return changed;
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Header?bg:Hex("1A2231"));
            int inset=(int)Math.Round(depth*2);
            var rect=new Rectangle(1+inset,1+inset,Width-3-inset*2,Height-3-inset*2);
            Color fill=Header?Mix(Hex("1C2938"),Hex("214440"),light):Locked?Hex("28364A"):Mix(Tint,Color.White,.22f*light);
            using(var path=Round(rect,Header?18:13))
            using(var brush=new SolidBrush(Mix(fill,bg,depth*.14f))){
                g.FillPath(brush,path);
                if(Header)using(var pen=new Pen(Mix(Hex("38505E"),Tint,light)))g.DrawPath(pen,path);
            }
            int dy=(int)Math.Round(depth*2);
            var bounds=ClientRectangle;bounds.Y+=dy;
            if(Header){
                bounds.X+=13;
                using(var pen=new Pen(Tint,1.8f)){
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    for(int i=0;i<3;i++){
                        int y=Height/2-6+i*6+dy;
                        g.DrawLine(pen,20,y,21,y);g.DrawLine(pen,26,y,36-(i==2?4:0),y);
                    }
                }
            }
            TextRenderer.DrawText(g,Text,Font,bounds,Header?Mix(ink,Tint,light):Locked?Tint:bg,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(9,7,Width-18,Height-14));
        }
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        int dark=1, color=0x1F1510;
        DwmSetWindowAttribute(Handle,20,ref dark,4);
        DwmSetWindowAttribute(Handle,35,ref color,4);
    }
    public Window(){
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="FocusGuard";BackColor=bg;DoubleBuffered=true;
        ClientSize=new Size(904,493);FormBorderStyle=FormBorderStyle.FixedSingle;
        StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;
        for(int i=0;i<3;i++){
            int mode=i;
            var button=new ActionButton{Tint=accent[i],Bounds=new Rectangle(42+i*290,355,238,49),Cursor=Cursors.Hand,Font=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel)};
            button.Click+=(s,e)=>Change(mode);actions[i]=button;Controls.Add(button);
        }
        motion.Tick+=(s,e)=>Frame();
        MouseMove+=(s,e)=>Track();MouseLeave+=(s,e)=>Track();
        VisibleChanged+=(s,e)=>{if(!Visible)motion.Stop();else{Track();Animate();}};
        Disposed+=(s,e)=>motion.Dispose();
        var edit=new ActionButton{Header=true,Tint=accent[0],Text="Чёрный список",Bounds=new Rectangle(691,21,191,46),Font=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel),Cursor=Cursors.Hand};
        edit.Click+=(s,e)=>Blacklist.Edit(this);Controls.Add(edit);
        Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized)Hide();};
        tick.Interval=1000;tick.Tick+=(s,e)=>Invalidate(new Rectangle(22,245,860,100));
        VisibleChanged+=(s,e)=>RefreshState();
        FormClosed+=(s,e)=>{tick.Dispose();if(!Modes.Any)Application.ExitThread();};
        RefreshState();
    }
    static string[] labels={"Включить на 14 дней","Включить на 12 часов","Выбрать время"};
    public void RefreshState(){
        for(int i=0;i<3;i++){
            var b=(ActionButton)actions[i];
            b.Locked=Modes.Active(i);b.Enabled=!b.Locked;
            b.Text=b.Locked?"Включено":labels[i];
        }
        tick.Enabled=Visible&&Modes.Any;Invalidate();
    }
    void Change(int i){
        if(Modes.Active(i)||i==2&&!Modes.Setup(this))return;
        string msg=i==0?"Фильтр изменит настройки прокси Windows.":i==1?"Игры и приложения из списка закроются сразу. Сохрани свою работу.":"Игры и приложения из списка закроются сразу. Через прокси Windows будут доступны только разрешённые сайты с учётом фильтра 18+. Сохрани свою работу.";
        var end=DateTime.Now.AddMinutes(i==0?20160:i==1?720:Modes.Minutes);
        if(MessageBox.Show(this,msg+"\n\nДо "+end.ToString("dd.MM.yyyy HH:mm")+" режим нельзя будет отключить в приложении. Продолжить?",Modes.Names[i],MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        try{Modes.Start(i);Program.Wake();}catch(Exception ex){MessageBox.Show(this,ex.Message,"FocusGuard");}
        RefreshState();
    }
    static void LabelAt(Graphics g,string value,int x,int y,int size,Color color,bool bold=false){
        using(var font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))g.DrawString(value,font,brush,x,y);
    }
    static string[] line1={"Блокирует сайты для взрослых","Закрывает игры, лаунчеры,","Оставляет выбранные сайты,"};
    static string[] line2={"и адреса из твоего списка.","Discord и выбранные программы.","включает фокус и фильтр 18+."};
    static string[] idle={"14 дней","12 часов","1 мин — 24 часа"};
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using(var pen=new Pen(accent[0],4)){g.DrawArc(pen,28,28,30,30,135,270);g.DrawLine(pen,43,43,61,43);}
        LabelAt(g,"FocusGuard",70,22,28,ink,true);
        for(int i=0;i<3;i++){
            int x=22+290*i;bool on=Modes.Active(i);Color c=accent[i];
            using(var card=Round(new Rectangle(x,88,278,340),19))
            using(var fill=new SolidBrush(Hex("1A2231")))
            using(var border=new Pen(on?c:Mix(Hex("303C50"),c,.75f*glow[i]))){g.FillPath(fill,card);g.DrawPath(border,card);}
            using(var circle=new SolidBrush(Color.FromArgb(25+(int)(34*glow[i]),c)))g.FillEllipse(circle,x+19,107,44,44);
            using(var p=new Pen(c,2)){
                p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;
                if(i==0)g.DrawPolygon(p,new Point[]{new Point(x+41,117),new Point(x+51,121),new Point(x+50,134),new Point(x+41,141),new Point(x+32,134),new Point(x+31,121)});
                if(i==1){g.DrawEllipse(p,x+30,118,22,22);g.DrawEllipse(p,x+36,124,10,10);g.DrawLine(p,x+41,129,x+54,116);}
                if(i==2){g.DrawArc(p,x+30,118,22,22,-55,315);g.DrawLines(p,new[]{new Point(x+45,113),new Point(x+46,120),new Point(x+39,121)});}
            }
            LabelAt(g,on?"Включено":"Выключено",x+170,119,14,on?c:muted);
            LabelAt(g,Modes.Names[i],x+17,161,23,ink,true);
            LabelAt(g,line1[i],x+18,200,15,muted);LabelAt(g,line2[i],x+18,221,15,muted);
            LabelAt(g,on?Modes.Left(i):idle[i],x+17,255,23,c,true);
            LabelAt(g,on?"До "+Modes.End[i].ToLocalTime().ToString("dd.MM.yyyy  ·  HH:mm:ss"):i==2?"Свой список рабочих сайтов":"Длительность режима",x+18,291,14,muted);
            using(var p=new Pen(Hex("36435A"),4)){
                g.DrawLine(p,x+21,328,x+257,328);
                if(on){p.Color=c;double total=i==0?20160:i==1?720:Modes.Minutes;
                    g.DrawLine(p,x+21,328,x+21+(float)(236*Math.Max(0,Math.Min(1,1-(Modes.End[i]-DateTime.UtcNow).TotalMinutes/total))),328);}
            }
        }
        LabelAt(g,global::Focus.Error!=""?global::Focus.Error:Modes.Any?"Окно можно закрыть. Таймеры останутся в трее.":"Режимы можно включать вместе. У каждого свой таймер.",23,451,14,muted);
        LabelAt(g,"v1.1.0",828,451,14,muted);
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
    static string Request(int port,string request){
        using(var c=new TcpClient("127.0.0.1",port)){
            c.ReceiveTimeout=6000;
            var io=c.GetStream();var bytes=Encoding.ASCII.GetBytes(request+" HTTP/1.1\r\nHost: localhost\r\n\r\n");
            io.Write(bytes,0,bytes.Length);
            return new StreamReader(io).ReadToEnd();
        }
    }
    [STAThread] static void Main(string[] args){
        Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
        #if TEST
        if(args.Length>0 && args[0]=="/verify-focus"){Checks.Run();return;}
        if(args.Length>0 && args[0]=="/test-session"){
            Filter.Testing=true;
            Filter.State="test.deadline";
            Application.EnableVisualStyles();
            Filter.Enable();
            DateTime saved=Filter.Deadline();
            bool blocked=false;
            try{Filter.Disable();}catch(InvalidOperationException){blocked=true;}catch(Exception e){blocked=e.Message.Contains("Срок");}
            if(!blocked||!Filter.Active||Filter.Address()!=Filter.Url){Environment.ExitCode=1;return;}
            using(var form=new Window()){var handle=form.Handle;form.Close();}
            File.WriteAllText("test-session.txt",saved.Ticks+" "+Filter.Active);
            return;
        }
        if(args.Length>0&&args[0]=="/test-end"){
            Filter.Testing=true;
            Filter.State="test.deadline";
            Filter.Enable();
            if(Filter.Deadline().Ticks+" True"!=File.ReadAllText("test-session.txt")){Environment.ExitCode=2;return;}
            File.WriteAllText(Filter.State,DateTime.UtcNow.AddSeconds(-1).Ticks.ToString());
            Filter.Disable();
            if(Filter.Active||File.Exists(Filter.State)||Filter.Address()!="")Environment.ExitCode=3;
            return;
        }
        if(args.Length>0&&args[0]=="/test"){
            try{
                var now=DateTime.UtcNow;
                var end=now.AddDays(14);
                if(Filter.CanStop(end.AddTicks(-1),end)||!Filter.CanStop(end,end)||!Filter.CanStop(now.AddDays(15),end))throw new Exception("timer");
                if(!Filter.Blocked("www.pornhub.com")||Filter.Blocked("youtube.com"))throw new Exception("list");
                Filter.StartServers();
                if(!Request(39173,"GET /guard.pac").Contains("FindProxyForURL"))throw new Exception("PAC");
                if(!Request(39174,"CONNECT probe.focusguard.invalid:443").StartsWith("HTTP/1.1 403"))throw new Exception("HTTPS");
                if(!Request(39174,"GET http://probe.focusguard.invalid/").StartsWith("HTTP/1.1 403"))throw new Exception("HTTP");
                GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
                var me=Process.GetCurrentProcess();var cpu=me.TotalProcessorTime;
                Thread.Sleep(5000);me.Refresh();
                File.WriteAllText("test.txt","PASS HTTP HTTPS PAC LIST TIMER. Private bytes "+me.PrivateMemorySize64+" WS "+me.WorkingSet64+" idle CPU ms "+(me.TotalProcessorTime-cpu).TotalMilliseconds);
            }catch(Exception e){File.WriteAllText("test.txt",e.ToString());Environment.ExitCode=1;}
            return;
        }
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
            try{Modes.Load();}catch(Exception err){MessageBox.Show(err.Message,"Восстановление FocusGuard");bg=false;retry=true;}
            if(bg&&!Modes.Any)return;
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
                    double next=60000;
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
                using(var menu=new ContextMenuStrip()){
                    tray.ContextMenuStrip=menu;
                    tray.DoubleClick+=(s,e)=>Show();
                    menu.Items.Add("Открыть FocusGuard",null,(s,e)=>Show());
                    var site=menu.Items.Add("");
                    var game=menu.Items.Add("");
                    var reset=menu.Items.Add("");site.Enabled=game.Enabled=reset.Enabled=false;
                    menu.Items.Add(new ToolStripSeparator());
                    var quit=menu.Items.Add("Выйти",null,(s,e)=>{if(!Modes.Any)Application.ExitThread();});
                    menu.Opening+=(s,e)=>{
                        site.Text=Modes.Summary(0);
                        game.Text=Modes.Summary(1);reset.Text=Modes.Summary(2);
                        quit.Enabled=!Modes.Any;
                    };
                    Application.Run();
                }
                wait.Unregister(null);
            }
        }
    }
}

