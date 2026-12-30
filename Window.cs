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
    static readonly Color[] accent={Hex("7DE6C6"),Hex("BBA8FF")};
    readonly Button[] actions=new Button[2];
    readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer();
    static GraphicsPath Round(Rectangle r,int radius){
        var path=new GraphicsPath();
        int d=radius*2;
        path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    class ActionButton:Button{
        public bool Locked;
        public Color Tint;
        bool hover;
        public ActionButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;DoubleBuffered=true;}
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Hex("1A2231"));
            using(var path=Round(new Rectangle(0,0,Width-1,Height-1),13))
            using(var brush=new SolidBrush(Locked?Hex("28364A"):hover?ControlPaint.Light(Tint,.3f):Tint))
                g.FillPath(brush,path);
            TextRenderer.DrawText(g,Text,Font,ClientRectangle,Locked?Tint:bg,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(6,6,Width-12,Height-12));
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
        ClientSize=new Size(714,485);FormBorderStyle=FormBorderStyle.FixedSingle;
        StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;
        for(int i=0;i<2;i++){
            int mode=i;
            var button=new ActionButton{Tint=accent[i],Location=new Point(48+i*340,352),Size=new Size(278,50),Cursor=Cursors.Hand,Font=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel)};
            button.Click+=(s,e)=>Change(mode);
            actions[i]=button;Controls.Add(button);
        }
        var edit=new Button{Text="Чёрный список",Bounds=new Rectangle(283,24,148,37),FlatStyle=FlatStyle.Flat,ForeColor=accent[0],Font=new Font("Segoe UI",10),Cursor=Cursors.Hand};
        edit.FlatAppearance.BorderColor=Hex("37445B");
        edit.Click+=(s,e)=>Blacklist.Edit(this);Controls.Add(edit);
        Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized)Hide();};
        tick.Interval=1000;tick.Tick+=(s,e)=>RefreshState();
        FormClosed+=(s,e)=>{tick.Dispose();if(!Filter.Active&&!global::Focus.Running)Application.ExitThread();};
        RefreshState();
    }
    static bool Saved(int i){return File.Exists(i==0?Filter.State:global::Focus.State);}
    static DateTime End(int i){return i==0?Filter.Deadline():global::Focus.End();}
    static bool On(int i){return i==0?Filter.Active:global::Focus.Running;}
    public void RefreshState(){
        bool any=false;
        for(int i=0;i<2;i++){
            var b=(ActionButton)actions[i];
            b.Locked=On(i);any|=On(i);
            b.Enabled=!b.Locked;
            b.Text=b.Locked?"Режим активен":Saved(i)?"Возобновить":i==0?"Включить на 14 дней":"Включить на 12 часов";
        }
        tick.Enabled=any;Invalidate();
    }
    void Change(int i){
        if(On(i))return;
        string msg=i==0?"Включить фильтр на 14 дней?\n\nFocusGuard изменит настройки прокси Windows. Браузеры со своим прокси могут пропускать сайты.":"Включить фокус на 12 часов?\n\nИгры, Steam, Epic Games, Discord и приложения из списка закроются сразу. Сначала сохрани всё важное.";
        if(!Saved(i)&&MessageBox.Show(this,msg+"\n\nПосле перезагрузки отсчёт продолжится. Отменить таймер в приложении нельзя.","FocusGuard",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        try{if(i==0)Filter.Enable();else global::Focus.Start();}
        catch(Exception ex){MessageBox.Show(this,ex.Message,"FocusGuard");}
        RefreshState();
    }
    static void LabelAt(Graphics g,string value,int x,int y,int size,Color color,bool bold=false){
        using(var font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))g.DrawString(value,font,brush,x,y);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using(var pen=new Pen(accent[0],4)){g.DrawArc(pen,32,28,30,30,135,270);g.DrawLine(pen,47,43,65,43);}
        LabelAt(g,"FocusGuard",74,23,27,ink,true);
        int n=(Filter.Active?1:0)+(global::Focus.Running?1:0);
        LabelAt(g,n==0?"Режимы выключены":n==1?"Включён один режим":"Оба режима включены",493,34,14,n==0?muted:accent[0]);
        for(int i=0;i<2;i++){
            int x=26+340*i;
            using(var card=Round(new Rectangle(x,86,322,338),22))
            using(var fill=new SolidBrush(Hex("1A2231")))
            using(var border=new Pen(Hex("2C374B"))){g.FillPath(fill,card);g.DrawPath(border,card);}
            using(var circle=new SolidBrush(Color.FromArgb(26,accent[i])))g.FillEllipse(circle,x+22,108,52,52);
            using(var p=new Pen(accent[i],2.4f)){
                p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;
                if(i==0){
                    g.DrawPolygon(p,new Point[]{new Point(x+48,119),new Point(x+60,124),new Point(x+58,139),new Point(x+48,148),new Point(x+38,139),new Point(x+36,124)});
                    g.DrawLines(p,new Point[]{new Point(x+42,133),new Point(x+47,138),new Point(x+54,129)});
                }else{g.DrawEllipse(p,x+35,121,26,26);g.DrawEllipse(p,x+42,128,12,12);g.DrawLine(p,x+48,134,x+63,119);}
            }
            using(var pill=Round(new Rectangle(x+211,117,89,31),15))
            using(var b=new SolidBrush(Color.FromArgb(22,accent[i])))g.FillPath(b,pill);
            LabelAt(g,i==0?"14 ДНЕЙ":"12 ЧАСОВ",x+224,123,14,accent[i],true);
            LabelAt(g,i==0?"Фильтр 18+":"Режим фокуса",x+19,178,22,ink,true);
            LabelAt(g,i==0?"Блокирует сайты для взрослых":"Закрывает Steam, Discord, игры",x+20,218,16,muted);
            LabelAt(g,i==0?"и домены из твоего списка.":"и приложения из твоего списка.",x+20,241,16,muted);
            string status=i==0?"Работает через прокси Windows":"ShareX продолжит работать";
            if(Saved(i)){
                var left=End(i)-DateTime.UtcNow;
                status=left.TotalSeconds<=0?"Завершение…":(left.Days>0?left.Days+" дн. ":"")+left.ToString(@"hh\:mm\:ss")+"   ·   до "+End(i).ToLocalTime().ToString("dd.MM HH:mm");
                if(!On(i))status="Требуется повторный запуск";
                if(i==0&&On(i)&&Filter.Address()!=Filter.Url)status="Настройки прокси изменены";
                if(i==1&&global::Focus.Error!="")status=global::Focus.Error;
            }
            double progress=0;
            if(Saved(i))progress=Math.Max(0,Math.Min(1,1-(End(i)-DateTime.UtcNow).TotalHours/(i==0?336:12)));
            using(var track=new Pen(Hex("37445B"),4)){
                track.StartCap=track.EndCap=LineCap.Round;
                g.DrawLine(track,x+24,281,x+298,281);
                if(progress>0){track.Color=accent[i];g.DrawLine(track,x+24,281,x+24+(float)(274*progress),281);}
            }
            LabelAt(g,status,x+20,301,15,On(i)?accent[i]:muted,true);
        }
        LabelAt(g,"Можно закрыть окно. Пока идёт отсчёт, FocusGuard остаётся в трее.",29,444,14,muted);
    }
}

class Program{
    static string Summary(string name,bool active,Func<DateTime> end){
        if(!active)return name+" — выключен";
        var left=end()-DateTime.UtcNow;
        return name+" — осталось "+Math.Max(0,(int)left.TotalHours)+" ч "+Math.Max(0,left.Minutes)+" мин";
    }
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
            try{Blacklist.Load();}catch(Exception err){MessageBox.Show(err.Message,"Чёрный список");} bool bg=args.Length>0&&args[0]=="/background";
            if(File.Exists(Filter.State)){
                try{if(Filter.Deadline()<=DateTime.UtcNow)Filter.Disable();else Filter.Enable();}
                catch(Exception e){MessageBox.Show(e.Message,"FocusGuard");bg=false;}
            }
            if(File.Exists(global::Focus.State)){
                try{global::Focus.Start();}catch(Exception e){MessageBox.Show(e.Message,"FocusGuard");bg=false;}
            }
            if(bg&&!global::Focus.Running&&!Filter.Active)return;
            var expiry=new System.Windows.Forms.Timer{Interval=2000};
            expiry.Tick+=(s,e)=>{
                try{
                    bool changed=false;
                    if(Filter.Active&&DateTime.UtcNow>=Filter.Deadline()){Filter.Disable();changed=true;}
                    if(global::Focus.Running&&DateTime.UtcNow>=global::Focus.End()){global::Focus.Stop();changed=true;}
                    if(changed){
                        if(win!=null&&!win.IsDisposed)win.RefreshState();
                        else if(!global::Focus.Running&&!Filter.Active)Application.ExitThread();
                    }
                }catch(Exception err){expiry.Stop();MessageBox.Show(err.Message,"FocusGuard");}
            };
            expiry.Start();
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
                    site.Enabled=game.Enabled=false;
                    menu.Items.Add(new ToolStripSeparator());
                    var quit=menu.Items.Add("Выйти",null,(s,e)=>{if(!Filter.Active&&!global::Focus.Running)Application.ExitThread();});
                    menu.Opening+=(s,e)=>{
                        site.Text=Summary("Фильтр 18+",Filter.Active,Filter.Deadline);
                        game.Text=Summary("Фокус",global::Focus.Running,global::Focus.End);
                        quit.Enabled=!Filter.Active&&!global::Focus.Running;
                    };
                    Application.Run();
                }
                wait.Unregister(null);
            }
        }
    }
}







