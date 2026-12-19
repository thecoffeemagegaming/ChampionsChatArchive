using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using Microsoft.Win32;

sealed class Studio:UserControl {
 readonly Color ink=Color.FromArgb(10,18,33),navy=Color.FromArgb(16,29,50),card=Color.FromArgb(32,48,73),gold=Color.FromArgb(255,198,72),mint=Color.FromArgb(108,228,206),muted=Color.FromArgb(179,199,223);
 LogStore store;
 readonly ReplaySurface surface=new ReplaySurface();
 Button play;
 Panel backdrop;
 internal bool Busy {get{return stop!=null;}}
 internal void StopPlayback(){if(stop!=null)stop.Cancel();}
 internal void Sync(LogStore logs,string current,string character){
  store=logs;
  string previous=demos.Text;
  demos.Items.Clear();person.Items.Clear();
  if(Directory.Exists(Demo.Folder))foreach(var file in new DirectoryInfo(Demo.Folder).GetFiles("*.demo").OrderByDescending(x=>x.LastWriteTime))demos.Items.Add(file.Name);
  int selected=demos.Items.IndexOf(Path.GetFileName(current??""));
  if(selected<0)selected=demos.Items.IndexOf(previous);
  if(demos.Items.Count>0)demos.SelectedIndex=Math.Max(0,selected);
  person.Items.AddRange(store.Characters());
  if(!string.IsNullOrWhiteSpace(character))person.Text=character;
  play.Enabled=render.Enabled=demos.Items.Count>0;
  if(demos.Items.Count==0)note.Text="No recordings found. Use /demo_record Name and /demo_record_stop in game, then click Refresh.";
 }
 readonly PictureBox image=new PictureBox();
 readonly ComboBox person=new ComboBox(),demos=new ComboBox(),preset=new ComboBox();
 readonly NumericUpDown distance=new NumericUpDown(),pitch=new NumericUpDown(),turn=new NumericUpDown(),start=new NumericUpDown();
 readonly TextBox title=new TextBox();
 readonly List<byte[]> frames=new List<byte[]>();
 readonly List<string> captions=new List<string>();
 Label note,caption,count;
 Button render,save,prev,next;
 int index;
 CancellationTokenSource stop;
 readonly List<Control> camera=new List<Control>();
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
  store=logs;Font=new Font("Segoe UI",10);
  BackColor=ink;ForeColor=Color.WhiteSmoke;
  DoubleBuffered=true;ResizeRedraw=true;ClientSize=new Size(1152,732);
  LabelAt("Demo player",94,11,338,36,ForeColor,19,true);
  LabelAt("CHAMPION COMPANION   /   STUDIO",96,47,410,21,mint,9,true);
  var backButton=Btn("Back to chats",465,20,159,back);backButton.Anchor=right;
  var chatButton=Btn("Read demo chat",637,20,151,()=>{if(demos.SelectedIndex>=0)readChat(Path.Combine(Demo.Folder,demos.Text));});chatButton.Anchor=right;
  var photos=Btn("Import photo",800,20,148,Import);photos.Anchor=right;
  Btn("My gallery",961,20,165,Gallery);
  Add(image,"",22,98,762,466);image.BackColor=Color.Black;image.SizeMode=PictureBoxSizeMode.Zoom;image.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Right;
  surface.Bounds=image.Bounds;surface.Visible=false;surface.BackColor=Color.Black;surface.Anchor=image.Anchor;Controls.Add(surface);
  caption=LabelAt("No photo selected",23,581,490,30,ForeColor,12,true);caption.Anchor=bottom|AnchorStyles.Right;
  count=LabelAt("",24,613,510,25,mint,10,false);count.Anchor=bottom|AnchorStyles.Right;
  prev=Btn("Previous",562,586,105,()=>Display(index-1));next=Btn("Next",678,586,106,()=>Display(index+1));
  prev.Anchor=next.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
  note=LabelAt("",24,657,750,63,muted,10,false);note.Anchor=bottom|AnchorStyles.Right;
  FieldLabel("RECORDING",96);Combo(demos,120,false);
  var refresh=Btn("Refresh",1033,87,93,()=>Sync(store,demos.Text,person.Text));refresh.Height=27;refresh.BringToFront();
  if(Directory.Exists(Demo.Folder))foreach(var f in new DirectoryInfo(Demo.Folder).GetFiles("*.demo").OrderByDescending(f=>f.LastWriteTime))demos.Items.Add(f.Name);
  if(demos.Items.Count>0)demos.SelectedIndex=Math.Max(0,demos.Items.IndexOf(Path.GetFileName(current??"")));
  FieldLabel("CAMERA PRESET",166);Combo(preset,189,false);
  preset.Items.AddRange(new[]{"Original recording","Full body","Close-up","Custom camera"});
  FieldLabel("DISTANCE          PITCH °          ROTATE °",238);
  Number(distance,830,263,93,2,100,1);Number(pitch,932,263,88,-70,70,0);Number(turn,1029,263,97,-180,180,0);
  FieldLabel("START TIME  /  SECONDS",311);Number(start,830,334,296,0,86400,0);
  camera.AddRange(new Control[]{distance,pitch,turn});
  preset.SelectedIndexChanged+=delegate{
   int mode=preset.SelectedIndex;
   if(mode==1||mode==2){distance.Value=mode==1?10.3m:4.7m;pitch.Value=mode==1?9:3;turn.Value=0;}
   foreach(var c in camera)c.Enabled=mode==3;
  };preset.SelectedIndex=0;
  play=Btn("Play demo",830,379,140,()=>Run(true));play.BackColor=gold;play.ForeColor=ink;
  render=Btn("Render frames",980,379,146,()=>Run(false));render.BackColor=Color.FromArgb(27,100,126);render.Enabled=demos.Items.Count>0;
  LabelAt("Isolated client   /   Allow 10 GB free",830,426,300,24,muted,9,false).Anchor=right;
  FieldLabel("SAVE UNDER CHARACTER",464);Combo(person,488,true);person.MaxLength=60;
  try{person.Items.AddRange(store.Characters());}catch(Exception e){note.Text=e.Message;}
  FieldLabel("PHOTO TITLE",536);Add(title,"",830,560,296,28);title.Anchor=right;title.MaxLength=90;
  save=Btn("Save to gallery",830,608,296,SavePhoto);save.BackColor=gold;save.ForeColor=ink;
  Btn("Open character folder",830,661,296,()=>Process.Start("explorer.exe","\""+Folder()+"\""));
  Disposed+=delegate{if(image.Image!=null)image.Image.Dispose();};
  Display(0);
  caption.Text="Select a recording to begin";
  note.Text="Play a trusted demo here or render stills for a character. Playback uses a temporary game copy.";
  backdrop=new Panel{Bounds=image.Bounds,Anchor=image.Anchor,BackColor=navy};
  backdrop.Paint+=delegate(object sender,PaintEventArgs e){Art.Crest(e.Graphics,backdrop.Width/2-55,backdrop.Height/2-100,2.1f);
   TextRenderer.DrawText(e.Graphics,"Choose a recording, then Play demo or Render frames.",Font,new Rectangle(10,backdrop.Height/2+30,backdrop.Width-20,48),mint,TextFormatFlags.HorizontalCenter|TextFormatFlags.WordBreak);};
  Controls.Add(backdrop);backdrop.BringToFront();surface.BringToFront();
 }
 void LoadFiles(string[] files){
  frames.Clear();captions.Clear();
  foreach(var f in files){frames.Add(File.ReadAllBytes(f));captions.Add(Path.GetFileNameWithoutExtension(f));}
  Display(0);
 }
 void Display(int i){
  if(image.Image!=null){image.Image.Dispose();image.Image=null;}
  if(backdrop!=null)backdrop.Visible=frames.Count==0;
  save.Enabled=frames.Count>0;prev.Enabled=next.Enabled=frames.Count>1;
  if(frames.Count==0){caption.Text="No photographs yet";count.Text="";title.Clear();return;}
  index=(i+frames.Count)%frames.Count;
  using(var ms=new MemoryStream(frames[index]))using(var im=Image.FromStream(ms))image.Image=new Bitmap(im);
  caption.Text=captions[index];title.Text=caption.Text;
  count.Text=String.Format("{0} / {1}     •     {2} × {3}",index+1,frames.Count,image.Image.Width,image.Image.Height);
 }
 void Import(){
  using(var d=new OpenFileDialog{Filter="JPEG screenshots|*.jpg;*.jpeg",Multiselect=true}){
   if(d.ShowDialog()==DialogResult.OK){LoadFiles(d.FileNames.Take(30).ToArray());note.Text="Imported for preview. Save the selected photo to keep it in your gallery.";}
  }
 }
 string Folder(){return store.PhotoFolder(person.Text);}
 void Gallery(){
  string folder=Folder();
  var files=new DirectoryInfo(folder).GetFiles("*.jpg").Where(f=>(f.Attributes&FileAttributes.ReparsePoint)==0).OrderByDescending(f=>f.LastWriteTimeUtc).Select(f=>f.FullName).Take(30).ToArray();
  if(files.Length==0){note.Text="No photos under this character yet. Use Save to gallery first.";return;}
  LoadFiles(files);note.Text="Showing the latest photos for "+person.Text+". Use Open character folder for all files.";
 }
 void SavePhoto(){
  string name=LogStore.Validate(title.Text,90);string folder=Folder();
  string path=Path.Combine(folder,name+".jpg");
  using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(frames[index],0,frames[index].Length);
  if(!person.Items.Contains(person.Text.Trim()))person.Items.Add(person.Text.Trim());
  note.Text="Saved "+path;
 }
 async void Run(bool playback){
  if(stop!=null){stop.Cancel();note.Text="Stopping and cleaning up the temporary client…";return;}
  if(demos.SelectedIndex<0)return;
  if(MessageBox.Show(this,"Use only trusted recordings. This launches a temporary copy of the game client and requires about 10 GB free. A game window may briefly appear during loading. Continue?",playback?"Play demo":"Render frames",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
  string file=Path.Combine(Demo.Folder,demos.Text);int mode=preset.SelectedIndex,sec=(int)start.Value;
  string label=preset.Text;decimal z=distance.Value,p=pitch.Value,t=turn.Value;
  Button active=playback?play:render;active.Text="Stop";stop=new CancellationTokenSource();
  foreach(Control c in Controls)if(c!=active && c!=surface && !(c is Label))c.Enabled=false;
  try{
   var token=stop.Token;
   Action<string> status=msg=>BeginInvoke(new Action(()=>note.Text=msg));
   Func<IntPtr,int,bool> attach=(h,id)=>(bool)Invoke(new Func<bool>(()=>surface.Attach(h,id)));
   var data=await Task.Run(()=>CaptureEngine.Run(file,mode,z,p,t,sec,status,token,Path.GetTempPath(),playback?attach:null));
   if(playback){note.Text="Playback finished.";return;}
   frames.Clear();frames.AddRange(data);captions.Clear();
   for(int i=1;i<=frames.Count;i++)captions.Add(Path.GetFileNameWithoutExtension(file)+" - "+label+" - "+sec+"s - "+i);
   note.Text="Rendered "+frames.Count+" frames. Choose a character and title to keep a frame.";
  }catch(OperationCanceledException){note.Text="Cancelled.";}catch(Exception e){note.Text=e.Message;}
  finally{
   foreach(Control c in Controls)c.Enabled=true;
   foreach(var c in camera)c.Enabled=mode==3;
   surface.ResetSurface();play.Text="Play demo";render.Text="Render frames";stop.Dispose();stop=null;
   if(playback){save.Enabled=frames.Count>0;prev.Enabled=next.Enabled=frames.Count>1;}else Display(frames.Count-1);
  }
 }
}
