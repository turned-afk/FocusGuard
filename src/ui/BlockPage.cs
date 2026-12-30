using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

partial class Window {
    internal class Confirmation:AppForm {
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
            finish.Text="До "+DateTime.Now.AddMinutes(mode==1?720:Modes.Minutes).ToString("dd.MM.yyyy   ·   HH:mm:ss");
        }
        internal Confirmation(int i,int delay=0,bool request=false){
            if(i==0&&delay==0)throw new ArgumentException("Выбери задержку");mode=i;color=accent[i];Text="FocusGuard";BackColor=bg;ForeColor=ink;DoubleBuffered=true;
            ClientSize=new Size(510,424);FormBorderStyle=FormBorderStyle.FixedDialog;
            MinimizeBox=MaximizeBox=false;StartPosition=FormStartPosition.CenterParent;
            Caption(Modes.Names[i],23,39,26,ink,true);
            string duration=request?delay+" ч":delay>0?"Бессрочно":i==1?"12 часов":Modes.Minutes+" мин";
            Caption(duration,78,32,19,color,true);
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
            Controls.Add(cancel);Controls.Add(go);CancelButton=cancel;ActiveControl=cancel;
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);e.Graphics.ScaleTransform(Zoom,Zoom);e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if(showReminder){
                using(var card=Round(new Rectangle(22,199,466,90),14))
                using(var fill=new SolidBrush(Mix(bg,Violet,.11f)))e.Graphics.FillPath(fill,card);
            }
            using(var shape=Round(new Rectangle(22,65,466,51),13))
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
