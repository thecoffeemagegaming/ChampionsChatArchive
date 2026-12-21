using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Net;

class Demo {
 public const string Folder=@"C:\Program Files (x86)\Steam\steamapps\common\Champions Online\Champions Online\Live\demos";
 static string Field(string s,string key){
  var m=Regex.Match(s,@"(?m)^[ \t]*"+key+@"[ \t]+([^\n]*)");
  string v=m.Groups[1].Value.Trim();
  if(v.Length>=2 && v[0]=='"' && v[v.Length-1]=='"')v=v.Substring(1,v.Length-2);
  return v.Replace("\\\\","\\").Replace("\\\"","\"").Replace("\\&","&").Replace("\\> ","> ");
 }
 static string Who(string body,string key){
  var m=Regex.Match(body,@"(?m)^[ \t]*"+key+@"\s*\{([^}]*)\}");
  string n=Field(m.Groups[1].Value,"Pchname"),h=Field(m.Groups[1].Value,"Pchhandle");
  return n+(h==""?"":"@"+h);
 }
 public static string[] Read(string file){
  List<string> list=new List<string>();string time="0";
  using(var fs=new FileStream(FileGuard.DemoSource(file),FileMode.Open,FileAccess.Read,FileShare.Read))
  using(var r=new StreamReader(fs,Encoding.UTF8,true)){
   string line;
   while((line=r.ReadLine())!=null){

    line=line.TrimStart();
    if(line=="Messages")time="0";
    if(line.StartsWith("Time "))time=line.Substring(5).Trim();
    if(!line.StartsWith("Message <&ChatLog_AddMessage "))continue;
    string body=line.Replace(@"\\r\\n","\n");
    string text=Field(body,"Text"),kind=Field(body,"Type"),ch=Field(body,"Channeldisplay");
    if(text=="")continue;
    if(kind=="Channel" && ch=="")ch=Field(body,"Channel");
    if(ch=="")ch=kind==""?"Other":kind;
    string from=Who(body,"From"),to=Who(body,"To");
    double seconds;double.TryParse(time,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out seconds);
    var t=TimeSpan.FromSeconds(seconds);
    list.Add(string.Format("[+{0:00}:{1:00}:{2:00}] [{3}] {4}{5}: {6}",(int)t.TotalHours,t.Minutes,t.Seconds,ch,from,to==""?"":" → "+to,text));
   }
  }
  return list.ToArray();
 }
}

class Entry {
 public Entry WithText(string text){
  if(text==Text)return this;
  var copy=(Entry)MemberwiseClone();copy.Text=text;return copy;
 }
 public Entry InCharacter(){
  if(Regex.IsMatch(Channel,@"^(?:OOC|Out[ -]of[ -]character)$",RegexOptions.IgnoreCase) ||
     Regex.IsMatch(Who,@"^(?:OOC|Out[ -]of[ -]character)$",RegexOptions.IgnoreCase) ||
     Regex.IsMatch(Text,@"^\s*(?:OOC\s*[:\-]|\[OOC\]|\(OOC\))",RegexOptions.IgnoreCase))return null;
  if(!Text.Contains("((")&&!Text.Contains("))"))return this;
  string clean=Regex.Replace(Text,@"[ \t]*\(\(.*?\)\)[ \t]*"," ").Trim();
  if(clean.StartsWith("((")||clean.EndsWith("))")||clean.Length==0)return null;
  int open=clean.IndexOf("((",StringComparison.Ordinal);
  if(open>=0)clean=clean.Substring(0,open).TrimEnd();
  return clean.Length==0?null:WithText(clean);
 }
 public bool CanJoin(Entry other){
  return Who.Length!=0 && !IsInfo() && !other.IsInfo() &&
    string.Equals(Who,other.Who,StringComparison.OrdinalIgnoreCase) &&
    string.Equals(Channel,other.Channel,StringComparison.OrdinalIgnoreCase);
 }

 public string Time,Channel,Who,Text,Names;
 public Entry(string line){
  var m=Regex.Match(line,@"^(?<stamp>\[[+]?\d+:\d+(?::\d+)?(?: ?[AP]M)?\])?\s*(?:\[(?<ch>[^\]]+)\]\s*)?(?<body>.*)$",RegexOptions.IgnoreCase);
  Time=m.Groups["stamp"].Value;Channel=m.Groups["ch"].Value;
  if(Channel=="")Channel="Unlabeled";
  string body=m.Groups["body"].Value;
  if(Channel.Contains("@") && body.StartsWith(":")){body=Channel+body;Channel="Unlabeled";}
  int cut=body.IndexOf(": ",StringComparison.Ordinal);
  if(cut<0 && body.Contains("@"))cut=body.IndexOf(':');
  Who=cut<0?"":body.Substring(0,cut);
  Text=cut<0?body:body.Substring(cut+1).TrimStart();
  Identify();
  Names=Regex.Replace(Who,@"\s*@[^\s:→\[\],]+","");
 }
 public string Render(bool hide,bool time,bool channel,bool strip=false){
  var n=strip&&!IsInfo()?(hide?"":string.Join(" → ",Handles)):(hide?Names:Who);
  return (time && Time!=""?Time+" ":"")+(channel && Channel!="Unlabeled"?"["+Channel+"] ":"")+(n==""?"":n+": ")+Text;
 }
 public string[] Characters,Handles;
 public void Identify(){
  var players=new List<string>();var accounts=new List<string>();
  if(!IsInfo())foreach(string part in Regex.Split(Who,@"\s*(?:→|->)\s*")){
   string p=part.Trim();
   if(p.Contains("@")||Regex.IsMatch(Channel,@"^(Tell|Private|Whisper)",RegexOptions.IgnoreCase))
    p=Regex.Replace(p,@"^(?:From|To|Tell from|Tell to)\s+","",RegexOptions.IgnoreCase);
   p=p.Trim('[',']',' ');
   var account=Regex.Match(p,@"@[^@\s\[\],:()<>]+");
   if(account.Success){accounts.Add(account.Value);p=p.Substring(0,account.Index).Trim(' ','(','[');}
   if(p.Length>0 && p.Length<=80)players.Add(p);
  }
  Characters=players.ToArray();Handles=accounts.ToArray();
 }
 public bool Blocked(HashSet<string> chars,HashSet<string> accounts){
  return Characters.Any(chars.Contains)||Handles.Any(accounts.Contains);
 }
 public bool Match(HashSet<string> channels,string person,string query,bool hide){
  return channels.Contains(Channel) && (person==""||Characters.Any(x=>string.Equals(x,person,StringComparison.OrdinalIgnoreCase))) && Render(hide,true,true).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
 }
 public static Entry[] Paste(string value){
  return Regex.Split(value,"\r\n|\r|\n").Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>new Entry(x.Trim())).ToArray();
 }
 public bool IsInfo(){
  return Regex.IsMatch(Channel,@"^(Info(?:rmation(?:al)?)?|System|Notification[s]?|Admin|Server|Combat(?: Log)?|Loot|Reward[s]?|Error|Tip[s]?|Announcement[s]?)$",RegexOptions.IgnoreCase)
   || (Channel=="Unlabeled" && Regex.IsMatch(Who,@"^(?:Info(?:rmation)?|System|Notification|Server|Error|Tip|Loot|Reward)$",RegexOptions.IgnoreCase));
 }
 public bool Keep(bool skipInfo,string[] omit){
  if(skipInfo && IsInfo())return false;
  string full=Render(false,true,true);
  return !omit.Any(x=>full.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0);
 }
 public static int[] Selected(string[] lines,int start,int length){
  var result=new List<int>();int offset=0;
  for(int i=0;i<lines.Length;i++){
   if(offset<start+length && start<offset+lines[i].Length && length>0)result.Add(i);
   offset+=lines[i].Length+2;
  }
  return result.ToArray();
 }
 public static string Html(string title,string[] lines){
  return "<!doctype html><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'><title>"+WebUtility.HtmlEncode(title)+"</title><style>body{max-width:860px;margin:5% auto;padding:0 5%;background:#101927;color:#e4eaf3;font:17px/1.65 Segoe UI,sans-serif}h1{color:#68e0c8}p{white-space:pre-wrap;overflow-wrap:anywhere;border-bottom:1px solid #253447;padding-bottom:14px}</style><h1>"+WebUtility.HtmlEncode(title)+"</h1>"+string.Join("",lines.Select(x=>"<p>"+WebUtility.HtmlEncode(x)+"</p>"));
 }
}
class ActionButton:Button{
 bool over;
 public ActionButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;UseMnemonic=false;Font=new Font("Segoe UI",9.5f,FontStyle.Bold);}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=false;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  Graphics g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  var c=Enabled?(over?ControlPaint.Light(BackColor,.14f):BackColor):Color.FromArgb(29,41,63);
  g.Clear(Parent.BackColor);
  using(var path=Art.Round(0,0,Width-1,Height-1,7))
  using(var b=new SolidBrush(c)){g.FillPath(b,path);if(Focused)g.DrawPath(Pens.White,path);}
  TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?ForeColor:Color.FromArgb(129,148,174),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
 }
}
static class Art{
 public static System.Drawing.Drawing2D.GraphicsPath Round(int x,int y,int w,int h,int r){
  var p=new System.Drawing.Drawing2D.GraphicsPath();int d=r*2;
  p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
 }
 public static void Crest(Graphics g,int x,int y,float scale){
  var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(scale/2,scale/2);
  g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  using(var ink=new SolidBrush(Color.FromArgb(13,28,56)))
  using(var gold=new SolidBrush(Color.FromArgb(255,199,64)))
  using(var cyan=new SolidBrush(Color.FromArgb(82,202,255)))
  using(var face=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(14,8,85,79),Color.White,Color.FromArgb(207,240,255),85f))
  using(var edge=new Pen(Color.FromArgb(13,28,56),3.5f))
  using(var body=new System.Drawing.Drawing2D.GraphicsPath()){
   edge.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
   body.StartFigure();body.AddBezier(12,43,12,-5,101,-8,101,43);
   body.AddBezier(101,43,101,66,84,81,61,82);
   body.AddBezier(61,82,50,92,38,98,26,99);
   body.AddBezier(26,99,34,90,36,82,35,78);
   body.AddBezier(35,78,21,72,12,60,12,43);body.CloseFigure();
   g.FillPath(cyan,body);
   var save=g.Save();g.SetClip(body);g.TranslateTransform(0,-6);g.FillPath(face,body);g.Restore(save);
   g.DrawPath(edge,body);
   g.FillPolygon(gold,new[]{new Point(5,19),new Point(34,31),new Point(55,37),new Point(81,30),new Point(104,17),new Point(98,41),new Point(60,51),new Point(14,42)});
   using(var mask=new System.Drawing.Drawing2D.GraphicsPath()){
    mask.AddLines(new[]{new Point(6,25),new Point(35,30),new Point(57,36),new Point(79,30),new Point(104,23),new Point(97,44)});
    mask.AddBezier(97,44,93,57,76,59,66,53);mask.AddLine(66,53,57,48);mask.AddLine(57,48,48,53);
    mask.AddBezier(48,53,31,62,17,52,14,42);mask.CloseFigure();g.FillPath(ink,mask);
   }
   g.FillPolygon(Brushes.White,new[]{new Point(22,36),new Point(48,42),new Point(37,48),new Point(28,46)});
   g.FillPolygon(Brushes.White,new[]{new Point(92,35),new Point(66,42),new Point(77,48),new Point(86,46)});
   for(int i=0;i<3;i++)g.FillEllipse(ink,38+15*i,60,8,8);
   g.FillPolygon(gold,new[]{new Point(57,9),new Point(60,17),new Point(69,19),new Point(60,22),new Point(57,30),new Point(54,22),new Point(45,19),new Point(54,17)});
  }g.Restore(state);
 }
}
class Welcome:Panel{
 public Welcome(){DoubleBuffered=true;ResizeRedraw=true;}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);Graphics g=e.Graphics;int w=Width,h=Height;
  using(var sky=new System.Drawing.Drawing2D.LinearGradientBrush(ClientRectangle,Color.FromArgb(17,30,54),Color.FromArgb(29,56,92),90f))g.FillRectangle(sky,ClientRectangle);
  var rand=new Random(43);
  using(var stars=new SolidBrush(Color.FromArgb(110,137,190,233)))for(int i=0;i<w/9;i++)g.FillEllipse(stars,rand.Next(w),rand.Next(h),2,2);
  for(int layer=0;layer<2;layer++){
   using(var b=new SolidBrush(layer==0?Color.FromArgb(23,42,70):Color.FromArgb(12,23,42)))
   using(var window=new SolidBrush(layer==0?Color.FromArgb(65,100,144):Color.FromArgb(178,143,83)))
   for(int x=-4;x<w;){
    int bw=rand.Next(18,50),bh=rand.Next(15,50)+(Math.Abs(x-w/2)>w*.33?rand.Next(20,80):0)-layer*13;
    g.FillRectangle(b,x,h-bh,bw,bh);
    if(bh>75){g.FillRectangle(b,x+bw/3,h-bh-9,bw/3,10);g.FillRectangle(b,x+bw/2,h-bh-32,2,32);}
    for(int j=x+5;j<x+bw-4;j+=8)for(int k=h-bh+6;k<h;k+=10)if(rand.Next(6)==0)g.FillRectangle(window,j,k,3,4);
    x+=bw+rand.Next(1,5);
   }
  }
  int cy=h/2-12;Art.Crest(g,w/2-43,cy-104,1.65f);
  using(var font=new Font("Segoe UI",17,FontStyle.Bold))TextRenderer.DrawText(g,"Start with a conversation",font,new Rectangle(0,cy-12,w,40),Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
  TextRenderer.DrawText(g,"Paste chat or drop a .demo or .txt file here",Font,new Rectangle(0,cy+29,w,26),Color.FromArgb(188,210,236),TextFormatFlags.HorizontalCenter);
 }
}
partial class Library:Form{
 Studio studio;
 void OpenStudio(){
  if(studio==null){
   studio=new Studio(library,source,delegate{studio.Hide();AllowDrop=true;},delegate(string path){
    if(rows.Length>0 && !path.Equals(source,StringComparison.OrdinalIgnoreCase) && MessageBox.Show(this,"Replace the current chat preview? Save changes first.","Read demo chat",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
    studio.Hide();AllowDrop=true;
    if(path.Equals(source,StringComparison.OrdinalIgnoreCase))ShowBoard(false);else OpenFile(path);
   });
   studio.Visible=false;Controls.Add(studio);studio.Dock=DockStyle.Fill;
  }
  studio.Sync(library,source,board.Visible&&roster.SelectedIndex>0?roster.Text:ownerName);
  AllowDrop=false;studio.Show();studio.BringToFront();studio.Focus();
 }
 Color card=Color.FromArgb(30,44,65),mint=Color.FromArgb(110,228,201),soft=Color.FromArgb(174,195,218);
 TextBox title=new TextBox(),search=new TextBox();
 RichTextBox preview=new RichTextBox();
 ComboBox people=new ComboBox(),demos=new ComboBox();
 CheckedListBox channels=new CheckedListBox();
 CheckBox names=new CheckBox(),times=new CheckBox(),labels=new CheckBox();
 Label info=new Label(),total=new Label();
 Button txt,html;
 string source="";
 Entry[] rows=new Entry[0];string[] shown=new string[0];
 bool filling;
 int request;
 string logs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Champions Chat Archive");
 T Put<T>(T c,string s,int x,int y,int w,int h) where T:Control{
  c.Text=s;c.SetBounds(x,y,w,h);c.ForeColor=ForeColor;c.BackColor=(c is Label||c is CheckBox)?BackColor:card;
  Controls.Add(c);return c;
 }
 void Caption(string text,int x,int y,int w){var l=Put(new Label(),text,x,y,w,21);l.BackColor=x<284?navy:BackColor;l.ForeColor=soft;l.Font=new Font("Segoe UI",9,FontStyle.Bold);}
 Button ButtonAt(string text,int x,int y,int w,Action act){
  var b=Put(new ActionButton(),text,x,y,w,36);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
  b.Click+=delegate{try{act();}catch(Exception e){info.Text=e.Message;}};return b;
 }
 void Combo(ComboBox box,int x,int y,int w){
  Put(box,"",x,y,w,30);box.DropDownStyle=ComboBoxStyle.DropDownList;box.FlatStyle=FlatStyle.Flat;
  box.DrawMode=DrawMode.OwnerDrawFixed;box.ItemHeight=22;
  box.DrawItem+=delegate(object sender,DrawItemEventArgs e){
   int i=e.Index<0?box.SelectedIndex:e.Index;
   using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0?Color.FromArgb(32,75,104):card))e.Graphics.FillRectangle(b,e.Bounds);
   if(i>=0&&i<box.Items.Count)TextRenderer.DrawText(e.Graphics,box.Items[i].ToString(),Font,new Rectangle(e.Bounds.X+5,e.Bounds.Y,e.Bounds.Width-7,e.Bounds.Height),ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
  };
 }
 Welcome welcome=new Welcome();
 Color navy=Color.FromArgb(16,27,46),gold=Color.FromArgb(255,197,75);
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;int w=ClientSize.Width,h=ClientSize.Height;
  using(var b=new SolidBrush(navy)){g.FillRectangle(b,0,80,284,h-80);g.FillRectangle(b,305,236,w-327,h-352);}
  using(var b=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0,0,w,80),Color.FromArgb(24,44,75),Color.FromArgb(13,24,43),0f))g.FillRectangle(b,0,0,w,80);
  using(var b=new SolidBrush(Color.FromArgb(16,110,187,255)))for(int i=365;i<520;i+=17)g.FillPolygon(b,new[]{new Point(i,0),new Point(i+7,0),new Point(i-43,80),new Point(i-50,80)});
  Art.Crest(g,17,9,1.2f);
  using(var f=new Font("Segoe UI",17,FontStyle.Bold))TextRenderer.DrawText(g,"CHAMPION",f,new Point(86,10),Color.White);
  using(var f=new Font("Segoe UI",9,FontStyle.Bold))TextRenderer.DrawText(g,"C O M P A N I O N",f,new Point(90,44),gold);
  using(var pen=new Pen(Color.FromArgb(44,63,90))){
   g.DrawLine(pen,0,79,w,79);g.DrawLine(pen,284,80,284,h);g.DrawLine(pen,305,278,w-22,278);
   g.DrawLine(pen,20,224,264,224);g.DrawLine(pen,20,h-236,264,h-236);
  }
 }
 void FieldBox(TextBox box,int x,int y,int width){
  box.BorderStyle=BorderStyle.None;box.Font=new Font("Segoe UI",11);
  Put(box,"",x+10,y+7,width-20,24);
  var border=Put(new Panel(),"",x,y,width,35);border.BackColor=card;border.SendToBack();
  box.Anchor=border.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
 }
 void Highlight(){
  if(shown.Length==0||shown.Length>600)return;
  int pos=0;
  for(int i=0;i<shown.Length;i++){
   string line=shown[i];int offset=0;
   foreach(Match match in Regex.Matches(line,@"\G\[[^\]]+\] ")){
    preview.Select(pos+match.Index,match.Length);preview.SelectionColor=match.Value.Contains(":")?soft:mint;offset+=match.Length;
   }
   int colon=line.IndexOf(": ",offset,StringComparison.Ordinal);
   if(colon>offset && line.Length>visible[i].Text.Length && colon==line.Length-visible[i].Text.Length-2){
    preview.Select(pos+offset,colon-offset+1);preview.SelectionColor=gold;
   }
   pos+=line.Length+2;
  }
  preview.Select(0,0);preview.ScrollToCaret();
 }
 public Library(){
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="Champion Companion "+BuildInfo.Version;Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(10,18,33);ForeColor=Color.FromArgb(230,238,250);
  DoubleBuffered=true;ResizeRedraw=true;ClientSize=new Size(1060,680);StartPosition=FormStartPosition.CenterScreen;
  var right=AnchorStyles.Top|AnchorStyles.Right;
  welcome.Click+=delegate{PasteWindow();};welcome.Cursor=Cursors.Hand;
  SetupUpdates();
  var player=ButtonAt("Demo player",291,21,139,OpenStudio);player.BackColor=Color.Teal;player.Anchor=right;
  FormClosing+=delegate(object sender,FormClosingEventArgs e){if(studio!=null&&studio.EditorOpen){e.Cancel=true;MessageBox.Show("Choose Return to player to detach Demolisher before closing.");return;}if(studio!=null&&studio.Busy){studio.StopPlayback();e.Cancel=true;MessageBox.Show("Stopping playback and clearing the temporary copy. Close again after cleanup.");}};
  var paste=ButtonAt("Paste chat",604,21,144,PasteWindow);paste.BackColor=gold;paste.ForeColor=BackColor;paste.Anchor=right;
  ButtonAt("Open demo",760,21,136,()=>Pick(false)).Anchor=right;
  ButtonAt("Open log",908,21,130,()=>Pick(true)).Anchor=right;
  Caption("RECORDINGS",20,100,142);var refresh=ButtonAt("Refresh",182,92,82,RefreshFiles);refresh.Height=28;
  Combo(demos,20,128,244);demos.DropDownWidth=440;
  demos.SelectedIndexChanged+=delegate{if(!filling && demos.SelectedIndex>0)OpenFile(Path.Combine(Demo.Folder,demos.Text));};
  Caption("CHARACTER",20,165,235);Combo(people,20,187,244);people.SelectedIndexChanged+=delegate{Filter();};
  Caption("CHANNELS",20,240,234);Put(channels,"",20,265,244,122);channels.CheckOnClick=true;channels.BorderStyle=BorderStyle.None;channels.BackColor=navy;
  channels.ItemCheck+=delegate{if(!filling)BeginInvoke(new Action(Filter));};
  ButtonAt("All",20,395,62,()=>SelectChannels(1));ButtonAt("None",90,395,72,()=>SelectChannels(0));ButtonAt("No tells",170,395,94,()=>SelectChannels(2));
  Caption("DISPLAY AND EXPORT",20,461,244);
  int y=487;foreach(var c in new[]{names,times,labels,skip}){
   Put(c,c==names?"Hide @handles":c==times?"Show timestamps":c==labels?"Show channel labels":"Hide info and system lines",20,y,248,26);c.BackColor=navy;c.Checked=c!=skip;c.CheckedChanged+=delegate{Filter();};y+=30;
  }
  ButtonAt("Reset filters",20,621,244,ResetFilters);
  foreach(Control sidebar in Controls)if(sidebar.Left<284 && sidebar.Top>=395)sidebar.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
  channels.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left;
  Caption("SESSION TITLE",305,96,240);FieldBox(title,305,118,320);
  download=ButtonAt("Download",638,118,124,()=>SaveLog(null));download.BackColor=gold;download.ForeColor=BackColor;download.Anchor=right;
  txt=ButtonAt("Save TXT",774,118,122,()=>Save(false));html=ButtonAt("Save HTML",908,118,130,()=>Save(true));txt.Anchor=html.Anchor=right;txt.BackColor=html.BackColor=Color.FromArgb(25,101,127);
  Caption("SEARCH MESSAGES",305,166,265);FieldBox(search,305,188,342);search.TextChanged+=delegate{Filter();};
  Caption("EXCLUDE PHRASES   •   SEPARATE WITH ;",662,166,370);FieldBox(omit,662,188,376);omit.TextChanged+=delegate{Filter();};
  foreach(Control c in Controls)if(c.Top>=164&&c.Top<=198&&c.Left>=662)c.Anchor=right;
  var label=Put(new Label(),"Conversation",321,246,177,28);label.BackColor=navy;label.Font=new Font("Segoe UI",12,FontStyle.Bold);
  Put(total,"",530,245,491,27);total.Anchor=right;total.BackColor=navy;total.ForeColor=mint;total.TextAlign=ContentAlignment.MiddleRight;
  Put(ooc,"Hide OOC",323,282,146,30);ooc.BackColor=navy;
  Put(chain,"Join consecutive messages",480,282,275,30);chain.BackColor=navy;
  link=ButtonAt("Join selected",854,282,166,JoinSelection);link.Height=30;link.Anchor=right;
  tips.SetToolTip(ooc,"Hide OOC channels and labels, ((comments)), and lines starting with (( or ending with )).");
  tips.SetToolTip(chain,"Combine adjacent messages with identical sender, recipient and channel. Keep the first timestamp.");
  tips.SetToolTip(link,"Highlight two or more adjacent messages from one speaker to join them. Click Clear joins to restore all.");
  ooc.CheckedChanged+=delegate{Filter();};chain.CheckedChanged+=delegate{Filter();};
  preview.SelectionChanged+=delegate{link.Text=linked.Count>0 && preview.SelectionLength==0?"Clear joins":"Join selected";};
  preview.ReadOnly=true;preview.DetectUrls=false;preview.BorderStyle=BorderStyle.None;preview.Font=new Font("Segoe UI",11.5f);
  Put(preview,"",323,324,697,222);preview.BackColor=navy;preview.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Bottom|AnchorStyles.Right;preview.HideSelection=false;
  Put(welcome,"",305,319,733,245);welcome.Anchor=preview.Anchor;welcome.BringToFront();
  var cut=ButtonAt("Exclude selected",305,578,164,Exclude);cut.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
  restore=ButtonAt("Undo",481,578,85,delegate{if(undo.Count==0)return;foreach(var r in undo.Pop())hidden.Remove(r);Filter();info.Text="Last exclusion undone.";});restore.Anchor=cut.Anchor;
  manage=ButtonAt("Characters & @handles",691,578,347,Manage);manage.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;manage.BackColor=Color.FromArgb(28,83,113);
  Put(info,"",305,628,733,48);info.ForeColor=soft;info.Anchor=AnchorStyles.Left|AnchorStyles.Bottom|AnchorStyles.Right;
  AllowDrop=true;DragEnter+=delegate(object o,DragEventArgs e){if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  DragDrop+=delegate(object o,DragEventArgs e){var files=(string[])e.Data.GetData(DataFormats.FileDrop);if(files.Length>0)OpenFile(files[0]);};
  BuildDashboard();ResetFilters();RefreshFiles();
  info.Text="Game files are read-only. Ctrl+V to paste chat. Only visible messages are exported.";
  MinimumSize=new Size(1168,772);
  Shown+=delegate{int available=Screen.FromControl(this).WorkingArea.Height;Height=Math.Max(Height,Math.Min(925,available-48));CenterToScreen();if(!StartStorage()){Close();return;}var args=Environment.GetCommandLineArgs();if(args.Length==2){if(args[1]=="--paste")PasteWindow();else if(args[1]=="--player"){ShowBoard(true);OpenStudio();}else OpenFile(args[1]);}else ShowBoard(true);};
 }
 void RefreshFiles(){
  filling=true;
  try{
   demos.Items.Clear();demos.Items.Add("Select a finished recording…");
   if(Directory.Exists(Demo.Folder))foreach(var f in new DirectoryInfo(Demo.Folder).GetFiles("*.demo").OrderByDescending(f=>f.LastWriteTime))demos.Items.Add(f.Name);
   demos.SelectedIndex=Math.Max(0,demos.Items.IndexOf(Path.GetFileName(source)));
   info.Text=(demos.Items.Count-1)+" recordings found in the game's demos folder.";
  }finally{filling=false;}
 }
 TextBox omit=new TextBox();
 CheckBox skip=new CheckBox();
 HashSet<Entry> hidden=new HashSet<Entry>();
 Stack<Entry[]> undo=new Stack<Entry[]>();
 Entry[] visible=new Entry[0];
 Button restore;
 HashSet<string> blockedNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase),blockedAccounts=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 bool noNames;
 Button manage;
 void Manage(){
  using(var dlg=new Form{Text="Characters and accounts",Font=Font,BackColor=BackColor,ForeColor=ForeColor,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(760,530),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
   dlg.Controls.Add(new Label{Text="Check names to hide their messages, including tells to or from them. An account hides all its characters.",Left=20,Top=15,Width=718,Height=46});
   var boxes=new CheckedListBox[2];
   for(int i=0;i<2;i++){
    int x=20+i*366;
    var old=i==0?blockedNames:blockedAccounts;
    var values=rows.SelectMany(r=>i==0?r.Characters:r.Handles).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(v=>v).ToArray();
    dlg.Controls.Add(new Label{Text=(i==0?"CHARACTERS":"@HANDLES")+"   ("+values.Length+")",Left=x,Top=65,Width=344,Height=24,ForeColor=mint});
    var box=new CheckedListBox{Left=x,Top=91,Width=350,Height=246,CheckOnClick=true,HorizontalScrollbar=true,BackColor=card,ForeColor=ForeColor,BorderStyle=BorderStyle.None};
    boxes[i]=box;dlg.Controls.Add(box);
    foreach(var val in values)box.Items.Add(val,old.Contains(val));
   }
   var strip=new CheckBox{Text="Hide character names in message headers",Left=20,Top=345,Width=355,Height=30,Checked=noNames};
   var handles=new CheckBox{Text="Hide @handles in message headers",Left=386,Top=345,Width=354,Height=30,Checked=names.Checked};
   var note=new Label{Text="These two options keep the messages. Names and @mentions inside message text are unchanged.",Left=20,Top=390,Width=715,Height=50,ForeColor=soft};
   var clear=new Button{Text="Uncheck everyone",Left=20,Top=460,Width=178,Height=40,BackColor=card,FlatStyle=FlatStyle.Flat};
   clear.Click+=delegate{foreach(var b in boxes)for(int k=0;k<b.Items.Count;k++)b.SetItemChecked(k,false);};
   var ok=new Button{Text="Apply filters",Left=568,Top=460,Width=166,Height=40,BackColor=Color.Teal,FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.OK};
   var cancel=new ActionButton{Text="Cancel",Left=423,Top=460,Width=130,Height=40,BackColor=card,FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
   dlg.Controls.AddRange(new Control[]{strip,handles,note,clear,ok,cancel});dlg.AcceptButton=ok;dlg.CancelButton=cancel;
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   blockedNames=new HashSet<string>(boxes[0].CheckedItems.Cast<string>(),StringComparer.OrdinalIgnoreCase);
   blockedAccounts=new HashSet<string>(boxes[1].CheckedItems.Cast<string>(),StringComparer.OrdinalIgnoreCase);
   noNames=strip.Checked;names.Checked=handles.Checked;Filter();
   info.Text=rows.Count(r=>r.Blocked(blockedNames,blockedAccounts))+" messages excluded by character or account. Original text is unchanged.";
  }
 }
 CheckBox ooc=new CheckBox(),chain=new CheckBox();
 Button link;
 ToolTip tips=new ToolTip();
 HashSet<Entry> linked=new HashSet<Entry>();
 List<List<Entry>> originals=new List<List<Entry>>();
 void JoinSelection(){
  if(linked.Count>0 && preview.SelectionLength==0){linked.Clear();Filter();info.Text="Manual joins cleared.";return;}
  var indices=Entry.Selected(shown,preview.SelectionStart,preview.SelectionLength);
  if(indices.Length<2){info.Text="Select at least two consecutive messages from one speaker in the same channel.";return;}
  var batch=indices.SelectMany(i=>originals[i]).ToArray();
  int first=Array.IndexOf(rows,batch[0]);
  for(int j=1;j<batch.Length;j++){
   if(rows[first+j]!=batch[j]||!batch[0].CanJoin(batch[j])){
    info.Text="Join only adjacent lines with the same speaker, channel and recipient. Hidden messages break a chain.";return;
   }
  }
  foreach(var item in batch.Skip(1))linked.Add(item);
  Filter();info.Text="Joined lines use the first timestamp. Clear joins restores the individual lines.";
 }
 void Compose(HashSet<string> chosen,string who,string[] terms){
  originals.Clear();
  var output=new List<Entry>();
  var pieces=new List<string>();
  Entry previous=null,head=null;
  Action flush=delegate{
   if(head!=null)output.Add(head.WithText(string.Join(" ",pieces)));
   pieces.Clear();head=null;
  };
  string query=search.Text.Trim();
  foreach(var row in rows){
   var clean=ooc.Checked?row.InCharacter():row;
   if(clean==null||hidden.Contains(row)||row.Blocked(blockedNames,blockedAccounts)||!row.Keep(skip.Checked,terms)||!clean.Match(chosen,who,query,names.Checked)){
    previous=null;continue;
   }
   if(previous==null||!(chain.Checked||linked.Contains(row))||!previous.CanJoin(row)){
    flush();head=clean;originals.Add(new List<Entry>());
   }
   originals[originals.Count-1].Add(row);pieces.Add(clean.Text);previous=row;
  }
  flush();visible=output.ToArray();
  link.Enabled=!chain.Checked && (linked.Count>0||visible.Length>1);
  link.Text=linked.Count>0 && preview.SelectionLength==0?"Clear joins":"Join selected";
 }
 void Exclude(){
  var batch=Entry.Selected(shown,preview.SelectionStart,preview.SelectionLength).SelectMany(i=>originals[i]).ToArray();
  if(batch.Length==0){info.Text="Highlight part of a message in the preview first. You can select multiple messages.";return;}
  int pos=preview.SelectionStart;
  undo.Push(batch);foreach(var row in batch)hidden.Add(row);
  Filter();preview.Select(Math.Min(preview.TextLength,pos),0);preview.ScrollToCaret();
  info.Text="Excluded "+batch.Length+" messages. Undo restores the last selection. Reset filters restores everything.";
 }
 public static string NormalizePaste(string s){
  return (s??"").Replace("\0","").Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n");
 }
 public static string ReadText(IDataObject data){
  if(data==null)return "";
  foreach(var format in new[]{DataFormats.UnicodeText,DataFormats.Text,DataFormats.OemText,DataFormats.StringFormat}){
   var text=data.GetData(format,true) as string;
   if(!string.IsNullOrWhiteSpace(text))return NormalizePaste(text);
  }
  return "";
 }
 static string ClipboardText(){
  for(int i=0;i<5;i++){
   try{var value=ReadText(Clipboard.GetDataObject());if(value.Length>0)return value;}
   catch(System.Runtime.InteropServices.ExternalException){if(i==4)throw new Exception("Clipboard busy. Wait a moment and click Paste from clipboard again.");}
   System.Threading.Thread.Sleep(80);
  }
  throw new Exception("No text found. Select the game chat history, press Ctrl+C, then try again.");
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(studio!=null&&studio.Visible)return base.ProcessCmdKey(ref msg,key);
  if(!findLog.Focused && (key==(Keys.Control|Keys.V)||key==(Keys.Shift|Keys.Insert)) && !title.Focused && !search.Focused && !omit.Focused){
   PasteWindow(true);return true;
  }
  return base.ProcessCmdKey(ref msg,key);
 }
 void PasteWindow(){PasteWindow(false);}
 void PasteWindow(bool immediate){
  using(var f=new Form{Text="Paste chat history",Font=Font,BackColor=BackColor,ForeColor=ForeColor,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(760,520),MinimizeBox=false,KeyPreview=true}){
   f.MinimumSize=f.Size;
   var help=new Label{Text="Paste your chat below, then click Import chat.",Left=18,Top=21,Width=480,Height=30};
   var paste=new ActionButton{Text="Paste from clipboard",Left=534,Top=13,Width=208,Height=36,BackColor=Color.Teal,FlatStyle=FlatStyle.Flat,Anchor=AnchorStyles.Top|AnchorStyles.Right};
   var box=new RichTextBox{Left=18,Top=63,Width=724,Height=356,MaxLength=int.MaxValue,DetectUrls=false,AcceptsTab=true,ScrollBars=RichTextBoxScrollBars.Vertical,BackColor=card,ForeColor=ForeColor,Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top|AnchorStyles.Bottom};
   var number=new Label{Left=18,Top=435,Width=407,Height=73,Anchor=AnchorStyles.Bottom|AnchorStyles.Left,Text="Click Paste from clipboard or press Ctrl+V.",ForeColor=mint};
   var go=new ActionButton{Text="Import chat",Left=590,Top=451,Width=152,Height=39,Anchor=AnchorStyles.Bottom|AnchorStyles.Right,DialogResult=DialogResult.OK,BackColor=Color.Teal,FlatStyle=FlatStyle.Flat,Enabled=false};
   var cancel=new ActionButton{Text="Cancel",Left=455,Top=451,Width=120,Height=39,Anchor=AnchorStyles.Bottom|AnchorStyles.Right,DialogResult=DialogResult.Cancel,BackColor=card,FlatStyle=FlatStyle.Flat};
   box.TextChanged+=delegate{go.Enabled=!string.IsNullOrWhiteSpace(box.Text);number.Text=box.TextLength.ToString("N0")+" characters   /   Import replaces the current preview";};
   Action insert=delegate{
    try{string text=ClipboardText();box.Focus();box.SelectedText=text;box.ScrollToCaret();}
    catch(Exception e){number.Text=e.Message;}
   };
   paste.Click+=delegate{insert();};
   f.KeyDown+=delegate(object sender,KeyEventArgs e){
    if(e.KeyData==(Keys.Control|Keys.V)||e.KeyData==(Keys.Shift|Keys.Insert)){e.SuppressKeyPress=true;insert();}
   };
   var menu=new ContextMenuStrip();
   menu.Items.Add("Paste plain text",null,delegate{insert();});
   menu.Items.Add("Select all",null,delegate{box.SelectAll();});
   box.ContextMenuStrip=menu;f.FormClosed+=delegate{menu.Dispose();};
   f.Controls.AddRange(new Control[]{box,help,paste,number,go,cancel});f.CancelButton=cancel;
   f.Shown+=delegate{box.Focus();if(immediate)insert();};
   if(f.ShowDialog(this)!=DialogResult.OK)return;
   var imported=Entry.Paste(box.Text);if(imported.Length==0)return;
   ShowBoard(false);ownerName="";request++;source="";rows=imported;title.Text="Chat "+DateTime.Now.ToString("yyyy-MM-dd HHmmss");
   filling=true;demos.SelectedIndex=0;filling=false;ResetFilters();
   info.Text="Pasted chat is in memory only. Highlight unwanted messages and click Exclude selected. Save before opening another log.";
  }
 }
 void Pick(bool log){
  using(var d=new OpenFileDialog{Filter=log?"Text logs|*.txt":"Game demos|*.demo",InitialDirectory=log?logs:Demo.Folder}){
   if(d.ShowDialog()==DialogResult.OK)OpenFile(d.FileName);
  }
 }
 async void OpenFile(string file){
  ShowBoard(false);ownerName="";int id=++request;
  try{
   string ext=Path.GetExtension(file).ToLowerInvariant();if(ext!=".demo" && ext!=".txt")throw new Exception("Choose a .demo or .txt file.");
   info.Text="Reading "+Path.GetFileName(file)+"…";source="";rows=new Entry[0];ResetFilters();
   var result=await Task.Run(()=> (ext==".demo"?Demo.Read(file):File.ReadAllLines(FileGuard.TextSource(file))).Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>new Entry(x)).ToArray());
   if(id!=request||IsDisposed)return;
   rows=result;source=Path.GetFullPath(file);title.Text=Path.GetFileNameWithoutExtension(file);
   var parent=Directory.GetParent(source);
   if(parent!=null && parent.Parent!=null && parent.Parent.FullName.Equals(library.Location,StringComparison.OrdinalIgnoreCase))ownerName=parent.Name;
   RefreshFiles();ResetFilters();
   info.Text=Path.GetFileName(file)+(rows.Length==0?"   •   No readable chat found. Check that recording has stopped.":"   •   Only the filtered messages will be saved."+(ext==".demo"?" Times are relative to the start of the recording.":""));
  }catch(Exception e){if(id==request)info.Text="Could not open file. "+e.Message;}
 }
 void ResetFilters(){
  blockedNames.Clear();blockedAccounts.Clear();noNames=false;
  filling=true;linked.Clear();ooc.Checked=false;chain.Checked=false;hidden.Clear();undo.Clear();skip.Checked=false;omit.Clear();search.Clear();people.Items.Clear();people.Items.Add("All characters");
  foreach(var p in rows.SelectMany(r=>r.Characters).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x))people.Items.Add(p);
  people.SelectedIndex=0;channels.Items.Clear();
  foreach(var ch in rows.Select(x=>x.Channel).Distinct().OrderBy(x=>x))channels.Items.Add(ch,true);
  filling=false;Filter();
 }
 void SelectChannels(int mode){
  filling=true;for(int i=0;i<channels.Items.Count;i++)channels.SetItemChecked(i,mode==1||(mode==2&&!Regex.IsMatch(channels.Items[i].ToString(),@"^(Private|Tell|Whisper)",RegexOptions.IgnoreCase)));
  filling=false;Filter();
 }
 void Filter(){
  if(filling)return;
  var chosen=new HashSet<string>(channels.CheckedItems.Cast<string>());
  string who=people.SelectedIndex>0?people.Text:"";
  var terms=omit.Text.Split(';').Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
  Compose(chosen,who,terms);
  manage.Enabled=rows.Length>0;
  manage.Text="Characters & @handles"+(blockedNames.Count+blockedAccounts.Count>0?"  ("+(blockedNames.Count+blockedAccounts.Count)+" hidden)":"");
  restore.Enabled=undo.Count>0;
  shown=visible.Select(r=>r.Render(names.Checked,times.Checked,labels.Checked,noNames)).ToArray();
  preview.Clear();preview.SelectionColor=ForeColor;
  preview.Text=shown.Length==0?(rows.Length==0?"  Paste chat, open a demo, or open an existing text log.":"  No messages match these filters."):string.Join("\n\n",shown);
  welcome.Visible=!board.Visible && rows.Length==0;preview.Visible=!board.Visible && rows.Length>0;Highlight();
  total.Text=originals.Sum(group=>group.Count)+" of "+rows.Length+" messages    /    "+shown.Length+" entries";
  download.Enabled=txt.Enabled=html.Enabled=shown.Length>0;
 }
 string saveFolder=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
 void Save(bool web){
  string name=title.Text.Trim();
  using(var d=new FolderBrowserDialog{Description="Save "+name+(web?".html":".txt")+" in an existing folder outside Champions Online.",SelectedPath=saveFolder,ShowNewFolderButton=false}){
   if(d.ShowDialog()!=DialogResult.OK)return;
   string file=FileGuard.Destination(d.SelectedPath,name,web);
   FileGuard.Export(d.SelectedPath,name,web,web?Entry.Html(name,shown):string.Join(Environment.NewLine,shown));
   saveFolder=d.SelectedPath;info.Text="Saved "+shown.Length+" entries to "+file;
  }
 }
 [STAThread]static void Main(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);try{Application.Run(new Library());}finally{try{CaptureEngine.ClearCache();}catch(Exception e){MessageBox.Show("Could not clear temporary archives. "+e.Message);}}}
}










static class FileGuard {
 [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
 static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);
 [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
 static extern uint GetFinalPathNameByHandleW(Microsoft.Win32.SafeHandles.SafeFileHandle h,StringBuilder result,uint length,uint flags);
 static string Physical(string path){
  using(var h=CreateFileW(Path.GetFullPath(path),0,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero)){
   var buf=new StringBuilder(32768);
   uint n=h.IsInvalid?0:GetFinalPathNameByHandleW(h,buf,(uint)buf.Capacity,0);
   if(n==0||n>=buf.Capacity)throw new IOException("Cannot verify this path. Choose another location.");
   string p=buf.ToString();
   if(p.StartsWith(@"\\?\UNC\",StringComparison.OrdinalIgnoreCase))return @"\\"+p.Substring(8);
   if(p.StartsWith(@"\\?\")&&p.Length>6&&p[5]==':')return p.Substring(4);
   throw new IOException("Unrecognized path. Choose a standard Windows folder.");
  }
 }
 internal static void OutsideGame(string folder){
  for(var d=new DirectoryInfo(folder);d!=null;d=d.Parent){
   if(Regex.IsMatch(d.Name,@"^Champions\s*Online$",RegexOptions.IgnoreCase) ||
      File.Exists(Path.Combine(d.FullName,"Champions Online.exe")) ||
      File.Exists(Path.Combine(d.FullName,"ChampionsOnline.exe")) ||
      File.Exists(Path.Combine(d.FullName,"GameClient.exe")) ||
      File.Exists(Path.Combine(d.FullName,@"Live\GameClient.exe")))
    throw new IOException("Champions Online is read-only. Choose a folder outside the game installation.");
  }
 }
 public static string DemoSource(string file){
  string path=Physical(file);
  if(!Path.GetExtension(path).Equals(".demo",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a .demo recording.");
  return path;
 }
 public static string TextSource(string path){
  string p=Physical(path);
  OutsideGame(Path.GetDirectoryName(p));
  if(!Path.GetExtension(p).Equals(".txt",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a text log outside the game folder.");
  return p;
 }
 public static string InstallerDestination(string folder,Version version){
  string checkedPath=Destination(folder,"ChampionCompanion-Setup-"+version,false);
  return Path.ChangeExtension(checkedPath,".exe");
 }
 public static string Destination(string folder,string name,bool html){
  if(string.IsNullOrWhiteSpace(name)||name.Length>160||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
     Regex.IsMatch(name,@"^(?:CON|NUL|PRN|AUX|COM[1-9]|LPT[1-9])(?:\.|$)",RegexOptions.IgnoreCase))
   throw new IOException("Enter a valid session title.");
  OutsideGame(folder);
  string path=Physical(folder);OutsideGame(path);
  if(!Directory.Exists(path))throw new IOException("Choose an existing folder.");
  return Path.Combine(path,name+(html?".html":".txt"));
 }
 public static void Export(string folder,string name,bool html,string data){
  string file=Destination(folder,name,html);
  if(File.Exists(file))throw new IOException("That file exists. Change the session title or choose another folder.");
  using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
  using(var writer=new StreamWriter(stream,Encoding.UTF8))writer.Write(data);
 }
}
