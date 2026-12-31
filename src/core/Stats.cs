using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Globalization;

static class Stats {
    // Daily totals: focus ticks, filtered ticks, finished timers, killed processes, rejected requests.
    static readonly SortedDictionary<DateTime,long[]> days=new SortedDictionary<DateTime,long[]>();
    static readonly object gate=new object();
    static DateTime cursor, saved;
    static bool dirty,ready;
    public static bool Failed;
    static string file{get{return Filter.Testing?"mock-activity.tsv":"activity.tsv";}}
    static long[] Day(DateTime date){
        long[] row;
        if(!days.TryGetValue(date,out row))days.Add(date,row=new long[5]);
        return row;
    }
    public static void Load(){
        lock(gate){
            days.Clear();dirty=false;cursor=saved=DateTime.UtcNow;
            try{
                if(File.Exists(file))foreach(string line in File.ReadAllLines(file)){
                    var a=line.Split('\t');
                    var d=DateTime.ParseExact(a[0],"yyyy-MM-dd",CultureInfo.InvariantCulture);
                    var row=a.Skip(1).Select(long.Parse).ToArray();
                    if(row.Length!=5||row.Any(n=>n<0)||row[0]>TimeSpan.TicksPerDay*2||row[1]>TimeSpan.TicksPerDay*2||row.Skip(2).Any(n=>n>int.MaxValue))throw new InvalidDataException();
                    days.Add(d,row);
                }
                ready=true;
            }catch{Failed=true;days.Clear();}
        }
    }
    static void AddTime(int col,DateTime start,DateTime end){
        while(start<end){
            var day=start.ToLocalTime().Date;
            var until=day.AddDays(1).ToUniversalTime();
            if(until>end||until<=start)until=end;
            Day(day)[col]+=(until-start).Ticks;
            dirty=true;start=until;
        }
    }
    public static void Update(bool force=false){
        lock(gate){
            if(!ready)return;

            var now=DateTime.UtcNow;
            for(int i=0;i<2;i++){
                var end=Modes.End[1-i]>Modes.End[2]?Modes.End[1-i]:Modes.End[2];
                if(i==0?Modes.StandardGames:Modes.StandardWeb)AddTime(i,cursor,end<now?end:now);
            }
            cursor=now;
            if(!dirty||(!force&&(now-saved).TotalSeconds<60))return;
            try{
                Modes.Save(file,string.Join("\n",days.Select(x=>x.Key.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"\t"+string.Join("\t",x.Value))));
                saved=now;dirty=Failed=false;
            }catch{Failed=true;}
        }
    }
    public static void Event(int col,DateTime when){
        lock(gate){if(ready){Day(when.ToLocalTime().Date)[col]++;dirty=true;}}
    }
    public static SortedDictionary<DateTime,long[]> Read(){
        Update();
        lock(gate){
            var result=new SortedDictionary<DateTime,long[]>();
            foreach(var pair in days)result.Add(pair.Key,(long[])pair.Value.Clone());
            return result;
        }
    }
    public static int Streak(SortedDictionary<DateTime,long[]> rows){
        int best=0,n=0;DateTime last=DateTime.MinValue;
        foreach(var pair in rows)if(pair.Value[0]>0){
            n=(pair.Key-last).Days==1?n+1:1;
            last=pair.Key;best=Math.Max(best,n);
        }
        return best;
    }
#if TEST
    public static void Verify(){
        var d=new DateTime(2026,1,7);
        AddTime(0,d.AddMinutes(-20).ToUniversalTime(),d.AddMinutes(40).ToUniversalTime());
        AddTime(0,d.AddDays(2).ToUniversalTime(),d.AddDays(2).AddMinutes(1).ToUniversalTime());
        if(days.Count!=3||Streak(days)!=2||days[d][0]!=TimeSpan.FromMinutes(40).Ticks)throw new Exception("calendar");
        days.Clear();dirty=false;
    }
#endif
}

partial class Window {
    bool statsPage;
    readonly ToolTip hint=new ToolTip{InitialDelay=150,ReshowDelay=50,AutoPopDelay=12000};
    readonly Button[] tabs=new Button[3];
    int page;
    DateTime firstDay;
    SortedDictionary<DateTime,long[]> rows;
    string[] titles={"Время в фокусе","Дни с фильтром 18+","Завершённые сессии","Заблокировано запусков","Заблокировано запросов","Лучшая серия в фокусе"};
    string[] tips={"Время работы фокуса и «Перезагрузки» без пересечений.","Календарные дни с фильтром 18+ или «Перезагрузкой».","Каждый закончившийся таймер считается один раз.","Число завершённых процессов, включая открытые до запуска режима.","Одна страница может вызвать несколько заблокированных запросов.","Дни подряд, когда работал фокус или «Перезагрузка»."};
    ActionButton week;
    bool weekly;
    void SetupTabs(){
        week=ButtonFor("За неделю",new Rectangle(697,258,180,39),Mint,true);week.Tag="week";week.Visible=false;
        week.Click+=(s,e)=>{weekly=!weekly;week.Text=weekly?"За год":"За неделю";SetTip("");Invalidate();};Controls.Add(week);
        for(int i=0;i<3;i++){
            int id=i;
            var tab=new Button{Bounds=new Rectangle(471+i*137,24,133,40),Text=i==0?"Режимы":i==1?"Статистика":"Настройки",
                Font=new Font(AppForm.Face,14,FontStyle.Bold,GraphicsUnit.Pixel),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
            tab.FlatAppearance.BorderSize=0;tab.FlatAppearance.MouseOverBackColor=bg;tab.FlatAppearance.MouseDownBackColor=bg;
            tab.Click+=(s,e)=>Navigate(id);Controls.Add(tab);tabs[i]=tab;
        }
        MouseMove+=(s,e)=>InspectDay(LocalPoint(e.Location));
        MouseLeave+=(s,e)=>SetTip("");
        hint.OwnerDraw=true;
        hint.Popup+=(s,e)=>{var sz=TextRenderer.MeasureText(tip,Font);e.ToolTipSize=new Size(sz.Width+24,sz.Height+16);};
        hint.Draw+=(s,e)=>{e.Graphics.Clear(Hex("282C3E"));TextRenderer.DrawText(e.Graphics,e.ToolTipText,Font,e.Bounds,ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);};
        Disposed+=(s,e)=>hint.Dispose();
        SelectPage(false);
    }
    internal void SelectPage(bool stats){Navigate(stats?1:0);}
    internal void Navigate(int id){
        int old=page;
        if(transition!=0)FinishPage();
        page=id;statsPage=id==1;over=-1;
        for(int i=0;i<3;i++){
            tabs[i].ForeColor=i==page?accent[0]:muted;
            tabs[i].BackColor=bg;
        }
        SetTip("");
        if(narrow||ClientSize.Width<ClientSize.Height*1.39){Arrange();FinishPage();}else if(old!=id&&Visible)EnterPage(old);else FinishPage();
        Invalidate();
    }
    string tip="";
    void SetTip(string text){if(tip!=text){tip=text;hint.SetToolTip(this,text);}}
    static string Duration(long ticks){
        var t=TimeSpan.FromTicks(ticks);
        if(ticks>0&&t.TotalMinutes<1)return "< 1 мин";
        return (int)t.TotalHours+" ч "+t.Minutes+" мин";
    }
    static string Count(int n){return n+(n%100>=11&&n%100<=14?" дней":n%10==1?" день":n%10>=2&&n%10<=4?" дня":" дней");}
    void InspectDay(Point pt){
        if(!statsPage||rows==null||transition!=0)return;
        for(int i=0;i<6;i++)if(Tile(i).Contains(pt)){SetTip(tips[i]);return;}
        if(weekly){SetTip("");return;}
        int x=pt.X-75,y=pt.Y-326;
        if(x<0||y<0||x>=53*15||y>=105){SetTip("");return;}
        DateTime day=firstDay.AddDays(x/15*7+y/15);
        long[] r;
        if(day>DateTime.Today){SetTip("");return;}
        if(!rows.TryGetValue(day,out r))r=new long[5];
        SetTip(day.ToString("dd.MM.yyyy")+"\nФокус   "+Duration(r[0])+"\nФильтр   "+Duration(r[1])+
            "\nСессии   "+r[2]+"\nЗапуски   "+r[3]+"\nЗапросы   "+r[4]);
    }
    static Rectangle Tile(int i){return new Rectangle(22+i%3*290,83+i/3*89,278,79);}
    void PaintWeek(Graphics g){
        DateTime day=DateTime.Today;
        long[] times=new long[14];
        for(int i=0;i<14;i++){
            long[] row;
            if(rows.TryGetValue(day.AddDays(i-13),out row))times[i]=row[0];
        }
        long current=times.Skip(7).Sum(),before=times.Take(7).Sum();
        LabelAt(g,"Фокус за 7 дней",23,265,18,ink,true);
        LabelAt(g,Duration(current)+"   ·   предыдущие 7 дней   "+Duration(before),213,267,15,muted);
        double max=Math.Max(TimeSpan.TicksPerMinute,times.Skip(7).Max());
        for(int i=0;i<7;i++){
            int x=29+i*83,h=(int)(times[i+7]*90.0/max);
            LabelAt(g,Duration(times[i+7]),x,391-h,12,ink);
            using(var bar=Round(new Rectangle(x+3,415-h,52,Math.Max(5,h+5)),3))
            using(var b=new SolidBrush(i==6?Mint:Violet))g.FillPath(b,bar);
            LabelAt(g,day.AddDays(i-6).ToString("dd.MM"),x+8,430,13,muted);
        }
        int percent=(int)(times[13]*100.0/TimeSpan.TicksPerMinute/ClockPrefs.Goal);
        LabelAt(g,"Цель на сегодня",639,321,17,ink,true);
        LabelAt(g,percent+" %",636,349,28,Mint,true);
        LabelAt(g,Duration(times[13])+" из "+Modes.Duration(ClockPrefs.Goal),639,397,15,muted);
        LabelAt(g,"Настройки → Основные",639,434,13,muted);
    }
    void PaintStats(Graphics g){
        rows=Stats.Read();
        var values=new[]{Duration(rows.Values.Sum(a=>a[0])),Count(rows.Values.Count(a=>a[1]>0)),
            rows.Values.Sum(a=>a[2]).ToString(),rows.Values.Sum(a=>a[3]).ToString(),rows.Values.Sum(a=>a[4]).ToString(),Count(Stats.Streak(rows))};
        for(int i=0;i<6;i++){
            var rect=Tile(i);
            using(var path=Round(rect,16))
            using(var b=new System.Drawing.Drawing2D.LinearGradientBrush(rect,Mix(Hex("191B26"),accent[i%3],.09f),Hex("191B26"),10f))
            using(var edge=new Pen(Hex("323649"))){g.FillPath(b,path);g.DrawPath(edge,path);}
            LabelAt(g,titles[i],rect.X+15,rect.Y+9,14,muted);
            LabelAt(g,values[i],rect.X+14,rect.Y+31,24,accent[i%3],true);
        }
        if(weekly){PaintWeek(g);return;}
        LabelAt(g,"Активность за год",23,265,18,ink,true);
        LabelAt(g,"Наведи курсор на день для подробностей",337,269,14,muted);
        DateTime today=DateTime.Today;
        firstDay=today.AddDays(-364-((int)today.DayOfWeek+6)%7);
        var colors=new[]{"292D40","224D49","287568","46AC90","7BE7D3"}.Select(Hex).ToArray();
        var ru=CultureInfo.GetCultureInfo("ru-RU");
        for(int col=0;col<53;col++){
            var monday=firstDay.AddDays(7*col);
            if(monday.Day<=7&&col<51)LabelAt(g,monday.ToString("MMM",ru),73+col*15,300,12,muted);
            for(int row=0;row<7;row++){
                var date=monday.AddDays(row);
                if(date>today)break;
                long[] a;
                int level=0;
                if(rows.TryGetValue(date,out a)){
                    double h=TimeSpan.FromTicks(a[0]).TotalHours;
                    level=h>=6?4:h>=2?3:h>0?2:a.Any(n=>n>0)?1:0;
                }
                using(var cell=Round(new Rectangle(75+col*15,326+row*15,12,12),3))
                using(var brush=new SolidBrush(colors[level]))g.FillPath(brush,cell);
            }
        }
        for(int j=0;j<3;j++)LabelAt(g,new[]{"пн","ср","пт"}[j],32,323+j*30,12,muted);
        LabelAt(g,Stats.Failed?"Ошибка сохранения статистики":"Данные только на этом компьютере",22,452,14,Stats.Failed?accent[2]:muted);
        for(int i=0;i<5;i++){
            int x=419+i*95;
            using(var b=new SolidBrush(colors[i]))g.FillRectangle(b,x,456,11,11);
            LabelAt(g,new[]{"нет","без фокуса","до 2 ч","2–6 ч","6+ ч"}[i],x+14,451,12,muted);
        }
    }
}
