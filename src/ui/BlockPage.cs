using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

partial class Window {
    internal class FocusSlider:Control {
        internal Color Tone=Violet;public int Value{get;private set;}
        public event Action Changed;
        public FocusSlider(){
            DoubleBuffered=true;TabStop=true;Cursor=Cursors.Hand;BackColor=bg;
            AccessibleName="Длительность фокуса в минутах";AccessibleRole=AccessibleRole.Slider;
            SetStyle(ControlStyles.Selectable,true);
            Set(Modes.FocusMinutes);
        }
        public void Set(int n){
            n=Math.Max(1,Math.Min(1440,n));
            if(n==Value)return;
            Value=n;AccessibleDescription=Modes.Duration(n);Invalidate();if(Changed!=null)Changed();
        }
        static readonly int[] marks={1,30,60,120,360,1440};
        static readonly string[] captions={"1 мин","30 мин","1 ч","2 ч","6 ч","24 ч"};
        int offset;
        bool dragging,hot;
        int Pad{get{return Px(24);}}
        internal int Position(int n){
            int i=0;
            while(i<4&&n>marks[i+1])i++;
            double t=i+(n-marks[i])/(double)(marks[i+1]-marks[i]);
            return Pad+(int)Math.Round((Width-2*Pad)*t/5);
        }
        internal void Pick(int x){
            double t=Math.Max(0,Math.Min(5,5.0*(x-Pad)/Math.Max(1,Width-2*Pad)));
            int i=Math.Min(4,(int)t),step=i<3?1:i==3?5:15;
            Set(marks[i]+(int)Math.Round((t-i)*(marks[i+1]-marks[i])/step)*step);
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
            Focus();
            if(e.Y>=Px(36)){
                int nearest=Math.Max(0,Math.Min(5,(int)Math.Round(5.0*(e.X-Pad)/(Width-2*Pad))));
                Set(marks[nearest]);return;
            }
            offset=e.X-Position(Value);
            if(Math.Abs(offset)>Px(11)){offset=0;Pick(e.X);}
            dragging=true;Capture=true;Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            if(dragging&&Capture&&e.Button==MouseButtons.Left)Pick(e.X-offset);
        }
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);dragging=false;Invalidate();}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;Invalidate();}
        protected override void OnMouseWheel(MouseEventArgs e){if(Focused)Set(Value+Math.Sign(e.Delta)*(ModifierKeys==Keys.Shift?15:1));else base.OnMouseWheel(e);}
        protected override bool IsInputKey(Keys k){
            switch(k&Keys.KeyCode){case Keys.Left:case Keys.Right:case Keys.Home:case Keys.End:return true;}
            return base.IsInputKey(k);
        }
        protected override void OnKeyDown(KeyEventArgs e){
            base.OnKeyDown(e);
            switch(e.KeyCode){
                case Keys.Home:Set(1);break;
                case Keys.End:Set(1440);break;
                case Keys.Left:Set(Value-(e.Shift?15:1));break;
                case Keys.Right:Set(Value+(e.Shift?15:1));break;
                default:return;
            }
            e.Handled=true;
        }
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int y=Px(18),x=Position(Value);
            using(var pen=new Pen(Hex("44455E"),Px(7))){
                pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                g.DrawLine(pen,Pad,y,Width-Pad,y);
                pen.Color=Tone;if(x>Pad)g.DrawLine(pen,Pad,y,x,y);
            }
            for(int i=0;i<marks.Length;i++){
                int pos=Position(marks[i]);
                using(var dot=new SolidBrush(marks[i]<=Value?Hex("7161AE"):Hex("A4A5C0")))
                    g.FillEllipse(dot,pos-Px(2),y-Px(2),Px(4),Px(4));
                TextRenderer.DrawText(g,captions[i],Font,new Rectangle(pos-Px(32),Px(35),Px(64),Px(24)),
                    marks[i]==Value?Tone:muted,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
            }
            int radius=Px(dragging?16:14);
            using(var halo=new SolidBrush(Color.FromArgb(hot||Focused?85:40,Tone)))
                g.FillEllipse(halo,x-radius,y-radius,radius*2,radius*2);
            using(var knob=new SolidBrush(Tone))g.FillEllipse(knob,x-Px(10),y-Px(10),2*Px(10),2*Px(10));
            g.FillEllipse(Brushes.White,x-Px(5),y-Px(5),2*Px(5),2*Px(5));
            if(Focused&&ShowFocusCues)g.DrawEllipse(Pens.White,x-radius,y-radius,radius*2,radius*2);
        }
    }
    internal class TimeEditor:AppForm {
        internal readonly TextBox value=new TextBox();
        internal int Result;
        internal TimeEditor(int minutes,bool shortcuts){
            Text=shortcuts?"Быстрый выбор":"Точное время";BackColor=bg;ForeColor=ink;
            ClientSize=new Size(470,223);StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            Controls.Add(new Label{Text=shortcuts?"Пять интервалов в минутах через пробел":"Минуты или длительность в формате ЧЧ:ММ",Bounds=new Rectangle(21,17,430,27)});
            value.Text=shortcuts?string.Join(" ",ClockPrefs.Quick):minutes.ToString();
            FieldBox(value,new Rectangle(23,51,424,42));
            var until=new CheckBox{Text="Это время окончания сегодня или завтра",ForeColor=Mint,Bounds=new Rectangle(23,101,427,35),Visible=!shortcuts};
            until.CheckedChanged+=(s,e)=>{value.Text=until.Checked?DateTime.Now.AddMinutes(minutes).ToString("HH:mm"):minutes.ToString();};
            Controls.Add(until);
            var cancel=ButtonFor("Отмена",new Rectangle(23,155,158,43),Mint,true);
            cancel.DialogResult=DialogResult.Cancel;Controls.Add(cancel);CancelButton=cancel;
            var ok=ButtonFor("Применить",new Rectangle(231,155,216,43),Mint);
            ok.Click+=(s,e)=>{
                try{
                    if(shortcuts){
                        int[] numbers=ClockPrefs.Parse(value.Text);
                        ClockPrefs.Write(numbers);ClockPrefs.Quick=numbers;
                    }else{
                        string t=value.Text.Trim();int n;
                        if(t.Contains(":")){
                            var parts=t.Split(':');int h,m;
                            if(parts.Length!=2||!int.TryParse(parts[0],out h)||!int.TryParse(parts[1],out m)||h<0||h>24||m<0||m>59||until.Checked&&h==24)throw new FormatException();
                            n=h*60+m;
                            if(until.Checked){
                                var now=DateTime.Now;var target=now.Date.AddMinutes(n);
                                if(target<=now)target=target.AddDays(1);
                                n=(int)Math.Ceiling((target-now).TotalMinutes);
                            }
                        }else if(until.Checked||!int.TryParse(t,out n))throw new FormatException();
                        if(n<1||n>1440)throw new FormatException();
                        Result=n;
                    }
                    DialogResult=DialogResult.OK;
                }catch(FormatException){Notice(this,shortcuts?"Введи пять разных чисел от 1 до 1440.":"Укажи от 1 до 1440 минут или время в формате ЧЧ:ММ.");}
                catch(Exception ex){Notice(this,ex.Message);}
            };
            Controls.Add(ok);AcceptButton=ok;ActiveControl=value;
        }
    }
    internal class Confirmation:AppForm {
        internal int SelectedMinutes=Modes.FocusMinutes;
        internal readonly TextBox Goal=new TextBox();
        static readonly string[] reminders={
            "Желание приходит и уходит. Дай себе время переждать эту волну.",
            "Вспомни, ради чего ты начал. Эта причина всё ещё с тобой.",
            "Попробуй отложить решение на десять минут. Ты сам выбираешь, что делать дальше.",
            "Сегодня достаточно одного небольшого шага в ту сторону, которую ты выбрал.",
            "Можно чувствовать сильное желание и всё равно поступить по-своему.",
            "Встань, пройдись, выпей воды. Иногда смена обстановки меняет и решение.",
            "Какой выбор тебе захочется вспомнить с улыбкой завтра утром?",
            "Даже в трудный день ты можешь сделать для себя что-то хорошее.",
            "Весь путь сразу проходить не нужно. Сосредоточься на ближайших пяти минутах.",
            "Сделай медленный выдох. У тебя есть время подумать, чего тебе сейчас хочется на самом деле.",
            "Уже то, что ты остановился и задумался, имеет значение.",
            "Вспомни один случай, когда ты справился. Что помогло тебе тогда?"
        };
        static readonly Random random=new Random();
        static int remaining;
        static string previousReminder;
        internal static string NextReminder(){
            // Shuffle once per cycle. The last entry was shown most recently.
            if(remaining==0){
                string last=previousReminder;
                for(int i=reminders.Length-1;i>0;i--){
                    int j=random.Next(i+1);
                    string tmp=reminders[i];reminders[i]=reminders[j];reminders[j]=tmp;
                }
                if(reminders[0]==last){
                    int j=random.Next(1,reminders.Length);
                    reminders[0]=reminders[j];reminders[j]=last;
                }
                remaining=reminders.Length;
            }
            previousReminder=reminders[reminders.Length-remaining];
            remaining--;return previousReminder;
        }
        readonly bool showReminder;
        readonly Label finish=new Label();
        readonly System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer{Interval=1000};
        readonly int mode;
        readonly Color color;

        void Caption(string value,int y,int h,int size,Color tone,bool bold=false){
            Controls.Add(new Label{Text=value,BackColor=y==78?Mix(bg,color,22f/255):bg,Bounds=new Rectangle(28,y,454,h),ForeColor=tone,
                Font=new Font(AppForm.Face,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)});
        }
        void UpdateEnd(){
            finish.Text="До "+DateTime.Now.AddMinutes(SelectedMinutes).ToString("dd.MM.yyyy   ·   HH:mm:ss");
        }
        internal Confirmation(int i,int delay=0,bool request=false){
            if(i==0&&delay==0)throw new ArgumentException("Выбери задержку");mode=i;SelectedMinutes=i==2?Modes.Minutes:Modes.FocusMinutes;color=accent[i];Text="FocusGuard";BackColor=bg;ForeColor=ink;DoubleBuffered=true;
            ClientSize=new Size(510,424);FormBorderStyle=FormBorderStyle.FixedDialog;
            MinimizeBox=MaximizeBox=false;StartPosition=FormStartPosition.CenterParent;
            Caption(Modes.Names[i],23,39,26,ink,true);
            string duration=request?delay+" ч":delay>0?"Бессрочно":i==1?Modes.Duration(SelectedMinutes):Modes.Minutes+" мин";
            Caption(duration,78,32,19,color,true);
            var durationText=Controls.OfType<Label>().First(c=>c.Top==78);
            finish.BackColor=Mix(bg,color,22f/255);finish.Bounds=new Rectangle(186,79,296,29);finish.Font=new Font(AppForm.Face,16,FontStyle.Regular,GraphicsUnit.Pixel);
            finish.TextAlign=ContentAlignment.TopRight;Controls.Add(finish);
            if(delay>0)finish.Text=request?"До отключения":"Задержка "+delay+" ч";
            else {UpdateEnd();
            clock.Tick+=(s,e)=>UpdateEnd();clock.Start();}Disposed+=(s,e)=>clock.Dispose();
            Caption(request?"Фильтр останется включён ещё "+delay+" ч. Пока идёт отсчёт, запрос можно отменить в главном окне.":i==0?"Фильтр изменит настройки прокси Windows и закроет доступ к сайтам для взрослых и адресам из списка.":
                i==1?"Игры, лаунчеры, Discord и приложения из списка закроются сразу. Сохрани всё, над чем работаешь.":
                "Игры и приложения из списка закроются сразу. Через прокси Windows будут доступны только выбранные сайты с учётом фильтра 18+.",133,request?62:72,16,muted);
            Caption("Текущая задача  ·  необязательно",215,27,15,ink,true);
            var box=new Panel{Bounds=new Rectangle(30,245,450,40),BackColor=bg};
            Goal.MaxLength=90;Goal.BackColor=Hex("1F2230");Goal.ForeColor=ink;Goal.BorderStyle=BorderStyle.None;
            Goal.Font=new Font(AppForm.Face,16,FontStyle.Regular,GraphicsUnit.Pixel);Goal.Bounds=new Rectangle(11,9,425,24);
            box.Paint+=(s,e)=>{e.Graphics.ScaleTransform(Zoom,Zoom);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using(var path=Round(new Rectangle(0,0,449,39),11))
                using(var fill=new SolidBrush(Goal.BackColor))
                using(var edge=new Pen(Goal.Focused?color:Hex("373B51"))){
                    e.Graphics.FillPath(fill,path);e.Graphics.DrawPath(edge,path);
                }
            };
            Goal.Enter+=(s,e)=>box.Invalidate();Goal.Leave+=(s,e)=>box.Invalidate();
            box.Controls.Add(Goal);Controls.Add(box);
            Caption(request?"Новый запрос запустит отсчёт заново.":delay>0?"После запроса фильтр останется включён ещё "+delay+" ч.":"Остановить сессию раньше срока нельзя.",305,30,15,Hex("FFB98E"));
            var cancel=new ActionButton{Header=true,Tint=color,Tag="cancel",Text="Отмена",Bounds=new Rectangle(30,348,150,48),FlatStyle=FlatStyle.Flat,ForeColor=ink,
                DialogResult=DialogResult.Cancel,Cursor=Cursors.Hand,Font=new Font(AppForm.Face,15,FontStyle.Regular,GraphicsUnit.Pixel)};
            cancel.FlatAppearance.BorderColor=Hex("394862");
            var go=new ActionButton{Text=request?"Отключить через "+delay+" ч":delay>0?"Включить бессрочно":"Включить на "+duration,Bounds=new Rectangle(194,348,286,48),Tint=color,
                Cursor=Cursors.Hand,DialogResult=DialogResult.OK,Font=new Font(AppForm.Face,15,FontStyle.Bold,GraphicsUnit.Pixel)};

            if(request){
                foreach(Control c in Controls)if(c.Top>=215&&c.Top<305)c.Visible=false;
                foreach(Control c in Controls)if(c.Top==305)c.Visible=false;
                showReminder=true;
                var quote=new Label{Text="«"+NextReminder()+"»",UseMnemonic=false,
                    Bounds=new Rectangle(40,207,430,74),TextAlign=ContentAlignment.MiddleLeft,
                    Font=new Font(Face,15,FontStyle.Bold,GraphicsUnit.Pixel),
                    BackColor=Mix(bg,Violet,.11f),ForeColor=Hex("E4DFFF")};
                Controls.Add(quote);
                Caption("Твоя записка",308,28,16,Mint,true);
                var edit=ButtonFor("Изменить",new Rectangle(346,298,134,37),Mint,true);
                Controls.Add(edit);
                var reminder=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,TabStop=false};
                Action reload=()=>{
                    string note=PersonalNote.ReadNote();
                    edit.Text=note.Length==0?"Написать":"Изменить";
                    reminder.Text=note.Length==0?"Здесь можно оставить себе напоминание о том, зачем ты включил фильтр.":note;
                    reminder.ForeColor=note.Length==0?muted:ink;
                };
                FieldBox(reminder,new Rectangle(30,343,450,96));reload();
                edit.Click+=(s,e)=>{
                    using(var f=new PersonalNote())if(f.ShowDialog(this)==DialogResult.OK)reload();
                };
                cancel.Text="Оставить фильтр";cancel.Top=go.Top=456;ClientSize=new Size(510,520);
            }
            if(i==1||i==2){
                ClientSize=new Size(510,512);
                foreach(Control c in Controls)if(c.Top>=133)c.Top+=94;
                cancel.Top+=94;go.Top+=94;
                foreach(Control title in Controls)if(title.Top==23)title.Bounds=new Rectangle(28,16,207,40);
                finish.Bounds=new Rectangle(238,20,244,31);finish.TextAlign=ContentAlignment.MiddleRight;finish.BackColor=bg;finish.ForeColor=muted;
                finish.Font=new Font(Face,14,FontStyle.Regular,GraphicsUnit.Pixel);
                durationText.Bounds=new Rectangle(92,70,326,40);durationText.TextAlign=ContentAlignment.MiddleCenter;
                durationText.Font=new Font(Face,23,FontStyle.Bold,GraphicsUnit.Pixel);
                var slider=new FocusSlider{Tone=color,Bounds=new Rectangle(32,109,446,61),BackColor=durationText.BackColor,
                    Font=new Font(Face,14,FontStyle.Bold,GraphicsUnit.Pixel)};
                var minus=ButtonFor("−",new Rectangle(34,71,48,38),color,true);
                var plus=ButtonFor("+",new Rectangle(428,71,48,38),color,true);
                foreach(var b in new[]{minus,plus}){
                    b.Tag="stepper";b.Font=new Font(Face,21,FontStyle.Bold,GraphicsUnit.Pixel);
                }
                minus.AccessibleName="Уменьшить на минуту";plus.AccessibleName="Добавить минуту";
                minus.Click+=(s,e)=>slider.Set(slider.Value-1);
                plus.Click+=(s,e)=>slider.Set(slider.Value+1);
                Controls.AddRange(new Control[]{minus,slider,plus});
                slider.Set(SelectedMinutes);
                var quick=ClockPrefs.Quick.Select((n,k)=>{
                    var b=ButtonFor(Modes.Duration(n),new Rectangle(23+k*94,179,88,37),color,true);
                    b.Click+=(s,e)=>slider.Set(n);Controls.Add(b);return b;
                }).ToArray();
                Action refresh=()=>{
                    SelectedMinutes=slider.Value;durationText.Text=Modes.Duration(SelectedMinutes);
                    go.Text="Включить на "+durationText.Text;UpdateEnd();
                    minus.Enabled=SelectedMinutes>1;plus.Enabled=SelectedMinutes<1440;
                    foreach(var b in quick){b.Header=b.Text!=durationText.Text;b.Invalidate();}
                };
                durationText.Cursor=Cursors.Hand;
                durationText.Click+=(s,e)=>{using(var f=new TimeEditor(slider.Value,false))if(f.ShowDialog(this)==DialogResult.OK)slider.Set(f.Result);};
                var tip=new ToolTip();tip.SetToolTip(durationText,"Ввести длительность или время окончания");Disposed+=(s,e)=>tip.Dispose();
                slider.Changed+=refresh;refresh();
            }
            Controls.Add(cancel);Controls.Add(go);CancelButton=cancel;ActiveControl=cancel;
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);e.Graphics.ScaleTransform(Zoom,Zoom);e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if(showReminder){
                using(var card=Round(new Rectangle(22,199,466,90),14))
                using(var fill=new SolidBrush(Mix(bg,Violet,.11f)))e.Graphics.FillPath(fill,card);
            }
            using(var shape=Round(mode!=0?new Rectangle(22,62,466,110):new Rectangle(22,65,466,51),13))
            using(var brush=new SolidBrush(Color.FromArgb(22,color)))e.Graphics.FillPath(brush,shape);
        }
    }
}

static class BlockPage {
    public static readonly string[] Goals={"","",""};
    static string Resource(string name){
        using(var reader=new StreamReader(typeof(BlockPage).Assembly.GetManifestResourceStream(name)))return reader.ReadToEnd();
    }
    static readonly Lazy<string> template=new Lazy<string>(()=>Resource("blocked.html"));
    static bool Allowed(string host){
        return Modes.Permitted(host);
    }
    public static string Decision(string host){
        host=host.TrimEnd('.').ToLowerInvariant();
        if(host=="localhost"||host=="127.0.0.1"||host.Length>253||Uri.CheckHostName(host)==UriHostNameType.Unknown)return "null";
        int i=-1;
        if(Modes.Active(2)&&(!Allowed(host)||Filter.Blocked(host)))i=2;
        if(Modes.Active(0)&&(i<0||Modes.End[0]>Modes.End[2])&&Filter.Blocked(host))i=0;
        if(Preset.Site(host)&&(i<0||Preset.End>Modes.End[i]))return "{\"mode\":3,\"end\":"+((Preset.End.Ticks-621355968000000000L)/10000)+"}";
        if(i<0||Modes.End[i]<=DateTime.UtcNow)return "null";
        if(Modes.End[i]==DateTime.MaxValue)return "{\"mode\":0,\"indefinite\":true}";
        var end=(Modes.End[i].Ticks-621355968000000000L)/10000;
        return "{\"mode\":"+i+",\"end\":"+end+"}";
    }
    static readonly string[] Quotes={
        "Иногда самый важный шаг — закрыть одну вкладку.",
        "Дай себе минуту. Желание может подождать, пока ты решаешь, что делать дальше.",
        "Вспомни, ради чего ты освободил это время. Начни с пяти минут.",
        "Можно отвлечься и вернуться. Эти два решения не зависят друг от друга.",
        "Один спокойный вдох. Один маленький шаг к тому, что ты выбрал.",
        "У тебя есть время передумать. Закрой вкладку и немного пройдись."
    };
    static int sequence=Environment.TickCount;
    public static byte[] Html(string host){
        int i=(System.Threading.Interlocked.Increment(ref sequence)&int.MaxValue)%Quotes.Length;
        var page=template.Value.Replace("const STATE=null;","const STATE="+Decision(host)+";");
        int start=page.IndexOf("<blockquote>",StringComparison.Ordinal)+"<blockquote>".Length;
        int stop=page.IndexOf("</blockquote>",start,StringComparison.Ordinal);
        return Encoding.UTF8.GetBytes(page.Substring(0,start)+"«"+System.Net.WebUtility.HtmlEncode(Quotes[i])+"»"+page.Substring(stop));
    }
    }
