using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

static class Modes {
    static string[] files{get{return new[]{Filter.State,Focus.State,Filter.Testing?"mock-reset.utc":"reset.utc"};}}
    public static readonly string[] Names={"Фильтр 18+","Фокус","Перезагрузка"};
    public static DateTime[] End=new DateTime[3];
    public static int Minutes=60;
    const string defaults="docs.google.com\naccounts.google.com\ndrive.google.com\ngstatic.com\ngoogleapis.com\ngoogleusercontent.com\noffice.com\nmicrosoftonline.com\nmicrosoft365.com\nlive.com\ngithub.com\ngithubassets.com\ngithubusercontent.com\nwikipedia.org\nwikimedia.org";
    static string[] allowed={};
    public static bool Active(int i){return End[i]!=DateTime.MinValue;}
    public static bool Any{get{return Active(0)||Active(1)||Active(2);}}
    public static string Left(int i){
        var t=End[i]-DateTime.UtcNow;
        return t.TotalSeconds<=0?"00:00:00":(t.Days>0?t.Days+" дн. ":"")+t.ToString(@"hh\:mm\:ss");
    }
    public static string Summary(int i){
        return Names[i]+(Active(i)?"   "+Left(i)+"   до "+End[i].ToLocalTime().ToString("dd.MM.yyyy HH:mm"):"   •   выключен");
    }
    static string[] Domains(string[] lines){
        return lines.Select(x=>x.Trim()).Where(x=>x!="").Select(Blacklist.Domain).Distinct().ToArray();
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
        for(int i=0;i<3;i++){
            string f=files[i];
            if(!File.Exists(f))continue;
            try{
                var a=File.ReadAllLines(f);
                var end=new DateTime(long.Parse(a[0]),DateTimeKind.Utc);
                if(end<=DateTime.UtcNow){File.Delete(f);continue;}
                if(i==2){Minutes=int.Parse(a[1]);allowed=Domains(a.Skip(2).ToArray());if(allowed.Length==0||Minutes<1||Minutes>1440)throw new InvalidDataException();}
                End[i]=end;
            }catch(Exception){
                File.Move(f,f+"."+DateTime.UtcNow.Ticks+".bad");
                MessageBox.Show("Не удалось восстановить таймер. Повреждённый файл сохранён отдельно — "+f);
            }
        }
        Apply();
    }
    public static void Start(int i){
        if(Active(i))return;
        var end=DateTime.UtcNow.AddMinutes(i==0?20160:i==1?720:Minutes);
        Save(files[i],end.Ticks.ToString()+(i==2?"\n"+Minutes+"\n"+string.Join("\n",allowed):""));
        End[i]=end;
        try{Apply();}
        catch{End[i]=DateTime.MinValue;File.Delete(files[i]);Apply();throw;}
    }
    public static void Apply(){
        bool web=Active(0)||Active(2),games=Active(1)||Active(2);
        if(web){
            if(!Filter.Active)Filter.Enable(true);
            else Filter.RefreshRoute();
        }else{
            Filter.ClearRoute();
            if(Filter.Active)Filter.StopServers();
        }
        if(games){
            DateTime end=End[1]>End[2]?End[1]:End[2];
            if(!Focus.Running)Focus.Start(end);else Focus.Extend(end);
        }else if(Focus.Running)Focus.Stop();
        Filter.SetLogin(Any);
    }
    public static bool Expire(){
        bool change=false;
        for(int i=0;i<3;i++)if(Active(i)&&End[i]<=DateTime.UtcNow){
            File.Delete(files[i]);End[i]=DateTime.MinValue;change=true;
        }
        if(change)Apply();
        return change;
    }
    public static bool Setup(Form owner){
        using(var f=new Form{Text="Перезагрузка",Icon=owner.Icon,BackColor=owner.BackColor,ForeColor=Color.White,
            ClientSize=new Size(520,476),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,MinimizeBox=false,Font=new Font("Segoe UI",10)}){
            var tint=Color.FromArgb(255,195,126);
            var duration=new NumericUpDown{Minimum=1,Maximum=1440,Value=Minutes,Bounds=new Rectangle(25,24,90,32)};
            var finish=new Label{Bounds=new Rectangle(128,26,380,32),ForeColor=tint};
            Action update=()=>finish.Text="минут   ·   до "+DateTime.Now.AddMinutes((int)duration.Value).ToString("dd.MM.yyyy HH:mm");
            duration.ValueChanged+=(s,e)=>update();update();
            var info=new Label{Bounds=new Rectangle(22,72,475,93),Text="Оставь только нужные домены, по одному в строке. Их поддомены тоже будут доступны. Остальные сайты через прокси Windows будут заблокированы. Для входа в аккаунт могут понадобиться дополнительные адреса."};
            var box=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.FromArgb(29,39,55),ForeColor=Color.White,
                Bounds=new Rectangle(25,166,470,218),Lines=File.Exists("work.txt")?File.ReadAllLines("work.txt"):defaults.Split('\n')};
            var ok=new Button{Bounds=new Rectangle(25,405,470,44),FlatStyle=FlatStyle.Flat,Text="Далее",ForeColor=Color.Black,BackColor=tint};
            ok.Click+=(s,e)=>{
                try{
                    var a=Domains(box.Lines);
                    if(a.Length==0)throw new Exception("Добавь хотя бы один рабочий сайт.");
                    Save("work.txt",string.Join("\n",a));allowed=a;Minutes=(int)duration.Value;f.DialogResult=DialogResult.OK;
                }catch(Exception ex){MessageBox.Show(f,ex.Message);}
            };
            f.Controls.AddRange(new Control[]{duration,finish,info,box,ok});
            return f.ShowDialog(owner)==DialogResult.OK;
        }
    }
}
