using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;
class Checks{
    static void Assert(bool ok,string name){if(!ok)throw new Exception(name);}
    public static void Run(){
        try{
            Blacklist.Verify();Filter.Testing=true;Filter.State="mock-web.utc";
            Focus.TestMode=true;Focus.State="mock-focus.utc";
            Focus.TestPath=Path.GetFullPath("MockGame.exe");
            foreach(string x in new[]{"steam.exe","DiscordDevelopment.exe","EpicGamesLauncher.exe",@"C:\Soft\Steam\steamapps\common\Team Fortress 2\tf_win64.exe",@"D:\SteamLibrary\steamapps\common\Example\Game.exe"})
                Assert(Focus.Match(x),x);
            foreach(string x in new[]{@"C:\Soft\Steam\steamapps\common\ShareX\ShareX\ShareX.exe","ShareX_Launcher.exe","explorer.exe","Telegram.exe","chrome.exe"})
                Assert(!Focus.Match(x),x);
            Application.EnableVisualStyles();
            using(var win=new Window()){
                win.FormBorderStyle=FormBorderStyle.None;win.ShowInTaskbar=false;win.StartPosition=FormStartPosition.Manual;win.Location=new Point(-3000,-3000);win.Show();Application.DoEvents();
                using(var bitmap=new Bitmap(win.Width,win.Height)){win.DrawToBitmap(bitmap,new Rectangle(0,0,win.Width,win.Height));bitmap.Save("preview.png");}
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
            using(var ui=new Window()){
                ui.ShowInTaskbar=false;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-3000,-3000);ui.Show();Application.DoEvents();
                using(var b=new Bitmap(ui.Width,ui.Height)){ui.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save("active.png");}
            }
            File.WriteAllText(Focus.State,DateTime.UtcNow.AddSeconds(-1).Ticks.ToString());
            Focus.Stop();Assert(Filter.Active&&!Focus.Running,"expiry");
            File.WriteAllText(Filter.State,DateTime.UtcNow.AddSeconds(-1).Ticks.ToString());
            Filter.Disable();
            File.WriteAllText("mock-reset.utc",DateTime.UtcNow.AddMinutes(25).Ticks+"\n25\ngithub.com\n");
            Modes.Load();
            Assert(Filter.Address()==Filter.WorkUrl&&Focus.Running&&Modes.Active(2),"restore");
            File.WriteAllText("work-test.js",Modes.Script(File.ReadAllText("filter.pac.in")));
            Modes.Start(0);Modes.Start(1);
            using(var form=new Window()){
                form.FormBorderStyle=FormBorderStyle.None;form.ShowInTaskbar=false;
                form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-3000,-3000);
                form.Show();Application.DoEvents();
                using(var bitmap=new Bitmap(form.Width,form.Height)){
                    form.DrawToBitmap(bitmap,form.ClientRectangle);bitmap.Save("timers.png");
                }
            }
            Modes.End[2]=DateTime.UtcNow.AddSeconds(-1);
            Modes.Expire();
            Assert(Filter.Address()==Filter.Url&&Focus.Running,"overlap");
            Modes.End[1]=Modes.End[0]=DateTime.UtcNow.AddSeconds(-1);
            Modes.Expire();
            Assert(!Modes.Any&&!Filter.Active&&!Focus.Running&&Filter.Address()=="","finish");
            File.WriteAllText("focus-test.txt","PASS");
        }catch(Exception e){File.WriteAllText("focus-test.txt",e.ToString());Environment.ExitCode=1;}
    }
}
