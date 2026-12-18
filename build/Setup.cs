using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
[assembly:AssemblyTitle("Champions Chat Archive Setup")]
[assembly:AssemblyVersion(BuildInfo.Version+".0")]
[assembly:AssemblyProduct("Champions Chat Archive")]
class Setup:Form{
 [System.Runtime.InteropServices.DllImport("msi.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]static extern int MsiQueryProductState(string code);
 Button install;
 Label detail;
 string app=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Champions Chat Archive","ChampionsArchive.exe");
 bool busy;
 public Setup(){
  Text="Champions Chat Archive Setup";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  Font=new Font("Segoe UI",10);StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
  BackColor=Color.FromArgb(14,25,45);ForeColor=Color.WhiteSmoke;ClientSize=new Size(540,308);
  var logo=new PictureBox{Left=24,Top=24,Width=74,Height=74,SizeMode=PictureBoxSizeMode.Zoom};
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("logo"))using(var im=Image.FromStream(s))logo.Image=new Bitmap(im);
  Controls.Add(logo);
  Controls.Add(new Label{Text="Champions Chat Archive",Left=112,Top=25,Width=410,Height=40,Font=new Font(Font.FontFamily,17,FontStyle.Bold)});
  Controls.Add(new Label{Text="VERSION "+BuildInfo.Version+"     /     WINDOWS",Left=115,Top=70,Width=390,Height=24,ForeColor=Color.FromArgb(114,222,211)});
  detail=new Label{Text="Close the archive before installing or updating version "+BuildInfo.Version+". The archive reads demos without changing game files.\r\n\r\n"+Path.GetDirectoryName(app),Left=28,Top=117,Width=484,Height=107};
  Controls.Add(detail);
  var cancel=new Button{Text="Cancel",Left=242,Top=241,Width=112,Height=40,FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
  install=new Button{Text="Install",Left=369,Top=241,Width=143,Height=40,BackColor=Color.FromArgb(255,197,75),ForeColor=BackColor,FlatStyle=FlatStyle.Flat,Font=new Font(Font,FontStyle.Bold)};
  Controls.Add(cancel);Controls.Add(install);CancelButton=cancel;AcceptButton=install;
  FormClosing+=delegate(object o,FormClosingEventArgs e){e.Cancel=busy;};
  install.Click+=async delegate{
   if(install.Text=="Open app"){Process.Start(app);Close();return;}
   busy=true;cancel.Enabled=install.Enabled=false;detail.Text="Installing Champions Chat Archive…";
   string temp=Path.Combine(Path.GetTempPath(),"Champions-"+Guid.NewGuid().ToString("N"));
   string path=Path.Combine(temp,"ChampionsArchive.msi");
   try{
    Directory.CreateDirectory(temp);
    using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("package"))
    using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))s.CopyTo(f);
    bool installed=MsiQueryProductState(BuildInfo.ProductCode)==5;
    var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/i \""+path+"\" /qb /norestart"+(installed?" REINSTALL=ALL REINSTALLMODE=vamus":"")){UseShellExecute=false};
    int result=await System.Threading.Tasks.Task.Run(()=>{using(var p=Process.Start(info)){p.WaitForExit();return p.ExitCode;}});
    if(result==1602){detail.Text="Installation cancelled.";return;}
    if(result!=0 && result!=3010)throw new Exception("Windows Installer returned code "+result+".");
    if(!File.Exists(app))throw new Exception("The application file was not found in the expected location.");
    detail.Text="Installation complete. Open the archive here or find it in your Start menu. To uninstall, use Settings > Apps > Installed apps.";
    install.Text="Open app";cancel.Text="Close";
   }catch(Exception e){detail.Text=e.Message;}
   finally{busy=false;cancel.Enabled=install.Enabled=true;try{File.Delete(path);Directory.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
  };
 }
 [STAThread]static void Main(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Setup());}
}
