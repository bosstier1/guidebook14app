using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly:AssemblyVersion("3.9.1.0")]
[assembly:AssemblyProduct("Guide Book 14")]
internal sealed class Host : Form {
    const string Domain = "chemistry-ss14.example";
    static readonly string Profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GuideBook14","Desktop");
    static readonly string Declined = Path.Combine(Profile,"deferred.txt");
    static CoreWebView2Environment env;
    static bool approved, launcher;
    readonly WebView2 web = new WebView2();
    readonly bool compact;
    readonly Timer timer = new Timer { Interval = 4*60*60*1000 };
    bool manualRequested,checking,keys,full,installing;
    Host overlay;
    Rectangle normal;
    FormWindowState previous;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread] static int Main(string[] args){
        launcher=Array.IndexOf(args,"--launcher")>=0;
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Host(false));
        return approved ? 42 : 0;
    }
    Host(bool small) {
        compact=small;
        Text=small?"Варка · Guide Book 14":"Guide Book 14";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=web.DefaultBackgroundColor=Color.FromArgb(12,13,18);
        StartPosition=FormStartPosition.CenterScreen;
        MinimumSize=small?new Size(340,320):new Size(740,510);
        ClientSize=small?new Size(520,560):new Size(1320,820);
        if(!small)WindowState=FormWindowState.Maximized;
        web.Dock=DockStyle.Fill;
        Controls.Add(web);
        timer.Tick+=async (s,e)=>await Check(false);
        FormClosing+=(s,e)=>{ if(installing && !approved)e.Cancel=true; };
        FormClosed+=(s,e)=>{timer.Dispose();if(keys)ReleaseKeys();if(overlay!=null&&!overlay.IsDisposed)overlay.Close();};
    }
    static bool Local(Uri u){return u.Scheme=="https"&&u.Host==Domain&&u.IsDefaultPort;}
    static void OpenLink(Uri u){
        if(u.Scheme!="https" || Local(u) || u.UserInfo.Length>0)return;
        try{ Process.Start(new ProcessStartInfo(u.AbsoluteUri){UseShellExecute=true}); }catch{}
    }
    protected override async void OnShown(EventArgs e){
        base.OnShown(e);
        try{
            if(env==null){
                Directory.CreateDirectory(Profile);
                CoreWebView2Environment.SetLoaderDllFolderPath(Application.StartupPath);
                env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Profile,"WebView2"));
            }
            await web.EnsureCoreWebView2Async(env);
            var core=web.CoreWebView2;
            core.Settings.AreHostObjectsAllowed=false;
            core.SetVirtualHostNameToFolderMapping(Domain,Path.Combine(Application.StartupPath,"www"),CoreWebView2HostResourceAccessKind.DenyCors);
            core.NavigationStarting+=(s,a)=>{
                Uri u;
                if(!Uri.TryCreate(a.Uri,UriKind.Absolute,out u) || !Local(u)){
                    a.Cancel=true;
                    if(u!=null&&a.IsUserInitiated)OpenLink(u);
                }
            };
            core.NewWindowRequested+=(s,a)=>{a.Handled=true;Uri u;if(a.IsUserInitiated&&Uri.TryCreate(a.Uri,UriKind.Absolute,out u))OpenLink(u);};
            core.WebMessageReceived+=(s,a)=>{
                Uri u;
                if(!Uri.TryCreate(a.Source,UriKind.Absolute,out u)||!Local(u))return;
                try{Receive(a.TryGetWebMessageAsString());}catch(ArgumentException){}
            };
            core.Navigate("https://"+Domain+"/index.html"+(compact?"#brew":""));
        }catch(Exception ex){
            if(!IsDisposed){ MessageBox.Show("Проверьте установку Microsoft Edge WebView2 Runtime и файлы приложения.\n"+ex.Message,Text);Close(); }
        }
    }
    void Send(string s){
        if(IsDisposed||web.IsDisposed)return;
        try{web.CoreWebView2.PostWebMessageAsString(s);}catch(InvalidOperationException){}
    }
    void State(){Send(TopMost?"pinned":"unpinned");Send(full?"full":"normal");Send(keys?"keysOn":"keysOff");}
    void ReleaseKeys(){ for(int i=1;i<=3;i++)UnregisterHotKey(Handle,i);keys=false; }
    protected override void WndProc(ref Message m){
        if(keys&&m.Msg==0x312){
            int i=m.WParam.ToInt32();
            if(i>=1&&i<=3)Send(i==1?"stepBack":i==2?"stepNext":"stepDone");
        }
        base.WndProc(ref m);
    }
    void Receive(string s){
        switch(s){
            case "ready":
                if(!compact){
                    Send("installed:"+Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
                    if(!timer.Enabled){timer.Start();_ = Check(false);}
                }
                break;
            case "checkUpdate": if(!compact)_ = Check(true);break;
            case "display": case "displayTop":
                if(compact)break;
                if(overlay==null||overlay.IsDisposed){overlay=new Host(true);overlay.Show();}
                if(overlay.WindowState==FormWindowState.Minimized)overlay.WindowState=FormWindowState.Normal;
                if(s=="displayTop")overlay.TopMost=true;
                if(overlay.web.CoreWebView2!=null)overlay.State();
                overlay.Activate();break;
            case "close": if(compact)Close();break;
            case "state": State();break;
            case "top": TopMost=!TopMost;State();break;
            case "fullscreen":
                if(!full){
                    previous=WindowState;WindowState=FormWindowState.Normal;normal=Bounds;
                    FormBorderStyle=FormBorderStyle.None;Bounds=Screen.FromControl(this).Bounds;
                } else {FormBorderStyle=FormBorderStyle.Sizable;Bounds=normal;WindowState=previous;}
                full=!full;State();break;
            case "keys":
                if(!compact)break;
                if(keys)ReleaseKeys();
                else if(RegisterHotKey(Handle,1,0x4003,33)&&RegisterHotKey(Handle,2,0x4003,34)&&RegisterHotKey(Handle,3,0x4003,13))keys=true;
                else{ReleaseKeys();Send("keysBusy");}
                State();break;
        }
    }
    async Task Check(bool manual){
        if(checking){
            if(manual){
                manualRequested=true;
                Send(installing?"updateInfo:Загрузка и проверка архива…":"updateInfo:Запрашиваем релиз GitHub…");
            }
            return;
        }
        manualRequested=manual;
        checking=true;
        string reminder=null;
        try{
            var release=await Updates.Latest();
            if(IsDisposed)return;
            var current=Assembly.GetExecutingAssembly().GetName().Version;
            if(new Version(release.tag_name.Substring(1))<=new Version(current.ToString(3))){
                Send("updateInfo:Обновлений нет. Установлена v"+current.ToString(3)+".");Send("current");return;
            }
            reminder="later:"+release.tag_name;
            if(!manualRequested&&File.Exists(Declined)&&File.ReadAllText(Declined)==release.tag_name){Send(reminder);return;}
            if(MessageBox.Show(this,"Вышла версия "+release.tag_name+". Скачать её с GitHub и перезапустить приложение? Сохраните незавершённые изменения.","Guide Book 14",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
                Send(reminder);File.WriteAllText(Declined,release.tag_name);return;
            }
            if(!launcher){Send(reminder);OpenLink(new Uri(Updates.Repo+"/releases/latest"));return;}
            installing=true;
            Send("updateInfo:Загрузка и проверка архива…");
            Text="Guide Book 14 · Загрузка обновления…";
            await Updates.Stage(release);
            approved=true;Close();
        }catch(Exception ex){
            if(IsDisposed)return;
            if(reminder!=null)Send(reminder);
            string reason=ex is InvalidDataException ? ex.Message :
                (installing ? "Обновление не установлено. Проверьте интернет и доступ к папке." :
                "Не удалось связаться с GitHub. Повторите проверку позже.");
            Send("updateInfo:"+reason);
            if(installing)MessageBox.Show(this,reason,"Обновление не установлено");
        }finally{
            checking=installing=manualRequested=false;
            if(!IsDisposed){Text="Guide Book 14";Send("checkFinished");}
        }
    }
}
