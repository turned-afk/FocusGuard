using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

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
    void Option(string caption,int x,int y,int width,Action run,bool primary=false){
        var b=ButtonFor(caption,new Rectangle(x,y,width,38),Mint,!primary);
        b.Click+=(s,e)=>{try{run();}catch(Exception ex){AppForm.Notice(this,ex.Message);}UpdateOptions();};
        b.Tag="option";b.Visible=false;preferences.Add(b);Controls.Add(b);
    }
    void SetupOptions(){
        for(int i=0;i<4;i++){
            int id=i;
            Option("",348,149+79*i,88,delegate{
                if(id==0)Preferences.Motion=!Preferences.Motion;
                if(id==1)Preferences.Alerts=!Preferences.Alerts;
                if(id==2)Preferences.Tray=!Preferences.Tray;
                if(id==3){Preferences.Remember=!Preferences.Remember;Preferences.Width=ClientSize.Width;Preferences.Height=ClientSize.Height;}
                Preferences.Save();
            });
        }
        foreach(int n in new[]{25,45,60,90}){
            int minutes=n;
            Option(n+" мин",492+91*(preferences.Count-4),200,83,()=>{Preferences.Minutes=minutes;Preferences.Save();});
        }
        Option("Проверить правила",492,341,359,()=>{using(var f=new Preview(null,false))f.ShowDialog(this);});
        Option("Записка себе",492,421,169,()=>{using(var f=new PersonalNote())if(f.ShowDialog(this)==DialogResult.OK)Popup.Push("Фильтр 18+","Записка обновлена");});
        Option("Тест уведомления",667,421,184,()=>Popup.Push("FocusGuard","Так выглядит уведомление о сессии.",true));
        UpdateOptions();
    }
    void UpdateOptions(){
        var values=Values();
        for(int i=0;i<8;i++){
            var b=preferences[i];
            if(i<4)b.Text=values[i]?"Вкл":"Выкл";
            b.Header=i<4?!values[i]:Preferences.Minutes!=new[]{25,45,60,90}[i-4];
            b.Invalidate();
        }
        Invalidate();
    }
    void PaintOptions(Graphics g){
        LabelAt(g,"Настройки",21,79,24,ink,true);
        LabelAt(g,"Сохраняются на этом компьютере",490,89,14,muted);
        foreach(var rect in new[]{new Rectangle(22,126,436,352),new Rectangle(472,126,410,133),new Rectangle(472,272,410,206)}){
            using(var shape=Round(rect,18))
            using(var b=new SolidBrush(Hex("191B26")))
            using(var pen=new Pen(Hex("323649"))){g.FillPath(b,shape);g.DrawPath(pen,shape);}
        }
        for(int i=0;i<4;i++){
            int y=145+i*79;
            LabelAt(g,settingNames[i],42,y,17,ink,true);LabelAt(g,settingNotes[i],42,y+29,13,muted);
            if(i<3)using(var pen=new Pen(Hex("323649")))g.DrawLine(pen,43,y+62,435,y+62);
        }
        LabelAt(g,"Новый пресет",490,142,17,ink,true);
        LabelAt(g,"Начальная длительность в минутах",490,169,14,muted);
        LabelAt(g,"Предпросмотр блокировки",490,285,17,ink,true);
        LabelAt(g,"Проверка сайта или EXE без запуска режима",490,311,14,muted);
        LabelAt(g,"Личное напоминание и уведомления",490,390,16,ink,true);
    }
    readonly Dictionary<Control,Rectangle> originalBounds=new Dictionary<Control,Rectangle>();
    readonly Dictionary<Control,Font> originalFonts=new Dictionary<Control,Font>();
    readonly Dictionary<Control,Font> currentFonts=new Dictionary<Control,Font>();
    float scale=1;
    int ox,oy;
    bool arranging,ready;
    int X(int n){return ox+(int)Math.Round(n*scale);}
    int Y(int n){return oy+(int)Math.Round(n*scale);}
    Rectangle ScreenBox(Rectangle r){return Rectangle.FromLTRB(X(r.Left),Y(r.Top),X(r.Right),Y(r.Bottom));}
    Point LocalPoint(Point p){return new Point((int)((p.X-ox)/scale),(int)((p.Y-oy)/scale));}
    void Transform(Graphics g){g.TranslateTransform(ox,oy);g.ScaleTransform(scale,scale);}
    protected override void OnLoad(EventArgs e){
        foreach(Control c in Controls){originalBounds[c]=c.Bounds;originalFonts[c]=c.Font;}
        base.OnLoad(e);
        MinimumSize=SizeFromClientSize(new Size(Math.Min(Px(730),880),Math.Min(Px(398),480)));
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
            float next=Math.Min(ClientSize.Width/904f,ClientSize.Height/493f);
            if(next<.5f)return;
            scale=next;ox=(ClientSize.Width-(int)(904*scale))/2;oy=(ClientSize.Height-(int)(493*scale))/2;
            foreach(var pair in originalBounds){
                var c=pair.Key;var src=originalFonts[c];float size=(float)Math.Round(src.Size*scale);
                if(c.Font.Size!=size){
                    Font old;currentFonts.TryGetValue(c,out old);
                    c.Font=currentFonts[c]=new Font(Face,size,src.Style,GraphicsUnit.Pixel);
                    if(old!=null)old.Dispose();
                }
                c.Bounds=ScreenBox(pair.Value);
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
            Controls.Add(new Label{Text=start?"Подтвердить запуск":"Предпросмотр блокировки",Bounds=new Rectangle(22,16,557,41),Font=new Font(Face,23,FontStyle.Bold,GraphicsUnit.Pixel)});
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
