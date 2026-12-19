using System;
using System.Linq;
using System.IO;
using System.Windows.Forms;
class StudioChecks{
 public static void Run(){
  string original="\tdist 24.366533";
  if(CaptureEngine.Camera(original,0,10,0,0)!=original)throw new Exception("Original camera changed");
  if(CaptureEngine.Camera(original,1,10.3m,9,0)!="\tdist 10.3")throw new Exception("Distance was not applied");
  if(!CaptureEngine.Camera("\tPYR  0.1,  0,  0",3,12,0,90).Contains("1.570796"))throw new Exception("Rotation");
  var store=new LogStore(Path.GetFullPath(Path.Combine("work",Guid.NewGuid().ToString("N"))));
  store.Save("Test Hero","Test only",new[]{"Hi"});
  var dir=store.PhotoFolder("Test Hero");
  if(Path.GetFileName(dir)!="Screenshots" || store.List().Length!=1)throw new Exception("Gallery layout");
  using(var studio=new Studio(store,"",delegate{},delegate(string path){})){
    studio.Sync(store,"","Test Hero");
    if(!studio.Controls.Cast<Control>().Any(c=>c.Text=="Play demo"))throw new Exception("Replay button");
  }
  Console.WriteLine("Camera calculations, studio controls and gallery separation passed");
 }
}
