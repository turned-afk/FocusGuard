using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

static class ClockPrefs {
    internal static int[] Quick={25,45,60,90,120};
    internal static int Goal=120;
    static string PathName{get{return Filter.Testing?"mock-times.txt":"times.txt";}}
    internal static int[] Parse(string text){
        var a=text.Split(new[]{' ',',',';'},StringSplitOptions.RemoveEmptyEntries).Select(x=>{int n;if(!int.TryParse(x,out n)||n<1||n>1440)throw new FormatException();return n;}).Distinct().ToArray();
        if(a.Length!=5)throw new FormatException();return a;
    }
    internal static void Write(int[] a){Modes.Save(PathName,string.Join(" ",a)+"\n"+Modes.FocusMinutes+"\n"+Modes.Minutes+"\n"+Goal);}
    internal static void Load(){
        if(!File.Exists(PathName))return;
        var a=File.ReadAllLines(PathName);
        if(a.Length!=4)throw new FormatException();
        var times=Parse(a[0]);int[] v=a.Skip(1).Select(int.Parse).ToArray();
        if(v.Any(n=>n<1||n>1440))throw new FormatException();
        Quick=times;Modes.FocusMinutes=v[0];Modes.Minutes=v[1];Goal=v[2];
    }
}
static class Preferences {
    internal static bool Motion=true, Alerts=true, Tray=false, Remember=true;
    internal static int Minutes=45, Width, Height;
    static string FileName {get{return Filter.Testing?"mock-options.txt":"options.txt";}}
    internal static void Load(){
        if(!File.Exists(FileName))return;
        var a=File.ReadAllText(FileName).Split('|');
        int m,w,h;
        if(a.Length!=7||a.Take(4).Any(x=>x!="0"&&x!="1")||!int.TryParse(a[4],out m)||m<1||m>10080||
           !int.TryParse(a[5],out w)||!int.TryParse(a[6],out h)||w<0||h<0||w>32768||h>32768)
           throw new Exception("Не удалось прочитать настройки. Используются исходные значения.");
        Motion=a[0]=="1";Alerts=a[1]=="1";Tray=a[2]=="1";Remember=a[3]=="1";Minutes=m;Width=w;Height=h;
    }
    internal static void Save(){
        Modes.Save(FileName,string.Join("|",new[]{Motion?1:0,Alerts?1:0,Tray?1:0,Remember?1:0,Minutes,Remember?Width:0,Remember?Height:0}));
    }
}

partial class Window {
    readonly List<ActionButton> preferences=new List<ActionButton>();
    readonly string[] settingNames={"Плавные переходы","Уведомления","Закрывать в трей","Запоминать размер"};
    readonly string[] settingNotes={"Анимации вкладок и кнопок","Начало и конец сессии, сохранение","Крестик скрывает окно даже без сессии","При запуске восстановить размер окна"};
    bool[] Values(){return new[]{Preferences.Motion,Preferences.Alerts,Preferences.Tray,Preferences.Remember};}
    ActionButton health;
    bool checking,showReport;
    DateTime lastScan;
    string lastState="";
    string HealthKey(){
        return string.Join("/",Modes.StandardWeb,Modes.StandardGames,Modes.Active(2),Preset.Current==null?"":Preset.Current.Name,global::Focus.Error);
    }
    internal async void CheckHealth(bool manual){
        if(health==null||IsDisposed||Disposing)return;
        showReport|=manual;
        if(checking)return;
        string key=HealthKey();
        if(!manual&&key==lastState&&(DateTime.UtcNow-lastScan).TotalSeconds<60)return;
        lastState=key;lastScan=DateTime.UtcNow;
        if(!Modes.Any&&!manual){health.Text="Защита выключена";health.Tint=muted;return;}
        if(!Visible&&!manual&&!Filter.Testing){lastState="";return;}
        checking=true;
        if(manual||health.Text=="Проверить защиту"||health.Text=="Защита выключена")health.Text="Проверяем защиту…";
        string[] report;
        try{report=Filter.Testing?Filter.Diagnose():await System.Threading.Tasks.Task.Run(()=>Filter.Diagnose());}
        catch(Exception){report=new[]{"Ошибка диагностики","—","—","—"};}
        finally{checking=false;}
        if(IsDisposed||Disposing)return;
        if(key!=HealthKey()){lastState="";CheckHealth(showReport);return;}
        bool bad=report.Any(x=>x.StartsWith("Ошибка"));
        health.Tint=bad?Peach:Modes.Any?Mint:muted;
        health.Text=bad?"Проверить защиту  ·  Сбой":Modes.Any?"Защита активна  ·  Проверить":"Защита выключена";
        if(showReport){
            showReport=false;
            using(var f=new AppForm{BackColor=bg,ForeColor=ink,Text="Состояние защиты",ClientSize=new Size(552,375),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
                f.Controls.Add(new Label{Text=bad?"Нужна проверка":Modes.Any?"Компоненты работают":"Нет активных режимов",Bounds=new Rectangle(22,17,505,42),Font=new Font(Face,23,FontStyle.Bold,GraphicsUnit.Pixel)});
                for(int i=0;i<4;i++){
                    f.Controls.Add(new Label{Text=new[]{"Прокси Windows","Правила сайтов","Локальный запрос","Контроль программ"}[i],Bounds=new Rectangle(24,78+i*40,185,31),ForeColor=muted});
                    f.Controls.Add(new Label{Text=report[i],Bounds=new Rectangle(213,78+i*40,330,31),ForeColor=report[i].StartsWith("Ошибка")?Peach:report[i]=="Не требуется"?muted:Mint});
                }
                f.Controls.Add(new Label{Text="Проверка локальная. Браузер со своими настройками прокси может обходить системный фильтр.",Bounds=new Rectangle(24,243,500,60),ForeColor=muted});
                var retry=ButtonFor("Проверить снова",new Rectangle(23,308,214,44),Mint,true);retry.DialogResult=DialogResult.Retry;
                var done=ButtonFor("Готово",new Rectangle(364,308,162,44),Mint);done.DialogResult=DialogResult.OK;
                f.Controls.AddRange(new Control[]{retry,done});f.CancelButton=done;
                if(f.ShowDialog(this)==DialogResult.Retry)BeginInvoke((Action)(()=>CheckHealth(true)));
            }
        }
        CheckHealth(false);
    }
    int section;
    readonly string[] groups={"Основные","Внешний вид","Блокировки","Уведомления","Данные","Обновления","О приложении"};
    readonly Dictionary<ActionButton,int> group=new Dictionary<ActionButton,int>();
    bool InGroup(ActionButton b){return group[b]<0||group[b]==section;}
    ActionButton Option(int id,string caption,int x,int y,int width,Action run){
        var b=ButtonFor(caption,new Rectangle(x,y,width,40),Mint,true);
        b.Click+=(s,e)=>{try{run();}catch(Exception ex){AppForm.Notice(this,ex.Message);}UpdateOptions();ShowActions(false);Animate();};
        b.Tag=id<0?"category":"option";b.Visible=false;preferences.Add(b);group[b]=id;Controls.Add(b);return b;
    }
    void Backup(){
        using(var f=new FolderBrowserDialog{Description="Куда сохранить копию настроек и статистики?"}){
            if(f.ShowDialog(this)!=DialogResult.OK)return;
            string target=Path.Combine(f.SelectedPath,"FocusGuard-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(target);
            foreach(string name in new[]{"options.txt","presets.xml","times.txt","work.txt","blacklist.txt","activity.tsv","note.txt"})
                if(File.Exists(name))File.Copy(name,Path.Combine(target,name));
            AppForm.Notice(this,"Копия сохранена в "+target);
        }
    }
    int[] categories={0,3,0,1};
    void SetupOptions(){
        health=ButtonFor("Проверить защиту",new Rectangle(22,440,286,42),Mint,true);health.Tag="status";
        health.Click+=(s,e)=>CheckHealth(true);Controls.Add(health);
        for(int i=0;i<4;i++){
            int id=i;
            Option(categories[i],"",778,i==2?240:162,76,delegate{
                if(id==0)Preferences.Motion=!Preferences.Motion;
                if(id==1)Preferences.Alerts=!Preferences.Alerts;
                if(id==2)Preferences.Tray=!Preferences.Tray;
                if(id==3){Preferences.Remember=!Preferences.Remember;Preferences.Width=ClientSize.Width;Preferences.Height=ClientSize.Height;}
                Preferences.Save();
            }).Switch=true;
        }
        for(int i=0;i<groups.Length;i++){
            int id=i;
            Option(-1,groups[i],22,90+52*i,219,()=>section=id);
        }
        for(int i=0;i<4;i++){
            int minutes=new[]{25,45,60,90}[i];
            Option(0,minutes+" мин",294+i*109,377,101,()=>{Preferences.Minutes=minutes;Preferences.Save();});
        }
        var goal=Option(0,"Цель",742,377,120,delegate{
            using(var f=new TimeEditor(ClockPrefs.Goal,false)){
                f.Text="Дневная цель";foreach(var c in f.Controls.OfType<CheckBox>())c.Visible=false;
                if(f.ShowDialog(this)==DialogResult.OK){ClockPrefs.Goal=f.Result;ClockPrefs.Write(ClockPrefs.Quick);}
            }
        });
        goal.Name="goal";
        Option(2,"Чёрный список",294,174,225,()=>Blacklist.Edit(this));
        Option(2,"Проверить правила",535,174,289,()=>{using(var f=new Preview(null,false))f.ShowDialog(this);});
        Option(2,"Записка себе",294,244,225,()=>{using(var f=new PersonalNote())if(f.ShowDialog(this)==DialogResult.OK)Popup.Push("Фильтр 18+","Записка обновлена");});
        Option(2,"Быстрый выбор времени",535,244,289,()=>{using(var f=new TimeEditor(0,true))f.ShowDialog(this);});
        Option(3,"Тест уведомления",294,257,242,()=>Popup.Push("FocusGuard","Так выглядит уведомление о сессии.",true));
        Option(4,"Создать копию",294,263,211,Backup);
        Option(5,"Релизы на GitHub",294,243,220,()=>System.Diagnostics.Process.Start("https://github.com/turned-afk/FocusGuard/releases"));
        UpdateOptions();
    }
    void UpdateOptions(){
        Controls["goal"].Text=Modes.Duration(ClockPrefs.Goal);var values=Values();
        for(int i=0;i<15;i++){
            var b=preferences[i];
            if(i<4)b.Text=values[i]?"Вкл":"Выкл";
            b.Header=i<4?!values[i]:i<11?section!=i-4:Preferences.Minutes!=new[]{25,45,60,90}[i-11];
            if(!Visible)b.Step(1);
            b.Invalidate();
        }
        Invalidate();
    }
    void PaintOptions(Graphics g){
        using(var shape=Round(new Rectangle(264,86,618,384),19))
        using(var b=new SolidBrush(Hex("191B26")))g.FillPath(b,shape);
        LabelAt(g,groups[section],291,106,23,ink,true);
        for(int i=0;i<4;i++)if(categories[i]==section){
            int y=i==2?235:157;
            LabelAt(g,settingNames[i],292,y,17,ink,true);LabelAt(g,settingNotes[i],292,y+28,14,muted);
        }
        if(section==0)LabelAt(g,"Цель в день",740,338,16,ink,true);
        if(section==0)LabelAt(g,"Длительность нового пресета",292,338,16,ink,true);
        if(section==2)LabelAt(g,"Изменения пресета применятся при следующем запуске.",292,335,15,muted);
        if(section==4){
            LabelAt(g,"В копию войдут настройки, списки, записка и статистика.",292,165,15,ink);
            LabelAt(g,"Файлы сохраняются без шифрования. Таймеры не копируются.",292,197,15,muted);
        }
        if(section==5)LabelAt(g,"Скачать новую версию можно на странице релизов.",292,167,16,muted);
        if(section==6){
            LabelAt(g,"FocusGuard    "+Application.ProductVersion,292,166,19,Mint,true);
            LabelAt(g,"Правила и статистика хранятся на этом компьютере.",292,212,15,muted);
        }
    }
    readonly Dictionary<Control,Rectangle> originalBounds=new Dictionary<Control,Rectangle>();
    readonly Dictionary<Control,Font> originalFonts=new Dictionary<Control,Font>();
    readonly Dictionary<Control,Font> currentFonts=new Dictionary<Control,Font>();
    float scale=1;
    int ox,oy;
    bool arranging,ready,narrow;
    int X(int n){return ox+(int)Math.Round(n*scale);}
    int Y(int n){return oy+(int)Math.Round(n*scale);}
    Rectangle ScreenBox(Rectangle r){return Rectangle.FromLTRB(X(r.Left),Y(r.Top),X(r.Right),Y(r.Bottom));}
    Point LocalPoint(Point p){return new Point((int)((p.X-ox)/scale),(int)((p.Y-oy)/scale));}
    void Transform(Graphics g){g.TranslateTransform(ox,oy);g.ScaleTransform(scale,scale);}
    protected override void OnLoad(EventArgs e){
        foreach(Control c in Controls){originalBounds[c]=c.Bounds;originalFonts[c]=c.Font;}
        base.OnLoad(e);
        MinimumSize=SizeFromClientSize(new Size(Math.Min(Px(620),745),Math.Min(Px(398),480)));
        if(Preferences.Remember&&Preferences.Width>0&&Preferences.Height>0&&StartPosition!=FormStartPosition.Manual){
            var area=Screen.FromControl(this).WorkingArea;
            ClientSize=new Size(Math.Min(area.Width-24,Preferences.Width),Math.Min(area.Height-62,Preferences.Height));
            CenterToScreen();
        }
        ready=true;Arrange();
    }
    void Arrange(){
        if(!ready||arranging||WindowState==FormWindowState.Minimized||IsDisposed||Disposing)return;
        arranging=true;SuspendLayout();
        try{
            if(transition!=0)FinishPage();
            narrow=page==0&&ClientSize.Width<ClientSize.Height*1.39;
            int width=narrow?640:904,height=narrow?606:493;
            float next=Math.Min(ClientSize.Width/(float)width,ClientSize.Height/(float)height);
            if(next<.5f)return;
            scale=next;ox=(ClientSize.Width-(int)(width*scale))/2;oy=(ClientSize.Height-(int)(height*scale))/2;
            foreach(var pair in originalBounds){
                var c=pair.Key;var src=originalFonts[c];float size=(float)Math.Round(src.Size*scale);
                if(c.Font.Size!=size){
                    Font old;currentFonts.TryGetValue(c,out old);
                    c.Font=currentFonts[c]=new Font(Face,size,src.Style,GraphicsUnit.Pixel);
                    if(old!=null)old.Dispose();
                }
                var rect=pair.Value;
                if(narrow){
                    if(c==health)rect=new Rectangle(20,520,340,44);
                    if(c==library)rect=new Rectangle(378,520,242,44);
                    for(int i=0;i<3;i++){
                        if(c==tabs[i])rect=new Rectangle(201+i*141,17,133,40);
                        if(c==actions[i])rect=new Rectangle(352,151+i*144,247,44);
                    }
                }
                c.Bounds=ScreenBox(rect);
            }
        }finally{ResumeLayout(false);arranging=false;Invalidate();}
    }
    void SaveWindow(){
        if(!ready||!Preferences.Remember||WindowState!=FormWindowState.Normal||Filter.Testing)return;
        if(Preferences.Width==ClientSize.Width&&Preferences.Height==ClientSize.Height)return;
        Preferences.Width=ClientSize.Width;Preferences.Height=ClientSize.Height;
        try{Preferences.Save();}catch(Exception ex){AppForm.Notice(this,ex.Message);}
    }
    void SetupLayout(){
        ResizeRedraw=true;
        Resize+=(s,e)=>Arrange();
        ResizeEnd+=(s,e)=>SaveWindow();
        FormClosing+=(s,e)=>{
            if(e.CloseReason!=CloseReason.UserClosing)return;
            SaveWindow();
            if(Preferences.Tray){e.Cancel=true;Hide();}
        };
        Disposed+=(s,e)=>{foreach(var f in currentFonts.Values)f.Dispose();};
    }
}

class Popup:AppForm {
    static Popup last;
    readonly Timer timer=new Timer{Interval=3500};
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
    internal static void Push(string title,string body,bool force=false){
        if(!force&&!Preferences.Alerts)return;
        if(last!=null&&!last.IsDisposed)last.Close();
        try{last=new Popup(title,body);last.Show();}catch(System.ComponentModel.Win32Exception){if(last!=null)last.Dispose();last=null;}
    }
    internal Popup(string title,string body){
        Text=title;ClientSize=new Size(366,98);BackColor=Color.FromArgb(25,27,38);
        ShowInTaskbar=false;TopMost=true;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
        Controls.Add(new Label{Text=title,ForeColor=Mint,UseMnemonic=false,AutoEllipsis=true,Bounds=new Rectangle(65,13,285,25),Font=new Font(Face,16,FontStyle.Bold,GraphicsUnit.Pixel)});
        Controls.Add(new Label{Text=body,UseMnemonic=false,AutoEllipsis=true,Bounds=new Rectangle(65,42,283,48)});
        foreach(Control c in Controls)c.Click+=(s,e)=>Close();
        Click+=(s,e)=>Close();
        Shown+=(s,e)=>{if(IsDisposed)return;var a=Screen.FromPoint(Cursor.Position).WorkingArea;Location=new Point(a.Right-Width-18,a.Bottom-Height-18);timer.Start();};
        timer.Tick+=(s,e)=>Close();FormClosed+=(s,e)=>timer.Dispose();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);Brand.Draw(e.Graphics,Px(16),Px(16),Px(34));
    }
}
partial class Window {
    internal class PersonalNote:AppForm {
        static string NoteFile {get{return Filter.Testing?"mock-note.txt":"note.txt";}}
        internal static string ReadNote(){
            try{return File.Exists(NoteFile)?File.ReadAllText(NoteFile).Trim():"";}
            catch(IOException){return "";}
            catch(UnauthorizedAccessException){return "";}
        }
        internal static void Store(string value){
            value=value.Trim();
            if(value.Length>400)throw new Exception("Сократи записку до 400 символов.");
            if(value.Length==0)File.Delete(NoteFile);else Modes.Save(NoteFile,value);
        }
        internal PersonalNote(){
            Text="FocusGuard   /   Записка себе";
            ClientSize=new Size(540,373);StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            Controls.Add(new Label{Text="Записка себе",Bounds=new Rectangle(22,16,480,38),Font=new Font(Face,23,FontStyle.Bold,GraphicsUnit.Pixel)});
            Controls.Add(new Label{Text="Что ты хочешь напомнить себе в момент, когда захочется отключить фильтр 18+?",ForeColor=muted,Bounds=new Rectangle(24,60,492,52)});
            var input=new TextBox{Multiline=true,MaxLength=400,ScrollBars=ScrollBars.Vertical,Text=ReadNote(),AcceptsReturn=true};
            FieldBox(input,new Rectangle(24,115,492,133));
            var count=new Label{Bounds=new Rectangle(415,257,100,26),TextAlign=ContentAlignment.TopRight,ForeColor=muted};
            input.TextChanged+=(s,e)=>count.Text=input.TextLength+" / 400";count.Text=input.TextLength+" / 400";Controls.Add(count);
            Controls.Add(new Label{Text="Хранится только на этом компьютере. Чтобы удалить записку, сохрани пустое поле.",Bounds=new Rectangle(24,256,375,49),ForeColor=muted});
            var cancel=ButtonFor("Отмена",new Rectangle(24,308,135,42),Mint,true);
            cancel.DialogResult=DialogResult.Cancel;Controls.Add(cancel);CancelButton=cancel;
            var save=ButtonFor("Сохранить",new Rectangle(339,308,177,42),Mint);
            save.Click+=(s,e)=>{try{Store(input.Text);DialogResult=DialogResult.OK;}catch(Exception ex){Notice(this,ex.Message);}};
            Controls.Add(save);ActiveControl=input;
        }
    }
    internal class Preview:AppForm {
        readonly Preset draft;
        readonly Label result=new Label(),detail=new Label();
        readonly TextBox input=new TextBox();
        readonly ActionButton[] modes=new ActionButton[3];
        int mode;
        internal static bool WouldBlock(int id,Preset p,string value,bool exe){
            if(exe)return global::Focus.Rule(value,p,p==null&&id!=0);
            string host=Blacklist.Domain(value.Trim());
            if(p!=null)return p.Sites.Any(x=>host==x||host.EndsWith("."+x,StringComparison.Ordinal));
            return id!=1&&(Filter.StandardSite(host)||id==2&&!Modes.PreviewAllowed(host));
        }
        void CheckValue(){
            try{
                string value=input.Text.Trim().Trim('"');
                bool exe=Path.IsPathRooted(value)&&value.EndsWith(".exe",StringComparison.OrdinalIgnoreCase);
                if(exe)value=Path.GetFullPath(value);
                bool hit=WouldBlock(mode,draft,value,exe);
                result.ForeColor=hit?Peach:Mint;
                result.Text=hit?(exe?"Приложение закроется":"Доступ будет ограничен"):"Это правило не блокирует "+(exe?"приложение":"сайт");
            }catch(Exception ex){result.ForeColor=Peach;result.Text=ex.Message;}
        }
        void Choose(int n){
            mode=n;result.Text="";
            for(int i=0;i<3;i++){modes[i].Header=i!=n;modes[i].Invalidate();}
            detail.Text=new[]{"Сайты из базы 18+ и чёрного списка. Приложения останутся открыты.","Игры, лаунчеры, Discord и выбранные EXE. Сайты доступны.","Игры и фильтр 18+. Доступны только сайты из рабочего списка."}[n];
            if(input.TextLength>0)CheckValue();
        }
        internal Preview(Preset p,bool start){
            draft=p;Text="FocusGuard   /   Предпросмотр";ClientSize=new Size(604,466);
            StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            Controls.Add(new Label{Text=start?"Подтвердить запуск":"Правила блокировки",Bounds=new Rectangle(22,16,557,41),Font=new Font(Face,23,FontStyle.Bold,GraphicsUnit.Pixel)});
            detail.Bounds=new Rectangle(24,111,556,54);detail.ForeColor=muted;detail.UseMnemonic=false;Controls.Add(detail);
            if(p==null){
                for(int i=0;i<3;i++){
                    int id=i;
                    var b=modes[i]=ButtonFor(Modes.Names[i],new Rectangle(23+i*187,59,182,40),accent[i],true);
                    b.Click+=(s,e)=>Choose(id);Controls.Add(b);
                }
                Choose(0);
            }else{
                Controls.Add(new Label{Text=p.Name+"  ·  "+p.Minutes+" мин",UseMnemonic=false,ForeColor=Mint,Bounds=new Rectangle(24,61,552,39),Font=new Font(Face,17,FontStyle.Bold,GraphicsUnit.Pixel)});
                detail.Text="Сайтов: "+p.Sites.Length+"     Приложений: "+p.Apps.Length+"     До "+DateTime.Now.AddMinutes(p.Minutes).ToString("dd.MM в HH:mm")+"\n"+string.Join("   ·   ",p.Sites.Concat(p.Apps.Select(x=>Path.GetFileName(x))).Take(4));
                detail.AutoEllipsis=true;
            }
            Controls.Add(new Label{Text="Домен, ссылка или полный путь к EXE",Bounds=new Rectangle(24,171,550,25)});
            FieldBox(input,new Rectangle(24,199,409,43));
            var choose=ButtonFor("Выбрать EXE",new Rectangle(443,199,138,43),Mint,true);
            choose.Click+=(s,e)=>{using(var f=new OpenFileDialog{Filter="Приложения|*.exe",RestoreDirectory=true})if(f.ShowDialog(this)==DialogResult.OK){input.Text=f.FileName;CheckValue();}};
            Controls.Add(choose);
            var check=ButtonFor("Проверить",new Rectangle(24,256,140,41),Mint,true);
            check.Click+=(s,e)=>CheckValue();Controls.Add(check);AcceptButton=check;
            result.Bounds=new Rectangle(178,257,400,58);result.UseMnemonic=false;result.AutoEllipsis=true;Controls.Add(result);
            input.TextChanged+=(s,e)=>result.Text="";
            if(p!=null){input.Text=p.Sites.Length>0?p.Sites[0]:p.Apps[0];CheckValue();}
            Controls.Add(new Label{Text=start?"Пресет сохранится, выбранные приложения закроются. Остановить сессию раньше срока нельзя.":"Проверяется только выбранное правило. Другие активные режимы могут ограничить доступ. Проверка не открывает сайты и не запускает EXE.",ForeColor=start?Peach:muted,Bounds=new Rectangle(24,321,552,69)});
            var close=ButtonFor(start?"Отмена":"Закрыть",new Rectangle(24,402,165,42),Mint,true);
            close.DialogResult=DialogResult.Cancel;Controls.Add(close);CancelButton=close;
            if(start){
                var go=ButtonFor("Запустить на "+p.Minutes+" мин",new Rectangle(309,402,272,42),Mint);
                go.DialogResult=DialogResult.OK;Controls.Add(go);
            }
        }
    }
}
