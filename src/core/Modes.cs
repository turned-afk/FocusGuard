using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

static class Modes {
    public static bool StandardGames{get{return Active(1)||Active(2);}}
    public static bool StandardWeb{get{return Active(0)||Active(2);}}
    static string[] files{get{return new[]{Filter.State,Focus.State,Filter.Testing?"mock-reset.utc":"reset.utc"};}}
    public static readonly string[] Names={"Фильтр 18+","Фокус","Перезагрузка"};
    public static DateTime[] End=new DateTime[3];
    public static int Delay{get;private set;}
    public static bool Pending{get{return Delay!=0&&End[0]!=DateTime.MaxValue;}}
    static bool Valid(int h){return h==24||h==48||h==72;}
    public static void RequestStop(bool cancel){
        if(!Active(0)||Delay==0||cancel!=Pending||End[0]<=DateTime.UtcNow)return;
        var end=cancel?DateTime.MaxValue:DateTime.UtcNow.AddHours(Delay);
        Save(files[0],end.Ticks+"\n"+Delay);
        End[0]=end;
    }
    public static int Minutes=60;
    const string defaults="docs.google.com\naccounts.google.com\ndrive.google.com\ngstatic.com\ngoogleapis.com\ngoogleusercontent.com\noffice.com\nmicrosoftonline.com\nmicrosoft365.com\nlive.com\ngithub.com\ngithubassets.com\ngithubusercontent.com\nwikipedia.org\nwikimedia.org";
    static string[] allowed={};
    public static bool Active(int i){return End[i]!=DateTime.MinValue;}
    public static bool Any{get{return Preset.Current!=null||Active(0)||Active(1)||Active(2);}}
    public static string Left(int i){
        if(i==0&&Delay!=0&&!Pending)return "Бессрочно";
        var t=End[i]-DateTime.UtcNow;
        if(i==0&&Pending&&t.TotalSeconds>0)return ((int)t.TotalHours).ToString("00")+t.ToString(@"\:mm\:ss");
        return t.TotalSeconds<=0?"00:00:00":(t.Days>0?t.Days+" дн. ":"")+t.ToString(@"hh\:mm\:ss");
    }
    public static string Summary(int i){
        if(i==0&&Delay!=0)return Names[i]+(Pending?"   •   отключение через "+Left(i):"   •   бессрочно");
        return Names[i]+(Active(i)?"   "+Left(i)+"   до "+End[i].ToLocalTime().ToString("dd.MM.yyyy HH:mm"):"   •   выключен");
    }
    static string[] Domains(string[] lines){
        return lines.Select(x=>x.Trim()).Where(x=>x!="").Select(Blacklist.Domain).Distinct().ToArray();
    }
    internal static bool PreviewAllowed(string host){
        if(Active(2))return Permitted(host);
        return Domains(File.Exists("work.txt")?File.ReadAllLines("work.txt"):defaults.Split('\n')).Any(x=>host==x||host.EndsWith("."+x,StringComparison.Ordinal));
    }
    public static bool Permitted(string host){
        foreach(var name in allowed)if(host==name||host.EndsWith("."+name,StringComparison.Ordinal))return true;
        return false;
    }
    public static string Script(string original){
        if(!Active(2))return original;
        string map=string.Join(",",allowed.Select(x=>"\""+x+"\":1"));
        return "var work={"+map+"};function permitted(h){while(h.indexOf('.')>0){if(work[h]===1)return true;h=h.substring(h.indexOf('.')+1);}return false;}\n"+
            original.Replace("if(isPlainHostName(host)", "if(host!='127.0.0.1'&&host!='localhost'&&!permitted(host))return 'PROXY 127.0.0.1:39174';if(isPlainHostName(host)");
    }
    public static void Save(string path,string value){
        string tmp=path+".new";
        File.WriteAllText(tmp,value);
        if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
    }
    public static void Load(){
        try{Preset.Restore();}
        catch(Exception ex){
            if(ex is IOException||ex is UnauthorizedAccessException)throw;
            File.Move(Preset.FileName,Preset.FileName+"."+DateTime.UtcNow.Ticks+".bad");
            AppForm.Notice("Не удалось прочитать сохранённый пресет. Файл сохранён отдельно.");
        }
        for(int i=0;i<3;i++){
            string f=files[i];
            if(!File.Exists(f))continue;
            try{
                var a=File.ReadAllLines(f);
                var end=new DateTime(long.Parse(a[0]),DateTimeKind.Utc);
                if(i==0){
                    Delay=0;
                    if(a.Length>1){
                        int hours=int.Parse(a[1]);
                        if(!Valid(hours))throw new InvalidDataException();
                        Delay=hours;
                    }
                }
                if(end<=DateTime.UtcNow){if(i==0)Delay=0;File.Delete(f);Stats.Event(2,end);Stats.Update(true);continue;}
                if(i==2){Minutes=int.Parse(a[1]);allowed=Domains(a.Skip(2).ToArray());if(allowed.Length==0||Minutes<1||Minutes>1440)throw new InvalidDataException();}
                End[i]=end;
            }catch(Exception){
                File.Move(f,f+"."+DateTime.UtcNow.Ticks+".bad");
                AppForm.Notice("Не удалось восстановить таймер. Повреждённый файл сохранён отдельно — "+f);
            }
        }
        Apply();
    }
    public static void Start(int i,int delay=0){
        if(i==0?!Valid(delay):delay!=0)throw new ArgumentException("Недопустимая задержка");
        if(Active(i))return;
        Stats.Update();
        var end=delay!=0?DateTime.MaxValue:DateTime.UtcNow.AddMinutes(i==1?720:Minutes);
        Save(files[i],end.Ticks.ToString()+(delay!=0?"\n"+delay:i==2?"\n"+Minutes+"\n"+string.Join("\n",allowed):""));
        End[i]=end;
        if(i==0)Delay=delay;
        try{Apply();}
        catch{if(i==0)Delay=0;End[i]=DateTime.MinValue;File.Delete(files[i]);Apply();throw;}
    }
    public static void Apply(){
        bool web=StandardWeb||Preset.Web,games=StandardGames||Preset.Games;
        if(web){
            if(!Filter.Active)Filter.Enable(true);
            else Filter.RefreshRoute();
        }else{
            Filter.ClearRoute();
            if(Filter.Active)Filter.StopServers();
        }
        if(games){
            DateTime end=End[1]>End[2]?End[1]:End[2];
            if(Preset.Games&&Preset.End>end)end=Preset.End;
            if(!Focus.Running)Focus.Start(end);else Focus.Extend(end);
        }else if(Focus.Running)Focus.Stop();
        Filter.SetLogin(Any);
    }
    public static bool Expire(){
        Stats.Update();
        bool change=false;
        if(Preset.Current!=null&&Preset.End<=DateTime.UtcNow){
            File.Delete(Preset.FileName);Stats.Event(2,Preset.End);Preset.Current=null;change=true;
        }
        for(int i=0;i<3;i++)if(Active(i)&&End[i]<=DateTime.UtcNow){
            File.Delete(files[i]);if(i==0)Delay=0;BlockPage.Goals[i]="";Stats.Event(2,End[i]);End[i]=DateTime.MinValue;change=true;
        }
        if(change){Stats.Update(true);Apply();}
        return change;
    }
    public static bool Setup(Form owner){
        using(var f=new AppForm{Text="Перезагрузка",Icon=owner.Icon,BackColor=owner.BackColor,ForeColor=Color.White,
            ClientSize=new Size(520,476),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,MinimizeBox=false,Font=new Font(AppForm.Face,14,FontStyle.Regular,GraphicsUnit.Pixel)}){
            var tint=AppForm.Peach;
            var duration=new NumericUpDown{BackColor=Color.FromArgb(29,39,55),ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle,Minimum=1,Maximum=1440,Value=Minutes,Bounds=new Rectangle(25,24,90,32)};
            foreach(Control part in duration.Controls){
                if(part is TextBoxBase)continue;
                part.Paint+=(sender,args)=>{
                    int w=part.Width,h=part.Height/2;
                    args.Graphics.Clear(Color.FromArgb(43,56,75));
                    using(var pen=new Pen(tint,1.5f)){
                        for(int k=0;k<2;k++){
                            int y=h*k+h/2,d=k==0?2:-2;
                            args.Graphics.DrawLines(pen,new[]{new Point(w/2-3,y+d),new Point(w/2,y-d),new Point(w/2+3,y+d)});
                        }
                    }
                };
            }
            var finish=new Label{Bounds=new Rectangle(128,26,380,32),ForeColor=tint};
            Action update=()=>finish.Text="минут   ·   до "+DateTime.Now.AddMinutes((int)duration.Value).ToString("dd.MM.yyyy HH:mm");
            duration.ValueChanged+=(s,e)=>update();update();
            var info=new Label{Bounds=new Rectangle(22,72,475,93),Text="Какие сайты оставить доступными? Введи по одному домену в строке. Поддомены откроются автоматически. Если для входа нужен другой сайт, добавь и его."};
            var box=new TextBox{BorderStyle=BorderStyle.FixedSingle,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.FromArgb(29,39,55),ForeColor=Color.White,
                Bounds=new Rectangle(25,166,470,218),Lines=File.Exists("work.txt")?File.ReadAllLines("work.txt"):defaults.Split('\n')};
            var ok=AppForm.ButtonFor("Далее",new Rectangle(25,405,470,44),tint);
            ok.Click+=(s,e)=>{
                try{
                    var a=Domains(box.Lines);
                    if(a.Length==0)throw new Exception("Добавь хотя бы один рабочий сайт.");
                    Save("work.txt",string.Join("\n",a));allowed=a;Minutes=(int)duration.Value;f.DialogResult=DialogResult.OK;
                }catch(Exception ex){AppForm.Notice(f,ex.Message);}
            };
            f.FieldBox(duration,new Rectangle(25,18,94,40));f.FieldBox(box,new Rectangle(25,166,470,218));f.Controls.AddRange(new Control[]{finish,info,ok});
            return f.ShowDialog(owner)==DialogResult.OK;
        }
    }
}
