using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Only host the window of the isolated replay process created by CaptureEngine.
sealed class ReplaySurface : Panel {
    [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr child,IntPtr parent);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr child);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int style);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,int flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct Rect {public int left,top,right,bottom;}
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    readonly Timer watch=new Timer{Interval=1250};
    public ReplaySurface(){watch.Tick+=delegate{Fit();};}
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
        if(child==window && Owned() && GetParent(window)==Handle)return true;
        Visible=true;BringToFront();
        int style=GetWindowLong(window,-16);
        SetWindowLong(window,-16,(style & ~unchecked((int)0x80CF0000))|0x40000000);
        SetParent(window,Handle);
        if(GetParent(window)!=Handle){SetWindowLong(window,-16,style);Visible=false;return false;}
        child=window;processId=id;Fit();watch.Start();return true;
    }
    void Fit(){
        if(!Owned()||GetParent(child)!=Handle||Width<100||Height<100)return;
        int style=GetWindowLong(child,-16);
        int desired=(style & ~unchecked((int)0x80CF0000))|0x40000000;
        Rect rect;
        if(style==desired && GetWindowRect(child,out rect) && Math.Abs(rect.right-rect.left-Width)<3 && Math.Abs(rect.bottom-rect.top-Height)<3)return;
        if(style!=desired)SetWindowLong(child,-16,desired);
        SetWindowPos(child,IntPtr.Zero,0,0,ClientSize.Width,ClientSize.Height,0x4064);
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);Fit();}
    public static void CloseOwned(IntPtr h,int id){
        int actual;
        if(h!=IntPtr.Zero && GetWindowThreadProcessId(h,out actual)!=0 && actual==id)
            PostMessage(h,0x10,IntPtr.Zero,IntPtr.Zero);
    }
    public void ResetSurface(){watch.Stop();child=IntPtr.Zero;processId=0;Visible=false;}
}
