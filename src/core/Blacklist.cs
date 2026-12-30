using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

static class Blacklist {
    const string FileName="blacklist.txt";
    static HashSet<string> sites=new HashSet<string>();
    static HashSet<string> apps=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public static bool Site(string host){return sites.Contains(host);}
    public static bool App(string path){return apps.Contains(path);}
    public static string Pac(string script){
        if(sites.Count==0||!Modes.StandardWeb&&Preset.Web)return script;
        return "var denied={"+string.Join(",",sites.Select(x=>"\""+x+"\":1"))+"};\n"+
            script.Replace("if(maybe(host))","if(denied[host]===1||maybe(host))").Replace("if(personal[host]","if(denied[host]===1||personal[host]");
    }
    public static string Domain(string input){
        Uri u;
        if(!Uri.TryCreate(input.Contains("://")?input:"https://"+input,UriKind.Absolute,out u)
            ||(u.Scheme!="https"&&u.Scheme!="http")||u.UserInfo!=""||u.HostNameType!=UriHostNameType.Dns)
            throw new Exception("Проверь адрес сайта — "+input);
        var host=new System.Globalization.IdnMapping{UseStd3AsciiRules=true}.GetAscii(u.Host.TrimEnd('.')).ToLowerInvariant();
        if(!host.Contains("."))throw new Exception("Нужен полный домен — "+input);
        return host;
    }
    public static string AppPath(string path){
        if(path.Length<4||path[1]!=':'||path[2]!='\\')throw new Exception("Выбери локальный EXE-файл.");
        path=Path.GetFullPath(path);
        string name=Path.GetFileName(path).ToLowerInvariant();
        if(!name.EndsWith(".exe")||name.StartsWith("sharex")||name=="focusguard.exe"||
           path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase)||
           path.Equals(Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))
           throw new Exception("Это приложение нельзя добавить — "+name);
        return path;
    }
    public static void Load(){
        if(!File.Exists(FileName))return;
        foreach(var line in File.ReadAllLines(FileName)){
            if(line.StartsWith("D "))sites.Add(Domain(line.Substring(2)));
            if(line.StartsWith("A "))apps.Add(AppPath(line.Substring(2)));
        }
    }
    public static void Edit(Form parent){
        using(var f=new AppForm{Text="FocusGuard   /   Чёрный список",Icon=parent.Icon,BackColor=parent.BackColor,
            ForeColor=Color.White,Font=new Font(AppForm.Face,10),ClientSize=new Size(650,425),
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent}){
            bool web=Modes.Active(0)||Modes.Active(2), games=Modes.Active(1)||Modes.Active(2);
            var mint=Color.FromArgb(125,230,198);
            var purple=Color.FromArgb(187,168,255);
            Action<string,int,Color> label=(t,y,c)=>f.Controls.Add(new Label{Text=t,ForeColor=c,AutoSize=true,Location=new Point(20,y)});
            label("Сайты   /   Фильтр 18+      "+(web?"До конца режима только просмотр":"По одному домену в строке, включая поддомены"),17,mint);
            label("Приложения   /   Фокус      "+(games?"До конца режима только просмотр":"Блокировка по пути к файлу"),184,purple);
            var panel=Color.FromArgb(30,40,56);
            var domains=new TextBox{Multiline=true,ReadOnly=web,ScrollBars=ScrollBars.Vertical,WordWrap=false,
                Lines=sites.OrderBy(x=>x).ToArray(),Bounds=new Rectangle(22,47,606,119),BackColor=panel,ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle};
            var list=new ListBox{HorizontalScrollbar=true,Bounds=new Rectangle(22,215,606,125),BackColor=panel,ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle};
            list.Items.AddRange(apps.OrderBy(x=>x).ToArray());
            f.Controls.AddRange(new Control[]{domains,list});
            Func<string,int,Color,Button> button=(t,x,c)=>{
                var b=new Button{Text=t,Bounds=new Rectangle(x,360,144,40),BackColor=c,ForeColor=Color.Black,FlatStyle=FlatStyle.Flat};
                f.Controls.Add(b);return b;
            };
            var add=button("+ Выбрать EXE",22,purple);
            var remove=button("Убрать",174,panel);remove.ForeColor=Color.White;remove.FlatAppearance.BorderColor=Color.FromArgb(58,74,96);
            add.Enabled=remove.Enabled=!games;
            add.Click+=(s,e)=>{
                using(var d=new OpenFileDialog{Filter="Приложения|*.exe",Multiselect=true,RestoreDirectory=true}){
                    if(d.ShowDialog(f)!=DialogResult.OK)return;
                    try{foreach(var p in d.FileNames)if(!list.Items.Contains(AppPath(p)))list.Items.Add(p);}
                    catch(Exception ex){MessageBox.Show(f,ex.Message);}
                }
            };
            remove.Click+=(s,e)=>{if(list.SelectedIndex>=0)list.Items.RemoveAt(list.SelectedIndex);};
            button(web&&games?"Закрыть":"Сохранить",484,mint).Click+=(s,e)=>{
                if(web&&games){f.Close();return;}
                try{
                    var a=new HashSet<string>(domains.Lines.Select(x=>x.Trim()).Where(x=>x!="").Select(Domain));
                    var b=new HashSet<string>(list.Items.Cast<string>().Select(AppPath),StringComparer.OrdinalIgnoreCase);
                    var tmp=FileName+".tmp";
                    File.WriteAllLines(tmp,a.Select(x=>"D "+x).Concat(b.Select(x=>"A "+x)));
                    if(File.Exists(FileName))File.Replace(tmp,FileName,null);else File.Move(tmp,FileName);
                    sites=a;apps=b;f.Close();
                }catch(Exception ex){MessageBox.Show(f,ex.Message,"FocusGuard");}
            };
            f.ShowDialog(parent);
        }
    }
#if TEST
    public static void Verify(){
        sites.Add(Domain("https://Example.invalid/path"));
        apps.Add(AppPath(@"C:\Games\Demo.exe"));
        if(!Filter.Blocked("www.example.invalid")||!Pac(File.ReadAllText("filter.pac.in")).Contains("denied[host]")||
           !global::Focus.Match(@"c:\games\demo.exe")||global::Focus.Match(@"C:\Other\Demo.exe"))throw new Exception("Blacklist");
        sites.Clear();apps.Clear();
    }
#endif
}
