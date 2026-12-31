using System;
using System.IO;
using System.Diagnostics;
using System.Management;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;

static class Focus {
    public static string State="focus.utc";
    static ManagementEventWatcher watcher;
    static long until;
    static readonly int session=Process.GetCurrentProcess().SessionId;
    static readonly int ownPid=Process.GetCurrentProcess().Id;
    public static bool Running {get{return watcher!=null;}}
    public static string Error="";
    static readonly HashSet<string> names=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
        "steam","steamwebhelper","Discord","DiscordDevelopment","DiscordPTB","DiscordCanary","DiscordPhoenix",
        "EpicGamesLauncher","EpicWebHelper","Battle.net","EADesktop","UbisoftConnect","upc","GalaxyClient",
        "RiotClientServices","RiotClientUx","RockstarGamesLauncher","MinecraftLauncher","RobloxPlayerBeta",
        "VALORANT","VALORANT-Win64-Shipping","LeagueClient","League of Legends","FortniteClient-Win64-Shipping",
        "cs2","csgo","dota2","gmod","hl2","hl2_win64","tf_win64","GTA5","GTA5_Enhanced","RDR2","DayZ_x64",
        "TslGame","r5apex","Overwatch","Terraria","Stardew Valley","RustClient","GenshinImpact","osu","WorldOfTanks"
    };
    public static bool Match(string file){return Rule(file,Preset.Current,Preset.Current==null||Modes.StandardGames);}
    internal static bool Rule(string file,Preset custom,bool standard){
        string name=Path.GetFileNameWithoutExtension(file);
        string path=file.Replace('/','\\').ToLowerInvariant();
        if(name.StartsWith("ShareX",StringComparison.OrdinalIgnoreCase)||path.Contains(@"\steamapps\common\sharex\"))return false;

        if(custom!=null){
            if(Array.Exists(custom.Apps,x=>String.Equals(x,file,StringComparison.OrdinalIgnoreCase)))return true;

        }
        if(!standard)return false;
        if(Blacklist.App(file)||names.Contains(name))return true;
        if(path.Contains(@"\steamapps\common\")&&!path.Contains(@"\steamapps\common\steamworks shared\"))return true;
        return path.Contains(@"\epic games\")&&!path.Contains(@"\epic games\launcher\")||
            path.Contains(@"\xboxgames\")||path.Contains(@"\gog games\")||
            (name=="javaw"&&path.Contains(@"\.minecraft\"));
    }
    public static bool IsTarget(Process p){
        if(p.SessionId!=session||p.Id==ownPid)return false;
        if(Modes.StandardGames&&names.Contains(p.ProcessName))return true;
        return Match(p.MainModule.FileName);
    }
 #if TEST
    public static string TestPath;
#endif
    static void Check(int id){
        if(DateTime.UtcNow.Ticks>=Interlocked.Read(ref until))return;
        try{
            using(var p=Process.GetProcessById(id)){
                if(p.SessionId!=session)return;
#if TEST
                    if(!String.Equals(p.MainModule.FileName,TestPath,StringComparison.OrdinalIgnoreCase))return;
#else
                if(!IsTarget(p))return;
#endif
                if(DateTime.UtcNow.Ticks<Interlocked.Read(ref until)){p.Kill();Stats.Event(3,DateTime.UtcNow);}
            }
        }catch(ArgumentException){}catch(InvalidOperationException){}
        catch(System.ComponentModel.Win32Exception){ }
    }
    public static DateTime End(){return new DateTime(long.Parse(File.ReadAllLines(State)[0]),DateTimeKind.Utc);}
    public static void Extend(DateTime end){Interlocked.Exchange(ref until,end.Ticks);Scan();}
    static void Scan(){
#if !TEST
        ThreadPool.QueueUserWorkItem(x=>{
        foreach(var p in Process.GetProcesses()){using(p){Check(p.Id);}}
    });
#endif
    }
    public static void Start(DateTime? managed=null){
        bool fresh=!managed.HasValue&&!File.Exists(State);
        var end=managed??(fresh?DateTime.UtcNow.AddMinutes(Modes.FocusMinutes):End());
        if(end<=DateTime.UtcNow){Stop();return;}
        var w=new ManagementEventWatcher("SELECT * FROM Win32_ProcessStartTrace WHERE SessionID="+session);
        w.EventArrived+=(sender,e)=>Check(Convert.ToInt32(e.NewEvent["ProcessID"]));
        w.Stopped+=(sender,e)=>{if(watcher==sender)Error="Служба наблюдения остановлена";};
        try{
            Error="";w.Start();
            if(fresh){File.WriteAllText(State+".new",end.Ticks.ToString());File.Move(State+".new",State);}
            Filter.SetLogin(true);
            watcher=w;Error="";
            Interlocked.Exchange(ref until,end.Ticks);
        }catch{w.Dispose();if(fresh&&File.Exists(State))File.Delete(State);throw;}
        Scan();
    }
    public static void Stop(){
        if(File.Exists(State)&&DateTime.UtcNow<End())throw new InvalidOperationException("Срок ещё идёт.");
        Interlocked.Exchange(ref until,0);
        var old=watcher;watcher=null;
        if(old!=null)old.Dispose();
        File.Delete(State);
        if(!File.Exists(Filter.State))Filter.SetLogin(false);
    }
}
