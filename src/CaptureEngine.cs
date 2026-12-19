using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading;

static class CaptureEngine {
    internal static string Camera(string line,int preset,decimal zoom,decimal pitch,decimal turn){
        if(preset==0)return line;
        var inv=CultureInfo.InvariantCulture;
        if(line.TrimStart().StartsWith("dist "))return "\tdist "+zoom.ToString(inv);
        if(line.TrimStart().StartsWith("PYR ")){
            var values=line.Trim().Substring(3).Split(',');
            double angle;
            if(values.Length==3 && double.TryParse(values[1],NumberStyles.Float,inv,out angle))
                return "\tPYR  "+((double)pitch*Math.PI/180).ToString("0.######",inv)+",  "+(angle+(double)turn*Math.PI/180).ToString("0.######",inv)+",  "+values[2].Trim();
        }
        return line;
    }
    static void MakeDemo(string source,string dest,int preset,decimal zoom,decimal pitch,decimal turn){
        if(preset==0){File.Copy(source,dest);return;}
        int views=0;
        using(var input=new StreamReader(source))
        using(var output=new StreamWriter(dest,false,new UTF8Encoding(false))){
            string line;bool camera=false;
            while((line=input.ReadLine())!=null){
                if(line.Trim()=="relativeCameraViews"){camera=true;views++;}
                if(line.Trim()=="}")camera=false;
                output.WriteLine(camera?Camera(line,preset,zoom,pitch,turn):line);
            }
        }
        if(views==0)throw new IOException("This recording has no relative camera. Try Original.");
    }
    static void CopyAsset(string from,string to,CancellationToken token){
        if((File.GetAttributes(from)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked game assets are unsupported.");
        using(var input=new FileStream(from,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
        using(var output=new FileStream(to,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            var buffer=new byte[1024*1024];int len;
            while((len=input.Read(buffer,0,buffer.Length))>0){token.ThrowIfCancellationRequested();output.Write(buffer,0,len);}
        }
    }
    static void Cleanup(string folder){
        if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked staging directory.");
        foreach(var d in Directory.GetDirectories(folder))Cleanup(d);
        foreach(var f in Directory.GetFiles(folder))File.Delete(f);
        Directory.Delete(folder);
    }
    internal static List<byte[]> Run(string demo,int preset,decimal zoom,decimal pitch,decimal turn,int second,Action<string> report,CancellationToken token,string parent,Func<IntPtr,int,bool> attach=null){
        string game=Directory.GetParent(Demo.Folder).FullName;
        string original=FileGuard.DemoSource(demo);
        if(!Path.GetDirectoryName(original).Equals(Demo.Folder,StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choose a recording from the installed game's demos folder.");
        var assets=new List<string>{"GameClient.exe",@"Microsoft.VC80.CRT\Microsoft.VC80.CRT.manifest"};
        assets.AddRange("D3DCompiler_42 d3dx11_42 D3DX9_37 d3dx9_42 dbghelp libsndfile-1 nvtt NxCooking ortp PhysXCore physxcudart_20 PhysXLoader steam_api vivoxoal vivoxsdk xinput1_3 xinput9_1_0".Split(' ').Select(n=>n+".dll"));
        assets.AddRange(Directory.GetFiles(Path.Combine(game,"piggs"),"*.hogg").Select(asset=>Path.Combine("piggs",Path.GetFileName(asset))));
        long size=assets.Sum(a=>new FileInfo(Path.Combine(game,a)).Length);
        FileGuard.Destination(parent,"test",false);
        if(new DriveInfo(Path.GetPathRoot(parent)).AvailableFreeSpace<size+2000000000L)throw new IOException("Free at least 10 GB on the working drive before rendering.");
        string root=Path.Combine(parent,"HeroStudio-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Process p=null;IntPtr window=IntPtr.Zero;
        try{
            string d=Directory.CreateDirectory(Path.Combine(root,"Live")).FullName;
            foreach(string sub in new[]{"demos","localdata","screenshots","piggs","Microsoft.VC80.CRT"})Directory.CreateDirectory(Path.Combine(d,sub));
            MakeDemo(original,Path.Combine(d,"demos","Studio.demo"),preset,zoom,pitch,turn);
            long copied=0;
            foreach(string a in assets){
                report("Preparing isolated client   "+(100*copied/size)+"%");
                CopyAsset(Path.Combine(game,a),Path.Combine(d,a),token);
                copied+=new FileInfo(Path.Combine(d,a)).Length;
            }
            string prefs=Path.Combine(game,"localdata","Gameprefs.Pref");
            var settings=new List<string>();
            if(File.Exists(prefs))settings.AddRange(File.ReadLines(prefs).Where(l=>Regex.IsMatch(l,@"^\s*PrefEntry GfxSettings\.[a-zA-Z0-9_]+ [a-zA-Z0-9. -]+$")&&!Regex.IsMatch(l,@"\.(ScreenHeight|ScreenWidth|Maximized|Fullscreen|CharacterDetailLevel) ")));
            settings.AddRange(new[]{"\tPrefEntry GfxSettings.ScreenWidth 1440","\tPrefEntry GfxSettings.ScreenHeight 960","\tPrefEntry GfxSettings.Fullscreen 0","\tPrefEntry GfxSettings.Maximized 0","\tPrefEntry GfxSettings.CharacterDetailLevel 2","\tPrefEntry HasSetGamma 1"});
            if(attach!=null){
                settings.RemoveAll(line=>line.Contains("GfxSettings.ScreenWidth")||line.Contains("GfxSettings.ScreenHeight"));
                settings.Add("\tPrefEntry GfxSettings.ScreenWidth 800");settings.Add("\tPrefEntry GfxSettings.ScreenHeight 480");
            }
            File.WriteAllLines(Path.Combine(d,"localdata","Gameprefs.Pref"),settings,new UTF8Encoding(false));
            token.ThrowIfCancellationRequested();
            report("Loading the recording…");
            string args=String.Format(CultureInfo.InvariantCulture,"-demo_movie_save Studio -demo_playbackRange {0} {1} -demo_playback_fps 5 -windowed",second,second+8);
            if(attach!=null)args="-demo_play Studio -windowed"+(second>0?" -demo_playbackStart "+second.ToString(CultureInfo.InvariantCulture):"");
            p=Process.Start(new ProcessStartInfo(Path.Combine(d,"GameClient.exe"),args){UseShellExecute=false,WorkingDirectory=d});
            if(attach!=null){
                var wait=Stopwatch.StartNew();
                while(!p.WaitForExit(400)){
                    token.ThrowIfCancellationRequested();
                    if(window==IntPtr.Zero){
                        p.Refresh();IntPtr h=p.MainWindowHandle;
                        if(h!=IntPtr.Zero && p.MainWindowTitle.StartsWith("Champions Online",StringComparison.OrdinalIgnoreCase) && attach(h,p.Id)){
                            window=h;report("Playing the recording in Champion Companion. Stop to return to your shots.");
                        }
                        if(wait.Elapsed.TotalSeconds>120)throw new IOException("Replay window could not be embedded. Try Render frames.");
                    }
                }
                if(window==IntPtr.Zero||p.ExitCode!=0)throw new IOException("The client ended before playback completed.");
                return new List<byte[]>();
            }
            long last=0;var timer=Stopwatch.StartNew();var frames=new List<byte[]>();var read=new HashSet<string>();
            while(timer.Elapsed.TotalSeconds<120){
                token.ThrowIfCancellationRequested();
                bool done=p.HasExited;
                foreach(string f in Directory.GetFiles(Path.Combine(d,"screenshots"),"Studio_*.jpg").OrderBy(x=>x)){
                    if(read.Contains(f)||frames.Count>=8)continue;
                    try{
                        byte[] data=File.ReadAllBytes(f);
                        if(data.Length<100||data[data.Length-2]!=255||data[data.Length-1]!=217)continue;
                        read.Add(f);frames.Add(data);last=timer.ElapsedMilliseconds;
                    }catch(IOException){}
                }
                if(done||frames.Count>=8||frames.Count>0 && timer.Elapsed.TotalSeconds>90)break;
                report("Rendering   "+(int)timer.Elapsed.TotalSeconds+"s   /   "+frames.Count+" frames");
                if(frames.Count>0 && timer.ElapsedMilliseconds-last>15000)break;
                Thread.Sleep(400);
            }
            if(frames.Count==0)throw new IOException("No frame returned. Try the original camera at 0 seconds.");
            return frames;
        }finally{
            if(p!=null){
                if(!p.HasExited){if(window!=IntPtr.Zero)ReplaySurface.CloseOwned(window,p.Id);else p.CloseMainWindow();if(!p.WaitForExit(6000)){p.Kill();p.WaitForExit(5000);}}
                p.Dispose();
            }
            report("Clearing temporary game copy…");
            for(int i=0;Directory.Exists(root);i++){
                try{Cleanup(root);}catch(IOException){if(i>=4)throw new IOException("Could not remove temporary copy: "+root);Thread.Sleep(600);}
            }
        }
    }
}
