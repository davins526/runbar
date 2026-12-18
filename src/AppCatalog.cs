using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;

static class AppCatalog {
    internal sealed class Entry { public string Name, Exe, Package; }
    static readonly object gate=new object();
    static List<Entry> current=new List<Entry>();
    static DateTime fetched=DateTime.MinValue;
    static bool running;
    static readonly Regex BadName=new Regex(@"uninstall|setup|installer|repair|update|readme|documentation|license|help|удален|удалит|деинстал|инструкц|установ|обновлен|документац|лицензи|справка",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex PackageId=new Regex(@"^[a-zA-Z0-9][a-zA-Z0-9.\-]+_[a-zA-Z0-9]+![a-zA-Z0-9][a-zA-Z0-9.\-]*$",RegexOptions.CultureInvariant);
    static readonly HashSet<string> blocked=new HashSet<string>(new[]{"cmd.exe","powershell.exe","pwsh.exe","wscript.exe","cscript.exe","mshta.exe","rundll32.exe","regsvr32.exe","shutdown.exe","msiexec.exe","reg.exe","unins000.exe"},StringComparer.OrdinalIgnoreCase);
    internal static bool SafeName(string n){
        return !String.IsNullOrWhiteSpace(n)&&n.Length<=110&&!n.Any(Char.IsControl)&&n!="shutdown"&&n!="exit"&&n!="list";
    }
    static bool Usable(string n){return SafeName(n)&&!BadName.IsMatch(n)&& !n.StartsWith("RunBar",StringComparison.OrdinalIgnoreCase);}
    static IEnumerable<string> Links(string root,int depth=0){
        if(depth>5||String.IsNullOrWhiteSpace(root)||!Directory.Exists(root))yield break;
        string[] files,dirs;
        try{files=Directory.GetFiles(root,"*.lnk");dirs=Directory.GetDirectories(root);}catch(IOException){yield break;}catch(UnauthorizedAccessException){yield break;}
        foreach(var p in files)yield return p;
        foreach(var dir in dirs){
            bool reparse;try{reparse=(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0;}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
            if(!reparse)foreach(var p in Links(dir,depth+1))yield return p;
        }
    }
    static bool ValidExe(string path){
        if(String.IsNullOrWhiteSpace(path)||path.Length<4||path[1]!=':'||path[2]!='\\'||!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(path))return false;
        var file=Path.GetFileName(path);if(blocked.Contains(file)||Regex.IsMatch(file,@"^(?:setup|install|update|unins|uninst)",RegexOptions.IgnoreCase))return false;
        string full=Path.GetFullPath(path);
        string[] roots={Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Environment.GetFolderPath(Environment.SpecialFolder.Windows)};
        return roots.Any(r=>!String.IsNullOrEmpty(r)&&full.StartsWith(r.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase));
    }
    static void Release(object o){if(o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
    internal static void RefreshNow(){
        var found=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);object raw=null,folder=null,collection=null;
        try{
            var type=Type.GetTypeFromProgID("WScript.Shell");
            if(type!=null){
                raw=Activator.CreateInstance(type);dynamic shell=raw;
                foreach(var root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.Programs),Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)}){
                    foreach(var path in Links(root).Take(500)){
                        object rawLink=null;
                        try{
                            string name=Path.GetFileNameWithoutExtension(path);if(!Usable(name)||found.ContainsKey(name))continue;
                            rawLink=shell.CreateShortcut(path);dynamic link=rawLink;
                            string exe=Environment.ExpandEnvironmentVariables((string)link.TargetPath??"");
                            if(!ValidExe(exe)||!String.IsNullOrWhiteSpace((string)link.Arguments))continue;
                            found.Add(name,new Entry{Name=name,Exe=exe});
                        }catch(Exception){}finally{Release(rawLink);}
                    }
                }
            }
        }catch(Exception){}finally{Release(raw);raw=null;}
        try{
            var type=Type.GetTypeFromProgID("Shell.Application");
            if(type!=null){
                raw=Activator.CreateInstance(type);dynamic shell=raw;folder=shell.NameSpace("shell:AppsFolder");
                if(folder!=null){
                    dynamic dir=folder;collection=dir.Items();dynamic items=collection;
                    int count=Math.Min(1000,(int)items.Count);
                    for(int i=0;i<count;i++){
                        object item=null;
                        try{
                            item=items.Item(i);dynamic entry=item;
                            string name=(string)entry.Name;string id=(string)entry.Path;
                            if(Usable(name)&&!found.ContainsKey(name)&&id!=null&&PackageId.IsMatch(id))found.Add(name,new Entry{Name=name,Package=id});
                        }catch(Exception){}finally{Release(item);}
                    }
                }
            }
        }catch(Exception){}finally{Release(collection);Release(folder);Release(raw);}
        lock(gate){current=found.Values.OrderBy(e=>e.Name,StringComparer.OrdinalIgnoreCase).ToList();fetched=DateTime.UtcNow;}
    }
    internal static void Queue(Action done){
        lock(gate){if(running||DateTime.UtcNow-fetched<TimeSpan.FromSeconds(50))return;running=true;}
        var t=new Thread(delegate(){
            try{RefreshNow();}finally{lock(gate)running=false;}
            if(done!=null)done();
        });
        t.IsBackground=true;t.SetApartmentState(ApartmentState.STA);t.Start();
    }
    internal static List<Entry> All(){lock(gate)return current.ToList();}
    internal static Entry Exact(string name){lock(gate)return current.Find(e=>e.Name.Equals(name,StringComparison.OrdinalIgnoreCase));}
    internal static Entry Match(string name){
        var apps=All();
        return apps.FirstOrDefault(e=>e.Name.StartsWith(name,StringComparison.OrdinalIgnoreCase) && e.Name.Length>name.Length)
            ?? apps.FirstOrDefault(e=>!e.Name.Equals(name,StringComparison.OrdinalIgnoreCase) && e.Name.IndexOf(name,StringComparison.OrdinalIgnoreCase)>=0);
    }
    [ComImport,Guid("2e941141-7f97-4756-ba1d-9decde894a3d"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ActivatorApi {
        [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string id,[MarshalAs(UnmanagedType.LPWStr)] string args,uint flags,out uint pid);
    }
    internal static bool Launch(Entry e,bool keepFocus){
        if(e.Exe!=null){
            if(!ValidExe(e.Exe))return false;
            return Commands.OpenNative(e.Exe,null,Path.GetDirectoryName(e.Exe),keepFocus);
        }
        if(!PackageId.IsMatch(e.Package??""))return false;
        object obj=null;
        try{
            obj=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")));
            uint pid;return ((ActivatorApi)obj).ActivateApplication(e.Package,null,2,out pid)>=0&&pid!=0;
        }finally{Release(obj);}
    }
}
