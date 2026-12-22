using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Diagnostics;

sealed class Studio:UserControl {
 readonly Color ink=Color.FromArgb(10,18,33),navy=Color.FromArgb(16,29,50),card=Color.FromArgb(32,48,73),gold=Color.FromArgb(255,198,72),mint=Color.FromArgb(108,228,206),muted=Color.FromArgb(179,199,223);
 readonly ReplaySurface surface=new ReplaySurface();
 readonly ComboBox person=new ComboBox(),demos=new ComboBox(),preset=new ComboBox(),rate=new ComboBox();
 readonly NumericUpDown distance=new NumericUpDown(),pitch=new NumericUpDown(),turn=new NumericUpDown();
 readonly TextBox title=new TextBox();
 readonly CheckBox fast=new CheckBox();
 readonly CheckBox silent=new CheckBox();
 readonly CheckBox direct=new CheckBox{Checked=true};
 readonly TrackBar bar=new TrackBar();
 readonly Timer tick=new Timer{Interval=28};
 readonly Stopwatch clock=new Stopwatch();
 readonly List<string> files=new List<string>();
 readonly double[] rates={.25,.5,1,1.5,2,4};
 readonly List<Control> locked=new List<Control>();
 LogStore store;
 Label note,count,caption;
 Button play,halt,apply,save,rewind,forward;
 readonly LiveView live=new LiveView();
 System.Threading.CancellationTokenSource liveStop;
 Button liveButton,tools,edit;
 bool editing,large;
 Button free,restore,largeShot,largeFree,largeTools;
 Button pop,largePop;
 ReplayWindow popup;
 internal static Rectangle PlayerBounds(Size size){
  const int margin=14,header=78,sidebar=345,footer=124;
  return new Rectangle(margin,header+margin,size.Width-sidebar-2*margin,size.Height-footer-header-2*margin);
 }
 Rectangle LiveArea{get{return PlayerBounds(ClientSize);}}
 void PopOut(){
  if(popup!=null){DockReplay();return;}
  if(!live.Attached)return;
  if(large)LargeLive(false);
  var win=new ReplayWindow(live,DockReplay,CameraKey,SavePhoto,ToggleTools);
  try{
   win.OpenAt(FindForm());
   popup=win;
   surface.SetFrame(null);surface.Waiting("Live camera is in the pop-out window. Click Dock to bring it back.");surface.Visible=true;
   UpdateControls();
  }catch{if(live.Parent!=win)win.Dispose();throw;}
 }
 void DockReplay(){
  var win=popup;
  if(win==null)return;
  if(win.FullScreen)win.ToggleFull();
  live.MoveView(this,LiveArea);
  popup=null;surface.Visible=false;
  win.Dispose();UpdateTools();UpdateControls();
 }
 Label transport;
 LiveView docked;
 Button undock;
 void Header(bool show){
  foreach(Control c in Controls)
   if(c!=restore&&c!=undock&&c!=live&&c!=docked&&c.Top<60&&(c is Label||c is Button))c.Visible=show;
 }
 void Undock(){
  if(docked==null)return;
  docked.ReleaseEditor();docked.Dispose();docked=null;
  undock.Dispose();undock=null;Header(true);UpdateControls();
  if(!Busy&&photos==null)Sync(store,Selected,person.Text);
 }
 async Task Embed(Process editor){
  for(int i=0;i<80&&!editor.HasExited;i++){
   await Task.Delay(200);
   if(IsDisposed||Busy||editor.HasExited||!Visible||expanded||photos!=null)return;
   editor.Refresh();
   if(editor.MainWindowHandle==IntPtr.Zero||editor.MainWindowTitle.IndexOf("Demolisher",StringComparison.OrdinalIgnoreCase)<0)continue;
   docked=Add(new LiveView(),"",0,64,ClientSize.Width,ClientSize.Height-64);
   docked.Anchor=surface.Anchor;
   undock=Btn("Return to player",22,14,200,Undock);
   undock.BringToFront();Header(false);
   if(!docked.DockEditor(editor.MainWindowHandle,editor.Id))Undock();
   return;
  }
 }
 void CameraKey(){
  note.Text=live.FreeCamera()?"F2 sent to replay. WASD moves, Q rises, Z descends. Press F2 again to return.":"Click in the loaded scene and press F2.";
 }
 void LargeLive(bool value){
  largeShot.Text="Screenshot";large=value;Header(!value);restore.Visible=largeShot.Visible=largeFree.Visible=largeTools.Visible=value;
  live.Bounds=value?new Rectangle(0,60,Width,Height-60):LiveArea;largePop.Visible=value;
  if(value){live.BringToFront();foreach(var b in new[]{restore,largeShot,largeFree,largeTools,largePop})b.BringToFront();}
 }
 Label help;
 readonly List<Control> timeline=new List<Control>();
 Session session;
 Movie clip;
 bool playing,dragging,wasPlaying,changing,closing;
 int length,index=-1,offset;
 double position;
 string[] photos;
 string Selected{get{return demos.SelectedIndex<0?"":files[demos.SelectedIndex];}}
 internal bool EditorOpen{get{return docked!=null;}}
 internal bool Busy{get{return session!=null||liveStop!=null;}}
 internal void StopPlayback(){if(liveStop!=null){liveStop.Cancel();halt.Enabled=false;note.Text="Closing live camera…";return;}if(session!=null){closing=true;playing=false;tick.Stop();session.Close();note.Text="Closing renderer and clearing temporary files…";halt.Enabled=play.Enabled=apply.Enabled=false;}}
 internal void Sync(LogStore logs,string current,string character){
  store=logs;
  string previous=Selected;
  changing=true;
  try{
   demos.Items.Clear();files.Clear();person.Items.Clear();
   if(Directory.Exists(Demo.Folder))files.AddRange(new DirectoryInfo(Demo.Folder).GetFiles("*.demo").OrderByDescending(x=>x.LastWriteTime).Select(x=>x.FullName));
   try{files.InsertRange(0,DemoEditor.Edits(DemoEditor.Root));}
   catch(IOException){note.Text="Edits folder unavailable.";}
   catch(UnauthorizedAccessException){note.Text="Edits folder unavailable.";}
   string desired=Path.GetExtension(current??"").Equals(".demo",StringComparison.OrdinalIgnoreCase)?current:previous;
   if(!string.IsNullOrEmpty(desired)&&File.Exists(desired)&&!files.Contains(desired))files.Insert(0,desired);
   foreach(string f in files)demos.Items.Add((Path.GetDirectoryName(f)==DemoEditor.Folder(DemoEditor.Root)?"[Edit] ":"")+Path.GetFileName(f));
   if(files.Count>0)demos.SelectedIndex=Math.Max(0,files.IndexOf(desired));
   person.Items.AddRange(store.Characters());if(!string.IsNullOrWhiteSpace(character))person.Text=character;
  }finally{changing=false;}
  SelectFile();
 }
 void SelectFile(){
  if(changing||Busy)return;
  photos=null;surface.SetFrame(null);surface.Fit();index=-1;position=0;length=0;
  try{
   if(Selected=="")throw new IOException("Browse to a completed .demo file to begin.");
   length=Movie.Length(Selected);
   note.Text="Play starts Live camera. Choose Timeline for frame-by-frame browsing and numeric camera presets.";
   title.Text=Path.GetFileNameWithoutExtension(Selected);
  }catch(Exception ex){note.Text=ex.Message;}
  surface.Waiting(length>0?Path.GetFileName(Selected)+"\nPress Play for Live camera.":note.Text);
  bar.Maximum=Math.Max(1,length*fps-1);bar.Value=0;UpdateControls();
 }
 void Browse(){
  using(var d=new OpenFileDialog{Filter="Champions Online demo|*.demo",InitialDirectory=Demo.Folder}){
   if(d.ShowDialog(this)==DialogResult.OK)Sync(store,d.FileName,person.Text);
  }
 }
 const AnchorStyles bottom=AnchorStyles.Left|AnchorStyles.Bottom;
 const AnchorStyles right=AnchorStyles.Top|AnchorStyles.Right;
 T Add<T>(T c,string text,int x,int y,int w,int h) where T:Control{
  c.SetBounds(x,y,w,h);c.Text=text;c.ForeColor=ForeColor;c.BackColor=card;Controls.Add(c);return c;
 }
 Label LabelAt(string s,int x,int y,int w,int h,Color fg,float size,bool bold){
  var l=Add(new Label(),s,x,y,w,h);l.Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular);l.BackColor=x>=800?navy:ink;l.ForeColor=fg;l.AutoEllipsis=true;return l;
 }
 void FieldLabel(string text,int y){LabelAt(text,830,y,298,21,mint,9,true).Anchor=right;}
 Button Btn(string s,int x,int y,int w,Action act){
  var b=Add(new ActionButton(),s,x,y,w,36);
  b.Click+=delegate{try{act();}catch(Exception ex){note.Text=ex.Message;}};
  if(x>=800)b.Anchor=right;return b;
 }
 void Combo(ComboBox c,int y,bool edit){
  Add(c,"",830,y,296,29);c.FlatStyle=FlatStyle.Flat;c.Anchor=right;
  c.DropDownStyle=edit?ComboBoxStyle.DropDown:ComboBoxStyle.DropDownList;
  if(!edit){c.DrawMode=DrawMode.OwnerDrawFixed;c.ItemHeight=22;c.DrawItem+=delegate(object sender,DrawItemEventArgs e){
   int i=e.Index<0?c.SelectedIndex:e.Index;
   using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0?Color.FromArgb(33,75,98):card))e.Graphics.FillRectangle(b,e.Bounds);
   if(i>=0 && i<c.Items.Count)TextRenderer.DrawText(e.Graphics,c.Items[i].ToString(),Font,e.Bounds,ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
  };}
 }
 void Number(NumericUpDown n,int x,int y,int w,int min,int max,int digits){
  Add(n,"",x,y,w,30);n.Minimum=min;n.Maximum=max;n.DecimalPlaces=digits;n.Increment=digits>0?.1m:1m;n.Anchor=right;n.BorderStyle=BorderStyle.FixedSingle;
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);
  using(var b=new SolidBrush(navy))e.Graphics.FillRectangle(b,ClientSize.Width-345,78,345,ClientSize.Height-78);
  using(var pen=new Pen(card))e.Graphics.DrawLine(pen,0,77,ClientSize.Width,77);
  Art.Crest(e.Graphics,21,10,1.1f);
 }

 public Studio(LogStore logs,string current,Action back,Action<string> readChat){
  store=logs;Font=new Font("Segoe UI",10);BackColor=ink;ForeColor=Color.WhiteSmoke;
  DoubleBuffered=true;ResizeRedraw=true;ClientSize=new Size(1152,732);
  LabelAt("Demo player",94,11,338,36,ForeColor,19,true);
  LabelAt("CHAMPION COMPANION   /   STUDIO",96,47,350,21,mint,9,true);
  var b=Btn("Back to chats",465,20,159,back);b.Anchor=right;locked.Add(b);
  b=Btn("Read demo chat",637,20,151,()=>{if(Selected!="")readChat(Selected);});b.Anchor=right;locked.Add(b);
  b=Btn("Import photo",800,20,148,Import);b.Anchor=right;locked.Add(b);
  locked.Add(Btn("My gallery",961,20,165,Gallery));
  surface.Expand=Expand;
  Add(surface,"",22,95,762,431);surface.BackColor=Color.Black;surface.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Right;
  Add(live,"",22,95,762,431);live.Anchor=surface.Anchor;live.Visible=false;live.BackColor=Color.Black;
  caption=LabelAt("",22,539,482,28,ForeColor,11,true);caption.Anchor=bottom|AnchorStyles.Right;
  count=LabelAt("",507,539,275,28,mint,10,true);count.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;count.TextAlign=ContentAlignment.TopRight;
  Add(bar,"",18,566,774,32);bar.Anchor=surface.Anchor&~AnchorStyles.Top;bar.AutoSize=false;bar.Height=31;bar.TickStyle=TickStyle.None;bar.BackColor=ink;
  bar.MouseDown+=delegate{dragging=true;wasPlaying=playing;playing=false;};
  bar.Scroll+=delegate{if(dragging)count.Text=Stamp(bar.Value)+"  /  "+Stamp(bar.Maximum+1);else Seek(bar.Value);};
  bar.MouseUp+=delegate{dragging=false;playing=wasPlaying;Seek(bar.Value);};
  play=Btn("Play",22,608,104,Toggle);play.BackColor=gold;play.ForeColor=ink;
  rewind=Btn("−10 s",134,608,78,()=>Step(-1));forward=Btn("+10 s",220,608,78,()=>Step(1));
  halt=Btn("Stop",306,608,80,StopPlayback);
  foreach(var x in new[]{play,rewind,forward,halt})x.Anchor=bottom;
  Add(direct,"Direct mouse",390,610,116,32);direct.Anchor=bottom;direct.BackColor=ink;direct.Font=new Font("Segoe UI",9);
  direct.CheckedChanged+=delegate{note.Text=direct.Checked?"The replay handles mouse input directly. Click the scene, press F2 and try right-drag.":"Compatibility mode uses the previous embedded player. Mouse turning may be limited.";};
  Add(rate,"",397,612,103,30);rate.DropDownStyle=ComboBoxStyle.DropDownList;rate.FlatStyle=FlatStyle.Flat;rate.Anchor=bottom;
  rate.Items.AddRange(new[]{"0.25×","0.5×","1×","1.5×","2×","4×"});rate.SelectedIndex=2;
  var fullView=Btn("Expand",507,608,76,()=>{if(liveStop!=null)LargeLive(true);else if(surface.HasFrame)Expand();else note.Text="Play a recording or load a photo to expand the picture.";});fullView.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
  timeline.Add(fullView);
  pop=Btn("Pop out",594,608,190,PopOut);pop.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;pop.Visible=false;pop.BackColor=mint;pop.ForeColor=ink;
  foreach(var x in new[]{Btn("−",590,608,52,()=>surface.Zoom(-.25f)),Btn("Fit",650,608,74,surface.Fit),Btn("+",732,608,52,()=>surface.Zoom(.25f))}){timeline.Add(x);x.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;}
  transport=LabelAt("",22,566,762,35,mint,10,true);transport.Anchor=bottom|AnchorStyles.Right;transport.Visible=false;
  note=LabelAt("",187,660,596,65,muted,10,false);note.Anchor=bottom|AnchorStyles.Right;
  const string settings=@"HKEY_CURRENT_USER\Software\ChampionsChatArchive\Preferences";
  Add(silent,"Disable sound",22,654,155,34);silent.Anchor=bottom;silent.BackColor=ink;
  try{silent.Checked=object.Equals(Microsoft.Win32.Registry.GetValue(settings,"ReplaySilent",0),1);}
  catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}catch(IOException){}
  silent.CheckedChanged+=delegate{
   note.Text=silent.Checked?"Sound disabled for Live camera and Timeline.":"Replay sound enabled.";
   try{Microsoft.Win32.Registry.SetValue(settings,"ReplaySilent",silent.Checked?1:0,Microsoft.Win32.RegistryValueKind.DWord);}
   catch(Exception){note.Text+=" This choice could not be saved for next time.";}
  };
  FieldLabel("RECORDING",96);Combo(demos,121,false);locked.Add(demos);
  demos.SelectedIndexChanged+=delegate{SelectFile();};
  b=Btn("Browse",951,87,82,Browse);b.Height=27;locked.Add(b);
  b=Btn("Refresh",1039,87,87,()=>Sync(store,Selected,person.Text));b.Height=27;locked.Add(b);
  LabelAt("CAMERA PRESET",830,166,145,21,mint,9,true).Anchor=right;
  Add(fast,"Light preview",979,159,147,28);fast.BackColor=navy;fast.Anchor=right;fast.Font=new Font("Segoe UI",9);
  fast.CheckedChanged+=delegate{
   double seconds=(double)bar.Value/fps;
   fps=fast.Checked?Movie.PreviewFPS:Movie.FPS;
   bar.Maximum=Math.Max(1,length*fps-1);
   bar.Value=Math.Min(bar.Maximum,(int)Math.Round(seconds*fps));position=bar.Value;
   surface.SetFrame(null);surface.Waiting("Press Play to load at "+Stamp(bar.Value));
   note.Text=fast.Checked?"Light preview samples 3 frames/s at up to 1280 × 800. Stop and uncheck for full detail.":"Full detail at 12 frames/s. Live camera uses the live window size.";
   UpdateControls();
  };
  Combo(preset,189,false);
  preset.Items.AddRange(new[]{"Original recording","Full body","Close-up","Custom camera"});
  FieldLabel("DISTANCE          PITCH °          ROTATE °",238);
  Number(distance,830,263,93,2,100,1);Number(pitch,932,263,88,-70,70,0);Number(turn,1029,263,97,-180,180,0);
  preset.SelectedIndexChanged+=delegate{
   int m=preset.SelectedIndex;
   if(m==1||m==2){distance.Value=m==1?10.3m:4.7m;pitch.Value=m==1?9:3;turn.Value=0;}
   distance.Enabled=pitch.Enabled=turn.Enabled=m==3;
  };
  distance.Value=10;pitch.Value=9;preset.SelectedIndex=0;
  apply=Btn("Apply camera",830,315,144,()=>{if(!Busy)Start();else Request((int)position,playing);});apply.BackColor=Color.FromArgb(27,100,126);
  liveButton=Btn("Timeline",982,315,144,()=>{if(session!=null)StartLive();else Start();});liveButton.BackColor=mint;liveButton.ForeColor=ink;
  free=Btn("Free cam · F2",982,315,144,CameraKey);free.BackColor=mint;free.ForeColor=ink;
  restore=Btn("Restore view",18,12,195,()=>LargeLive(false));restore.Visible=false;
  tools=Btn("Hide tools",830,315,144,ToggleTools);
  largeTools=Btn("Hide tools",225,12,142,ToggleTools);
  largeFree=Btn("Free cam · F2",379,12,155,CameraKey);
  largeShot=Btn("Screenshot",546,12,170,SavePhoto);
  largePop=Btn("Pop out",728,12,130,PopOut);largePop.Visible=false;
  largeShot.Visible=largeFree.Visible=largeTools.Visible=false;
  var feedback=new Timer{Interval=1400};
  feedback.Tick+=delegate{largeShot.Text="Screenshot";if(popup!=null)popup.Saved(false);feedback.Stop();};
  largeShot.TextChanged+=delegate{if(largeShot.Text=="Saved!"){feedback.Stop();feedback.Start();}};
  Disposed+=delegate{feedback.Dispose();};
  help=LabelAt("",830,357,295,48,muted,9,false);help.Anchor=right;
  edit=Btn("Edit in Demolisher",830,406,197,EditDemo);
  Btn("Edits",1035,406,91,delegate{
   string folder=DemoEditor.Folder(DemoEditor.Root);
   if(!Directory.Exists(folder)){note.Text="Open a recording in Demolisher to create your edits folder.";return;}
   FileGuard.Destination(folder,"check",false);
   Process.Start("explorer.exe","\""+folder+"\"");
  });
  FieldLabel("SAVE UNDER CHARACTER",447);Combo(person,473,true);person.MaxLength=60;
  FieldLabel("PHOTO TITLE",523);Add(title,"",830,549,296,28);title.Anchor=right;title.MaxLength=90;
  save=Btn("Save frame to gallery",830,600,296,SavePhoto);save.BackColor=gold;save.ForeColor=ink;
  Btn("Open character folder",830,657,296,()=>Process.Start("explorer.exe","\""+store.PhotoFolder(person.Text)+"\""));
  tick.Tick+=delegate{TickPlayer();};
  Disposed+=delegate{tick.Dispose();};
  Sync(store,current,"");
 }
 int fps=Movie.FPS;
 string Stamp(int frame){return TimeSpan.FromSeconds(frame/fps).ToString(@"hh\:mm\:ss");}
 async void EditDemo(){
  if(EditorOpen||Busy||editing||photos!=null||length<1)return;
  string source=Selected;
  try{
   string exe=DemoEditor.Choose(this);
   if(exe==null)return;
   editing=true;UpdateControls();
   note.Text="Preparing local edit…";
   Directory.CreateDirectory(DemoEditor.Root);
   string copy=await Task.Run(()=>DemoEditor.Prepare(DemoEditor.Root,source));
   if(IsDisposed)return;
   DemoEditor.Verify(exe);
   using(var editor=Process.Start(DemoEditor.LaunchInfo(exe,copy))){
    if(!Busy&&Selected==source&&photos==null)Sync(store,copy,person.Text);
    note.Text="Save in Demolisher, then click Refresh to see new versions marked [Edit].";
    await Embed(editor);
    await Task.Run(()=>editor.WaitForExit());
    if(!IsDisposed)Undock();
   }
   if(!IsDisposed&&!Busy&&photos==null&&Selected==copy){
    Sync(store,copy,person.Text);
    note.Text="Edits refreshed. Choose a saved version in Recording to play it or read its chat.";
   }
  }catch(Exception e){if(!IsDisposed)note.Text=e.Message;}
  finally{editing=false;if(!IsDisposed)UpdateControls();}
 }
 void ToggleTools(){
  live.Toolbar=!live.Toolbar;
  UpdateTools();
 }
 void UpdateTools(){
  if(popup!=null)popup.RefreshTools();
  tools.Text=largeTools.Text=live.Toolbar?"Hide tools":"Show tools";
  transport.Text=live.Toolbar?"Top left    |    Rewind to start     Play     Pause     Slower     Faster":"Show tools for playback controls. Click in the scene and press F2 for free camera.";
 }
 async void StartLive(){
  if(EditorOpen||liveStop!=null||closing||length<1||photos!=null)return;
  if(MessageBox.Show(this,"Open this trusted demo in live mode? Live camera uses about 10 GB of temporary space. Game archives are reused until you exit. A window may appear during loading.","Live camera",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
  int seconds=bar.Value/fps;
  string source=Selected;
  if(session!=null)StopPlayback();
  liveStop=new System.Threading.CancellationTokenSource();
  var token=liveStop.Token;
  try{
   live.Silent=silent.Checked;
   live.DirectMouse=direct.Checked;
   live.Toolbar=true;UpdateTools();
   UpdateControls();
   while(session!=null)await Task.Delay(100,token);
   token.ThrowIfCancellationRequested();
   live.Bounds=LiveArea;surface.Visible=false;live.Visible=true;live.BringToFront();
   var handle=live.Handle;
   note.Text="Preparing live camera…";
   await Task.Run(()=>Realtime.Run(source,seconds,live,s=>Invoke(new Action(()=>{note.Text=s;UpdateControls();})),token));
   note.Text="Live replay ended.";
  }catch(OperationCanceledException){note.Text="Live camera stopped.";}
  catch(Exception e){note.Text=e.Message;}
  finally{
   if(large)LargeLive(false);
   live.ResetSurface();DockReplay();surface.Visible=true;
   if(!surface.HasFrame)surface.Waiting("Press Play for Live camera.");
   liveStop.Dispose();liveStop=null;UpdateControls();
  }
 }
 void UpdateControls(){
  edit.Enabled=!editing&&!Busy&&length>0&&photos==null;
  bool active=liveStop!=null;
  bool ready=active&&live.Attached&&!liveStop.IsCancellationRequested;
  foreach(var c in new Control[]{bar,play,rewind,forward,rate})c.Visible=!active;
  foreach(var c in timeline.Skip(1))c.Visible=!active;
  pop.Visible=active;pop.Enabled=largePop.Enabled=ready;
  pop.Text=popup==null?"Pop out":"Dock player";
  caption.Visible=count.Visible=!active||popup!=null;
  transport.Visible=active&&popup!=null;
  free.Enabled=tools.Enabled=largeFree.Enabled=largeShot.Enabled=largeTools.Enabled=ready;
  save.Text=active?"Save live screenshot":"Save frame to gallery";
  liveButton.Text=session==null?"Timeline":"Live camera";
  foreach(var c in timeline)c.Enabled=!active;
  timeline[0].Enabled=!active||(ready&&popup==null);
  free.Visible=active;liveButton.Visible=!active;
  silent.Enabled=!Busy&&photos==null;
  silent.Text=Busy?(silent.Checked?"Sound off":"Sound on"):"Disable sound";
  direct.Visible=!Busy&&photos==null;
  fast.Enabled=!Busy&&photos==null;
  preset.Enabled=!active;
  distance.Enabled=pitch.Enabled=turn.Enabled=!active&&preset.SelectedIndex==3;
  tools.Visible=active;apply.Visible=!active;
  liveButton.Enabled=!active&&!closing&&photos==null&&length>0;
  help.Text=active?"Click in the scene. F2 toggles free camera. Try right-drag to turn.":"Play opens Live camera. Timeline uses the camera preset and preview settings.";
  bool gallery=photos!=null;
  play.Enabled=!gallery&&length>0&&!closing;play.Text=playing?"Pause":"Play";
  halt.Enabled=Busy&&!closing;apply.Enabled=!gallery&&length>0&&!closing;
  rewind.Enabled=forward.Enabled=gallery?photos.Length>1:length>0;
  rewind.Text=gallery?"Prev":"−10 s";forward.Text=gallery?"Next":"+10 s";
  bar.Enabled=gallery||length>0;rate.Enabled=!gallery;rate.Visible=session!=null&&!active;
  save.Enabled=surface.HasFrame;
  foreach(var c in locked)c.Enabled=!Busy;
  caption.Text=gallery?Path.GetFileName(photos[bar.Value]):Path.GetFileName(Selected)+(session!=null&&session.Current!=null?"    •    "+preset.Items[session.Current.Mode].ToString():"");
  if(active){
   play.Enabled=rewind.Enabled=forward.Enabled=bar.Enabled=rate.Enabled=false;
   save.Enabled=ready;
   halt.Enabled=!liveStop.IsCancellationRequested;
   if(ready)note.Text=popup==null?"Top left controls restart, play, pause and change speed. Pop out for full screen (F11).":"Use F11 in the pop-out for full screen. Escape restores the window. Close it to dock.";
   count.Text=ready?(live.NativeInput?"LIVE  •  DIRECT MOUSE":"LIVE  •  EMBEDDED"):"LIVE CAMERA";return;
  }
  count.Text=gallery?(bar.Value+1)+" / "+photos.Length:Stamp(bar.Value)+"  /  "+Stamp(length*fps);
 }
 bool expanded;
 void Expand(){
  expanded=!expanded;surface.BringToFront();surface.Focus();surface.Fit();
  if(expanded){surface.Dock=DockStyle.Fill;}
  else{surface.Dock=DockStyle.None;surface.Bounds=new Rectangle(22,95,ClientSize.Width-390,ClientSize.Height-301);surface.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;}
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(liveStop!=null&&key==Keys.F11&&live.Attached&&popup==null){
   if((msg.LParam.ToInt64()&0x40000000)==0){PopOut();if(popup!=null)popup.ToggleFull();}
   return true;
  }
  if(liveStop!=null&&key==Keys.F2){if((msg.LParam.ToInt64()&0x40000000)==0)CameraKey();return true;}
  if(large&&key==Keys.Escape){LargeLive(false);return true;}
  if(liveStop==null&&(expanded||surface.Focused)){
   if(key==Keys.Escape&&expanded){Expand();return true;}
   if(key==Keys.Space&&play.Enabled){Toggle();return true;}
   if(key==Keys.Left||key==Keys.Right){Step(key==Keys.Left?-1:1);return true;}
   if(key==Keys.Home){Seek(0);return true;}
  }
  return base.ProcessCmdKey(ref msg,key);
 }
 void Toggle(){
  if(liveStop!=null)return;
  if(!Busy){StartLive();return;}
  if(clip.Ended&&clip.Ready==0){Request((int)position,true);return;}
  if(!playing&&clip.Ended&&clip.Ready>0&&index==clip.Ready-1){Seek(0);}
  playing=!playing;clock.Restart();UpdateControls();
 }
 void Step(int dir){
  Seek(photos!=null?bar.Value+dir:bar.Value+dir*fps*10);
 }
 void Seek(int target){
  target=Math.Max(0,Math.Min(target,bar.Maximum));
  if(photos!=null){ShowPhoto(target);return;}
  if(!Busy){bar.Value=target;position=target;surface.SetFrame(null);surface.Waiting("Press Play to load at "+Stamp(target));UpdateControls();return;}
  int local=target-clip.First*fps;
  if(local>=clip.Requested && local<clip.Ready){position=target;ShowFrame(local);clock.Restart();}
  else if(clip.CanWaitFor(local)){
   position=target;index=-1;bar.Value=target;clock.Restart();
   surface.SetFrame(null);surface.Waiting("Buffering to "+Stamp(target)+"…");UpdateControls();
   note.Text="Buffering to "+Stamp(target)+"…";
  }else Request(target,playing);
 }
 void Request(int target,bool run){
  target=Math.Max(0,Math.Min(target,bar.Maximum));
  int sec=target/fps;
  clip=new Movie{First=sec,Duration=length,FrameRate=fps,Silent=silent.Checked};
  session.Request(new Session.Job{Source=Selected,Mode=preset.SelectedIndex,Distance=distance.Value,Pitch=pitch.Value,Yaw=turn.Value,Clip=clip});
  playing=run;index=-1;offset=sec*fps;position=target;bar.Value=target;
  surface.Fit();surface.SetFrame(null);surface.Waiting("Preparing "+preset.Text+" at "+Stamp(target)+"…");UpdateControls();clock.Restart();
 }
 async void Start(){
  if(EditorOpen||Busy||length<1||MessageBox.Show(this,"Play this trusted recording? The first load needs about 10 GB free. Temporary game archives are reused until you exit. A window may flash during loading. The player shows silent rendered frames.","Prepare demo",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
  session=new Session{Fast=fast.Checked};Request(bar.Value,true);tick.Start();
  try{await Task.Run(()=>session.Run());note.Text="Playback files cleared. Game archives stay cached until exit.";}
  catch(OperationCanceledException){note.Text="Player stopped.";}
  catch(Exception ex){note.Text=ex.Message;}
  finally{tick.Stop();if(!surface.HasFrame)surface.Waiting(note.Text);session.Dispose();session=null;closing=false;playing=false;UpdateControls();}
 }
 void TickPlayer(){
  if(closing||session==null)return;
  note.Text=string.IsNullOrEmpty(session.Message)?clip.Status:session.Message;
  if(!surface.HasFrame && clip.Ready==0)surface.Waiting(note.Text);
  double elapsed=clock.Elapsed.TotalSeconds;clock.Restart();
  if(clip.Ready==0){if(clip.Ended){playing=false;UpdateControls();}return;}
  if(index<0){
   int desired=Math.Max(0,(int)position-offset);
   if(clip.Ready<=desired&&!clip.Ended){surface.Waiting("Loading camera at "+Stamp((int)position)+"…");return;}
   if(clip.Ended&&clip.Ready<=desired&&desired>=fps){Request((int)position,playing);return;}
   int first=Math.Min(clip.Ready-1,desired);
   position=offset+first;ShowFrame(first);clock.Restart();return;
  }
  if(dragging||!playing)return;
  if(rate.SelectedIndex<0)return;
  int last=offset+clip.Ready-1;
  position=Math.Min(last+0.999,position+elapsed*fps*rates[rate.SelectedIndex]);
  int wanted=(int)position-offset;
  if(wanted!=index)ShowFrame(wanted);
  if(!clip.Ended && index==clip.Ready-1)note.Text="Buffering… Pause to build a buffer. For continuous playback, choose Live camera.";
  if(clip.Ended && index==clip.Ready-1){
   if(last<bar.Maximum-2*fps&&clip.Ready>fps*3){Request(last+1,true);return;}
   playing=false;UpdateControls();
  }
 }
 void ShowFrame(int n){
  try{
   using(var raw=new Bitmap(clip.Frame(n))){
    // Omit the bottom diagnostic strip generated by the movie renderer.
    surface.SetFrame(raw.Clone(new Rectangle(0,0,raw.Width,raw.Height-(int)Math.Ceiling(raw.Height*.035)),raw.PixelFormat));
   }
   index=n;clip.Position=n;bar.Value=Math.Min(bar.Maximum,offset+n);UpdateControls();
  }catch(Exception e){playing=false;note.Text=e.Message;UpdateControls();}
 }
 void SavePhoto(){
  if(liveStop!=null){
   try{
   if(string.IsNullOrWhiteSpace(person.Text)){
    if(large)LargeLive(false);
    note.Text="Enter a character name before saving a screenshot.";FindForm().Activate();person.Focus();return;
   }
   string name=LogStore.Validate(title.Text,90)+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".jpg";
   string target=Path.Combine(store.PhotoFolder(person.Text),name);
   using(var image=live.Snapshot())
   using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    image.Save(output,System.Drawing.Imaging.ImageFormat.Jpeg);
   if(!person.Items.Contains(person.Text.Trim()))person.Items.Add(person.Text.Trim());
   note.Text="Saved "+target;
   if(large||popup!=null)largeShot.Text="Saved!";
   if(popup!=null)popup.Saved(true);
   return;
   }catch(Exception error){
    if(large)LargeLive(false);
    note.Text=error.Message;return;
   }
  }
  playing=false;UpdateControls();
  var stem=LogStore.Validate(title.Text,90);
  string suffix=photos==null?"-"+Stamp(bar.Value).Replace(':','-')+"-"+(bar.Value%fps).ToString("D2"):"";
  if(photos==null&&fast.Checked)suffix+="-preview";
  string path=Path.Combine(store.PhotoFolder(person.Text),stem+suffix+".jpg");
  surface.SaveImage(path);if(!person.Items.Contains(person.Text.Trim()))person.Items.Add(person.Text.Trim());
  MessageBox.Show(this,"Saved "+path,"Gallery");
 }
 void Import(){
  using(var d=new OpenFileDialog{Filter="JPEG screenshots|*.jpg;*.jpeg",Multiselect=true}){
   if(d.ShowDialog()==DialogResult.OK)LoadPhotos(d.FileNames);
  }
 }
 void Gallery(){
  LoadPhotos(new DirectoryInfo(store.PhotoFolder(person.Text)).GetFiles("*.jpg").Where(f=>(f.Attributes&FileAttributes.ReparsePoint)==0).OrderByDescending(f=>f.LastWriteTimeUtc).Select(f=>f.FullName).ToArray());
 }
 void LoadPhotos(string[] paths){
  if(paths.Length==0){note.Text="No saved photos for this character.";return;}
  photos=paths;bar.Maximum=paths.Length-1;ShowPhoto(0);note.Text="Select a demo or click Refresh to return to playback.";
 }
 void ShowPhoto(int n){
  try{
   using(var im=new Bitmap(photos[n]))surface.SetFrame(new Bitmap(im));
   title.Text=Path.GetFileNameWithoutExtension(photos[n]);bar.Value=n;surface.Fit();UpdateControls();
  }catch(Exception e){note.Text=e.Message;}
 }
}
