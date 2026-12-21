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
    internal static System.Drawing.Size Resolution(IEnumerable<string> lines){
        int w=0,h=0;
        foreach(var line in lines){
            var m=Regex.Match(line,@"^\s*PrefEntry\s+GfxSettings\.Screen(Width|Height)\s+(\d{3,5})\s*$");
            if(!m.Success)continue;
            int value=int.Parse(m.Groups[2].Value);
            if(m.Groups[1].Value=="Width")w=value;else h=value;
        }
        if(w<1280||h<720||w>7680||h>4320)return new System.Drawing.Size(1920,1080);
        return new System.Drawing.Size(w,h);
    }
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
    internal static void MakeDemo(string source,string dest,int preset,decimal zoom,decimal pitch,decimal turn){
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
    // Reuse only independent archive copies, never binaries, preferences or recordings.
    static string cache;
    static readonly Dictionary<string,string> stamps=new Dictionary<string,string>();
    static string Stamp(string path){
        var f=new FileInfo(path);
        if(!f.Exists||(f.Attributes&FileAttributes.ReparsePoint)!=0)return null;
        return f.Length+":"+f.LastWriteTimeUtc.Ticks;
    }
    internal static void ClearCache(){
        if(cache!=null&&Directory.Exists(cache))Cleanup(cache);
        cache=null;stamps.Clear();
    }
    internal static System.Drawing.Size PreviewSize(System.Drawing.Size native){
        double scale=Math.Min(1280.0/native.Width,800.0/native.Height);
        return new System.Drawing.Size((int)(native.Width*scale/2)*2,(int)(native.Height*scale/2)*2);
    }
    internal static void Stage(Action<string> report,CancellationToken token,string parent,Action<string> prepared,bool fast=false){
        string game=Directory.GetParent(Demo.Folder).FullName;
        var assets=new List<string>{"GameClient.exe",@"Microsoft.VC80.CRT\Microsoft.VC80.CRT.manifest"};
        assets.AddRange("D3DCompiler_42 d3dx11_42 D3DX9_37 d3dx9_42 dbghelp libsndfile-1 nvtt NxCooking ortp PhysXCore physxcudart_20 PhysXLoader steam_api vivoxoal vivoxsdk xinput1_3 xinput9_1_0".Split(' ').Select(n=>n+".dll"));
        assets.AddRange(Directory.GetFiles(Path.Combine(game,"piggs"),"*.hogg").Select(asset=>Path.Combine("piggs",Path.GetFileName(asset))));
        var archives=assets.Where(a=>a.EndsWith(".hogg",StringComparison.OrdinalIgnoreCase)).ToArray();
        FileGuard.Destination(parent,"test",false);
        if(cache!=null&&(!Directory.Exists(cache)||Path.GetDirectoryName(cache)!=parent.TrimEnd(Path.DirectorySeparatorChar)))ClearCache();
        if(cache==null)cache=Directory.CreateDirectory(Path.Combine(parent,"HeroStudio-"+Guid.NewGuid().ToString("N"))).FullName;
        FileGuard.Destination(cache,"check",false);
        if((File.GetAttributes(cache)&FileAttributes.ReparsePoint)!=0)throw new IOException("Invalid archive cache.");
        var reusable=new HashSet<string>();
        var sources=new Dictionary<string,string>();
        foreach(string a in archives){
            string saved=Path.Combine(cache,Path.GetFileName(a));
            string stamp;
            sources[a]=Stamp(Path.Combine(game,a));
            if(sources[a]!=null&&stamps.TryGetValue(a,out stamp)&&stamp==sources[a]+"|"+Stamp(saved))reusable.Add(a);
            else if(File.Exists(saved))File.Delete(saved);
        }
        long size=assets.Where(a=>!reusable.Contains(a)).Sum(a=>new FileInfo(Path.Combine(game,a)).Length);
        if(new DriveInfo(Path.GetPathRoot(parent)).AvailableFreeSpace<size+2000000000L)throw new IOException("Free at least 10 GB on the working drive before rendering.");
        string root=Path.Combine(parent,"HeroStudio-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var staged=new Dictionary<string,string>();
        
        try{
            string d=Directory.CreateDirectory(Path.Combine(root,"Live")).FullName;
            foreach(string sub in new[]{"demos","localdata","screenshots","piggs","Microsoft.VC80.CRT"})Directory.CreateDirectory(Path.Combine(d,sub));

            long copied=0;
            foreach(string a in assets){
                token.ThrowIfCancellationRequested();
                if(reusable.Contains(a)){
                    File.Move(Path.Combine(cache,Path.GetFileName(a)),Path.Combine(d,a));
                    staged[a]=Stamp(Path.Combine(d,a));
                    continue;
                }
                report(reusable.Count==archives.Length?"Reusing game archives…":"Preparing playback   "+(100*copied/size)+"%");
                CopyAsset(Path.Combine(game,a),Path.Combine(d,a),token);
                if(sources.ContainsKey(a))staged[a]=Stamp(Path.Combine(d,a));
                copied+=new FileInfo(Path.Combine(d,a)).Length;
            }
            string prefs=Path.Combine(game,"localdata","Gameprefs.Pref");
            var settings=new List<string>();
            if(File.Exists(prefs))settings.AddRange(File.ReadLines(prefs).Where(l=>Regex.IsMatch(l,@"^\s*PrefEntry GfxSettings\.[a-zA-Z0-9_]+ [a-zA-Z0-9. -]+$")&&!Regex.IsMatch(l,@"\.(ScreenHeight|ScreenWidth|Maximized|Fullscreen|CharacterDetailLevel) ")));
            var resolution=Resolution(File.Exists(prefs)?File.ReadLines(prefs):Enumerable.Empty<string>());
            if(fast)resolution=PreviewSize(resolution);
            settings.AddRange(new[]{"\tPrefEntry GfxSettings.ScreenWidth "+resolution.Width,"\tPrefEntry GfxSettings.ScreenHeight "+resolution.Height,"\tPrefEntry GfxSettings.Fullscreen 0","\tPrefEntry GfxSettings.Maximized 0","\tPrefEntry GfxSettings.CharacterDetailLevel 2","\tPrefEntry HasSetGamma 1"});
            File.WriteAllLines(Path.Combine(d,"localdata","Gameprefs.Pref"),settings,new UTF8Encoding(false));
            token.ThrowIfCancellationRequested();
            report("Loading the recording…");
            prepared(d);

        }finally{
            report("Clearing playback files…");
            foreach(var pair in staged){
                string a=pair.Key;
                string path=Path.Combine(root,"Live",a);
                try{
                    if(pair.Value==null||pair.Value!=Stamp(path)||sources[a]!=Stamp(Path.Combine(game,a)))continue;
                    File.Move(path,Path.Combine(cache,Path.GetFileName(a)));
                    stamps[a]=sources[a]+"|"+pair.Value;
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            for(int i=0;Directory.Exists(root);i++){
                try{Cleanup(root);}catch(IOException){if(i>=4)throw new IOException("Could not remove temporary copy: "+root);Thread.Sleep(600);}
            }
        }
    }
}
