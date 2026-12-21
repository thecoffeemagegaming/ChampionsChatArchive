using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows.Forms;

internal static class DemoEditor {
    const string Fingerprint="66D62FE6DA3D5E88185B3C0E81C5AADDF82324AC4D5D535E501DB80CED01FCD3";
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Champion Companion","Demolisher");
    internal static string Folder(string root){return Path.Combine(root,"Live","demos");}
    internal static string[] Edits(string root){
        string folder=Folder(root);
        if(!Directory.Exists(folder))return new string[0];
        FileGuard.Destination(folder,"check",false);
        return Directory.GetFiles(folder,"*.demo").Where(p=>Path.GetExtension(p).Equals(".demo",StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p=>File.GetLastWriteTimeUtc(p)).ToArray();
    }
    static string Make(string parent,string name){
        FileGuard.Destination(parent,"check",false);
        var dir=Directory.CreateDirectory(Path.Combine(parent,name));
        FileGuard.Destination(dir.FullName,"check",false);
        if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Choose a regular local folder for edits.");
        return dir.FullName;
    }
    internal static string Prepare(string root,string source){
        source=FileGuard.DemoSource(source);
        Movie.Length(source);
        string live=Make(root,"Live");
        Make(live,"localdata");
        string folder=Make(live,"demos");
        if(Path.GetDirectoryName(source).Equals(folder,StringComparison.OrdinalIgnoreCase))return source;
        string name=new string(Path.GetFileNameWithoutExtension(source).Take(42).Select(c=>char.IsLetterOrDigit(c)?c:'_').ToArray());
        string target=Path.Combine(folder,name+"_Edit_"+Guid.NewGuid().ToString("N").Substring(0,8)+".demo");
        using(var input=File.OpenRead(source))
        using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            try{input.CopyTo(output);output.Flush();}
            catch{output.Dispose();File.Delete(target);throw;}
        }
        return target;
    }
    internal static ProcessStartInfo LaunchInfo(string exe,string copy){
        return new ProcessStartInfo(exe,"\""+copy.Replace('\\','/')+"\""){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)};
    }
    internal static void Verify(string exe){
        using(var sha=SHA256.Create())
        using(var file=File.OpenRead(exe))
            if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=Fingerprint)
                throw new IOException("This file differs from the supplied Demolisher 0009b. Launch cancelled.");
    }
    internal static string Choose(IWin32Window owner){
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@"Downloads\Demolisherv0009b\Demolisher\Demolisher.exe");
        if(!File.Exists(path)){
            using(var pick=new OpenFileDialog{Title="Locate Demolisher 0009b",Filter="Demolisher|Demolisher.exe"}){
                if(pick.ShowDialog(owner)!=DialogResult.OK)return null;
                path=pick.FileName;
            }
        }
        Verify(path);
        if(MessageBox.Show(owner,"Open the unsigned third-party editor below?\n\n"+path+
            "\n\nGame recordings are copied to a local editing folder. Existing edits reopen in place. Use Champion Companion for playback. Do not point the editor at your game folder.",
            "Edit in Demolisher",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return null;
        return path;
    }
}
