using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;


static class WindowFit {
  [StructLayout(LayoutKind.Sequential)]
  internal struct Box {
    public int l,t,r,b;
    internal int Width {get{return r-l;}}
    internal int Height {get{return b-t;}}
    internal bool Same(Box o){return l==o.l&&t==o.t&&r==o.r&&b==o.b;}
    public override string ToString(){return l+","+t+" "+Width+"x"+Height;}
  }
  delegate bool Callback(IntPtr h,IntPtr arg);
  [DllImport("user32.dll")] static extern bool EnumWindows(Callback cb,IntPtr arg);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] internal static extern bool IsZoomed(IntPtr h);
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint command);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
  [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
  [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h,out Box b);
  [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr value);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out Box rect,int bytes);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out int value,int bytes);
  internal static IntPtr Find(out Box box) {
    var ids=new System.Collections.Generic.HashSet<uint>();
    int session=Process.GetCurrentProcess().SessionId;
    foreach(string name in new[]{"ChatGPT","Codex"})
      foreach(var p in Process.GetProcessesByName(name))
        using(p) try {if(p.SessionId==session)ids.Add((uint)p.Id);}catch{}
    Box selected=new Box();IntPtr best=IntPtr.Zero;
    if(ids.Count>0) EnumWindows((h,arg)=>{
      uint pid;GetWindowThreadProcessId(h,out pid);
      if(!ids.Contains(pid)||!IsWindowVisible(h)||IsIconic(h)||GetWindow(h,4)!=IntPtr.Zero||GetWindowTextLength(h)<3)return true;
      int cloaked;
      if(DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked!=0)return true;
      Box b;
      if(DwmGetWindowAttribute(h,9,out b,16)!=0 && !GetWindowRect(h,out b))return true;
      if(b.Width<380||b.Height<300)return true;
      selected=b;best=h;
      return false; // frontmost eligible client window
    },IntPtr.Zero);
    box=selected;return best;
  }

  [DllImport("user32.dll")] static extern IntPtr MonitorFromRect(ref Box b,uint flags);
  [StructLayout(LayoutKind.Sequential)]
  struct MonitorInfo { public int size; public Box monitor,work; public int flags; }
  [DllImport("user32.dll",CharSet=CharSet.Auto)] static extern bool GetMonitorInfo(IntPtr m,ref MonitorInfo b);
  static string CacheFile {get{return Path.Combine(Boot.Root,"last-stable-window.txt");}}
  internal static bool ReadCache(out Box b,out bool max) {
    b=new Box();max=false;
    try {
      string[] tokens=File.ReadAllText(CacheFile).Split(',');
      if(tokens.Length!=5)return false;
      b.l=int.Parse(tokens[0],CultureInfo.InvariantCulture); b.t=int.Parse(tokens[1],CultureInfo.InvariantCulture);
      b.r=int.Parse(tokens[2],CultureInfo.InvariantCulture); b.b=int.Parse(tokens[3],CultureInfo.InvariantCulture);
      max=tokens[4]=="1";
      IntPtr monitor=MonitorFromRect(ref b,0);
      var m=new MonitorInfo{size=40};
      if(monitor==IntPtr.Zero||!GetMonitorInfo(monitor,ref m)||b.Width<380||b.Height<300)return false;
      return b.l>=m.monitor.l-8&&b.t>=m.monitor.t-8&&b.r<=m.monitor.r+8&&b.b<=m.monitor.b+8;
    } catch { return false; }
  }
  internal static void SaveCache(Box b,bool max) {
    try {
      string value=string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4}",b.l,b.t,b.r,b.b,max?1:0);
      if(File.Exists(CacheFile)&&File.ReadAllText(CacheFile)==value)return;
      File.WriteAllText(CacheFile,value);
    } catch {}
  }
  internal sealed class Handoff {
    IntPtr handle;
    Box last;
    double since;
    int samples;
    internal void Observe(IntPtr active,Box rect,double t){
      if(active==IntPtr.Zero||active!=handle||!last.Same(rect)){
        since=t;samples=active==IntPtr.Zero?0:1;last=rect;handle=active;return;
      }
      samples++;
    }
    internal bool Stable(double t){return handle!=IntPtr.Zero&&samples>=4&&t-since>=.34;}
    internal static bool Check(){
      var g=new Handoff();
      var a=new Box{l=0,t=0,r=800,b=600};var b=new Box{l=0,t=0,r=1000,b=750};
      IntPtr id=new IntPtr(1),two=new IntPtr(2);
      g.Observe(id,a,0);g.Observe(id,a,.12);g.Observe(id,b,.22);g.Observe(id,b,.34);g.Observe(id,b,.46);
      if(g.Stable(.55))return false;
      g.Observe(id,b,.58);if(!g.Stable(.60))return false;
      g.Observe(two,b,.61);if(g.Stable(.70))return false;
      g.Observe(IntPtr.Zero,b,.72);return !g.Stable(2);
    }
  }

  internal static bool Align(IntPtr h,Box b) {
    if(h==IntPtr.Zero)return false;
    Box old;if(GetWindowRect(h,out old)&&old.Same(b))return true;
    return SetWindowPos(h,IntPtr.Zero,b.l,b.t,b.Width,b.Height,0x0014);
  }
}

static class Boot {
  [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IActivationManager {
    [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string id,[MarshalAs(UnmanagedType.LPWStr)] string arguments,uint options,out uint pid);
  }
  internal const string AppId = "OpenAI.Codex_2p2nqsd0c76g0!App";
  internal const double Duration = 3.20;
  internal static string Root = AppDomain.CurrentDomain.BaseDirectory;
  [STAThread] static int Main(string[] args) {
    try {
      try { WindowFit.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
      if(args.Length==1 && (args[0]=="--test-handoff"||args[0]=="--seed-fit")) {
        if(!WindowFit.Handoff.Check())return 3;
        if(args[0]=="--seed-fit") {
          WindowFit.Box found;
          var handle=WindowFit.Find(out found);
          if(handle!=IntPtr.Zero)WindowFit.SaveCache(found,WindowFit.IsZoomed(handle));
        }
        return 0;
      }
      bool exporting=Array.FindIndex(args,a=>a.StartsWith("--export",StringComparison.Ordinal))>=0;
      if(args.Length==1 && args[0]=="--probe-fit") {
        WindowFit.Box found; var handle=WindowFit.Find(out found);
        File.WriteAllText(Path.Combine(Root,"window-fit.log"),handle==IntPtr.Zero?"no visible client":found.ToString());
        return handle==IntPtr.Zero?2:0;
      }
      bool first;
      using(var once=new System.Threading.Mutex(true,@"Local\CodexSilverBootSplash",out first)){
      if(!first && !exporting)return 0;
      var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
      var panel = new BootPanel();
      if (args.Length == 1 && (args[0] == "--export" || args[0] == "--export-motion" || args[0] == "--export-eye")) {
        bool eye = args[0] == "--export-eye";
        bool motion = args[0] == "--export-motion";
        string output = Path.Combine(Root,"preview",eye?"eye-frames":motion?"frames":"");
        Directory.CreateDirectory(output);
        int width=eye?580:motion?960:1440,height=eye?524:motion?540:810;
        var shots=new[]{.36,.94,1.76,2.64};
        int count=eye?54:motion?(int)(Duration*30):shots.Length;
        for(int i=0;i<count;i++){
          double t=eye?1.02+i/30.0:motion?i/30.0:shots[i];
          panel.Time=t;
          var visual=new DrawingVisual();
          using(var drawing=visual.RenderOpen()) {
            if(eye) { if(panel.HasPortrait) panel.DrawSilverPortrait(drawing,new Rect(0,0,width,height),t); else panel.DrawOptics(drawing,new Rect(0,0,width,height),t); }
            else panel.DrawFrame(drawing,width,height);
          }
          var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
          bitmap.Render(visual);
          var encoder=new PngBitmapEncoder();
          encoder.Frames.Add(BitmapFrame.Create(bitmap));
          string name=(eye||motion)?i.ToString("000",CultureInfo.InvariantCulture):t.ToString("0.00",CultureInfo.InvariantCulture);
          using(var file=File.Create(Path.Combine(output,name+".png"))) encoder.Save(file);
        }
        return 0;
      }
      bool preview = Array.IndexOf(args,"--preview")>=0;
      bool verify = Array.IndexOf(args,"--verify-preview")>=0 || Array.IndexOf(args,"--verify-launch")>=0;
      bool real = Array.IndexOf(args,"--verify-launch")>=0 || (!preview && !verify);
      var screen = SystemParameters.WorkArea;
      double h=Math.Min(800,screen.Height*.88), w=Math.Min(h*4/3,screen.Width*.90);
      var window = new Window {
        Title = "Codex Silver Boot",Width=w,Height=h,
        WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
        WindowStartupLocation=WindowStartupLocation.CenterScreen,Topmost=true,AllowsTransparency=true,
        Background=Brushes.Transparent,Content=panel,UseLayoutRounding=true
      };
      // Place once before the first painted frame. Do not chase a zooming client.
      WindowFit.Box anchor; IntPtr initial=WindowFit.Find(out anchor);
      bool max=false;
      bool anchored=false;
      string anchorKind="fallback";
      if(initial!=IntPtr.Zero) {
        max=WindowFit.IsZoomed(initial);anchorKind="live";
      } else if(WindowFit.ReadCache(out anchor,out max)) anchorKind="last-stable";
      string anchorLog=null;
      IntPtr splashHandle=IntPtr.Zero;
      WindowFit.Box firstPaintBox=new WindowFit.Box();
      bool moved=false;
      double nextAudit=0;
      window.SourceInitialized += (o,e)=>{
        IntPtr hwnd=new WindowInteropHelper(window).Handle; splashHandle=hwnd;
        if(anchorKind!="fallback") {
          anchored=WindowFit.Align(hwnd,anchor);
          panel.Corner=max?0:8;
          WindowFit.Box bounds;
          WindowFit.GetWindowRect(hwnd,out bounds);
          anchorLog="anchor "+anchorKind+" desired "+anchor+" actual "+bounds+" matched="+anchor.Same(bounds);
        } else anchorLog="anchor fallback centered";
      };
      var tracker=new WindowFit.Handoff();
      double nextSample=0,fadeStart=-1;
      WindowFit.Box lastVisible=new WindowFit.Box();
      IntPtr visible=IntPtr.Zero;
      var timer = new DispatcherTimer(DispatcherPriority.Render);
      var sw = new Stopwatch();
      bool done=false;
      bool entered=false;
      int frames=0;
      Action<string> log = msg => {
        if (verify) File.AppendAllText(Path.Combine(Root,"verification.log"),msg+Environment.NewLine);
      };
      Action close = () => { if (!done) { done=true; timer.Stop(); window.Close(); } };
      window.PreviewKeyDown += (o,e) => { if(e.Key==Key.Escape){e.Handled=true;log("escape");close();} };
      window.Closed += (o,e) => { timer.Stop(); log("closed ms="+sw.ElapsedMilliseconds+" frames="+frames); };
      timer.Interval=TimeSpan.FromMilliseconds(16);
      timer.Tick += (o,e) => {
        double t=sw.Elapsed.TotalSeconds;
        if(verify && t>=nextAudit){
          WindowFit.Box actual;
          if(WindowFit.GetWindowRect(splashHandle,out actual) && !actual.Same(firstPaintBox))moved=true;
          nextAudit=t+.08;
        }
        if(real && t>=nextSample && fadeStart<0){
          visible=WindowFit.Find(out lastVisible);
          tracker.Observe(visible,lastVisible,t);
          nextSample=t+.115;
        }
        if(fadeStart<0 && t>=2.79 && (!real || tracker.Stable(t) || t>=3.64)){
          fadeStart=t;
          if(real && tracker.Stable(t))WindowFit.SaveCache(lastVisible,WindowFit.IsZoomed(visible));
          log("handoff t="+t.ToString("0.00",CultureInfo.InvariantCulture)+" stable="+tracker.Stable(t)+" anchorMoved="+moved);
        }
        if(fadeStart>=0 && (real||anchored)) window.Opacity=Math.Max(0,1-(t-fadeStart)/.405);
        panel.Time=Math.Min(t,Duration);frames++;panel.InvalidateVisual();
        if(fadeStart>=0 && t-fadeStart>=.41)close();
      };
      window.ContentRendered += (o,e) => {
        if (entered) return;
        entered=true;WindowFit.GetWindowRect(splashHandle,out firstPaintBox);log(anchorLog);log("first paint bounds "+firstPaintBox);sw.Start();timer.Start();
        log("shown portrait="+panel.HasPortrait+" size="+window.ActualWidth+"x"+window.ActualHeight);
        if (real) window.Dispatcher.BeginInvoke(new Action(() => {
          try {
            var activator=(IActivationManager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")));
            uint pid;
            try {
              int hr=activator.ActivateApplication(AppId,null,0,out pid);
              Marshal.ThrowExceptionForHR(hr);
              log("activation ok pid="+pid);
            } finally { Marshal.ReleaseComObject(activator); }
          } catch (Exception error) {
            close();
            MessageBox.Show("Codex 启动失败："+error.Message,"Codex 启动动画");
          }
        }),DispatcherPriority.Background);
      };
      app.Run(window); return 0; }
    } catch(Exception e) {
      try { File.WriteAllText(Path.Combine(Root,"last-error.log"),e.ToString()); } catch {}
      if(Array.FindIndex(args,a=>a.StartsWith("--export",StringComparison.Ordinal))<0) MessageBox.Show(e.Message,"Codex 启动动画");
      return 1;
    }
  }
}

sealed class BootPanel : FrameworkElement {
  const double W=1440, H=810;
  static readonly Typeface Sans=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
  static readonly Typeface Bold=new Typeface(new FontFamily("Segoe UI Semibold"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
  static readonly Typeface Mono=new Typeface(new FontFamily("Consolas"),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
  static readonly Typeface Cjk=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
  readonly BitmapImage portrait;
  readonly BitmapImage closedEyes;
  readonly bool silverPortrait;
  static BitmapImage LoadAsset(string p) {
    var bmp=new BitmapImage();
    using(var file=File.OpenRead(p)) {
      bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.StreamSource=file;bmp.EndInit();
    }
    bmp.Freeze();return bmp;
  }
  public bool HasPortrait {get{return portrait!=null;}}
  public double Time;
  public double Corner=8;
  public BootPanel() {
    RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
    string awake=Path.Combine(Boot.Root,"assets","GPT-silver-awake.jpg");
    string sleeping=Path.Combine(Boot.Root,"assets","GPT-silver-closed-eyes.jpg");
    try { if(File.Exists(awake)){portrait=LoadAsset(awake);silverPortrait=true;} } catch { }
    if(!silverPortrait) {
      string original=Path.Combine(Boot.Root,"assets","GPT-portrait.jpg");
      if(File.Exists(original))portrait=LoadAsset(original);
    }
    if(silverPortrait&&File.Exists(sleeping)){try{closedEyes=LoadAsset(sleeping);}catch {}}
  }
  static SolidColorBrush B(string h) {
    var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+h)); b.Freeze();return b;
  }
  static LinearGradientBrush G(string a,string b,double x,double y) {
    var g=new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#"+a),(Color)ColorConverter.ConvertFromString("#"+b),new Point(0,0),new Point(x,y));g.Freeze();return g;
  }
  static Brush Milk=G("FDFDFE","DCE2E9",1,1), Ink=B("232E3B"), Dim=B("546374"), Faint=B("94A0AE"),
    White=B("FFFFFF"), Steel=B("BBC7D5"), Edge=B("C4CED8"), Dark=B("10141C"), Lilac=B("857EA7"),
    Clear=B("00FFFFFF"), SoftWhite=B("99FFFFFF");
  static double Clamp(double x){return Math.Max(0,Math.Min(1,x));}
  static double E(double x){x=Clamp(x);return x*x*(3-2*x);}
  static double P(double t,double a,double b){return E((t-a)/(b-a));}
  static void Line(DrawingContext d,double x,double y,double xx,double yy,Brush b,double width){
    d.DrawLine(new Pen(b,width),new Point(x,y),new Point(xx,yy));
  }
  static void Box(DrawingContext d,double x,double y,double w,double h,Brush b){
    d.DrawRectangle(b,null,new Rect(x,y,w,h));
  }
  double Label(DrawingContext d,string s,double x,double y,double size,Brush brush,Typeface face){
    var f=new FormattedText(s,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,face,size,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip);
    d.DrawText(f,new Point(x,y));return f.WidthIncludingTrailingWhitespace;
  }
  void Spaced(DrawingContext d,string s,double x,double y,double size,double tracking,Brush brush,Typeface face){
    foreach(char c in s) x+=Label(d,c.ToString(),x,y,size,brush,face)+tracking;
  }
  static void Glyph(DrawingContext d,double x,double y,double u,Brush b) {
    Line(d,x,y,x+u*.36,y-u*.37,b,u*.095);
    Line(d,x,y,x+u*.36,y+u*.37,b,u*.095);
    Line(d,x+u,y,x+u*.64,y-u*.37,b,u*.095);
    Line(d,x+u,y,x+u*.64,y+u*.37,b,u*.095);
    Line(d,x+u*.44,y+u*.28,x+u*.56,y-u*.28,b,u*.07);
  }
  protected override void OnRender(DrawingContext d) {
    d.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),Corner,Corner));
    DrawFrame(d,ActualWidth,ActualHeight);
    d.Pop();
  }
  internal void DrawFrame(DrawingContext d,double width,double height) {
    double t=Time;
    Box(d,0,0,width,height,Dark);
    double s=Math.Min(width/W,height/H);
    if(s<=0)return;
    double canvasW=width/s,canvasH=height/s;
    double left=(canvasW-W)*.5,extra=canvasH-H;
    d.PushTransform(new TranslateTransform(left*s,0));
    d.PushTransform(new ScaleTransform(s,s));
    d.PushClip(new RectangleGeometry(new Rect(-left,0,canvasW,canvasH)));
    Box(d,-left,0,canvasW,canvasH,Dark);
    d.PushOpacity(P(t,.03,.22)*(1-P(t,.63,.87)));
    d.PushTransform(new TranslateTransform(0,extra*.5));
    Glyph(d,692,369,56,White);
    Spaced(d,"C O D E X",663,420,16,3,White,Mono);
    Line(d,652,461,788,461,Faint,.7);
    Line(d,652,461,652+136*P(t,.09,.65),461,White,1.6);
    d.Pop();
    d.Pop();
    double reveal=P(t,.48,.96)*canvasW;
    if(reveal>0){
      d.PushClip(new RectangleGeometry(new Rect(-left,0,reveal,canvasH)));
      DrawTerminal(d,t,left,canvasW,canvasH);
      d.Pop();
      if(reveal<canvasW-1){
        Box(d,-left+Math.Max(0,reveal-48),0,48,canvasH,G("00FFFFFF","B2FFFFFF",1,0));
        Line(d,reveal-left,0,reveal-left,canvasH,White,2.3);
      }
    }

    d.Pop();d.Pop();d.Pop();
  }

  internal void DrawSilverPortrait(DrawingContext d,Rect v,double t) {
    double dy=v.Height, dx=v.Width;
    double reveal=P(t,1.00,1.64);
    d.PushClip(new RectangleGeometry(v));
    Box(d,v.X,v.Y,dx,dy,G("262A35","555367",1,1));
    if(reveal>.001) {
      d.PushClip(new RectangleGeometry(new Rect(v.X,v.Y,dx,dy*reveal)));
      double scale=Math.Max(dx/portrait.PixelWidth,dy/portrait.PixelHeight);
      double pw=portrait.PixelWidth*scale,ph=portrait.PixelHeight*scale;
      var picture=new Rect(v.X+(dx-pw)*.5,v.Y+(dy-ph)*.5,pw,ph);
      d.DrawImage(portrait,picture);
      if(closedEyes!=null) {
        double open=P(t,1.59,1.99);
        if(open<.999){
          // The AI-edited closed eyelids are blended locally, not as a full face cut.
          d.PushOpacity(1-open);
          var strip=new Rect(picture.X+picture.Width*.303,picture.Y+picture.Height*.384,picture.Width*.461,picture.Height*.133);
          var feather=new LinearGradientBrush(Colors.Transparent,Colors.White,new Point(0,0),new Point(0,1));
          feather.GradientStops.Clear();
          feather.GradientStops.Add(new GradientStop(Colors.Transparent,0));
          feather.GradientStops.Add(new GradientStop(Colors.White,.18));
          feather.GradientStops.Add(new GradientStop(Colors.White,.82));
          feather.GradientStops.Add(new GradientStop(Colors.Transparent,1));
          d.PushOpacityMask(feather);
          var softX=new LinearGradientBrush(Colors.Transparent,Colors.White,new Point(0,0),new Point(1,0));
          softX.GradientStops.Clear();
          softX.GradientStops.Add(new GradientStop(Colors.Transparent,0));
          softX.GradientStops.Add(new GradientStop(Colors.White,.083));
          softX.GradientStops.Add(new GradientStop(Colors.White,.918));
          softX.GradientStops.Add(new GradientStop(Colors.Transparent,1));
          d.PushOpacityMask(softX);
          d.DrawImage(closedEyes,strip);
          d.Pop();d.Pop();d.Pop();
        }
      }
      d.Pop();
      if(reveal<.999) {
        double yy=v.Y+dy*reveal,band=Math.Min(21,dy*reveal);
        Box(d,v.X,yy-band,dx,band,G("00FFFFFF","A1EEE7FF",0,1));
        Line(d,v.X,yy,v.Right,yy,White,1.8);
      }
    }
    double pulse=P(t,1.75,1.92)*(1-P(t,1.98,2.32));
    if(pulse>.001){
      d.PushOpacity(pulse*.68);
      double ey=v.Y+dy*.454, lx=v.X+dx*.145, rx=v.Right-dx*.145;
      var violet=B("C9B5FD");
      Line(d,lx,ey,lx+dx*.13,ey,violet,1.4);
      Line(d,rx-dx*.13,ey,rx,ey,violet,1.4);
      Line(d,lx,ey-8,lx,ey+8,violet,1.4); Line(d,rx,ey-8,rx,ey+8,violet,1.4);
      d.Pop();
    }
    d.Pop();
  }


  internal void DrawOptics(DrawingContext d,Rect v,double t) {
    double scan=P(t,1.00,1.65),wake=P(t,1.55,2.06);
    d.PushClip(new RectangleGeometry(v));
    Box(d,v.X,v.Y,v.Width,v.Height,G("161D27","343549",1,1));
    if(scan<=.001){d.Pop();return;}
    d.PushClip(new RectangleGeometry(new Rect(v.X,v.Y,v.Width,v.Height*scan)));
    double unit=Math.Min(v.Width,v.Height),cx=v.X+v.Width*.50,cy=v.Y+v.Height*.47;
    for(double x=v.X+24;x<v.Right;x+=24)Line(d,x,v.Y,x,v.Bottom,B("195E6A83"),.8);
    for(double y=v.Y+24;y<v.Bottom;y+=24)Line(d,v.X,y,v.Right,y,B("195E6A83"),.8);
    var soft=new RadialGradientBrush(B("7078659E").Color,B("0078659E").Color);
    d.DrawEllipse(soft,null,new Point(cx,cy),unit*.34,unit*.34);
    double r=unit*(.205+.025*(1-wake));var center=new Point(cx,cy);
    var metal=B("A8BACCDD");var thin=B("536C7992");var purple=B("D8BFC9FB");
    for(int i=0;i<3;i++)d.DrawEllipse(null,new Pen(i==2?metal:thin,i==2?1.7:1),center,r*(1+i*.16),r*(1+i*.16));
    for(int i=0;i<60;i++){
      double a=(i*6-90)*Math.PI/180,ra=r*1.43,rb=r*(i%5==0?1.57:1.50);
      Line(d,cx+ra*Math.Cos(a),cy+ra*Math.Sin(a),cx+rb*Math.Cos(a),cy+rb*Math.Sin(a),i%5==0?metal:thin,i%5==0?1.5:1);
    }
    double iris=r*.61*wake;
    if(iris>.2){
      d.DrawEllipse(new RadialGradientBrush(B("E8AD94F9").Color,B("0678659E").Color),null,center,iris*1.48,iris*1.48);
      d.DrawEllipse(null,new Pen(purple,1.7),center,iris,iris);
      d.DrawEllipse(null,new Pen(metal,1),center,iris*.73,iris*.73);
      d.DrawEllipse(B("151A27"),null,center,iris*.28,iris*.28);
      double angle=(35-60*wake)*Math.PI/180;
      Box(d,cx+Math.Cos(angle)*r*1.32-2,cy+Math.Sin(angle)*r*1.32-2,4,4,purple);
    }
    Label(d,"OPTICAL ARRAY  /  LOCAL DEMO",v.X+26,v.Y+25,13,Steel,Mono);
    Line(d,v.X+26,cy,cx-r*1.64,cy,thin,1);
    Line(d,cx+r*1.64,cy,v.Right-26,cy,thin,1);
    d.Pop();
    if(scan<.999) Line(d,v.X,v.Y+v.Height*scan,v.Right,v.Y+v.Height*scan,White,1.5);
    d.Pop();
  }

  void DrawTerminal(DrawingContext d,double t,double left,double canvasW,double canvasH){
    double extra=canvasH-H;
    Box(d,-left,0,canvasW,canvasH,Milk);
    for(int i=1;i<canvasW/48;i++)Line(d,48*i-left,0,48*i-left,canvasH,B("168599AD"),.65);
    for(int i=1;i<canvasH/48;i++)Line(d,-left,48*i,canvasW-left,48*i,B("168599AD"),.65);
    const double L=80,R=1360,TOP=115,SPLIT=742; double BOT=675+extra;
    Box(d,-left,0,canvasW,86,SoftWhite);
    Glyph(d,80,51,24,Ink);
    Spaced(d,"CODEX",124,34,25,3,Ink,Bold);
    Label(d,"/   SILVER TERMINAL",279,42,13,Dim,Mono);
    Label(d,"RND / 00-19",1263,43,14,Dim,Mono);
    Line(d,L,87,R,87,Faint,.85); Line(d,L,711+extra,R,711+extra,Faint,.85);
    Line(d,L,TOP,R,TOP,Edge,1);Line(d,L,BOT,R,BOT,Edge,1);
    Line(d,L,TOP,L,BOT,Edge,1);Line(d,R,TOP,R,BOT,Edge,1);Line(d,SPLIT,TOP,SPLIT,BOT,Faint,1);
    Box(d,L,TOP,658,560+extra,B("C1F6F8FB"));
    Label(d,"01 / STARTUP SEQUENCE",104,143,14,Dim,Mono);
    Label(d,"LOCAL SESSION",551,143,14,Dim,Mono);
    Line(d,104,177,712,177,Edge,1);
    d.PushTransform(new TranslateTransform(0,extra*.47));
    d.PushOpacity(P(t,.77,1.28));
    Spaced(d,"SYSTEM  /  INITIALIZATION",104,239,16,2,Dim,Mono);
    Label(d,"系统唤醒",101,273,68,Ink,Cjk);
    Spaced(d,"CODEX",103,352,51,8,Ink,Bold);
    d.Pop();
    string[] cn={"验证访问许可","正在身份认证","身份验证通过"};
    string[] en={"VERIFY ACCESS","AUTHENTICATING","IDENTITY VERIFIED"};
    for(int i=0;i<3;i++){
      double y=458+i*49,a=1.03+i*.29;
      d.PushOpacity(P(t,a,a+.28));
      Line(d,104,y,712,y,Edge,1);
      Box(d,105,y+16,6,6,i==2?Lilac:Ink);
      Label(d,"0"+(i+1),128,y+10,15,Dim,Mono);
      Label(d,cn[i],186,y+7,19,Ink,Cjk);
      Label(d,en[i],468,y+10,15,Dim,Mono);
      d.Pop();
    }
    d.Pop();
    // Portrait and vector rails have independent reveal timings.
    var viewport=new Rect(762,133,580,524+extra);
    Box(d,762,133,580,524+extra,G("E9EDF3","C9D0DB",1,1));
    for(int i=0;i<10;i++)Line(d,782+i*59,133,782+i*59,657+extra,B("32FFFFFF"),1);
    if(silverPortrait) DrawSilverPortrait(d,viewport,t);
    else if(portrait!=null){
      d.PushClip(new RectangleGeometry(viewport));
      double a=P(t,1.00,2.13);
      d.PushClip(new RectangleGeometry(new Rect(762,133,580,524*a)));
      d.PushOpacity(.96*P(t,1.01,1.52));
      Box(d,762,133,580,524,G("353B45","656C79",1,1));
      const double pw = 900;
      double ph=pw*portrait.PixelHeight/portrait.PixelWidth;
      double y=23+(1-a)*27;
      d.PushClip(new RectangleGeometry(new Rect(815,133,527,524)));
      d.DrawImage(portrait,new Rect(453,y,pw,ph));
      d.Pop();
      Box(d,762,133,142,524,G("E3E8EF","00E3E8EF",1,0));
      Box(d,1268,133,74,524,G("00CBD2DE","CBD2DE",1,0));
      Box(d,762,541,580,116,G("00DCE2EB","FFDCE2EB",0,1));
      d.Pop();
      d.Pop();
      if(a>0 && a<.998){
        double yy=133+524*a;
        Box(d,762,Math.Max(133,yy-24),580,Math.Min(24,yy-133),G("00FFFFFF","7CFFFFFF",0,1));
        Line(d,762,yy,1342,yy,White,1.5);
      }
      d.Pop();
    } else {
      DrawOptics(d,viewport,t);
    }
    double rail=P(t,.93,1.76);
    for(int i=0;i<2;i++){
      double k=i==0?1:-1, x=i==0?762:1342;
      Line(d,x,133,x+46*k*rail,133,White,2);Line(d,x,133,x,133+48*rail,White,2);
      Line(d,x,657+extra,x+46*k*rail,657+extra,White,2);Line(d,x,657+extra,x,657+extra-48*rail,White,2);
    }
    d.PushTransform(new TranslateTransform(0,extra));
    Box(d,779,605,546,35,B("EAF5F7FB"));
    Label(d,HasPortrait?"FIG. 01   /   GPT PERSONA":"FIG. 01   /   OPTICAL ARRAY",794,613,15,Ink,Mono);
    Label(d,"VISUAL PROFILE",1169,613,14,Dim,Mono);
    Label(d,"LOCAL TERMINAL  /  SILVER SERIES",80,735,14,Dim,Mono);
    Label(d,"ESC   SKIP",1264,735,15,Dim,Mono);
    double r=P(t,.86,2.30);
    Line(d,494,747,946,747,Edge,1);
    Line(d,494,747,494+452*r,747,Dim,1.4);
    for(int i=0;i<9;i++)Line(d,494+56.5*i,742,494+56.5*i,752,Faint,1);
    d.Pop();
    double gleam=P(t,2.39,2.72);
    if(gleam>0&&gleam<1){
      double x=104+600*gleam;
      Line(d,104,177,x,177,White,2);
      Line(d,x-22,177,x,177,Steel,2.8);
    }
  }
}