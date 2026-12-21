﻿using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Host only the specific process launched for this session.
sealed class LiveView : Panel {
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetParent(IntPtr child,IntPtr parent);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr child,uint kind);
    static IntPtr GetParent(IntPtr window){return GetAncestor(window,1);}
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int style);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,int flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct Rect {public int left,top,right,bottom;}
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    readonly Timer watch=new Timer{Interval=1250};
    readonly Panel host=new Panel();
    public LiveView(){Controls.Add(host);watch.Tick+=delegate{Fit();};}
    protected override void Dispose(bool disposing){if(disposing)watch.Dispose();base.Dispose(disposing);}
    IntPtr child;
    int processId;
    bool Owned(){
        int id;
        return child!=IntPtr.Zero && GetWindowThreadProcessId(child,out id)!=0 && id==processId;
    }
    public bool Attach(IntPtr window,int id){
        int actual;
        if(window==IntPtr.Zero || GetWindowThreadProcessId(window,out actual)==0 || actual!=id)return false;
        if(child==window && Owned() && GetParent(window)==host.Handle)return true;
        Visible=true;BringToFront();
        int style=GetWindowLong(window,-16);
        IntPtr parent=host.Handle;
        SetWindowLong(window,-16,(style & ~unchecked((int)0x80CF0000))|0x40000000);
        SetParent(window,parent);
        int error=Marshal.GetLastWin32Error();
        if(GetParent(window)!=parent){
            SetWindowLong(window,-16,style);
            Visible=false;
            if(editorMode)return false;
            throw new InvalidOperationException("Could not dock live replay (Windows "+error+").");
        }
        SetWindowLong(window,-16,(style & ~unchecked((int)0x80CF0000))|0x40000000);
        child=window;processId=id;Fit();watch.Start();return true;
    }
    [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out Rect rect);
    [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32.dll")]static extern IntPtr SetFocus(IntPtr h);
    [DllImport("user32.dll")]static extern IntPtr GetFocus();
    public bool FreeCamera(){
        if(!Attached||editorMode)return false;
        SetFocus(child);
        if(GetFocus()!=child||!Attached)return false;
        // VK_F2, scan code 0x3C. Send only to the attached replay.
        return PostMessage(child,0x100,(IntPtr)0x71,(IntPtr)0x003C0001)
            && PostMessage(child,0x101,(IntPtr)0x71,(IntPtr)unchecked((int)0xC03C0001));
    }
    [DllImport("user32.dll")]static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    internal static bool HasPicture(Bitmap image){
        int lo=765,hi=0;
        for(int y=10;y<image.Height;y+=13)
         for(int x=10;x<image.Width;x+=13){
            var p=image.GetPixel(x,y);
            int light=p.R+p.G+p.B;
            lo=Math.Min(lo,light);hi=Math.Max(hi,light);
         }
        return hi-lo>12;
    }
    internal Bitmap Snapshot(){
        Rect bounds;
        if(!Attached||editorMode||!GetClientRect(child,out bounds)||bounds.right<100||bounds.bottom<100)
            throw new InvalidOperationException("Wait for the live scene to load.");
        using(var image=new Bitmap(bounds.right,bounds.bottom,System.Drawing.Imaging.PixelFormat.Format24bppRgb)){
            using(var g=Graphics.FromImage(image)){
                IntPtr dc=g.GetHdc();
                try{PrintWindow(child,dc,3);}finally{g.ReleaseHdc(dc);}
            }
            var frame=image.Clone(new Rectangle(0,52,image.Width,image.Height-52),image.PixelFormat);
            if(HasPicture(frame))return frame;
            frame.Dispose();
        }
        throw new InvalidOperationException("Wait for the scene to finish loading, then try Screenshot again.");
    }
    bool editorMode;
    int oldStyle;
    Rect previous;
    public bool DockEditor(IntPtr window,int pid){
        if(!GetWindowRect(window,out previous))return false;
        oldStyle=GetWindowLong(window,-16);
        editorMode=true;AutoScroll=true;
        return Attach(window,pid);
    }
    public void ReleaseEditor(){
        if(editorMode&&Attached){
            SetParent(child,IntPtr.Zero);
            if(GetParent(child)==host.Handle)throw new InvalidOperationException("Close Demolisher before leaving the editor.");
            SetWindowLong(child,-16,oldStyle);
            SetWindowPos(child,IntPtr.Zero,previous.left,previous.top,previous.right-previous.left,previous.bottom-previous.top,0x34);
        }
        ResetSurface();
    }
    bool toolbar;
    public bool Toolbar { get{return toolbar;} set{toolbar=value;Fit();} }
    public bool Attached {get{return Owned()&&GetParent(child)==host.Handle;}}
    void Fit(){
        if(!Attached||Width<100||Height<100)return;
        Rect client,outer;var origin=Point.Empty;
        if(!GetClientRect(child,out client)||!GetWindowRect(child,out outer)||!ClientToScreen(child,ref origin))return;

        if(editorMode){
            int w=previous.right-previous.left,h=previous.bottom-previous.top;
            host.Size=new Size(w,h);
            Point p=host.PointToScreen(Point.Empty);
            if(outer.left!=p.X||outer.top!=p.Y||outer.right-outer.left!=w||outer.bottom-outer.top!=h)
                SetWindowPos(child,IntPtr.Zero,0,0,w,h,0x4014);
            return;
        }
        int cut=toolbar?0:52;
        int left=origin.X-outer.left,top=origin.Y-outer.top;
        host.SetBounds(-left,-top-cut,Width+left,Height+top+cut);
        Point here=host.PointToScreen(Point.Empty);
        if(Math.Abs(outer.left-here.X)<2&&Math.Abs(outer.top-here.Y)<2&&Math.Abs(client.right-Width)<2&&Math.Abs(client.bottom-Height-cut)<2)return;
        SetWindowPos(child,IntPtr.Zero,0,0,Width+outer.right-outer.left-client.right,Height+cut+outer.bottom-outer.top-client.bottom,0x4014);
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);Fit();}
    public static void CloseOwned(IntPtr h,int id){
        int actual;
        if(h!=IntPtr.Zero && GetWindowThreadProcessId(h,out actual)!=0 && actual==id)
            PostMessage(h,0x10,IntPtr.Zero,IntPtr.Zero);
    }
    public void ResetSurface(){watch.Stop();child=IntPtr.Zero;processId=0;Visible=false;}
}

internal static class Realtime {
    internal static void Run(string source,int seconds,LiveView panel,Action<string> report,System.Threading.CancellationToken token){
        CaptureEngine.Stage(report,token,System.IO.Path.GetTempPath(),root=>{
            System.IO.File.Copy(FileGuard.DemoSource(source),System.IO.Path.Combine(root,"demos","LiveView.demo"));
            string args="-demo_play LiveView -windowed"+(seconds>0?" -demo_playbackStart "+seconds:"");
            var settings=new ProcessStartInfo(System.IO.Path.Combine(root,"GameClient.exe"),args){WorkingDirectory=root,UseShellExecute=false};
            using(var client=Process.Start(settings)){
                IntPtr h=IntPtr.Zero;var wait=Stopwatch.StartNew();
                try{
                    while(!client.WaitForExit(200)){
                        token.ThrowIfCancellationRequested();
                        if(h==IntPtr.Zero){
                            client.Refresh();var window=client.MainWindowHandle;
                            if(window!=IntPtr.Zero && client.MainWindowTitle.StartsWith("Champions Online",StringComparison.OrdinalIgnoreCase)
                               && (bool)panel.Invoke(new Func<bool>(()=>panel.Attach(window,client.Id)))){
                                h=window;report("Live camera connected. Click the scene and press F2. Move with WASD, Q up and Z down.");
                            }
                            if(wait.Elapsed.TotalSeconds>120)throw new Exception("The replay window could not be attached.");
                        }
                    }
                    if(h==IntPtr.Zero || client.ExitCode!=0)throw new Exception("Live playback failed. Use the timeline player instead.");
                }finally{
                    if(!client.HasExited){
                        if(h!=IntPtr.Zero)LiveView.CloseOwned(h,client.Id);else client.CloseMainWindow();
                        if(!client.WaitForExit(5000)){client.Kill();client.WaitForExit(5000);}
                    }
                }
            }
        });
    }
}
