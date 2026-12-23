using System;
using System.Linq;
using System.IO;
using System.Windows.Forms;
class StudioChecks{
 sealed class KeyProbe:Form{
    public int presses,releases;
    protected override void WndProc(ref Message m){
      if(m.WParam==(IntPtr)0x71){
        if(m.Msg==0x100)presses++;
        if(m.Msg==0x101)releases++;
      }
      base.WndProc(ref m);
    }
 }
 public static void Run(){
  string actions="";
  using(var header=new MainHeader(1060,boardActive=>actions+=boardActive?"D":"E",()=>actions+="P",log=>actions+=log?"L":"R",()=>actions+="C",()=>actions+="U")){
   foreach(int width in new[]{1152,1536,1152}){
    header.Width=width;
    int edge=230;
    foreach(Control c in header.Controls){
     if(c.Left<edge||!header.ClientRectangle.Contains(c.Bounds))throw new Exception("Menu overlap at "+width);
     edge=c.Right;
    }
    if(width-edge!=22)throw new Exception("Menu margin changed");
   }
   foreach(Button button in header.Controls){
    if(button.ContextMenuStrip==null)button.PerformClick();
    else foreach(ToolStripItem option in button.ContextMenuStrip.Items)option.PerformClick();
   }
   if(actions!="DEPURLC")throw new Exception("Unexpected menu routes "+actions);
  }
  Console.WriteLine("Header resizing and navigation, update, import and paste actions passed");
  foreach(var size in new[]{new System.Drawing.Size(1152,732),new System.Drawing.Size(1152,872),new System.Drawing.Size(1536,960)}){
   var area=Studio.PlayerBounds(size);
   if(area.Top-78!=14||size.Height-124-area.Bottom!=14||area.Left!=14||size.Width-345-area.Right!=14)
    throw new Exception("Live replay overlaps Studio controls");
  }
  int plain=LiveView.ReplayStyle(0x10CF0000);
  if((plain&0x00CF0000)!=0||(plain&0x10000000)==0||LiveView.ReplayStyle(plain)!=plain)throw new Exception("Replay title bar returned");
  Console.WriteLine("Live player margins and title bar removal passed");
  foreach(bool silent in new[]{false,true}){
    string live=Realtime.Arguments(15,silent);
    string timeline=new Movie{Silent=silent,First=15,Duration=120}.Arguments();
    if(live.Contains("-noaudio")!=silent||timeline.Contains("-noaudio")!=silent||!live.Contains("-demo_playbackStart 15")||!timeline.Contains("-demo_playbackRange 15 120"))
        throw new Exception("Replay audio preference");
  }
  Console.WriteLine("Live and timeline audio options passed");
  var native=CaptureEngine.Resolution(new[]{"  PrefEntry GfxSettings.ScreenHeight 1200","PrefEntry GfxSettings.ScreenWidth 1920"});
  if(native.Width!=1920||native.Height!=1200||CaptureEngine.Resolution(new string[0]).Height!=1080)throw new Exception("Game resolution");
  using(var host=new LiveView()){
   if(host.FreeCamera()||host.Attached)throw new Exception("Unattached F2 routing");
   using(var child=new Form()){
    int pid=System.Diagnostics.Process.GetCurrentProcess().Id;
    if(host.Attach(child.Handle,pid+1)||!host.DockEditor(child.Handle,pid)||!host.Attached||host.FreeCamera())throw new Exception("Editor isolation");
    host.ReleaseEditor();
    if(host.Attached)throw new Exception("Editor detach");
   }
  }
  using(var host=new LiveView())
  using(var probe=new KeyProbe()){
    if(!host.Attach(probe.Handle,System.Diagnostics.Process.GetCurrentProcess().Id)||!host.FreeCamera())throw new Exception("F2 focus");
    Application.DoEvents();
    if(probe.presses!=1||probe.releases!=1)throw new Exception("F2 delivery");
  }
  using(var owner=new Form())
  using(var host=new LiveView())
  using(var probe=new Form()){
    owner.Controls.Add(host);
    int pid=System.Diagnostics.Process.GetCurrentProcess().Id;
    if(host.AttachReplay(probe.Handle,pid+1)||!host.AttachReplay(probe.Handle,pid)||!host.NativeInput)
        throw new Exception("Direct mouse owner");
    using(var detached=new Form()){
     host.MoveView(detached,new System.Drawing.Rectangle(0,52,900,528));
     if(host.Parent!=detached||!host.NativeInput||host.Width!=900)throw new Exception("Pop-out lost the replay");
     host.MoveView(owner,new System.Drawing.Rectangle(10,81,785,518));
     if(host.Parent!=owner||!host.NativeInput||host.Height!=518)throw new Exception("Dock lost the replay");
    }
    host.ResetSurface();
    if(host.Attached||host.NativeInput)throw new Exception("Direct mouse reset");
  }
  Console.WriteLine("Direct mouse owner, pop-out, dock and reset passed");
  Console.WriteLine("Resolution, editor attachment, detach, F2 delivery and isolation passed");
  if(CaptureEngine.PreviewSize(native)!=new System.Drawing.Size(1280,800))throw new Exception("Light preview");
  var buffered=new Movie{Requested=15,Ready=100};
  if(!buffered.CanWaitFor(145)||buffered.CanWaitFor(149)||buffered.CanWaitFor(14))throw new Exception("Short seek");
  buffered.FrameRate=Movie.PreviewFPS;
  if(!buffered.CanWaitFor(112)||buffered.CanWaitFor(113))throw new Exception("Preview short seek");
  buffered.Ended=true;
  if(buffered.CanWaitFor(101))throw new Exception("Cannot wait after end");
  Console.WriteLine("Light preview sizing and short seek boundaries passed");
  using(var blank=new System.Drawing.Bitmap(300,200)){
    if(LiveView.HasPicture(blank))throw new Exception("Blank capture");
    using(var g=System.Drawing.Graphics.FromImage(blank))g.FillRectangle(System.Drawing.Brushes.White,10,30,90,60);
    if(!LiveView.HasPicture(blank))throw new Exception("Scene detection");
  }
  using(var client=new System.Drawing.Bitmap(779,594)){
   using(var g=System.Drawing.Graphics.FromImage(client)){
    g.Clear(System.Drawing.Color.Red);
    g.FillRectangle(System.Drawing.Brushes.Blue,0,52,779,524);
   }
   using(var frame=LiveView.CropScene(client)){
    if(frame.Height!=524||frame.Width!=779||frame.GetPixel(0,0).B!=255||frame.GetPixel(778,523).B!=255)throw new Exception("Screenshot borders");
   }
  }
  using(var empty=new LiveView()){
    try{
      empty.CaptureScene(new System.Threading.CancellationToken(true)).GetAwaiter().GetResult();
      throw new Exception("Screenshot ignored cancellation");
    }catch(OperationCanceledException){}
  }
  Console.WriteLine("Blank frame rejection and capture cancellation passed");
  using(var surface=new ReplaySurface()){
    surface.Size=new System.Drawing.Size(800,450);
    surface.SetFrame(new System.Drawing.Bitmap(800,450));
    surface.Pan(40,10);
    if(surface.View.Width!=1000||surface.View.X!=-60)throw new Exception("Drag from fit");
    surface.Pan(500,0);surface.Pan(-10,0);
    if(surface.View.X!=-10)throw new Exception("Drag reversal");
    surface.Fit();
    if(surface.View.X!=0||surface.View.Width!=800)throw new Exception("Reset frame");
  }
  var fit=ReplaySurface.BoundsFor(new System.Drawing.Size(800,600),new System.Drawing.Size(1920,1080),1,0,0);
  if(fit.Width!=800||fit.Height!=450||fit.Y!=75)throw new Exception("Fit must preserve aspect");
  if(Movie.Target(120,1,2,180)!=144||Movie.Target(120,-10,1,180)!=0)throw new Exception("Playback position");
  string original="\tdist 24.366533";
  if(CaptureEngine.Camera(original,0,10,0,0)!=original)throw new Exception("Original camera changed");
  if(CaptureEngine.Camera(original,1,10.3m,9,0)!="\tdist 10.3")throw new Exception("Distance was not applied");
  if(!CaptureEngine.Camera("\tPYR  0.1,  0,  0",3,12,0,90).Contains("1.570796"))throw new Exception("Rotation");
  var a=new Movie{DirectoryPath="frames"};var b=new Movie{DirectoryPath="frames"};
  if(a.Frame(0)==b.Frame(0)||a.Frame(1)==a.Frame(0))throw new Exception("Camera reload reused frame keys");
  var folder=Directory.CreateDirectory(Path.Combine("work",Guid.NewGuid().ToString("N"))).FullName;
  string project=Directory.CreateDirectory(Path.Combine(folder,"Local edits")).FullName;
  string originalDemo=Path.Combine(folder,"Example hero.demo");
  string data="StartTime 1\nEndTime 120\n";
  File.WriteAllText(originalDemo,data);
  string edit=DemoEditor.Prepare(project,originalDemo);
  if(edit==originalDemo||File.ReadAllText(edit)!=data||!edit.Contains(@"\Live\demos\"))throw new Exception("Bad editor copy");
  File.AppendAllText(edit,"changed");
  if(DemoEditor.Prepare(project,edit)!=edit||File.ReadAllText(originalDemo)!=data)throw new Exception("Edit isolation");
  if(DemoEditor.Prepare(project,originalDemo)==edit||DemoEditor.Edits(project).Length!=2)throw new Exception("Edit collision");
  var launch=DemoEditor.LaunchInfo(Path.Combine(folder,"Demolisher.exe"),edit);
  if(launch.UseShellExecute||launch.Arguments!="\""+edit.Replace('\\','/')+"\"")throw new Exception("Editor path");
  bool rejected=false;
  try{DemoEditor.Verify(originalDemo);}catch(IOException){rejected=true;}
  if(!rejected)throw new Exception("Unexpected editor accepted");
  Console.WriteLine("Demolisher copy, reopen, discovery, launch arguments and file verification passed");
  var source=Path.Combine(folder,"fixture.demo");
  var copy=Path.Combine(folder,"copy.demo");
  string sample="relativeCameraViews\n{\n\tTime 7.5\n\tPYR  0.1,  0,  0\n\tdist 24.366533\n}\nOther\n{\n\tdist 78\n}\n";
  File.WriteAllText(source,sample);
  CaptureEngine.MakeDemo(source,copy,3,5.5m,8m,120m);
  string view=File.ReadAllText(copy);
  if(File.ReadAllText(source)!=sample || !view.Contains("dist 5.5") || !view.Contains("2.094395") || !view.Contains("dist 78") || !view.Contains("Time 7.5"))throw new Exception("Camera copy regression");
  Console.WriteLine("Independent frames and isolated camera changes passed");
  var store=new LogStore(Path.GetFullPath(Path.Combine("work",Guid.NewGuid().ToString("N"))));
  store.Save("Test Hero","Test only",new[]{"Hi"});
  var dir=store.PhotoFolder("Test Hero");
  if(Path.GetFileName(dir)!="Screenshots" || store.List().Length!=1)throw new Exception("Gallery layout");
  string destinations="";
  using(var studio=new Studio(store,"",show=>destinations+=show?"D":"E",delegate(string path){})){
    var nav=studio.Controls.OfType<MainHeader>().Single();
    foreach(int width in new[]{1152,1536,1152}){
      studio.Width=width;
      int edge=230;
      foreach(Button item in nav.Controls){
        if(item.Left<edge||item.Right>width)throw new Exception("Studio header overlap");
        edge=item.Right;
      }
      if(edge!=width-26)throw new Exception("Studio action alignment");
    }
    foreach(string label in new[]{"Dashboard","Chat Recorder"})
      nav.Controls.OfType<Button>().Single(item=>item.Text==label).PerformClick();
    if(destinations!="DE")throw new Exception("Studio navigation");
    if(!studio.Controls.OfType<LiveView>().Any()||!studio.Controls.Cast<Control>().Any(c=>c.Text=="Timeline"))throw new Exception("Timeline alternative missing");
    if(!studio.Controls.Cast<Control>().Any(c=>c.Text=="Screenshot")||!studio.Controls.Cast<Control>().Any(c=>c.Text=="Free cam · F2"))throw new Exception("Live controls missing");
    studio.Sync(store,"","Test Hero");
    var controls=studio.Controls.Cast<Control>().ToArray();
    if(controls.Any(c=>c is NumericUpDown||c.Text=="Apply camera"||c.Text=="CAMERA PRESET"))
        throw new Exception("Legacy camera panel");
    foreach(var size in new[]{new System.Drawing.Size(1152,732),new System.Drawing.Size(1536,932)}){
     studio.Size=size;
     var recording=controls.Single(c=>c.Text=="RECORDING");
     var browse=controls.Single(c=>c.Text=="Browse…");
     var refresh=controls.Single(c=>c.Text=="Refresh");
     var edits=controls.Single(c=>c.Text=="Open edits folder");
     if(edits.Left!=browse.Left||edits.Right!=refresh.Right||edits.Top<=refresh.Bottom)throw new Exception("Edits folder alignment");
     var selector=controls.OfType<ComboBox>().Single(c=>c.Top==121);
     if(recording.Bottom>selector.Top||selector.Bottom>=browse.Top||browse.Right>=refresh.Left||
        browse.Top!=refresh.Top||refresh.Right>size.Width-20||browse.Left!=selector.Left)
         throw new Exception("Recording row overlap");
    }
    Console.WriteLine("Sidebar spacing passed at minimum and larger window sizes");
    if(!studio.Controls.OfType<CheckBox>().Single(c=>c.Text=="Direct mouse").Checked)throw new Exception("Direct mouse default");
    if(!studio.Controls.OfType<CheckBox>().Any(c=>c.Text=="Disable sound"))throw new Exception("Replay audio control");
    var toggle=studio.Controls.OfType<CheckBox>().Single(c=>c.Text=="Light preview");
    var bar=studio.Controls.OfType<TrackBar>().Single();
    if(toggle.Checked)throw new Exception("Full detail default");
    if(bar.Maximum>120){
      bar.Value=120;toggle.Checked=true;
      if(bar.Value!=30)throw new Exception("Light preview position");
      toggle.Checked=false;
      if(bar.Value!=120)throw new Exception("Full detail position");
    }
    if(controls.Any(c=>c.Text=="Edit in Demolisher"))throw new Exception("Removed editor button returned");
    if(!studio.Controls.Cast<Control>().Any(c=>c.Text=="Play"))throw new Exception("Replay button");
  }
  Console.WriteLine("Camera calculations, studio controls and gallery separation passed");
 }
}
