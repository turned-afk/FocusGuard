using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;
class Checks{
    static void Assert(bool ok,string name){if(!ok)throw new Exception(name);}
    static void Snapshot(Form f,string name){
        f.FormBorderStyle=FormBorderStyle.None;f.ShowInTaskbar=false;
        f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-3000,-3000);
        f.Show();Application.DoEvents();
        if(f is Window)((Window)f).FinishPage();
        using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,f.ClientRectangle);b.Save(name+".png");}
    }
    public static void Run(){
        try{
            Blacklist.Verify();Stats.Verify();File.Delete("mock-activity.tsv");Stats.Load();Filter.State="mock-web.utc";
            Focus.State="mock-focus.utc";
            Focus.TestPath=Path.GetFullPath("MockGame.exe");
            foreach(string x in new[]{"steam.exe","DiscordDevelopment.exe","EpicGamesLauncher.exe",@"C:\Soft\Steam\steamapps\common\Team Fortress 2\tf_win64.exe",@"D:\SteamLibrary\steamapps\common\Example\Game.exe"})
                Assert(Focus.Match(x),x);
            foreach(string x in new[]{@"C:\Soft\Steam\steamapps\common\ShareX\ShareX\ShareX.exe","ShareX_Launcher.exe","explorer.exe","Telegram.exe","chrome.exe"})
                Assert(!Focus.Match(x),x);
            Application.EnableVisualStyles();
            Window.PersonalNote.Store("Вспомни, зачем ты начал. Дай себе десять минут, выйди на улицу и только потом решай.");
            Assert(Window.PersonalNote.ReadNote().StartsWith("Вспомни"),"local note");
            var sequence=Enumerable.Range(0,120).Select(i=>Window.Confirmation.NextReminder()).ToArray();
            for(int i=0;i<120;i+=12)Assert(sequence.Skip(i).Take(12).Distinct().Count()==12,"quote cycle");
            Assert(!sequence.Skip(1).Where((q,i)=>q==sequence[i]).Any(),"consecutive repeat");
            using(var note=new Window.PersonalNote())Snapshot(note,"note");
            using(var owner=new Window()){
                AppForm.PreviewName="black";Blacklist.Edit(owner);
                AppForm.PreviewName="error";AppForm.Notice(owner,"Добавь сайт или приложение.");
                AppForm.PreviewName="notice";AppForm.Notice(owner,"Удалить выбранный пресет?","FocusGuard",true);
                AppForm.PreviewName="setup";Modes.Setup(owner);AppForm.PreviewName=null;
            }
            using(var m=new TrayMenu()){
                m.Items.Add("Открыть FocusGuard");m.Items.Add("Проверить защиту");
                for(int i=0;i<3;i++){var row=m.Items.Add(Modes.Summary(i));row.Tag=i;row.Enabled=false;}
                m.Items.Add(new ToolStripSeparator());m.Items.Add("Выйти");
                m.Size=m.GetPreferredSize(Size.Empty);
                using(var b=new Bitmap(m.Width,m.Height)){m.DrawToBitmap(b,m.ClientRectangle);b.Save("menu.png");}
            }
            using(var win=new Window()){
                win.FormBorderStyle=FormBorderStyle.None;win.ShowInTaskbar=false;win.StartPosition=FormStartPosition.Manual;win.Location=new Point(-3000,-3000);win.Show();Application.DoEvents();
                using(var bitmap=new Bitmap(win.Width,win.Height)){win.FinishPage();win.DrawToBitmap(bitmap,new Rectangle(0,0,win.Width,win.Height));bitmap.Save("preview.png");}
            }
            Focus.Start();
            Assert((Focus.End()-DateTime.UtcNow).TotalHours>11.99 && (Focus.End()-DateTime.UtcNow).TotalHours<=12,"deadline");
            bool locked=false;
            try{Focus.Stop();}catch(InvalidOperationException){locked=true;}
            Assert(locked,"lock");
            using(var p=Process.Start(Focus.TestPath)){
                if(!p.WaitForExit(4500)){p.Kill();throw new Exception("event missed");}
            }
            Filter.Enable();
            Assert(Filter.Active&&Focus.Running,"both");
            Filter.ClearRoute();
            Assert(Filter.Address()=="","simulate lost PAC");
            Filter.RefreshRoute();
            Assert(Filter.Address()==Filter.Url,"restore lost PAC");
            foreach(bool enabled in new[]{false,true,false}){
                Filter.MockHapp=enabled;
                Filter.RefreshRoute();
                Assert(Filter.Address()==Filter.Url+(enabled?"?happ":""),"proxy switch");
                string routePac=Program.Request(Filter.PacPort,"GET /guard.pac");
                Assert(routePac.Contains("39174") && routePac.Contains(enabled?"return \"PROXY 127.0.0.1:10809\";":"return \"DIRECT\";}"),"routePac route");
                File.WriteAllText(enabled?"happ-test.js":"direct-test.js",routePac.Substring(routePac.IndexOf("\r\n\r\n")+4));
            }
            using(var ui=new Window()){
                ui.ShowInTaskbar=false;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-3000,-3000);ui.Show();Application.DoEvents();
                using(var b=new Bitmap(ui.Width,ui.Height)){ui.FinishPage();ui.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save("active.png");}
                for(int pass=0;pass<2;pass++){
                    ui.WindowState=FormWindowState.Minimized;Application.DoEvents();
                    Assert(!ui.Visible,"minimize to tray");
                    Program.RestoreWindow(ui);Application.DoEvents();
                    Assert(ui.Visible && ui.WindowState==FormWindowState.Normal,"restore from tray");
                }
            }
            File.WriteAllText(Focus.State,DateTime.UtcNow.AddSeconds(-1).Ticks.ToString());
            Focus.Stop();Assert(Filter.Active&&!Focus.Running,"expiry");
            File.WriteAllText(Filter.State,DateTime.UtcNow.AddSeconds(-1).Ticks.ToString());
            Filter.Disable();
            File.WriteAllText("mock-reset.utc",DateTime.UtcNow.AddMinutes(25).Ticks+"\n25\ngithub.com\n");
            Modes.Load();
            Assert(Filter.Address()==Filter.WorkUrl&&Focus.Running&&Modes.Active(2),"restore");
            File.WriteAllText("work-test.js",Modes.Script(File.ReadAllText("filter.pac.in")));
            using(var picker=new Window.Confirmation(1)){
                var slider=picker.Controls.OfType<Window.FocusSlider>().Single();
                slider.Set(0);Assert(picker.SelectedMinutes==1,"minimum");
                slider.Set(1500);Assert(picker.SelectedMinutes==1440,"maximum");
                foreach(int n in new[]{1,25,30,45,60,90,120,360,1440}){
                    slider.Pick(slider.Position(n));Assert(slider.Value==n,"slider mapping");
                }
                Assert(slider.Font.Name=="Manrope","slider font");
                slider.Set(95);Assert(picker.SelectedMinutes==95&&Modes.FocusMinutes==720,"focus draft");
                Snapshot(picker,"focus-slider");
                picker.Controls.OfType<Button>().Single(c=>c.Text=="45 мин").PerformClick();
                Assert(picker.SelectedMinutes==45,"shortcut");
                picker.Controls.OfType<Button>().Single(c=>c.Text=="+").PerformClick();
                Assert(picker.SelectedMinutes==46,"minute step");
            }
            Modes.FocusMinutes=95;
            Modes.Start(0,24);Modes.Start(1);
            var expectedFocus=Modes.End[1];
            Filter.ClearRoute();
            Assert(Filter.Diagnose()[0].StartsWith("Ошибка"),"diagnose missing Windows PAC");
            Filter.RefreshRoute();
            Focus.Error="Служба наблюдения остановлена";
            Assert(Filter.Diagnose()[3].StartsWith("Ошибка"),"diagnose stopped watcher");
            Focus.Error="";
            long hits=Stats.Read().Values.Sum(x=>x[4]);
            Assert(!Filter.Diagnose().Any(x=>x.StartsWith("Ошибка"))&&Stats.Read().Values.Sum(x=>x[4])==hits,"local checks");
            using(var resetPicker=new Window.Confirmation(2)){
                resetPicker.Controls.OfType<Window.FocusSlider>().Single().Set(71);
                Assert(resetPicker.SelectedMinutes==71,"reset slider");Snapshot(resetPicker,"reset-slider");
            }
            Assert((expectedFocus-DateTime.UtcNow).TotalMinutes>94.9&&(expectedFocus-DateTime.UtcNow).TotalMinutes<=95,"selected duration");
            Modes.FocusMinutes=720;Modes.Load();
            Assert(Modes.FocusMinutes==95&&Modes.End[1]==expectedFocus&&Focus.End()==expectedFocus,"restore duration");
            BlockPage.Goals[2]="Подготовка к экзамену";
            using(var m=new TrayMenu()){
                m.Items.Add("Открыть FocusGuard");m.Items.Add("Проверить защиту");
                for(int i=0;i<3;i++){var row=m.Items.Add(Modes.Summary(i));row.Tag=i;row.Enabled=false;}
                m.Items.Add(new ToolStripSeparator());m.Items.Add("Выйти").Enabled=false;
                m.Size=m.GetPreferredSize(Size.Empty);
                using(var b=new Bitmap(m.Width,m.Height)){m.DrawToBitmap(b,m.ClientRectangle);b.Save("menu-active.png");}
                Assert(m.Items[1].Bounds.Right<=m.Width,"tray width");
            }
            Assert(AppForm.Face.Name=="Manrope","font");string reply=Program.Request(Filter.GuardPort,"GET http://test.invalid/");
            var html=System.Text.Encoding.UTF8.GetString(BlockPage.Html("test.invalid"));
            Assert(html.Contains("<blockquote>")&&!html.Contains("const STATE=null;")&&!html.Contains("зачем ты начал")&&!reply.Contains("зачем ты начал")&&!reply.Contains(html),"rotating quotes and private note");
            File.WriteAllText("blocked-demo.html",html);
            Assert(reply.Contains("Доступ ограничен")&&!reply.Contains("экзамену")&&reply.Contains("sandbox allow-scripts"),"HTTP page");
            using(var dlg=new Window.Confirmation(2)){
                dlg.ShowInTaskbar=false;dlg.StartPosition=FormStartPosition.Manual;dlg.Location=new Point(-3000,-3000);
                dlg.FormBorderStyle=FormBorderStyle.None;dlg.Goal.Text=BlockPage.Goals[2];dlg.Show();Application.DoEvents();
                using(var pic=new Bitmap(dlg.Width,dlg.Height)){dlg.DrawToBitmap(pic,dlg.ClientRectangle);pic.Save("confirmation.png");}
                dlg.Close();
            }
            Assert(Program.Request(Filter.GuardPort,"CONNECT sample.invalid:443").StartsWith("HTTP/1.1 403"),"rejected");
            using(var form=new Window()){
                form.FormBorderStyle=FormBorderStyle.None;form.ShowInTaskbar=false;
                form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-3000,-3000);
                form.Show();Application.DoEvents();
                using(var bitmap=new Bitmap(form.Width,form.Height)){
                    form.FinishPage();form.DrawToBitmap(bitmap,form.ClientRectangle);bitmap.Save("timers.png");
                    AppForm.PreviewName="protection";try{form.CheckHealth(true);}finally{AppForm.PreviewName=null;}
                    form.VerifyMotion();form.SelectPage(true);form.FinishPage();form.DrawToBitmap(bitmap,form.ClientRectangle);bitmap.Save("stats.png");
                    form.Navigate(2);form.FinishPage();
                    var toggle=form.Controls.OfType<Button>().First(c=>c.Visible&&c.Text=="Вкл");
                    toggle.PerformClick();Assert(!Preferences.Motion,"toggle motion");
                    toggle.PerformClick();Assert(Preferences.Motion,"restore motion");
                    form.DrawToBitmap(bitmap,form.ClientRectangle);bitmap.Save("settings.png");
                    form.Navigate(0);form.FinishPage();
                }
            }
            Modes.End[2]=DateTime.UtcNow.AddSeconds(-1);
            Modes.Expire();
            Assert(Filter.Address()==Filter.Url&&Focus.Running,"overlap");
            Modes.End[1]=Modes.End[0]=DateTime.UtcNow.AddSeconds(-1);
            Modes.Expire();
            Assert(!Modes.Any&&!Filter.Active&&!Focus.Running&&Filter.Address()=="","finish");
            Stats.Load();var totals=Stats.Read();
            long sessions=0,apps=0,requests=0;
            foreach(var day in totals.Values){sessions+=day[2];apps+=day[3];requests+=day[4];Assert(day[0]==day[1],"overlap time");}
            Assert(sessions==3&&apps==1&&requests==2&&File.Exists("mock-activity.tsv"),"stats");
            foreach(int h in new[]{24,48,72}){
                Modes.Start(0,h);
                Assert(Modes.Delay==h&&!Modes.Pending&&Filter.Active&&Modes.Left(0)=="Бессрочно","indefinite");
                Modes.End[0]=DateTime.MinValue;Modes.Load();
                Assert(Modes.Delay==h&&Filter.Deadline()==DateTime.MaxValue&&Modes.Active(0),"restore indefinite");
                Modes.RequestStop(false);
                var deadline=Modes.End[0];
                Modes.RequestStop(false);
                Modes.End[0]=DateTime.MinValue;Modes.Load();
                Assert(Modes.Pending&&Modes.End[0]==deadline&&Math.Abs((deadline-DateTime.UtcNow).TotalHours-h)<0.01,"restore delay");
                if(h==24){
                    using(var form=new Window())Snapshot(form,"pending");
                    using(var form=new Window.DurationPicker())Snapshot(form,"duration");
                    using(var form=new Window.Confirmation(0,h,true)){
                        Snapshot(form,"request");
                        Assert(form.Controls.OfType<Label>().Any(c=>c.Text.StartsWith("«")),"quote with note");
                        Assert(form.Controls.OfType<Panel>().SelectMany(c=>c.Controls.OfType<TextBox>()).Any(t=>t.Text==Window.PersonalNote.ReadNote()),"personal note shown");
                    }
                    using(var form=new Window.Confirmation(0,h))Snapshot(form,"indefinite");
                }
                Modes.RequestStop(true);Modes.End[0]=DateTime.MinValue;Modes.Load();
                Assert(!Modes.Pending&&Modes.Delay==h&&Filter.Active&&Modes.End[0]==DateTime.MaxValue,"cancel");
                Modes.RequestStop(false);
                if(h==48){
                    Modes.Save(Filter.State,DateTime.UtcNow.AddSeconds(-1).Ticks+"\n"+h);
                    Modes.End[0]=DateTime.MinValue;Modes.Load();
                }else{Modes.End[0]=DateTime.UtcNow.AddSeconds(-1);Modes.Expire();}
                Assert(!Modes.Any&&!Filter.Active&&Modes.Delay==0&&!File.Exists(Filter.State),"delayed finish");
            }
            var custom=new Preset{Name="Учёба",Tint=1,Symbol=2,Minutes=45,Sites=new[]{"example.org","video.example.com"},Apps=new[]{Focus.TestPath}};
            File.WriteAllText("mock-presets.xml",Preset.Encode(new[]{new Preset{Name="Учёба",Tint=1,Symbol=2,Minutes=45,Sites=new[]{"youtube.com","twitch.tv"},Apps=new[]{@"C:\Games\Launcher.exe"}}}));
            using(var form=new Window.Library()){Snapshot(form,"library");form.VerifyDraft();}
            AppForm.PreviewName="toast";
            using(var notification=new Popup("Мои пресеты","Изменения сохранены"))notification.ShowDialog();
            AppForm.PreviewName=null;
            using(var form=new Window.Library()){
                form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-3000,-3000);
                form.Show();Application.DoEvents();
                Assert(form.Region==null,"native DWM frame");
                using(var b=new Bitmap(form.Width,form.Height)){
                    form.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));
                    var client=form.PointToScreen(Point.Empty);
                    var p=new Point(client.X-form.Left+AppForm.Px(711),client.Y-form.Top+AppForm.Px(448));
                    Assert(b.GetPixel(p.X,p.Y).ToArgb()==form.BackColor.ToArgb(),"button background");
                    b.Save("framed.png");
                }
            }
            var sample=Preset.Decode(File.ReadAllText("mock-presets.xml"))[0];
            Assert(sample.Symbol==2&&sample.Tint==1,"preset appearance");
            Assert(Window.Preview.WouldBlock(0,sample,"sub."+sample.Sites[0],false),"custom preview");
            Assert(!Window.Preview.WouldBlock(0,sample,sample.Sites[0]+".invalid",false),"suffix boundary");
            Assert(Window.Preview.WouldBlock(0,sample,sample.Apps[0],true),"custom application");
            Assert(!Window.Preview.WouldBlock(1,null,"probe.focusguard.invalid",false),"focus ignores domains");
            Assert(Window.Preview.WouldBlock(2,null,"unknown.invalid",false),"work list");
            Assert(Window.Preview.WouldBlock(1,null,@"C:\Games\Steam.exe",true),"focus preview");
            Assert(!Window.Preview.WouldBlock(0,null,@"C:\Games\Steam.exe",true),"filter EXE");
            Assert(Window.Preview.WouldBlock(0,null,"probe.focusguard.invalid",false),"filter preview");
            using(var f=new Window.Preview(sample,true))Snapshot(f,"review");
            using(var f=new Window.Preview(null,false))Snapshot(f,"simulation");
            using(var f=new Window()){
                f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-3000,-3000);f.ShowInTaskbar=false;f.Show();
                f.ClientSize=new Size(916,512);Application.DoEvents();
                using(var b=new Bitmap(916,512)){f.DrawToBitmap(b,f.ClientRectangle);b.Save("compact.png");}
                f.ClientSize=new Size(655,635);Application.DoEvents();
                using(var b=new Bitmap(655,635)){f.DrawToBitmap(b,f.ClientRectangle);b.Save("stacked.png");}
                f.Navigate(1);f.FinishPage();f.Controls.OfType<Button>().First(c=>c.Text=="За неделю").PerformClick();
                f.ClientSize=new Size(904,493);
                using(var b=new Bitmap(904,493)){f.DrawToBitmap(b,f.ClientRectangle);b.Save("week.png");}
                f.Navigate(2);f.FinishPage();f.ClientSize=new Size(1290,750);Application.DoEvents();
                Assert(f.Controls.Cast<Control>().Where(c=>c.Visible).All(c=>f.ClientRectangle.Contains(c.Bounds)),"resize");
            }
            Preferences.Minutes=90;Preferences.Save();Preferences.Minutes=25;Preferences.Load();
            Assert(Preferences.Minutes==90,"saved preferences");Preferences.Minutes=45;File.Delete("mock-options.txt");
            Window.PersonalNote.Store("");Assert(!File.Exists("mock-note.txt"),"note removal");
            using(var f=new Window.Confirmation(0,24,true)){
                Snapshot(f,"request-empty");
                Assert(f.Controls.OfType<Label>().Any(c=>c.Text.StartsWith("«")),"quote without note");
            }
            File.Delete("mock-presets.xml");

            Preset.Start(custom);
            Assert(Filter.Active&&Focus.Running&&Modes.Any&&Focus.Match(Focus.TestPath)&&!Focus.Match("steam.exe"),"isolated EXE");
            Assert(Filter.Blocked("sub.example.org")&&!Filter.Blocked("probe.focusguard.invalid"),"isolated web");
            string pac=Program.Request(Filter.PacPort,"GET /guard.pac?custom");
            Assert(pac.Contains("var personal="),"custom PAC");
            File.WriteAllText("custom-test.js",pac.Substring(pac.IndexOf("var personal=",StringComparison.Ordinal)));
            Modes.Start(0,48);Modes.Start(1);
            Assert(Filter.Blocked("probe.focusguard.invalid")&&Focus.Match("steam.exe"),"combined");
            Preset.Current=null;Modes.Load();
            Assert(Preset.Current.Name=="Учёба"&&Modes.Delay==48,"restore combined");
            Preset.End=Modes.End[0]=Modes.End[1]=DateTime.UtcNow.AddSeconds(-1);
            Modes.Expire();
            Assert(!Modes.Any&&!Filter.Active&&!Focus.Running&&Filter.Address()=="","combined expiry");
            Preset.Start(new Preset{Name="Сайты",Minutes=2,Sites=new[]{"example.org"},Apps=new string[0]});
            Assert(!Focus.Running&&Filter.Active,"normal locked");
            Preset.End=DateTime.UtcNow.AddSeconds(-1);Modes.Expire();
            Assert(!Modes.Any&&!Filter.Active,"custom expiry");
            var demo=new System.Text.StringBuilder();
            var random=new Random(42);
            for(int i=364;i>=0;i--){
                var day=DateTime.Today.AddDays(-i);
                int mins=random.Next(100)<(i<90?73:42)?random.Next(15,295):0;
                if(mins==0&&i>55)continue;
                demo.AppendLine(day.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)+"\t"+TimeSpan.FromMinutes(mins).Ticks+"\t"+(i<=55?TimeSpan.TicksPerHour:0)+"\t"+(mins>0?1:0)+"\t"+random.Next(4)+"\t"+random.Next(6));
            }
            File.WriteAllText("mock-activity.tsv",demo.ToString());Stats.Load();
            using(var form=new Window()){form.SelectPage(true);Snapshot(form,"calendar");}
            File.Delete("mock-activity.tsv");
            File.WriteAllText("focus-test.txt","PASS");
        }catch(Exception e){File.WriteAllText("focus-test.txt",e.ToString());Environment.ExitCode=1;}
    }
}
