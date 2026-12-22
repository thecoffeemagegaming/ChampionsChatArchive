using System;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Threading;
using System.Runtime.InteropServices;
using System.Linq;
using System.Text.RegularExpressions;

internal sealed class Movie {
    public const int FPS=12;
    internal const int PreviewFPS=3;
    internal int FrameRate=FPS;
    internal bool Silent;
    internal volatile int Ready,Requested,Position;
    internal int First;
    internal volatile string Status="Preparing the recording…";
    internal volatile bool Ended;
    internal volatile string DirectoryPath;
    internal int Duration;
    public static int Length(string file){
        long from=0,to=0;
        foreach(string line in File.ReadLines(FileGuard.DemoSource(file)).Take(64)){
            if(line.StartsWith("StartTime "))long.TryParse(line.Substring(10),out from);
            if(line.StartsWith("EndTime "))long.TryParse(line.Substring(8),out to);
        }
        if(to<=from||to-from>86400)throw new IOException("This demo has no valid end time. Stop recording in game before opening it.");
        return (int)(to-from);
    }
    internal bool CanWaitFor(int local){
        int ready=Ready;
        return !Ended&&local>=Requested&&local>=0&&local<=ready+4*FrameRate;
    }
    public static int Target(int now,double delta,double rate,int last){
        return Math.Max(0,Math.Min(last,now+(int)Math.Floor(delta*rate*FPS)));
    }
    internal readonly string Shot="View"+Guid.NewGuid().ToString("N").Substring(0,10);
    public string Frame(int index){return Path.Combine(DirectoryPath,Shot+"_"+index.ToString("D5",CultureInfo.InvariantCulture)+".jpg");}
    [StructLayout(LayoutKind.Sequential)]struct Rect{public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Rect rect);
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")]static extern int GetSystemMetrics(int index);
    static void KeepOffscreen(Process game){
        if(game.HasExited)return;
        game.Refresh();
        IntPtr h=game.MainWindowHandle;
        Rect r;int pid;
        if(h==IntPtr.Zero||GetWindowThreadProcessId(h,out pid)==0||pid!=game.Id||!GetWindowRect(h,out r))return;
        int left=GetSystemMetrics(76);
        if(r.Right>left)SetWindowPos(h,new IntPtr(1),left-Math.Max(4096,r.Right-r.Left+64),0,0,0,0x4011);
    }
    internal string Arguments(){return "-demo_movie_save "+Shot+" -demo_playbackRange "+First+" "+Duration+" -demo_playback_fps "+FrameRate+" -maxInactiveFps 60 -windowed"+Realtime.AudioOption(Silent);}
    internal void Produce(string root,CancellationToken token){
        DirectoryPath=Path.Combine(root,"screenshots");
        string args=Arguments();
        var launch=new ProcessStartInfo(Path.Combine(root,"GameClient.exe"),args){WorkingDirectory=root,UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden};
        launch.EnvironmentVariables["__COMPAT_LAYER"]="HIGHDPIAWARE";
        using(var game=Process.Start(launch)){
            int oldest=0;var stall=Stopwatch.StartNew();
            try{
                while(true){
                    token.ThrowIfCancellationRequested();
                    bool exited=game.HasExited;
                    if(!exited)KeepOffscreen(game);
                    int before=Ready;
                    while(Ready<((Duration-First)*FrameRate)){
                        string path=Frame(Ready);
                        if(!File.Exists(path))break;
                        try{
                            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                                if(file.Length<100)break;
                                file.Seek(-2,SeekOrigin.End);if(file.ReadByte()!=255||file.ReadByte()!=217)break;
                            }
                        }catch(IOException){break;}
                        Ready++;
                    }
                    if(Ready>before)stall.Restart();
                    while(oldest<Position-90*FrameRate && oldest<Ready){
                        try{File.Delete(Frame(oldest));oldest++;Requested=oldest;}catch(IOException){break;}
                    }
                    if(exited||Ready>=(Duration-First)*FrameRate)break;
                    if(new DriveInfo(Path.GetPathRoot(root)).AvailableFreeSpace<1500000000L || Ready-Position>FrameRate*240){
                        Status="Buffer limit reached. Use Apply at the current time to continue.";break;
                    }
                    if(stall.Elapsed.TotalSeconds>(Ready==0?170:25)){
                        Status="Renderer stopped producing frames. Use Apply to resume.";break;
                    }
                    Status=Ready==0?"Loading the scene…  "+(int)stall.Elapsed.TotalSeconds+"s":"Rendering ahead   •   "+Math.Max(0,(Ready-Position)/FrameRate)+"s buffered";
                    token.WaitHandle.WaitOne(35);
                }
            }finally{
                if(!game.HasExited){game.CloseMainWindow();if(!game.WaitForExit(4500)){game.Kill();game.WaitForExit(5000);}}
            }
        }
        if(Ready==0)throw new IOException("No frames received. Try Original at 0 seconds and check free space.");
        Ended=true;
        if(Ready>=(Duration-First)*FrameRate-2)Status="Recording ready.";
        else if(Status.StartsWith("Rendering"))Status="End of available frames. Use Apply to load another section.";
        token.WaitHandle.WaitOne();
    }
}

internal sealed class Session : IDisposable {
    internal bool Fast;
    public class Job {
        public string Source;
        public int Mode;
        public decimal Distance,Pitch,Yaw;
        public Movie Clip;
        internal readonly CancellationTokenSource Cancel=new CancellationTokenSource();
    }
    readonly AutoResetEvent change=new AutoResetEvent(false);
    readonly CancellationTokenSource closing=new CancellationTokenSource();
    public volatile Job Current;
    public volatile string Message="Preparing player…";
    public void Request(Job next){
        var last=Current;
        Current=next;
        if(last!=null)last.Cancel.Cancel();
        change.Set();
    }
    public void Close(){
        closing.Cancel();
        if(Current!=null)Current.Cancel.Cancel();
        change.Set();
    }
    public void Run(){
        CaptureEngine.Stage(s=>Message=s,closing.Token,Path.GetTempPath(),folder=>{
            Job previous=null;
            while(!closing.IsCancellationRequested){
                change.WaitOne();
                if(closing.IsCancellationRequested)break;
                Job job=Current;
                if(job==previous)continue;
                try{
                    if(previous!=null){
                        foreach(var name in Directory.GetFiles(Path.Combine(folder,"screenshots"),previous.Clip.Shot+"_*.jpg"))File.Delete(name);
                        File.Delete(Path.Combine(folder,"demos",previous.Clip.Shot+".demo"));
                    }
                    previous=job;
                    string dest=Path.Combine(folder,"demos",job.Clip.Shot+".demo");
                    job.Cancel.Token.ThrowIfCancellationRequested();
                    job.Clip.Status="Preparing camera…";
                    CaptureEngine.MakeDemo(FileGuard.DemoSource(job.Source),dest,job.Mode,job.Distance,job.Pitch,job.Yaw);
                    job.Cancel.Token.ThrowIfCancellationRequested();
                    Message="";
                    job.Clip.Produce(folder,job.Cancel.Token);
                }catch(OperationCanceledException){}catch(Exception ex){
                    job.Clip.Ended=true;job.Clip.Status=ex.Message;Message="";
                }
            }
        },Fast);
    }
    public void Dispose(){change.Dispose();closing.Dispose();if(Current!=null)Current.Cancel.Dispose();}
}
