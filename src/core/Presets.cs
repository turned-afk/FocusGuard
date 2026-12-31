using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Xml.Serialization;

public class Preset {
    public string Name;
    public int Minutes,Symbol,Tint;
    public string[] Sites,Apps;
    public void Validate(){
        if(Symbol<0||Symbol>3)Symbol=0;if(Tint<0||Tint>2)Tint=0;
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
        readonly TextBox name=new TextBox(),minutes=new TextBox(),entry=new TextBox();
        readonly ListBox domains=new ListBox();
        readonly Dictionary<string,Icon> icons=new Dictionary<string,Icon>(StringComparer.OrdinalIgnoreCase);
        int tint,symbol;
        ActionButton badge,palette;
        readonly string[] symbols={"◆","●","★","▲"};
        void Colors(){
            badge.Text=symbols[symbol];palette.Text=new[]{"Мята","Сирень","Персик"}[tint];
            badge.Tint=palette.Tint=accent[tint];badge.Invalidate();palette.Invalidate();domains.Invalidate();
        }
        void AddSite(){
            if(entry.Text.Trim()=="")return;
            var addresses=entry.Text.Split(new[]{' ',',',';','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(Blacklist.Domain).ToArray();
            foreach(var d in addresses)if(!domains.Items.Contains(d))domains.Items.Add(d);
            entry.Clear();Changed();
        }
        void AddApps(IEnumerable<string> paths){
            foreach(var fileName in paths){
                var path=Blacklist.AppPath(fileName);
                if(!apps.Items.Cast<string>().Contains(path,StringComparer.OrdinalIgnoreCase)){apps.Items.Add(path);Changed();}
            }
        }
        void Search(){
            var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var root in new[]{Microsoft.Win32.Registry.CurrentUser,Microsoft.Win32.Registry.LocalMachine})
            using(var key=root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths")){
                if(key==null)continue;
                foreach(var sub in key.GetSubKeyNames())try{
                    using(var k=key.OpenSubKey(sub)){
                        string path=Blacklist.AppPath(Convert.ToString(k.GetValue("")).Trim('"'));
                        if(File.Exists(path))paths.Add(path);
                    }
                }catch(Exception){}
            }
            foreach(var process in System.Diagnostics.Process.GetProcesses()){
                using(process)try{if(process.MainWindowHandle!=IntPtr.Zero)paths.Add(Blacklist.AppPath(process.MainModule.FileName));}catch(Exception){}
            }
            using(var f=new AppForm{Text="Приложения",BackColor=bg,ForeColor=ink,ClientSize=new Size(604,433),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent}){
                f.Controls.Add(new Label{Text="Поиск по зарегистрированным и открытым программам",Bounds=new Rectangle(21,18,560,26)});
                var query=new TextBox();f.FieldBox(query,new Rectangle(22,51,560,43));
                var found=new ListBox{Bounds=new Rectangle(22,108,560,240),BackColor=panel,ForeColor=ink,BorderStyle=BorderStyle.None,HorizontalScrollbar=true};
                f.Controls.Add(found);
                var ok=ButtonFor("Добавить",new Rectangle(402,369,180,43),Mint);f.Controls.Add(ok);f.AcceptButton=ok;
                ok.Click+=(s,e)=>{if(found.SelectedItem!=null)f.DialogResult=DialogResult.OK;};
                found.DoubleClick+=(s,e)=>ok.PerformClick();
                Action filter=delegate{
                    found.Items.Clear();
                    found.Items.AddRange(paths.Where(x=>x.IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)>=0).OrderBy(x=>Path.GetFileName(x)).ToArray());
                    ok.Enabled=found.Items.Count>0;if(ok.Enabled)found.SelectedIndex=0;
                };
                query.TextChanged+=(s,e)=>filter();filter();f.ActiveControl=query;
                if(f.ShowDialog(this)==DialogResult.OK)AddApps(new[]{found.SelectedItem.ToString()});
            }
        }
        void RemoveHandler(ListBox box){
            Action<int> remove=i=>{if(i>=0&&i<box.Items.Count){box.Items.RemoveAt(i);Changed();}};
            box.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left&&e.X>=box.ClientSize.Width-Px(28))remove(box.IndexFromPoint(e.Location));};
            box.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Delete)remove(box.SelectedIndex);};
        }
        void Row(Graphics g,Rectangle bounds,string text,bool application){
            int x=Px(4),y=bounds.Top+(bounds.Height-Px(24))/2;
            Icon icon=null;
            if(application&&!icons.TryGetValue(text,out icon)){
                try{if(new DriveInfo(Path.GetPathRoot(text)).DriveType==DriveType.Fixed&&File.Exists(text))icon=Icon.ExtractAssociatedIcon(text);}catch(Exception){}
                icons[text]=icon;
            }
            if(icon!=null)g.DrawIcon(icon,new Rectangle(x,y,Px(24),Px(24)));
            else{
                using(var brush=new SolidBrush(Mix(panel,accent[tint],.15f)))g.FillEllipse(brush,x,y,Px(24),Px(24));
                TextRenderer.DrawText(g,application?"A":text.Substring(0,1).ToUpperInvariant(),Font,new Rectangle(x,y,Px(24),Px(24)),accent[tint],TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
            }
            int cx=bounds.Right-Px(13),cy=bounds.Top+bounds.Height/2,d=Px(4);
            using(var pen=new Pen(muted,1.5f)){g.DrawLine(pen,cx-d,cy-d,cx+d,cy+d);g.DrawLine(pen,cx-d,cy+d,cx+d,cy-d);}
        }
        readonly ListBox apps=new ListBox();
        readonly Label status=new Label();
        readonly string file=Filter.Testing?"mock-presets.xml":"presets.xml";
        static readonly Color panel=Hex("1F2230");
        readonly Dictionary<Control,Rectangle> fields=new Dictionary<Control,Rectangle>();
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);e.Graphics.ScaleTransform(Zoom,Zoom);
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            foreach(var pair in fields){
                using(var shape=Round(pair.Value,11))
                using(var brush=new SolidBrush(panel))
                using(var edge=new Pen(pair.Key.Focused?accent[0]:Hex("33374B"))){
                    g.FillPath(brush,shape);g.DrawPath(edge,shape);
                }
            }
            using(var line=new Pen(Hex("282C3E")))g.DrawLine(line,24,434,856,434);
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
            b.Click+=(s,e)=>{try{action();}catch(Exception ex){AppForm.Notice(this,ex.Message);}};
            Controls.Add(b);
        }
#if TEST
        internal void VerifyDraft(){
            int index=list.SelectedIndex;
            name.Text="Черновик";
            AppForm.PreviewName="unsaved";
            try{list.ClearSelected();}finally{AppForm.PreviewName=null;}
            if(list.SelectedIndex!=index||name.Text!="Черновик"||!dirty)throw new Exception("lost draft");
            Read();
        }
#endif
        bool loading,dirty;
        int previous=-1;
        bool Discard(){
            return !dirty||AppForm.Notice(this,"В пресете есть несохранённые изменения. Продолжить без сохранения?","Изменения пресета",true,"Продолжить")==DialogResult.Yes;
        }
        void Changed(){
            if(loading)return;
            dirty=true;Summary();
        }
        void Summary(){
            int n;int.TryParse(minutes.Text,out n);
            status.ForeColor=dirty?Peach:muted;
            status.Text=(dirty?"Не сохранено":"Сайтов "+domains.Items.Count+"   ·   EXE "+apps.Items.Count)+(n>0&&n<=10080?"   ·   до "+DateTime.Now.AddMinutes(n).ToString("HH:mm"):"");
        }
        void Read(){
            loading=true;
            previous=list.SelectedIndex;
            var p=list.SelectedItem as Preset;
            name.Text=p==null?"":p.Name;minutes.Text=(p==null?Preferences.Minutes:p.Minutes).ToString();
            entry.Clear();domains.Items.Clear();if(p!=null)domains.Items.AddRange(p.Sites);tint=p==null?0:p.Tint;symbol=p==null?0:p.Symbol;Colors();apps.Items.Clear();
            if(p!=null)apps.Items.AddRange(p.Apps);
            loading=false;dirty=false;Summary();
        }
        Preset Draft(){
            int n;int.TryParse(minutes.Text,out n);
            AddSite();var p=new Preset{Name=name.Text,Symbol=symbol,Tint=tint,Minutes=n,Sites=domains.Items.Cast<string>().ToArray(),Apps=apps.Items.Cast<string>().ToArray()};
            p.Validate();return p;
        }
        void Save(bool remove,bool notify=true){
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
            loading=true;
            list.Items.Clear();list.Items.AddRange(all.ToArray());list.SelectedIndex=remove?-1:index;Read();
            if(notify)Popup.Push("Мои пресеты",remove?"Пресет удалён":"Изменения сохранены");
        }
        public Library(){
            DoubleBuffered=true;
            list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=60;
            list.DrawItem+=(s,e)=>{
                if(e.Index<0)return;
                var p=(Preset)list.Items[e.Index];
                bool selected=(e.State&DrawItemState.Selected)!=0;
                var r=e.Bounds;r.Width=list.ClientSize.Width-1;r.Height-=Px(4);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using(var b=new SolidBrush(panel))e.Graphics.FillRectangle(b,e.Bounds);
                if(selected)using(var shape=Round(r,Px(10)))using(var b=new SolidBrush(Hex("254042")))e.Graphics.FillPath(b,shape);
                var flags=TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
                r.Inflate(-Px(8),0);r.Height=Px(30);
                using(var f=new Font(Face,Px(15),FontStyle.Bold,GraphicsUnit.Pixel))TextRenderer.DrawText(e.Graphics,symbols[p.Symbol]+"  "+p.Name,f,r,accent[p.Tint],flags);
                r.Y+=Px(24);
                using(var f=new Font(Face,Px(12),FontStyle.Regular,GraphicsUnit.Pixel))TextRenderer.DrawText(e.Graphics,p.Minutes+" мин   ·   Сайты "+p.Sites.Length+"   ·   EXE "+p.Apps.Length,f,r,muted,flags);
            };
            Text="FocusGuard   /   Мои пресеты";BackColor=bg;ForeColor=ink;ClientSize=new Size(880,522);
            StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            Controls.Add(new Label{Text="Мои пресеты",Bounds=new Rectangle(20,14,230,35),Font=new Font(Face,23,FontStyle.Bold,GraphicsUnit.Pixel)});
            Label("Название",276,21,222);Label("Значок и цвет",548,21,178);Label("Минуты",738,21,117);
            foreach(var l in new[]{list,apps}){l.BorderStyle=BorderStyle.None;l.IntegralHeight=false;}
            apps.DrawMode=DrawMode.OwnerDrawFixed;apps.ItemHeight=50;
            apps.DrawItem+=(s,e)=>{
                if(e.Index<0)return;
                string path=apps.Items[e.Index].ToString();
                bool selected=(e.State&DrawItemState.Selected)!=0;
                var r=e.Bounds;r.Width=apps.ClientSize.Width-1;r.Height-=Px(2);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using(var b=new SolidBrush(panel))e.Graphics.FillRectangle(b,e.Bounds);
                if(selected)using(var shape=Round(r,Px(8)))using(var b=new SolidBrush(Hex("254042")))e.Graphics.FillPath(b,shape);
                Row(e.Graphics,r,path,true);r.X+=Px(36);r.Width-=Px(65);r.Height=Px(24);
                var flags=TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
                TextRenderer.DrawText(e.Graphics,Path.GetFileName(path),apps.Font,r,selected?Mint:ink,flags|TextFormatFlags.EndEllipsis);
                r.Y+=Px(20);
                using(var f=new Font(Face,Px(12),FontStyle.Regular,GraphicsUnit.Pixel))TextRenderer.DrawText(e.Graphics,Path.GetDirectoryName(path),f,r,muted,flags|TextFormatFlags.PathEllipsis);
            };
            Place(list,24,54,228,314);
            list.SelectedIndexChanged+=(s,e)=>{
                if(loading)return;
                if(!Discard()){loading=true;list.SelectedIndex=previous;loading=false;return;}
                Read();
            };
            name.MaxLength=32;minutes.MaxLength=5;
            Place(name,278,54,258,40);
            badge=ButtonFor("",new Rectangle(548,54,48,40),Mint);
            palette=ButtonFor("",new Rectangle(603,54,120,40),Mint);
            badge.AccessibleName="Сменить значок";palette.AccessibleName="Сменить цвет";
            badge.Click+=(s,e)=>{symbol=(symbol+1)%symbols.Length;Colors();Changed();};
            palette.Click+=(s,e)=>{tint=(tint+1)%3;Colors();apps.Invalidate();Changed();};
            Controls.AddRange(new Control[]{badge,palette});Place(minutes,740,54,116,40);
            Label("Быстрый выбор",276,119,150);
            int k=0;
            foreach(int n in ClockPrefs.Quick){
                int duration=n;
                Btn(n>=60&&n%60!=0?n+" м":Modes.Duration(n),427+86*k++,107,81,()=>minutes.Text=duration.ToString());
            }
            Label("Сайты   ·   ввод внизу",276,165,271);Label("Приложения",576,165,118);
            domains.DrawMode=DrawMode.OwnerDrawFixed;domains.ItemHeight=37;domains.IntegralHeight=false;domains.BorderStyle=BorderStyle.None;
            domains.DrawItem+=(s,e)=>{
                if(e.Index<0)return;
                string d=domains.Items[e.Index].ToString();
                using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0?Hex("2D3547"):panel))e.Graphics.FillRectangle(b,e.Bounds);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Row(e.Graphics,e.Bounds,d,false);
                var area=e.Bounds;area.X+=Px(36);area.Width-=Px(65);
                TextRenderer.DrawText(e.Graphics,d,Font,area,ink,TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter);
            };
            RemoveHandler(domains);RemoveHandler(apps);
            Place(domains,278,192,278,176);Place(apps,578,192,278,176);
            Place(entry,278,381,215,40);Btn("+",501,381,56,()=>{AddSite();entry.Focus();});
            entry.AccessibleName="Адрес сайта";
            entry.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;try{AddSite();}catch(Exception ex){Notice(this,ex.Message);}}};
            AllowDrop=true;
            DragEnter+=(s,e)=>e.Effect=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
            DragDrop+=(s,e)=>{try{AddApps((string[])e.Data.GetData(DataFormats.FileDrop));}catch(Exception ex){Notice(this,ex.Message);}};
            Disposed+=(s,e)=>{foreach(var icon in icons.Values)if(icon!=null)icon.Dispose();};
            Btn("+ Новый",23,381,107,()=>{if(!Discard())return;loading=true;list.ClearSelected();Read();name.Focus();});
            Btn("Копия",136,381,117,()=>{
                var p=Draft();loading=true;list.ClearSelected();previous=-1;
                name.Text=p.Name.Substring(0,Math.Min(24,p.Name.Length))+" (копия)";loading=false;Changed();name.Focus();
            });
            Label("·  перетащи EXE",697,165,164);
            Btn("+ Выбрать EXE",577,381,159,()=>{
                using(var d=new OpenFileDialog{Filter="Приложения|*.exe",Multiselect=true,RestoreDirectory=true}){
                    if(d.ShowDialog(this)!=DialogResult.OK)return;
                    AddApps(d.FileNames);
                }
            });
            Btn("Поиск",742,381,115,Search);
            status.Bounds=new Rectangle(145,450,263,58);status.UseMnemonic=false;Controls.Add(status);
            foreach(var box in new[]{name,minutes,entry})box.TextChanged+=(s,e)=>Changed();
            Btn("Удалить",23,448,110,()=>{
                if(list.SelectedIndex<0)throw new Exception("Сначала выбери сохранённый пресет.");
                if(AppForm.Notice(this,"Удалить пресет «"+list.SelectedItem+"» вместе с несохранёнными изменениями?","Удаление пресета",true)==DialogResult.Yes)Save(true);
            });
            Btn("Сохранить",414,448,129,()=>Save(false));
            Btn("Предпросмотр",549,448,156,()=>{using(var f=new Preview(Draft(),false))f.ShowDialog(this);});
            Btn("Запустить",711,448,146,()=>{
                if(Preset.Current!=null)throw new Exception("Уже работает "+Preset.Summary()+". Дождись завершения.");
                var p=Draft();
                using(var f=new Preview(p,true))if(f.ShowDialog(this)!=DialogResult.OK)return;
                Save(false,false);Preset.Start(p);Popup.Push(p.Name,"Пресет запущен на "+p.Minutes+" мин");Close();
            },true);
            if(File.Exists(file))list.Items.AddRange(Preset.Decode(File.ReadAllText(file)));
            if(list.Items.Count>0)list.SelectedIndex=0;else Read();
            FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing&&!Discard())e.Cancel=true;};
        }
    }
}
