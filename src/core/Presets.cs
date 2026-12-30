using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Xml.Serialization;

public class Preset {
    public string Name;
    public int Minutes;
    public string[] Sites,Apps;
    public void Validate(){
        Name=(Name??"").Trim();
        if(Name.Length==0||Name.Length>32||Name.Any(char.IsControl))throw new Exception("Введи название до 32 символов.");
        if(Minutes<1||Minutes>10080)throw new Exception("Укажи от 1 до 10 080 минут.");
        Sites=Sites.Select(x=>x.Trim()).Where(x=>x!="").Select(Blacklist.Domain).Distinct().ToArray();
        Apps=Apps.Select(Blacklist.AppPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(Sites.Length+Apps.Length==0)throw new Exception("Добавь сайт или приложение.");
    }
    public override string ToString(){return Name;}
    public static volatile Preset Current;
    public static DateTime End;
    public static string FileName{get{return Filter.Testing?"mock-custom.utc":"custom.utc";}}
    public static string Encode(Preset[] items){
        using(var s=new StringWriter()){new XmlSerializer(typeof(Preset[])).Serialize(s,items);return s.ToString();}
    }
    public static Preset[] Decode(string text){
        using(var s=new StringReader(text)){
            var items=(Preset[])new XmlSerializer(typeof(Preset[])).Deserialize(s);
            foreach(var p in items)p.Validate();
            return items;
        }
    }
    public static void Restore(){
        if(!File.Exists(FileName))return;
        var raw=File.ReadAllText(FileName);int split=raw.IndexOf('\n');
        End=new DateTime(long.Parse(raw.Substring(0,split)),DateTimeKind.Utc);
        if(End<=DateTime.UtcNow){File.Delete(FileName);Stats.Event(2,End);Current=null;return;}
        Current=Decode(raw.Substring(split+1))[0];
    }
    public static void Start(Preset p){
        if(Current!=null)throw new Exception("Уже запущен свой пресет.");
        p.Validate();Stats.Update();
        End=DateTime.UtcNow.AddMinutes(p.Minutes);
        Modes.Save(FileName,End.Ticks+"\n"+Encode(new[]{p}));
        Current=p;
        try{Modes.Apply();Program.Wake();}
        catch{Current=null;File.Delete(FileName);Modes.Apply();throw;}
    }
    public static string Pac(string original){
        var p=Current;
        if(p==null||p.Sites.Length==0)return original;
        string map=string.Join(",",p.Sites.Select(x=>"\""+x+"\":1"));
        string check="if(personal[host]===1"+(Modes.Active(0)||Modes.Active(2)?"||maybe(host)":"")+")";
        return "var personal={"+map+"};\n"+original.Replace("if(maybe(host))",check);
    }
    public static bool Site(string host){
        var p=Current;
        return p!=null&&p.Sites.Any(x=>host==x||host.EndsWith("."+x,StringComparison.Ordinal));
    }
    public static bool Web{get{var p=Current;return p!=null&&p.Sites.Length>0;}}
    public static bool Games{get{var p=Current;return p!=null&&p.Apps.Length>0;}}
    public static string Summary(){
        var p=Current;
        return p==null?"":p.Name+"   ·   "+Math.Max(0,(int)Math.Ceiling((End-DateTime.UtcNow).TotalMinutes))+" мин";
    }
}

partial class Window {
    internal class Library:AppForm {
        readonly ListBox list=new ListBox();
        readonly TextBox name=new TextBox(),minutes=new TextBox(),sites=new TextBox();
        readonly ListBox apps=new ListBox();
        readonly Label status=new Label();
        readonly string file=Filter.Testing?"mock-presets.xml":"presets.xml";
        static readonly Color panel=Hex("1D2737");
        readonly Dictionary<Control,Rectangle> fields=new Dictionary<Control,Rectangle>();
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            foreach(var pair in fields){
                using(var shape=Round(pair.Value,11))
                using(var brush=new SolidBrush(panel))
                using(var edge=new Pen(pair.Key.Focused?accent[0]:Hex("303C50"))){
                    g.FillPath(brush,shape);g.DrawPath(edge,shape);
                }
            }
            using(var line=new Pen(Hex("28364A")))g.DrawLine(line,25,431,754,431);
        }
        void Place(Control c,int x,int y,int w,int h){
            fields.Add(c,new Rectangle(x,y,w,h));
            c.BackColor=panel;c.ForeColor=ink;
            var t=c as TextBox;
            if(t!=null)t.BorderStyle=BorderStyle.None;
            int pad=t!=null&&!t.Multiline?(h-t.PreferredHeight)/2:9;
            c.Bounds=new Rectangle(x+11,y+pad,w-22,h-2*pad);
            c.Enter+=(s,e)=>Invalidate();c.Leave+=(s,e)=>Invalidate();
            Controls.Add(c);
        }
        void Label(string t,int x,int y,int width){
            Controls.Add(new Label{Text=t,Bounds=new Rectangle(x,y,width,25),ForeColor=muted});
        }
        void Btn(string t,int x,int y,int w,Action action,bool primary=false){
            var b=new ActionButton{Header=!primary,Tag="preset",Tint=accent[0],Text=t,Bounds=new Rectangle(x,y,w,40),Cursor=Cursors.Hand,
                Font=new Font(AppForm.Face,14,FontStyle.Bold,GraphicsUnit.Pixel)};
            b.Click+=(s,e)=>{try{action();}catch(Exception ex){status.ForeColor=accent[2];status.Text=ex.Message;}};
            Controls.Add(b);
        }
        void Read(){
            var p=list.SelectedItem as Preset;
            name.Text=p==null?"":p.Name;minutes.Text=p==null?"45":p.Minutes.ToString();
            sites.Lines=p==null?new string[0]:p.Sites;apps.Items.Clear();
            if(p!=null)apps.Items.AddRange(p.Apps);
            status.Text="";armed=false;
        }
        Preset Draft(){
            int n;int.TryParse(minutes.Text,out n);
            var p=new Preset{Name=name.Text,Minutes=n,Sites=sites.Lines,Apps=apps.Items.Cast<string>().ToArray()};
            p.Validate();return p;
        }
        bool armed;
        DateTime armedAt;
        void Save(bool remove){
            var all=list.Items.Cast<Preset>().ToList();int index=list.SelectedIndex;
            if(remove){
                if(index<0)return;
                all.RemoveAt(index);
            }else{
                var p=Draft();
                if(all.Any(x=>x!=list.SelectedItem&&string.Equals(x.Name,p.Name,StringComparison.OrdinalIgnoreCase)))throw new Exception("Это название уже занято.");
                if(index<0){index=all.Count;all.Add(p);}else all[index]=p;
            }
            Modes.Save(file,Preset.Encode(all.ToArray()));
            list.Items.Clear();list.Items.AddRange(all.ToArray());list.SelectedIndex=remove?-1:index;Read();
            status.ForeColor=accent[0];status.Text=remove?"Пресет удалён.":"Сохранено. Изменения применятся при следующем запуске.";
        }
        public Library(){
            DoubleBuffered=true;
            list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=33;
            list.DrawItem+=(s,e)=>{
                if(e.Index<0)return;
                bool selected=(e.State&DrawItemState.Selected)!=0;
                var r=e.Bounds;r.Width=list.ClientSize.Width-1;r.Height-=2;
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using(var b=new SolidBrush(panel))e.Graphics.FillRectangle(b,e.Bounds);
                if(selected)using(var shape=Round(r,8))using(var b=new SolidBrush(Hex("22413F")))e.Graphics.FillPath(b,shape);
                r.Inflate(-6,0);
                TextRenderer.DrawText(e.Graphics,list.Items[e.Index].ToString(),list.Font,r,selected?accent[0]:ink,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
            };
            Text="FocusGuard   /   Мои пресеты";BackColor=bg;ForeColor=ink;ClientSize=new Size(780,522);
            StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            Controls.Add(new Label{Text="Мои пресеты",Bounds=new Rectangle(21,14,214,35),Font=new Font(AppForm.Face,24,FontStyle.Bold,GraphicsUnit.Pixel)});
            Label("Название пресета",255,23,300);Label("Минуты",636,23,110);
            foreach(var l in new[]{list,apps}){l.BorderStyle=BorderStyle.None;l.IntegralHeight=false;l.HorizontalScrollbar=true;}
            Place(list,25,52,205,318);list.SelectedIndexChanged+=(s,e)=>Read();
            foreach(var box in new[]{name,minutes,sites})box.BorderStyle=BorderStyle.FixedSingle;
            name.MaxLength=32;minutes.MaxLength=5;
            Place(name,257,52,360,38);Place(minutes,637,52,116,38);
            Label("Сайты   ·   по одному адресу в строке",255,101,490);
            sites.Multiline=true;sites.ScrollBars=ScrollBars.Vertical;
            Place(sites,257,128,496,107);
            Label("Приложения   ·   выбранные EXE закроются при запуске",255,249,510);
            Place(apps,257,280,496,90);
            Btn("+ Новый",24,379,102,()=>{list.ClearSelected();Read();name.Focus();});
            Btn("Удалить",130,379,100,()=>{if(list.SelectedIndex>=0&&MessageBox.Show(this,"Удалить выбранный пресет?","FocusGuard",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)Save(true);});
            Btn("+ Выбрать EXE",256,379,159,()=>{
                using(var d=new OpenFileDialog{Filter="Приложения|*.exe",Multiselect=true,RestoreDirectory=true}){
                    if(d.ShowDialog(this)!=DialogResult.OK)return;
                    foreach(var f in d.FileNames){var path=Blacklist.AppPath(f);if(!apps.Items.Contains(path))apps.Items.Add(path);}
                }armed=false;
            });
            Btn("Убрать",422,379,110,()=>{if(apps.SelectedIndex>=0)apps.Items.RemoveAt(apps.SelectedIndex);armed=false;});
            Btn("Сохранить",540,379,214,()=>Save(false));
            status.Bounds=new Rectangle(24,446,517,68);status.TextAlign=ContentAlignment.TopLeft;status.ForeColor=muted;Controls.Add(status);
            foreach(var box in new[]{name,minutes,sites})box.TextChanged+=(s,e)=>{armed=false;status.Text="";};
            Btn("Запустить",554,446,200,()=>{
                if(Preset.Current!=null)throw new Exception("Уже работает "+Preset.Summary()+". Дождись завершения.");
                var p=Draft();
                if(!armed){
                    status.ForeColor=accent[2];status.Text="Без досрочной отмены"+" · "+p.Minutes+" мин · сайтов "+p.Sites.Length+" · EXE "+p.Apps.Length+".\nДля подтверждения нажми «Запустить» ещё раз.";
                    armedAt=DateTime.UtcNow;armed=true;return;
                }
                if((DateTime.UtcNow-armedAt).TotalMilliseconds<650)return;
                armed=false;Save(false);Preset.Start(p);Close();
            },true);
            if(File.Exists(file))list.Items.AddRange(Preset.Decode(File.ReadAllText(file)));
            if(list.Items.Count>0)list.SelectedIndex=0;else Read();
            status.Text=Preset.Current!=null?"Работает "+Preset.Summary():"При запуске изменения сохранятся автоматически.";
        }
    }
}
