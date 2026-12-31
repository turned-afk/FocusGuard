using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Forms;
using System.Drawing;

static class Filter {
    public const string Url="http://127.0.0.1:39173/guard.pac";
    public const string NetKey=@"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
    public const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string WorkUrl="http://127.0.0.1:39173/work.pac";
    static string BaseUrl{get{return (Modes.Active(2)?WorkUrl:Url)+(Preset.Web?(Modes.StandardWeb?"?combined":"?custom"):"");}}
    public static string CurrentUrl{
        get{
            var url=BaseUrl;
            return Route()=="DIRECT"?url:url+(url.Contains("?")?"&":"?")+"happ";
        }
    }
    static bool Own(string url){
        if(url.EndsWith("?happ",StringComparison.Ordinal)||url.EndsWith("&happ",StringComparison.Ordinal))
            url=url.Substring(0,url.Length-5);
        return url==Url||url==WorkUrl||url==Url+"?custom"||url==Url+"?combined"||url==WorkUrl+"?combined";}
    public static void ClearRoute(){if(Own(Address()))SetAddress(false);}
    public static void RefreshRoute(){
        string old=Address();
        if(old!=""&&!Own(old))throw new Exception("В Windows уже задан другой сценарий прокси.");
        if(old!=CurrentUrl || !PacEnabled())SetAddress(true);
    }
    internal static string[] Diagnose(){
        bool web=Modes.StandardWeb||Preset.Web,apps=Modes.StandardGames||Preset.Games;
        var result=new[]{"Не требуется","Не требуется","Не требуется","Не требуется"};
        if(apps)result[3]=Focus.Running&&Focus.Error==""?"Работает":"Ошибка · наблюдение остановлено";
        if(!web)return result;
        result[0]="Ошибка · настройки Windows";
        result[1]="Ошибка · нет ответа PAC";
        result[2]="Ошибка · запрос не отклонён";
        try{
            var expected=CurrentUrl;
            if(Address()==expected&&PacEnabled())result[0]="Настроено";
            if(Active){
                string script=Program.Request(PacPort,"GET "+new Uri(expected).PathAndQuery);
                if(script.StartsWith("HTTP/1.1 200")&&script.Contains("FindProxyForURL")&&script.Contains("127.0.0.1:39174"))result[1]="Получены правила";
            }
        }catch(Exception){}
        try{
            var host=Modes.StandardWeb?"probe.focusguard.invalid":Preset.Current.Sites[0];
            if(Blocked(host)&&Program.Request(GuardPort,"CONNECT "+host+":443",true).StartsWith("HTTP/1.1 403"))result[2]="Заблокирован · 403";
        }catch(Exception){}
        return result;
    }
    static bool PacEnabled(){
        if(Testing)return true;
        using(var k=Registry.CurrentUser.OpenSubKey(NetKey+@"\Connections")){
            var settings=k==null?null:k.GetValue("DefaultConnectionSettings") as byte[];
            return settings==null || settings.Length<9 || (settings[8]&4)!=0;
        }
    }
    public static void VerifyFiles(){
        if(!File.Exists("index.txt")||new FileInfo("index.txt").Length<1000000||!File.Exists("filter.pac.in"))
            throw new Exception("Не найдена база сайтов. Восстанови файлы в папке data.");
        var pacText=File.ReadAllText("filter.pac.in");
        if(!pacText.Contains("function FindProxyForURL")||!pacText.Contains("if(isPlainHostName(host)")||!pacText.Contains("if(maybe(host))")||pacText.Length<786432)
            throw new Exception("Повреждён файл filter.pac.in");
    }
    public static string State="deadline.utc";
    public static readonly bool Testing=
#if TEST
    true;
#else
    false;
#endif
    static string testUrl="";
    static void SetAddress(bool enabled){
        if(Testing){testUrl=enabled?CurrentUrl:"";return;}
        using(var key=Registry.CurrentUser.OpenSubKey(NetKey,true)){
            if(enabled)key.SetValue("AutoConfigURL",CurrentUrl);
            else if(Own(Address()))key.DeleteValue("AutoConfigURL",false);
        }
        Notify();
    }
    public static void SetLogin(bool enabled){
        if(!enabled && Focus.Running)return;
        if(Testing)return;
        using(var run=Registry.CurrentUser.CreateSubKey(RunKey)){
            if(enabled)run.SetValue("FocusGuard","\""+Application.ExecutablePath+"\" /background");
            else if((string)run.GetValue("FocusGuard","")=="\""+Application.ExecutablePath+"\" /background")run.DeleteValue("FocusGuard",false);
        }
    }
    static byte[] data;
    static byte[] index { get {return data ?? (data=File.ReadAllBytes("index.txt"));} }
#if TEST
    public const int PacPort=49113,GuardPort=49114;
#else
    public const int PacPort=39173,GuardPort=39174;
#endif
    static readonly TcpListener pac=new TcpListener(IPAddress.Loopback,PacPort);
    static readonly TcpListener guard=new TcpListener(IPAddress.Loopback,GuardPort);
    static readonly SemaphoreSlim slots=new SemaphoreSlim(48);
    [DllImport("wininet.dll")] static extern bool InternetSetOption(IntPtr h,int option,IntPtr data,int length);
    public static bool Active {get;private set;}
    public static bool CanStop(DateTime now, DateTime end){return now>=end;}
    public static DateTime Deadline(){
        return new DateTime(long.Parse(File.ReadAllLines(State)[0]),DateTimeKind.Utc);
    }
    static bool Contains(string key){
        int lo=0,hi=index.Length;
        while(lo<hi){
            int pos=(lo+hi)/2;
            while(pos>lo && index[pos-1]!=10)pos--;
            int end=pos;
            while(index[end]!=10)end++;
            int cmp=string.CompareOrdinal(Encoding.ASCII.GetString(index,pos,end-pos),key);
            if(cmp==0)return true;
            if(cmp<0)lo=end+1;else hi=pos;
        }
        return false;
    }
    public static bool Blocked(string name){
        if(Preset.Site(name))return true;
        if(Preset.Web&&!Modes.StandardWeb)return false;
        return StandardSite(name);
    }
    internal static bool StandardSite(string name){
        string host=name.TrimEnd('.').ToLowerInvariant();
        while(host.Contains(".")){
            if(Blacklist.Site(host)||Contains(host))return true;
            host=host.Substring(host.IndexOf('.')+1);
        }
        return false;
    }
#if TEST
    internal static bool MockHapp;
#endif
    static string Route(){
#if TEST
        if(Testing)return MockHapp?"PROXY 127.0.0.1:10809":"DIRECT";
#endif
        using(var key=Registry.CurrentUser.OpenSubKey(NetKey)){
            if(Convert.ToInt32(key.GetValue("ProxyEnable",0))==0)return "DIRECT";
            string s=(string)key.GetValue("ProxyServer","");
            if(s!="127.0.0.1:10809")throw new Exception("Прокси изменился. Проверьте настройки Happ.");
            return "PROXY "+s;
        }
    }
    static async Task Reply(NetworkStream stream,string status,string mime,byte[] body){
        string policy=mime.StartsWith("text/html")?"Content-Security-Policy: sandbox allow-scripts; default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; frame-ancestors 'none'\r\nReferrer-Policy: no-referrer\r\n":"";
        byte[] head=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+"\r\n"+policy+"Connection: close\r\nCache-Control: no-store\r\nContent-Type: "+mime+"\r\nContent-Length: "+body.Length+"\r\n\r\n");
        await stream.WriteAsync(head,0,head.Length);
        await stream.WriteAsync(body,0,body.Length);
    }
    static async Task Handle(TcpClient client,bool script){
        using(client)
        using(var timeout=new System.Threading.Timer(x=>client.Close(),null,10000,Timeout.Infinite)){
            var io=client.GetStream();
            byte[] buf=new byte[16384];
            int len=0;
            string header="";
            while(len<buf.Length){
                int got=await io.ReadAsync(buf,len,buf.Length-len);
                if(got==0)return;
                len+=got;
                header=Encoding.ASCII.GetString(buf,0,len);
                if(header.Contains("\r\n\r\n"))break;
            }
            if(!header.Contains("\r\n\r\n"))return;
            string[] first=header.Split('\n')[0].Trim().Split(' ');
            if(first.Length!=3)return;
            if(script){
                if(first[0]!="GET"||(first[1].Split('?')[0]!="/guard.pac"&&first[1].Split('?')[0]!="/work.pac"))return;
                var data=Modes.Script(Blacklist.Pac(Preset.Pac(File.ReadAllText("filter.pac.in")))).Replace("\"ROUTE\"","\""+Route()+"\"");
                await Reply(io,"200 OK","application/x-ns-proxy-autoconfig",Encoding.ASCII.GetBytes(data));
                return;
            }
            bool tunnel=first[0]=="CONNECT";
            Uri url;
            if(!Uri.TryCreate(tunnel?"https://"+first[1]:first[1],UriKind.Absolute,out url)||url.UserInfo.Length!=0)return;
            string host=url.IdnHost.ToLowerInvariant();
            if(Modes.Active(2)||Blocked(host)){
                if(!header.Contains("\r\nX-FocusGuard-Check: 1\r\n"))Stats.Event(4,DateTime.UtcNow);
                if(tunnel)await Reply(io,"403 Forbidden","text/plain",Encoding.ASCII.GetBytes("FocusGuard"));
                else await Reply(io,"403 Forbidden","text/html; charset=utf-8",BlockPage.Html(host));
                return;
            }
            // Only confirmed false positives may be relayed via the local Happ HTTP proxy.
            if(Route()=="DIRECT"||!tunnel||url.Port!=443||first[1]!=host+":443"||Uri.CheckHostName(host)!=UriHostNameType.Dns){
                if(!header.Contains("\r\nX-FocusGuard-Check: 1\r\n"))Stats.Event(4,DateTime.UtcNow);
                await Reply(io,"403 Forbidden","text/plain",Encoding.ASCII.GetBytes("FocusGuard: check domain"));
                return;
            }
            using(var upstream=new TcpClient()){
                await upstream.ConnectAsync(IPAddress.Loopback,10809);
                var remote=upstream.GetStream();
                byte[] request=Encoding.ASCII.GetBytes("CONNECT "+host+":443 HTTP/1.1\r\nHost: "+host+":443\r\n\r\n");
                await remote.WriteAsync(request,0,request.Length);
                timeout.Change(Timeout.Infinite,Timeout.Infinite);
                await Task.WhenAny(io.CopyToAsync(remote),remote.CopyToAsync(io));
            }
        }
    }
    static async void Serve(TcpClient client,bool script){
        try{await Handle(client,script);}
        catch(Exception){client.Close();}
        finally{slots.Release();}
    }
    static async Task Listen(TcpListener server,bool script){
        while(Active){
            TcpClient c;
            try{c=await server.AcceptTcpClientAsync();}catch(ObjectDisposedException){return;}catch(SocketException){return;}
            if(slots.Wait(0))Serve(c,script);else c.Close();
        }
    }
    public static void StartServers(){
        if(index.Length<1000000||index[index.Length-1]!=10||!Contains("probe.focusguard.invalid"))throw new Exception("Проверьте файл index.txt");
        Route();
        if(!File.Exists("filter.pac.in"))throw new Exception("Нет файла filter.pac.in");
        pac.ExclusiveAddressUse=guard.ExclusiveAddressUse=true;
        try{pac.Start();guard.Start();}catch{pac.Stop();guard.Stop();throw;}
        Active=true;
        Task.Run(()=>Listen(pac,true));
        Task.Run(()=>Listen(guard,false));
    }
    public static void StopServers(){Active=false;pac.Stop();guard.Stop();data=null;}
    public static string Address(){
        if(Testing)return testUrl;
        using(var k=Registry.CurrentUser.OpenSubKey(NetKey))return (string)k.GetValue("AutoConfigURL","");
    }
    static void Notify(){
        InternetSetOption(IntPtr.Zero,39,IntPtr.Zero,0);
        InternetSetOption(IntPtr.Zero,37,IntPtr.Zero,0);
    }
    public static void Enable(bool managed=false){VerifyFiles();
        if(Address()!=""&&!Own(Address()))throw new Exception("В Windows уже задан другой файл автоконфигурации прокси.");
        bool fresh=!managed&&!File.Exists(State);
        StartServers();
        try{
            if(fresh){File.WriteAllText(State+".new",DateTime.MaxValue.Ticks+"\n24");File.Move(State+".new",State);}
            SetLogin(true);
            SetAddress(true);
        }catch{
            if(fresh){
                SetAddress(false);
                SetLogin(false);
                File.Delete(State);
            }
            ClearRoute();StopServers();throw;
        }
    }
    public static void Disable(){
        if(!CanStop(DateTime.UtcNow,Deadline()))throw new Exception("Срок ещё идёт.");
        SetAddress(false);
        SetLogin(false);
        File.Delete(State);
        StopServers();
    }
}
