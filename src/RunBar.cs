using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Ellipse = System.Windows.Shapes.Ellipse;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
[assembly:System.Reflection.AssemblyTitle("RunBar")]
[assembly:System.Reflection.AssemblyVersion("0.2.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("0.2.0.0")]

static class Commands {
    sealed class Target {
        public readonly string File, Args, Required;
        public readonly string Working; public Target(string f, string a, string r, string w=null) { File=f; Args=a; Required=r; Working=w; }
    }
    static string Q(string path) { return "\"" + path + "\""; }
    static readonly string hermes = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"hermes\hermes-agent\apps\desktop\release\win-unpacked\Hermes.exe");
    static readonly string code = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft VS Code", "Code.exe");
    static readonly string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
    static Target Native(string p) { return new Target(p,"",p,Path.GetDirectoryName(p)); }
    static Target App(string id) { return new Target(explorer,"shell:AppsFolder\\"+id,explorer); }
    static readonly Dictionary<string,Target> Targets = new Dictionary<string,Target>(StringComparer.OrdinalIgnoreCase) {
        {"chatgpt", App("OpenAI.Codex_2p2nqsd0c76g0!App")},
        {"hermes", new Target(hermes,"",hermes,Path.GetDirectoryName(hermes))},
        {"terminal", App("Microsoft.WindowsTerminal_8wekyb3d8bbwe!App")},
        {"lmstudio", Native(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\LM Studio\LM Studio.exe"))},
        {"vscode", new Target(code, "", code)},
        {"1c", new Target(@"C:\Program Files\1cv8\common\1cestart.exe", "", @"C:\Program Files\1cv8\common\1cestart.exe")},
        {"brave", Native(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"BraveSoftware\Brave-Browser\Application\brave.exe"))},
        {"telegram", Native(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Telegram Desktop\Telegram.exe"))},
        {"obsidian", Native(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\Obsidian\Obsidian.exe"))},
        {"word", Native(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Microsoft Office\root\Office16\WINWORD.EXE"))},
        {"excel", Native(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Microsoft Office\root\Office16\EXCEL.EXE"))},
        {"claude", App("Claude_pzs8sxrjxfjjc!Claude")},
        {"unity", App("UnityTechnologies.UnityHub_2vrhnee42bhxm!UnityHub")},
        {"rustdesk", new Target(@"C:\Program Files\RustDesk\RustDesk.exe", "", @"C:\Program Files\RustDesk\RustDesk.exe")},
        {"photoshop", new Target(@"C:\Program Files\Adobe\Adobe Photoshop CC 2019\Photoshop.exe", "", @"C:\Program Files\Adobe\Adobe Photoshop CC 2019\Photoshop.exe")},
        {"calc", new Target(Path.Combine(Environment.SystemDirectory,"calc.exe"),"",Path.Combine(Environment.SystemDirectory,"calc.exe"))}
    };
    public static readonly string Names = String.Join(", ", Targets.Keys);
    public static bool Execute(string name, bool dry, out string report, bool keepFocus=false) {
        name = (name ?? "").Trim();
        if (name == "" || name.Equals("list",StringComparison.OrdinalIgnoreCase)) { report = Names + ", shutdown, exit"; return true; }
        Target t;
                if (!Targets.TryGetValue(name,out t)) {
            var discovered=AppCatalog.Exact(name);
            if(discovered==null){report="No matching app. Type a name and press Tab.";return false;}
            if(dry){report=discovered.Exe??("Windows app: "+discovered.Package);return true;}
            try{if(AppCatalog.Launch(discovered,keepFocus)){History.Record(discovered.Name);report="";return true;}}
            catch(Exception){}
            report="Could not open "+discovered.Name+".";return false;
        }
        if (!(File.Exists(t.Required) || Directory.Exists(t.Required)) || !File.Exists(t.File)) {
            report = "Application or folder not found."; return false;
        }
        if (dry) { report = t.File + " " + t.Args; return true; }
        try {
            if(!OpenNative(t.File,t.Args,t.Working,keepFocus)){report="Could not open "+name+".";return false;}
            History.Record(name.ToLowerInvariant()); report = ""; return true;
        } catch (Exception) { report = "Could not open " + name + "."; return false; }
    }
    [DllImport("shell32.dll", CharSet=CharSet.Unicode, EntryPoint="ShellExecuteW")]
    static extern IntPtr ExecuteShell(IntPtr window,string verb,string file,string args,string directory,int show);
    internal static bool OpenNative(string file,string args,string working,bool keepFocus){
        if(keepFocus){
            // SW_SHOWNOACTIVATE is advisory; some apps activate themselves later.
            return ExecuteShell(IntPtr.Zero,"open",file,args,working,4).ToInt64()>32;
        }
        var si=new ProcessStartInfo(file,args){UseShellExecute=true};
        if(working!=null)si.WorkingDirectory=working;
        using(Process p=Process.Start(si)){}
        return true;
    }
    public static bool PowerOff(out string report) {
        try {
            var exe=Path.Combine(Environment.SystemDirectory,"shutdown.exe");
            using(var p=Process.Start(new ProcessStartInfo(exe,"/s /t 0"){UseShellExecute=false,CreateNoWindow=true})){
                if(p==null||!p.WaitForExit(2000)||p.ExitCode!=0){report="Windows did not confirm shutdown."; return false;}
            }
            report="";return true;
        }catch(Exception){report="Windows refused shutdown.";return false;}
    }
    public static bool Parse(string input, out string name) {
        input=(input??"").Trim(); name=null;
        if (input.Equals("run",StringComparison.OrdinalIgnoreCase)) { name="list"; return true; }
        if (input.Length<4 || !input.Substring(0,3).Equals("run",StringComparison.OrdinalIgnoreCase) || !Char.IsWhiteSpace(input[3])) { name=input;return name.Length>0; }
        name=input.Substring(4).Trim(); return true;
    }
}

static class Cli {
    [STAThread] public static int Main(string[] args) {
        if(args.Length>0&&args[0]!="--self-test"&&args[0]!="--history"&&args[0]!="--recent")AppCatalog.RefreshNow();
        if(args.Length==1&&args[0]=="--apps"){foreach(var e in AppCatalog.All())Console.WriteLine(e.Name);return 0;}
        if(args.Length==1 && args[0]=="--recent"){foreach(var s in History.LastCommands())Console.WriteLine("run "+s);return 0;}
        if(args.Length==1 && args[0]=="--history"){foreach(var e in History.Read()) Console.WriteLine(e.Name+" "+e.Count); return 0;}
        if(args.Length==1 && args[0]=="--self-test")return History.Test() ? 0 : 1;
        bool dry = args.Length == 2 && args[0] == "--check";
        if (args.Length > (dry?2:1)) { Console.Error.WriteLine("Usage: run <name> | run list | run --check <name>"); return 2; }
        if(args.Length>0 && args[dry?1:0].Equals("shutdown",StringComparison.OrdinalIgnoreCase)){
            if(dry){Console.WriteLine("Local shutdown, requires explicit confirmation, never forces apps.");return 0;}
            if(Console.IsInputRedirected){Console.Error.WriteLine("Shutdown requires an interactive confirmation.");return 2;}
            Console.Write("Save your work. Type SHUTDOWN to turn off this PC: ");
            if(Console.ReadLine()!="SHUTDOWN"){Console.WriteLine("Cancelled.");return 0;}
            string error;if(!Commands.PowerOff(out error)){Console.Error.WriteLine(error);return 1;}return 0;
        }
        if(args.Length>0 && args[dry?1:0].Equals("exit",StringComparison.OrdinalIgnoreCase)){Console.WriteLine("RunBar: type exit in the floating panel to hide it.");return 0;}
        string msg; bool ok = Commands.Execute(args.Length==0?"list":args[dry?1:0],dry,out msg);
        if (msg.Length>0) { if(ok)Console.WriteLine(msg);else Console.Error.WriteLine(msg); }
        return ok?0:1;
    }
}


static class History {
    internal sealed class Entry { public string Name; public int Count; public long Last; }
    static readonly string[] names=Commands.Names.Split(new[]{", "},StringSplitOptions.None);
        static readonly string store=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RunBar","History");
    static readonly string file=Path.Combine(store,"recent.tsv");
    static T Locked<T>(Func<T> op,T fallback) {
        using(var m=new Mutex(false,@"Local\RunBar.Public.History." + Environment.UserName + "")){
            bool ok=false;
            try { try{ok=m.WaitOne(500);}catch(AbandonedMutexException){ok=true;} if(!ok)return fallback; return op(); }
            catch(IOException){return fallback;}catch(UnauthorizedAccessException){return fallback;}
            finally{if(ok)m.ReleaseMutex();}
        }
    }
    static List<Entry> ReadCore() {
        var result=new List<Entry>();
        if(!File.Exists(file))return result;
        foreach(var line in File.ReadLines(file).Take(32)){
            var v=line.Split('\t'); int n; long t;
            if(v.Length==3&&AppCatalog.SafeName(v[0])&&Int32.TryParse(v[1],out n)&&n>0&&Int64.TryParse(v[2],out t))
                result.Add(new Entry{Name=v[0],Count=n,Last=t});
        }
        return result;
    }
    internal static List<Entry> Read(){return Locked(ReadCore,new List<Entry>());}
    static void Apply(List<Entry> items,string name,long ticks) {
        var e=items.Find(x=>x.Name==name);
        if(e==null){e=new Entry{Name=name};items.Add(e);}
        if(e.Count<Int32.MaxValue)e.Count++;e.Last=ticks;
    }
    static readonly string chronological=Path.Combine(store,"command-history.txt");
    static List<string> LastCore(List<Entry> fallback){
        if(File.Exists(chronological))return File.ReadLines(chronological).Take(10).Where(n=>AppCatalog.SafeName(n)).ToList();
        return fallback.OrderByDescending(e=>e.Last).Select(e=>e.Name).Take(10).ToList();
    }
    internal static List<string> LastCommands(){return Locked(()=>LastCore(ReadCore()),new List<string>());}
    static List<string> Push(IEnumerable<string> items,string name){return new[]{name}.Concat(items).Take(10).ToList();}
    internal static void Record(string name){
        if(!AppCatalog.SafeName(name))return;
        Locked(delegate {
            var items=ReadCore();var last=Push(LastCore(items),name);Apply(items,name,DateTime.UtcNow.Ticks);
            Directory.CreateDirectory(store);
            string ht=chronological+".tmp";File.WriteAllLines(ht,last);
            if(File.Exists(chronological))File.Replace(ht,chronological,null);else File.Move(ht,chronological);
            string tmp=file+".tmp";
            File.WriteAllLines(tmp,items.Select(e=>e.Name+"\t"+e.Count.ToString(CultureInfo.InvariantCulture)+"\t"+e.Last.ToString(CultureInfo.InvariantCulture)));
            if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);return true;
        },false);
    }
    internal static List<Entry> Order(List<Entry> items,bool frequent) {
        return (frequent?items.OrderByDescending(e=>e.Count).ThenByDescending(e=>e.Last):items.OrderByDescending(e=>e.Last)).Take(frequent?8:10).ToList();
    }
    internal static List<Entry> Quick(List<Entry> items){
        var ranked=Order(items,true);
        foreach(string s in new[]{"vscode","1c","hermes","chatgpt","telegram","brave","lmstudio","terminal","obsidian"}){
            if(ranked.Count>=8)break;
            if(!ranked.Any(x=>x.Name==s))ranked.Add(new Entry{Name=s,Count=0,Last=0});
        }
        return ranked;
    }
    static int Score(string candidate,string query){
        if(candidate.Equals(query,StringComparison.OrdinalIgnoreCase))return 0;
        if(candidate.StartsWith(query,StringComparison.OrdinalIgnoreCase))return 1;
        if(candidate.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)return 2;
        string compact=new string(candidate.Where(Char.IsLetterOrDigit).ToArray());
        string needle=new string(query.Where(Char.IsLetterOrDigit).ToArray());
        if(needle.Length>0&&compact.StartsWith(needle,StringComparison.OrdinalIgnoreCase))return 3;
        return 9;
    }
    internal static List<string> Suggestions(string typed,bool all){
        typed=(typed??"").TrimStart();
        string prefix=typed.StartsWith("run ",StringComparison.OrdinalIgnoreCase)?"run ":"";
        string query=typed.Substring(prefix.Length).Trim();
        if(query.Length==0&&!all)return new List<string>();
        var installed=names.Concat(AppCatalog.All().Select(e=>e.Name)).Distinct(StringComparer.OrdinalIgnoreCase);
        var options=(query.Length==0?installed:installed.Concat(new[]{"list","shutdown","exit"})).Distinct(StringComparer.OrdinalIgnoreCase);
        var found=options.Select(n=>new {Name=n,Rank=query.Length==0?9:Score(n,query)})
            .Where(x=>all?x.Rank<9||installed.Contains(x.Name,StringComparer.OrdinalIgnoreCase):x.Rank<9)
            .OrderBy(x=>x.Rank).ThenBy(x=>x.Name,StringComparer.OrdinalIgnoreCase)
            .Select(x=>prefix+x.Name);
        return (all?found:found.Take(6)).ToList();
    }
    internal static string Suggest(string typed){
        if(String.IsNullOrWhiteSpace(typed))return null;
        typed=typed.ToLowerInvariant();
        string prefix=typed.StartsWith("run ",StringComparison.Ordinal)?"run ":"";
        var existing=names.Concat(new[]{"list","shutdown","exit"}).Select(n=>prefix+n).FirstOrDefault(c=>c.Length>typed.Length&&c.StartsWith(typed,StringComparison.Ordinal));
        if(existing!=null)return existing;
        var query=typed.Substring(prefix.Length).Trim();
        if(query.Length<2||AppCatalog.Exact(query)!=null)return null;
        var found=AppCatalog.Match(query);
        return found==null?null:prefix+found.Name;
    }
    internal static bool Test(){
        var a=new List<Entry>();Apply(a,"hermes",1);Apply(a,"hermes",2);Apply(a,"chatgpt",3);
        bool ok=Order(a,false)[0].Name=="chatgpt"&&Order(a,true)[0].Name=="hermes"&&Suggest("run herm")=="run hermes"&&Suggest("run hermes")==null&&Suggest("run xxx")==null;
        var h=new List<string>();
        for(int i=0;i<12;i++)h=Push(h,"x"+i);
        h=Push(h,h[0]);
        ok=ok&&h.Count==10&&h[0]=="x11"&&h[1]=="x11"&&h[9]=="x3";
        string n;ok=ok&&Suggest("herm")=="hermes"&&Commands.Parse("1c",out n)&&n=="1c"&&Commands.Parse("run hermes",out n)&&n=="hermes";
        ok=ok&&Suggestions("o",false).Count<=6&&Suggestions("herm",false).FirstOrDefault()=="hermes"&&Suggestions("",true).Count>6;
        var q=Quick(a);var many=Enumerable.Range(0,15).Select(i=>new Entry{Name="t"+i,Count=i,Last=i}).ToList();
        ok=ok&&q.Count==8&&q[0].Name=="hermes"&&q.Skip(2).All(e=>e.Count==0)&&q.Select(e=>e.Name).Distinct().Count()==8&&Order(many,false).Count==10;
        Console.WriteLine(ok?"PASS: recent, frequent and suggested lists, completion and history":"FAIL");return ok;
    }
}

sealed class Palette : Window {
    const int HotkeyId=0x5211, WmHotkey=0x0312;
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size,Stamp; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput data);
    DispatcherTimer focusTimer;
    static uint InputStamp(){
        var data=new LastInput{Size=(uint)Marshal.SizeOf(typeof(LastInput))};
        return GetLastInputInfo(ref data)?data.Stamp:0;
    }
    void StopFocusReturn(){if(focusTimer!=null){focusTimer.Stop();focusTimer=null;}}
    void KeepInputFocus(uint snapshot){
        StopFocusReturn();
        if(IsActive){input.Focus();Keyboard.Focus(input);}
        if(snapshot==0||native==null)return;
        var clock=Stopwatch.StartNew();
        var guard=new DispatcherTimer(DispatcherPriority.Input,Dispatcher){Interval=TimeSpan.FromMilliseconds(75)};
        focusTimer=guard;
        guard.Tick+=delegate{
            if(!IsVisible||clock.ElapsedMilliseconds>1100||InputStamp()!=snapshot){guard.Stop();if(focusTimer==guard)focusTimer=null;return;}
            if(GetForegroundWindow()!=native.Handle){SetForegroundWindow(native.Handle);}
            if(GetForegroundWindow()==native.Handle&&!input.IsKeyboardFocused){input.Focus();Keyboard.Focus(input);}
        };
        guard.Start();
    }
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    static readonly FontFamily UiFont=LoadFont();
    static FontFamily LoadFont(){
        try{
            var uri=new Uri(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fonts")+Path.DirectorySeparatorChar,UriKind.Absolute);
            foreach(var f in Fonts.GetFontFamilies(uri)){
                GlyphTypeface glyph;
                var t=new Typeface(f,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
                if(t.TryGetGlyphTypeface(out glyph)&&glyph.FamilyNames.Values.Any(n=>n.Equals("JetBrains Mono",StringComparison.OrdinalIgnoreCase)))return f;
            }
        }catch(Exception){}
        return new FontFamily("Consolas");
    }
    readonly TextBox input=new TextBox();
    readonly TextBlock placeholder=new TextBlock();
    readonly StackPanel resultRows=new StackPanel();
    readonly ScrollViewer resultScroll=new ScrollViewer();
    readonly TextBlock moreLabel=new TextBlock();
    readonly Button moreButton;
    readonly List<Border> rowTiles=new List<Border>();
    List<string> options=new List<string>();
    int selectedOption=0;
    bool expandedOptions, usingOption, movedSelection;
    readonly Border suggestion;
    readonly StackPanel recent=new StackPanel(),frequent=new StackPanel();
    readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
    System.Drawing.Icon ownIcon;
    string hotkey="Tray only";
    readonly StackPanel bodyRoot;
    readonly TranslateTransform slide=new TranslateTransform();
    List<string> scrollHistory=new List<string>();
    int historyIndex=-1;
    string draft="";
    bool pickingHistory;
    HwndSource native;
    bool closing,registered;
    static SolidColorBrush ColorOf(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
    static LinearGradientBrush Glass(string top,string bottom){
        var hi=(Color)ColorConverter.ConvertFromString(top);var lo=(Color)ColorConverter.ConvertFromString(bottom);
        var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0.47,1)};
        byte reflected=(byte)Math.Min(255,hi.R+13);
        g.GradientStops.Add(new GradientStop(Color.FromArgb(hi.A,reflected,reflected,reflected),0));
        g.GradientStops.Add(new GradientStop(hi,0.29));
        g.GradientStops.Add(new GradientStop(lo,0.72));
        g.GradientStops.Add(new GradientStop(Color.FromArgb(lo.A,(byte)Math.Max(0,lo.R-6),(byte)Math.Max(0,lo.R-6),(byte)Math.Max(0,lo.R-6)),1));
        return g;
    }
    static TextBlock Label(string t,double size,string c){return new TextBlock{Text=t,FontSize=size,Foreground=ColorOf(c),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};}
    static Border Surface(double radius,string top,string bottom){return new Border{CornerRadius=new CornerRadius(radius),Background=Glass(top,bottom),BorderBrush=new LinearGradientBrush(Color.FromArgb(124,255,255,255),Color.FromArgb(43,255,255,255),70),BorderThickness=new Thickness(1)};}
    static Border Box(UIElement content,double radius,string color){return new Border{CornerRadius=new CornerRadius(radius),Background=ColorOf(color),Child=content};}
    static Button Wrap(UIElement content,string name){
        var template=new ControlTemplate(typeof(Button));
        var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        var present=new FrameworkElementFactory(typeof(ContentPresenter));present.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);present.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        border.AppendChild(present);template.VisualTree=border;
        var b=new Button{Content=content,Template=template,Cursor=Cursors.Hand,Focusable=false};
        AutomationProperties.SetName(b,name);return b;
    }
    public Palette(bool preview=false){
        Title="RunBar"; Width=520; SizeToContent=SizeToContent.Height; WindowStartupLocation=WindowStartupLocation.CenterScreen;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
        Background=Brushes.Transparent;ShowInTaskbar=true;Topmost=true;FontFamily=UiFont;UseLayoutRounding=true;SnapsToDevicePixels=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
        var root=new StackPanel{Margin=new Thickness(1,1,1,4)};
        var main=Surface(12,"#EC373737","#E61D1D1D");main.Height=47;
        var row=new Grid{Margin=new Thickness(19,0,11,0)};
        row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(42)});
        var editor=new Grid();
        input.FontSize=15;input.Foreground=ColorOf("#FFF8F8F8");input.Background=Brushes.Transparent;input.CaretBrush=Brushes.White;
        input.BorderThickness=new Thickness(0);input.Padding=new Thickness(0);input.VerticalContentAlignment=VerticalAlignment.Center;
        input.MaxLength=110;AutomationProperties.SetName(input,"Command");
        placeholder.Text="Type an app name\u2026";placeholder.Foreground=ColorOf("#FFC8C8C8");placeholder.FontSize=15;
        placeholder.VerticalAlignment=VerticalAlignment.Center;placeholder.Margin=new Thickness(2,0,0,0);placeholder.IsHitTestVisible=false;
        editor.Children.Add(input);editor.Children.Add(placeholder);row.Children.Add(editor);
        var dot=new Ellipse{Width=9,Height=9,Fill=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center};
        var submit=Wrap(dot,"Run command");submit.Height=40;submit.ToolTip="Run command";submit.Click+=delegate{Submit();};
        Grid.SetColumn(submit,1);row.Children.Add(submit);main.Child=row;root.Children.Add(main);

        suggestion=Surface(9,"#EC303030","#E6222222");suggestion.Margin=new Thickness(0,6,0,0);suggestion.Visibility=Visibility.Collapsed;
        var resultContent=new StackPanel{Margin=new Thickness(8,5,8,4)};
        UseCompactScroll(resultScroll);
        resultScroll.Content=resultRows;resultScroll.MaxHeight=145;resultScroll.CanContentScroll=false;resultScroll.Focusable=false;
        resultScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        resultScroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        resultContent.Children.Add(resultScroll);
        var footer=new DockPanel{Margin=new Thickness(3,3,3,0)};
        moreLabel.Text="Show all";moreLabel.FontSize=11;moreLabel.Foreground=ColorOf("#FFE9E9E9");
        var footerBox=Box(moreLabel,5,"#14FFFFFF");footerBox.Padding=new Thickness(7,3,7,3);
        moreButton=Wrap(footerBox,"Show all");moreButton.Click+=delegate{ToggleAll();};
        DockPanel.SetDock(moreButton,Dock.Right);footer.Children.Add(moreButton);
        var keyHint=Label("\u2191\u2193 Select  \u00b7  Tab Complete",10,"#FFBFBFBF");
        footer.Children.Add(keyHint);resultContent.Children.Add(footer);
        suggestion.Child=resultContent;root.Children.Add(suggestion);
        var cards=new Grid{Margin=new Thickness(0,9,0,0)};
        cards.ColumnDefinitions.Add(new ColumnDefinition());cards.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(9)});cards.ColumnDefinitions.Add(new ColumnDefinition());
        var left=Card("Recent",recent);var right=Card("Quick Access",frequent);
        Grid.SetColumn(left,0);Grid.SetColumn(right,2);cards.Children.Add(left);cards.Children.Add(right);root.Children.Add(cards);
        bodyRoot=root;root.RenderTransform=slide;Content=root;
        input.TextChanged+=delegate{
            if(!pickingHistory){historyIndex=-1;draft="";}
            if(!usingOption){selectedOption=0;movedSelection=false;resultScroll.ScrollToTop();}
            RefreshHint();
        };
        PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.Escape){e.Handled=true;Hide();}
            else if(e.Key==Key.Enter){e.Handled=true;Submit();}
            else if(e.Key==Key.Tab&&options.Count>0&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;Complete();}
            else if(e.Key==Key.Down&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;ToggleAll();}
            else if(e.Key==Key.Up&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;if(options.Count>0&&!pickingHistory&&historyIndex<0)MoveOption(-1);else StepHistory(1);}
            else if(e.Key==Key.Down&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;if(options.Count>0&&!pickingHistory&&historyIndex<0)MoveOption(1);else StepHistory(-1);}
        };
        var menu=new Forms.ContextMenuStrip();menu.Items.Add("Show RunBar",null,delegate{Reveal();});
        menu.Items.Add("Exit",null,delegate{closing=true;Close();});
        try{ownIcon=new System.Drawing.Icon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RunBar.ico"),16,16);}
        catch(IOException){}
        tray.Icon=ownIcon??System.Drawing.SystemIcons.Application;tray.ContextMenuStrip=menu;tray.Text="RunBar";tray.Visible=!preview;
        tray.DoubleClick+=delegate{Reveal();};
        SourceInitialized+=delegate{
            native=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);if(native==null)throw new InvalidOperationException("Window source unavailable");native.AddHook(Hook);
            if(RegisterHotKey(native.Handle,HotkeyId,0x4002,(uint)Forms.Keys.OemCloseBrackets)){registered=true;hotkey="Ctrl+]";}
            if(!registered)foreach(var k in new[]{Forms.Keys.J,Forms.Keys.F11,Forms.Keys.F10}){
                if(RegisterHotKey(native.Handle,HotkeyId,0x4003,(uint)k)){registered=true;hotkey="Ctrl+Alt+"+k;break;}
            }
            tray.Text="RunBar | "+hotkey;
        };
        IsVisibleChanged+=delegate{if(!IsVisible)StopFocusReturn();};
        Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){if(!closing){e.Cancel=true;Hide();}};
        Closed+=delegate{if(registered&&native!=null)UnregisterHotKey(native.Handle,HotkeyId);tray.Dispose();if(ownIcon!=null)ownIcon.Dispose();Application.Current.Shutdown();};
    }
    // Scope this template to these vertical viewers rather than changing Windows or WPF defaults.
    static readonly Style CompactScrollbar=(Style)System.Windows.Markup.XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ScrollBar}'>
  <Setter Property='Width' Value='9'/>
  <Setter Property='MinWidth' Value='9'/>
  <Setter Property='Margin' Value='3,0,0,0'/>
  <Setter Property='Focusable' Value='False'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='{x:Type ScrollBar}'>
        <Grid Background='Transparent'>
          <Border Width='3' CornerRadius='1.5' Background='#18FFFFFF' IsHitTestVisible='False'/>
          <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
            <Track.Resources>
              <Style TargetType='{x:Type RepeatButton}'>
                <Setter Property='Focusable' Value='False'/>
                <Setter Property='Template'>
                  <Setter.Value>
                    <ControlTemplate TargetType='{x:Type RepeatButton}'><Border Background='Transparent'/></ControlTemplate>
                  </Setter.Value>
                </Setter>
              </Style>
            </Track.Resources>
            <Track.DecreaseRepeatButton><RepeatButton Command='{x:Static ScrollBar.PageUpCommand}'/></Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton><RepeatButton Command='{x:Static ScrollBar.PageDownCommand}'/></Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb MinHeight='18' Cursor='Hand'>
                <Thumb.Template>
                  <ControlTemplate TargetType='{x:Type Thumb}'>
                    <Grid Background='Transparent'>
                      <Border x:Name='Grip' Width='4' CornerRadius='2' Background='#64FFFFFF'/>
                    </Grid>
                    <ControlTemplate.Triggers>
                      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Grip' Property='Background' Value='#A6FFFFFF'/><Setter TargetName='Grip' Property='Width' Value='5'/></Trigger>
                      <Trigger Property='IsDragging' Value='True'><Setter TargetName='Grip' Property='Background' Value='#D4FFFFFF'/><Setter TargetName='Grip' Property='Width' Value='5'/></Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
    static void UseCompactScroll(ScrollViewer viewer){
        viewer.Resources[typeof(ScrollBar)]=CompactScrollbar;
    }
    Border Card(string title,StackPanel body){
        var b=Surface(10,"#E5303030","#DF1B1B1B");
        b.Padding=new Thickness(9,7,9,6);b.MinHeight=57;
        var box=new StackPanel();
        var caption=Label(title,12,"#FFE7E7E7");caption.FontWeight=FontWeights.SemiBold;caption.Margin=new Thickness(3,0,0,6);
                var scroll=new ScrollViewer{Content=body,MaxHeight=101,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,Focusable=false};
        UseCompactScroll(scroll);
        box.Children.Add(caption);box.Children.Add(scroll);b.Child=box;return b;
    }
    void Fill(StackPanel panel,List<History.Entry> entries,bool top){
        panel.Children.Clear();
        if(entries.Count==0){
            var empty=Label(top?"Most-used commands will appear here.":"No commands run yet.",12,"#FFC7C7C7");
            empty.Margin=new Thickness(3,4,0,6);panel.Children.Add(empty);return;
        }
        foreach(var e in entries){
            string alias=e.Name;
            var item=new DockPanel{Margin=new Thickness(8,0,8,0)};
            if(top){var count=Label(e.Count>0?e.Count.ToString(CultureInfo.InvariantCulture):"Suggested",10,"#FFC3C3C3");DockPanel.SetDock(count,Dock.Right);item.Children.Add(count);}
            var label=Label(alias,12,"#FFF4F4F4");label.FontFamily=UiFont;item.Children.Add(label);
            var tile=Box(item,8,"#15FFFFFF");tile.Height=22;tile.Margin=new Thickness(0,0,0,3);
            var b=Wrap(tile,alias);b.MouseEnter+=delegate{tile.Background=ColorOf("#33FFFFFF");};b.MouseLeave+=delegate{tile.Background=ColorOf("#15FFFFFF");};
            b.Click+=delegate{Execute(alias);};panel.Children.Add(b);
        }
    }
    public void RenderPreview(string output){
        Fill(recent,new List<History.Entry>{new History.Entry{Name="chatgpt"},new History.Entry{Name="hermes"},new History.Entry{Name="vscode"},new History.Entry{Name="1c"}},false);
        Fill(frequent,new List<History.Entry>{new History.Entry{Name="vscode",Count=12},new History.Entry{Name="hermes",Count=9},new History.Entry{Name="chatgpt",Count=6},new History.Entry{Name="terminal",Count=3}},true);
        input.Text="herm";
        var available=new Size(Width,500);
        bodyRoot.Measure(available);
        var size=new Size(Width,bodyRoot.DesiredSize.Height);
        bodyRoot.Arrange(new Rect(size));bodyRoot.UpdateLayout();
        var render=new DrawingVisual();
        using(var d=render.RenderOpen()){
            d.DrawRectangle(new LinearGradientBrush(Color.FromRgb(28,28,28),Color.FromRgb(10,10,10),70), null, new Rect(0,0,Width+56,size.Height+48));
            d.DrawRectangle(new VisualBrush(bodyRoot){Stretch=Stretch.Fill}, null, new Rect(28,24,Width,size.Height));
        }
        var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling((Width+56)*2),(int)Math.Ceiling((size.Height+48)*2),192,192,PixelFormats.Pbgra32);
        bmp.Render(render);
        var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using(var stream=File.Create(output))encoder.Save(stream);
    }
    void StepHistory(int delta){
        if(historyIndex<0){
            if(delta<0)return;
            scrollHistory=History.LastCommands();
            if(scrollHistory.Count==0)return;
            draft=input.Text;
        }
        historyIndex=Math.Max(-1,Math.Min(scrollHistory.Count-1,historyIndex+delta));
        pickingHistory=true;
        try{input.Text=historyIndex<0?draft:scrollHistory[historyIndex];input.CaretIndex=input.Text.Length;}
        finally{pickingHistory=false;}
    }
    static DoubleAnimation Motion(double from,double to,int ms){
        return new DoubleAnimation(from,to,new Duration(TimeSpan.FromMilliseconds(ms))) {
            EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
        };
    }
    void AnimateEntry(){
        if(!SystemParameters.ClientAreaAnimation)return;
        bodyRoot.BeginAnimation(UIElement.OpacityProperty,Motion(0.45,1,120));
        slide.BeginAnimation(TranslateTransform.YProperty,Motion(-4,0,135));
    }
    void Highlight(){
        for(int i=0;i<rowTiles.Count;i++)rowTiles[i].Background=ColorOf(i==selectedOption?"#41FFFFFF":"#10FFFFFF");
    }
    void ToggleAll(){
        expandedOptions=!expandedOptions;selectedOption=0;movedSelection=false;resultScroll.ScrollToTop();RefreshHint();input.Focus();
    }
    void MoveOption(int delta){
        if(options.Count==0)return;
        if(!movedSelection&&delta<0)selectedOption=options.Count-1;
        else selectedOption=(selectedOption+delta+options.Count)%options.Count;
        movedSelection=true;Highlight();rowTiles[selectedOption].BringIntoView();
    }
    void RefreshHint(){
        placeholder.Text="Type an app name\u2026";placeholder.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        bool wasShown=suggestion.Visibility==Visibility.Visible;
        options=History.Suggestions(input.Text,expandedOptions);
        selectedOption=Math.Min(selectedOption,Math.Max(0,options.Count-1));
        resultRows.Children.Clear();rowTiles.Clear();
        for(int i=0;i<options.Count;i++){
            int index=i;
            var text=Label(options[i],12,"#FFF3F3F3");text.Margin=new Thickness(8,0,8,0);
            var tile=Box(text,5,"#10FFFFFF");tile.Height=22;tile.Margin=new Thickness(0,0,0,2);
            var pick=Wrap(tile,options[i]);
            pick.Click+=delegate{selectedOption=index;Complete();input.Focus();};
            rowTiles.Add(tile);resultRows.Children.Add(pick);
        }
        if(options.Count==0&&input.Text.Trim().Length>0){
            var empty=Label("No matching apps",11,"#FFBFBFBF");empty.Margin=new Thickness(6,3,4,3);
            resultRows.Children.Add(empty);
        }
        resultScroll.MaxHeight=expandedOptions?216:145;
        moreLabel.Text=expandedOptions?"Show less":"Show all";
        AutomationProperties.SetName(moreButton,moreLabel.Text);
        Highlight();
        suggestion.Visibility=(input.Text.Trim().Length>0||expandedOptions)?Visibility.Visible:Visibility.Collapsed;
        if(suggestion.Visibility==Visibility.Visible&&!wasShown&&SystemParameters.ClientAreaAnimation)suggestion.BeginAnimation(UIElement.OpacityProperty,Motion(0.45,1,100));
    }
    void Complete(){
        if(options.Count==0)return;
        string choice=options[selectedOption];
        usingOption=true;
        try{expandedOptions=false;input.Text=choice;input.CaretIndex=input.Text.Length;selectedOption=0;movedSelection=false;}
        finally{usingOption=false;}
        RefreshHint();
    }
    void Submit(){
        string raw=movedSelection&&options.Count>0?options[selectedOption]:input.Text.Trim();
        if(raw.Equals("exit",StringComparison.OrdinalIgnoreCase)){Hide();return;}
        if(raw.Equals("shutdown",StringComparison.OrdinalIgnoreCase)){Execute("shutdown");return;}
        string name;if(!Commands.Parse(raw,out name)){Status("Try hermes or list.");return;}Execute(name);
    }
    void Execute(string name){
        if(name.Equals("exit",StringComparison.OrdinalIgnoreCase)){Hide();return;}
        if(name.Equals("shutdown",StringComparison.OrdinalIgnoreCase)){
            var choice=MessageBox.Show(this,"Save your work first. Shut down this PC now?", "Shut down PC", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if(choice!=MessageBoxResult.Yes){Status("Shutdown cancelled.");return;}
            string error;if(!Commands.PowerOff(out error)){Status(error);return;}Hide();return;
        }
        if(String.IsNullOrEmpty(name)||name.Equals("list",StringComparison.OrdinalIgnoreCase)){
            MessageBox.Show(this,"Commands: "+Commands.Names+"\n\nshutdown  —  turn off the PC after confirmation\nexit  —  hide RunBar","RunBar commands",MessageBoxButton.OK,MessageBoxImage.None);
            Status("Type an app name\u2026");return;
        }
        uint stamp=InputStamp();bool keep=IsActive;
        string msg;bool ok=Commands.Execute(name,false,out msg,keep);
        if(!ok||msg.Length!=0){Status(msg);return;}
        historyIndex=-1;draft="";expandedOptions=false;movedSelection=false;input.Clear();RefreshHint();
        var updated=History.Read();Fill(recent,History.Order(updated,false),false);Fill(frequent,History.Quick(updated),true);if(keep)KeepInputFocus(stamp);
    }
    void Status(string message){
        input.Clear();placeholder.Text=message;placeholder.Visibility=Visibility.Visible;input.Focus();
    }
    IntPtr Hook(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled){
        if(msg==WmHotkey&&wParam.ToInt32()==HotkeyId){handled=true;if(IsVisible)Hide();else Reveal();}return IntPtr.Zero;
    }
    void RefreshApps(){AppCatalog.Queue(delegate{if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(RefreshHint));});}
    public void Arm(){RefreshApps();
        var h=new WindowInteropHelper(this).EnsureHandle();
    }
    public void Reveal(){RefreshApps();
        var e=History.Read();
        Fill(recent,History.Order(e,false),false);Fill(frequent,History.Quick(e),true);
        historyIndex=-1;draft="";expandedOptions=false;movedSelection=false;input.Clear();RefreshHint();
        Show();Top=SystemParameters.WorkArea.Top+42;
        Left=SystemParameters.WorkArea.Left+(SystemParameters.WorkArea.Width-Width)/2;
        Activate();if(native!=null){
            SetForegroundWindow(native.Handle);
        }
        AnimateEntry();Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate{input.Focus();Keyboard.Focus(input);}));
    }
}

static class Gui {
    [STAThread] public static void Main(string[] args){
        if(args.Length==2&&args[0]=="--render-preview"){
            var previewApp=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var preview=new Palette(true);
            try{preview.RenderPreview(args[1]);}finally{preview.Close();previewApp.Shutdown();}
            return;
        }
        bool background=Array.IndexOf(args,"--background")>=0;
        bool owner;
        using(var mutex=new Mutex(true,@"Local\RunBar.Public.Instance." + Environment.UserName + "",out owner))
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\RunBar.Public.Reveal." + Environment.UserName + "")){
            if(!owner){if(!background)signal.Set();return;}
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};var ui=new Palette();app.MainWindow=ui;
            var listener=ThreadPool.RegisterWaitForSingleObject(signal,delegate{ui.Dispatcher.BeginInvoke(new Action(ui.Reveal));},null,-1,false);
            try{app.Startup+=delegate{if(background)ui.Arm();else ui.Reveal();};app.Run();}catch(Exception){MessageBox.Show("RunBar could not start.","RunBar",MessageBoxButton.OK,MessageBoxImage.Error);}finally{listener.Unregister(null);}
        }
    }
}
