using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;
[assembly:System.Reflection.AssemblyVersion("3.9.1.0")]
internal static class Launcher {
    [STAThread] static void Main() {
        string root = AppDomain.CurrentDomain.BaseDirectory;
        string app = Path.Combine(root,"Application");
        string backup = Path.Combine(root,"Application.previous");
        bool first;
        using(var mutex=new Mutex(true, @"Local\GuideBook14Launcher39", out first)) {
            if (!first) { MessageBox.Show("Guide Book 14 уже запущен."); return; }
            try {
                if (!Directory.Exists(app) && Directory.Exists(backup)) Directory.Move(backup,app);
                while(true){
                    string staged;
                    using(var process = Process.Start(new ProcessStartInfo(Path.Combine(app,"GuideBook14.Desktop.exe"),"--launcher"){
                        WorkingDirectory=app,UseShellExecute=false
                    })){
                        staged=Path.Combine(root,".gb-next-"+process.Id);
                        process.WaitForExit();
                        if(process.ExitCode!=42) break;
                    }
                    if(!File.Exists(Path.Combine(staged,"GuideBook14.Desktop.exe"))) throw new IOException("Неполное обновление.");
                    if(Directory.Exists(backup)) {
                        if(!File.Exists(Path.Combine(backup,"GuideBook14.Desktop.exe")) ||
                            (File.GetAttributes(backup)&FileAttributes.ReparsePoint)!=0) throw new IOException("Проверьте папку Application.previous.");
                        Directory.Delete(backup,true);
                    }
                    Directory.Move(app,backup);
                    try { Directory.Move(staged,app); }
                    catch { Directory.Move(backup,app); throw; }
                }
            } catch (Exception e) {
                MessageBox.Show("Не удалось запустить или обновить Guide Book 14. Проверьте доступ к папке и распаковку архива.\n"+e.Message,"Guide Book 14");
            }
        }
    }
}
