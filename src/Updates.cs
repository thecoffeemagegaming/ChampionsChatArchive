using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

[assembly:System.Reflection.AssemblyVersion(BuildInfo.Version+".0")]
[assembly:System.Reflection.AssemblyFileVersion(BuildInfo.Version+".0")]

internal static class Updates {
    public const string Repo="thecoffeemagegaming/ChampionsChatArchive";
    public const string Web="https://github.com/"+Repo;
    public const string Installer="ChampionsChatArchive-Setup.exe";
    public class Asset {
        public string name {get;set;}
        public string digest {get;set;}
        public long size {get;set;}
    }
    public class Release {
        public string tag_name {get;set;}
        public bool draft {get;set;}
        public bool prerelease {get;set;}
        public Asset[] assets {get;set;}
        public Version Number {get{return new Version(tag_name.Substring(1));}}
    }
    public static Release Parse(string json){
        var r=new JavaScriptSerializer().Deserialize<Release>(json);
        if(r==null || r.draft || r.prerelease || !Regex.IsMatch(r.tag_name??"",@"\Av[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z"))
            throw new InvalidDataException("No valid stable release was found.");
        return r;
    }
    public static bool Verify(byte[] bytes, Asset asset){
        if(bytes.LongLength!=asset.size)return false;
        using(var sha=SHA256.Create()){
            string hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
            return string.Equals("sha256:"+hash,asset.digest,StringComparison.OrdinalIgnoreCase);
        }
    }
    static HttpClient Client(int limit){
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var c=new HttpClient{Timeout=TimeSpan.FromSeconds(25),MaxResponseContentBufferSize=limit};
        c.DefaultRequestHeaders.UserAgent.ParseAdd("ChampionsChatArchive/"+BuildInfo.Version);
        return c;
    }
    public static async Task<Release> Latest(){
        using(var c=Client(1024*1024))
            return Parse(await c.GetStringAsync("https://api.github.com/repos/"+Repo+"/releases/latest"));
    }
    public static async Task<byte[]> Download(Release r){
        var a=(r.assets??new Asset[0]).SingleOrDefault(x=>x.name==Installer);
        if(a==null || a.size<=0 || a.size>33554432 || string.IsNullOrEmpty(a.digest))
            throw new InvalidDataException("No verifiable installer was found for this release.");
        using(var c=Client(33554432)){
            var bytes=await c.GetByteArrayAsync(Web+"/releases/download/"+r.tag_name+"/"+Installer);
            if(!Verify(bytes,a))throw new InvalidDataException("Installer verification failed. No file was saved.");
            return bytes;
        }
    }
}

partial class Library {
    Button updateButton;
    bool checking;
    void SetupUpdates(){
        updateButton=ButtonAt("Check updates",411,21,175,delegate{CheckUpdates(true);});
        updateButton.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        Shown+=delegate{CheckUpdates(false);};
    }
    async void CheckUpdates(bool manual){
        if(checking)return;
        checking=true;
        updateButton.Enabled=false;
        updateButton.Text="Checking…";
        try{
            var release=await Updates.Latest();
            if(IsDisposed)return;
            if(release.Number<=new Version(BuildInfo.Version)){
                if(manual)MessageBox.Show(this,"You have version "+BuildInfo.Version+". No newer stable release is available.","Champions Chat Archive");
                return;
            }
            updateButton.BackColor=gold;updateButton.ForeColor=BackColor;
            updateButton.Text="Update "+release.tag_name;
            if(!manual)return;
            var choice=MessageBox.Show(this,"Download "+release.tag_name+" from GitHub and check its SHA-256 digest? Save your work and close the archive before running the installer.","Update available",MessageBoxButtons.YesNo,MessageBoxIcon.Information);
            if(choice!=DialogResult.Yes)return;
            using(var d=new FolderBrowserDialog{Description="Choose a folder outside Champions Online for the installer.",ShowNewFolderButton=false,SelectedPath=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)}){
                if(d.ShowDialog(this)!=DialogResult.OK)return;
                updateButton.Text="Downloading…";
                var bytes=await Updates.Download(release);
                if(IsDisposed)return;
                var path=FileGuard.InstallerDestination(d.SelectedPath,release.Number);
                using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))file.Write(bytes,0,bytes.Length);
                MessageBox.Show(this,"Verified installer saved here:\n"+path+"\n\nSave your chats, close the archive, then run this file.","Download complete");
            }
        }catch(Exception ex){
            if(manual&&!IsDisposed)MessageBox.Show(this,ex.Message+"\n\n"+Updates.Web+"/releases","Update check",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }finally{
            checking=false;
            if(!IsDisposed){
                updateButton.Enabled=true;
                if(!updateButton.Text.StartsWith("Update "))updateButton.Text="Check updates";
            }
        }
    }
}
