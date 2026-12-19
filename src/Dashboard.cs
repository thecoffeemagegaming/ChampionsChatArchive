using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using System.Text.RegularExpressions;

internal sealed class LogStore {
    internal readonly string Location;
    internal LogStore(string parent){ Location=Path.GetFullPath(Path.Combine(parent,"Logs")); }
    private LogStore(string folder,bool create){
        Location=CheckedPath(folder);
        if(!create && !Directory.Exists(Location))throw new IOException("Choose an existing folder or select Create a new folder here.");
        SafeDir(Location);
    }
    static string CheckedPath(string value){
        if(string.IsNullOrWhiteSpace(value)||!Regex.IsMatch(value,@"^[A-Za-z]:[\\/]"))
            throw new IOException("Select a folder on a local drive.");
        string path=Path.GetFullPath(value).TrimEnd('\\');
        if(path.Length<4 || path.Length>170)throw new IOException("Choose a dedicated folder with a shorter path, not a drive root.");
        FileGuard.OutsideGame(path);
        return path;
    }
    internal static LogStore At(string folder,bool create){return new LogStore(folder,create);}
    internal static string NewFolder(string parent,string name){
        if(!Directory.Exists(parent)||!Regex.IsMatch(parent,@"^[A-Za-z]:[\\/]"))throw new IOException("Choose an existing parent folder first.");
        string value=CheckedPath(Path.Combine(parent,Validate(name,60)));
        if(Directory.Exists(value)||File.Exists(value))throw new IOException("That folder already exists. Browse to it directly or choose another name.");
        return value;
    }
    internal void Probe(){
        string root=Root;
        Directory.GetDirectories(root);
        string temp=Path.Combine(root,".archive-"+Guid.NewGuid().ToString("N")+".tmp");
        using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.DeleteOnClose)){f.WriteByte(1);}
    }
    internal static string Validate(string value,int max){
        string name=value.Trim();
        if(name.Length==0 || name.Length>max || name.EndsWith(".") ||
           name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
           Regex.IsMatch(name,@"^(?:CON|NUL|PRN|AUX|COM[0-9]|LPT[0-9])(?:\.|$)",RegexOptions.IgnoreCase))
            throw new IOException("Choose a valid Windows name without trailing periods or special path characters.");
        return name;
    }
    static string SafeDir(string folder){
        FileGuard.OutsideGame(folder);
        if(!Directory.Exists(folder)){
            var parent=Directory.GetParent(folder);
            if(parent==null)throw new IOException("Local folder unavailable.");
            SafeDir(parent.FullName);
            Directory.CreateDirectory(folder);
        }
        if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Linked log folders are not supported.");
        FileGuard.Destination(folder,"log",false);
        return folder;
    }
    internal string Root { get {return SafeDir(Location);} }
    internal string[] Characters(){
        return new DirectoryInfo(Root).GetDirectories().Where(d=>(d.Attributes&FileAttributes.ReparsePoint)==0)
            .Select(d=>d.Name).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal FileInfo[] List(){
        string root=Root;
        return Characters().SelectMany(c=>new DirectoryInfo(SafeDir(Path.Combine(root,c))).GetFiles("*.txt"))
          .Where(f=>f.Extension.Equals(".txt",StringComparison.OrdinalIgnoreCase)&&(f.Attributes&FileAttributes.ReparsePoint)==0)
          .OrderByDescending(f=>f.LastWriteTimeUtc).ToArray();
    }
    internal string PhotoFolder(string name){return SafeDir(Path.Combine(SafeDir(Path.Combine(Root,Validate(name,60))),"Screenshots"));}
    internal string Save(string character,string title,string[] lines){
        string c=Validate(character,60), t=Validate(title,100);
        if(lines.Length==0)throw new IOException("No visible messages to download.");
        string dir=SafeDir(Path.Combine(Root,c));
        FileGuard.Export(dir,t,false,string.Join(Environment.NewLine,lines));
        return Path.Combine(dir,t+".txt");
    }
    internal string Rename(FileInfo old,string title){
        string folder=SafeDir(Path.Combine(Root,Validate(old.Directory.Name,60)));
        string path=FileGuard.Destination(folder,Validate(title,100),false);
        if(!old.DirectoryName.Equals(folder,StringComparison.OrdinalIgnoreCase)||
           !old.Extension.Equals(".txt",StringComparison.OrdinalIgnoreCase)||
           (File.GetAttributes(old.FullName)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Select a saved text log in this library.");
        if(old.FullName==path)return path;
        if(File.Exists(path)&&!old.FullName.Equals(path,StringComparison.OrdinalIgnoreCase))
            throw new IOException("This character already has that title. Choose a different one.");
        File.Move(old.FullName,path);
        return path;
    }
}

partial class Library {
    Panel board;
    Control[] editorControls;
    Button home,download,openSaved,rename;
    TextBox findLog;
    ListBox roster,history;
    Label stats,empty;
    LogStore library;
    FileInfo[] catalog=new FileInfo[0];
    bool loadingBoard;
    string ownerName="";
    const AnchorStyles horizontal=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
    const AnchorStyles bottom=AnchorStyles.Left|AnchorStyles.Bottom;
    const AnchorStyles fill=horizontal|AnchorStyles.Bottom;
    T BoardItem<T>(T c,string s,int x,int y,int w,int h,AnchorStyles a) where T:Control{
        c.SetBounds(x,y,w,h);c.Text=s;c.Anchor=a;c.BackColor=card;c.ForeColor=ForeColor;
        board.Controls.Add(c);return c;
    }
    Label Heading(string text,int x,int y,int w,int size){
        Label l=BoardItem(new Label(),text,x,y,w,40,AnchorStyles.Top|AnchorStyles.Left);
        l.BackColor=BackColor;l.Font=new Font("Segoe UI",size,FontStyle.Bold);
        return l;
    }
    Button BoardButton(string text,int x,int y,int width,Action action,AnchorStyles anchor){
        var b=BoardItem(new ActionButton(),text,x,y,width,38,anchor);
        b.Click+=delegate{try{action();}catch(Exception ex){BoardError(ex);}};
        return b;
    }
    void BoardError(Exception ex){MessageBox.Show(this,ex.Message,"Local logs",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    void BuildDashboard(){
        library=new LogStore(logs);
        home=ButtonAt("Dashboard",171,21,105,delegate{ShowBoard(!board.Visible);});
        home.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        editorControls=Controls.Cast<Control>().Where(c=>c.Top>=80).ToArray();
        board=Put(new Panel(),"",0,80,1060,600);board.BackColor=BackColor;board.Anchor=fill;
        Heading("My chat logs",24,17,380,21);
        stats=Heading("",26,64,720,10);stats.ForeColor=soft;
        BoardButton("Change folder",659,25,169,delegate{
            if(ChooseStorage(false,null)){findLog.Clear();roster.SelectedIndex=-1;ownerName="";LoadDashboard();}
        },AnchorStyles.Top|AnchorStyles.Right);
        BoardButton("Open Logs folder",842,25,192,delegate{Process.Start("explorer.exe","\""+library.Root+"\"");},AnchorStyles.Top|AnchorStyles.Right);
        Heading("CHARACTERS",25,115,224,10).ForeColor=mint;
        Heading("SAVED CHATS",305,115,174,10).ForeColor=mint;
        Heading("Find title",511,114,95,10).ForeColor=soft;
        findLog=BoardItem(new TextBox(),"",607,110,427,30,horizontal);findLog.BorderStyle=BorderStyle.FixedSingle;
        findLog.TextChanged+=delegate{FilterDashboard();};
        roster=BoardItem(new ListBox(),"",25,153,250,358,fill & ~AnchorStyles.Right);
        history=BoardItem(new ListBox(),"",305,153,729,358,fill);
        foreach(var list in new[]{roster,history}){
            list.DrawMode=DrawMode.OwnerDrawFixed;list.BorderStyle=BorderStyle.None;
            list.IntegralHeight=false;list.BackColor=navy;list.ItemHeight=list==history?66:46;
            list.DrawItem+=DrawLog;
        }
        empty=BoardItem(new Label(),"",320,218,698,136,horizontal);
        empty.BackColor=navy;empty.ForeColor=soft;empty.TextAlign=ContentAlignment.MiddleCenter;
        empty.Font=new Font("Segoe UI",12);empty.BringToFront();
        roster.SelectedIndexChanged+=delegate{if(!loadingBoard)FilterDashboard();};
        history.DoubleClick+=delegate{OpenSelected();};
        history.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;OpenSelected();}};
        history.SelectedIndexChanged+=delegate{openSaved.Enabled=rename.Enabled=history.SelectedItem!=null;};
        BoardButton("Refresh logs",25,535,250,LoadDashboard,bottom);
        openSaved=BoardButton("Open conversation",305,535,202,OpenSelected,bottom);
        openSaved.BackColor=gold;openSaved.ForeColor=BackColor;
        rename=BoardButton("Edit title",519,535,137,delegate{
            var f=history.SelectedItem as FileInfo;if(f!=null)SaveLog(f);
        },bottom);
        BoardButton("Back to editor",855,535,179,delegate{ShowBoard(false);},AnchorStyles.Right|AnchorStyles.Bottom);
        board.Visible=false;
    }
    void DrawLog(object sender,DrawItemEventArgs e){
        if(e.Index<0)return;
        var list=(ListBox)sender;
        bool selected=(e.State&DrawItemState.Selected)!=0;
        Rectangle r=e.Bounds;
        using(var b=new SolidBrush(selected?Color.FromArgb(30,67,96):e.Index%2==0?navy:Color.FromArgb(20,34,55)))
            e.Graphics.FillRectangle(b,r);
        if(selected)using(var b=new SolidBrush(gold))e.Graphics.FillRectangle(b,r.X,r.Y,4,r.Height);
        var file=list.Items[e.Index] as FileInfo;
        string text=file==null?list.Items[e.Index].ToString():Path.GetFileNameWithoutExtension(file.Name);
        var flags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
        using(var font=new Font("Segoe UI",file==null?10:11,FontStyle.Bold))
            TextRenderer.DrawText(e.Graphics,text,font,new Rectangle(14,r.Top+5,r.Width-30,file==null?36:29),selected?gold:ForeColor,flags);
        if(file!=null)TextRenderer.DrawText(e.Graphics,file.Directory.Name+"    •    "+file.LastWriteTime.ToString("MMM d, yyyy   h:mm tt"),Font,
            new Rectangle(14,r.Top+33,r.Width-30,25),mint,flags);
    }
    void ShowBoard(bool show){
        if(board==null)return;
        SuspendLayout();
        foreach(var c in editorControls)c.Visible=!show;
        if(!show){welcome.Visible=rows.Length==0;preview.Visible=rows.Length>0;}
        board.Visible=show;ResumeLayout();home.Text=show?"Editor":"Dashboard";
        if(show){board.BringToFront();LoadDashboard();}else if(rows.Length>0)preview.Focus();
    }
    void LoadDashboard(){
        string prior=roster.SelectedItem as string;
        try{
            catalog=library.List();
            loadingBoard=true;roster.Items.Clear();roster.Items.Add("All characters");
            var players=catalog.Select(f=>f.Directory.Name).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n).ToArray();
            roster.Items.AddRange(players);
            roster.SelectedIndex=prior==null?0:Math.Max(0,roster.Items.IndexOf(prior));
            stats.Text=players.Length+" characters    /    "+catalog.Length+" saved chats    /    "+library.Location;
            stats.AutoEllipsis=true;tips.SetToolTip(stats,library.Location);
        }catch(Exception e){catalog=new FileInfo[0];stats.Text=e.Message;}
        finally{loadingBoard=false;}
        FilterDashboard();
    }
    void FilterDashboard(){
        if(loadingBoard)return;
        history.BeginUpdate();history.Items.Clear();
        foreach(var file in catalog){
            if(roster.SelectedIndex>0 && file.Directory.Name!=roster.Text)continue;
            if(Path.GetFileNameWithoutExtension(file.Name).IndexOf(findLog.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
            history.Items.Add(file);
        }
        if(history.Items.Count>0)history.SelectedIndex=0;
        history.EndUpdate();
        openSaved.Enabled=rename.Enabled=history.Items.Count>0;
        history.Visible=history.Items.Count>0;
        empty.Visible=history.Items.Count==0;
        empty.Text=catalog.Length==0?"Your first conversation starts here.\n\nPaste chat or open a demo, then choose Download\nto save the conversation under your character.":"No titles match this search.";
    }
    void OpenSelected(){
        var f=history.SelectedItem as FileInfo;if(f==null)return;
        if(rows.Length>0 && MessageBox.Show(this,"Replace the current preview? Unsaved changes will be lost.","Open saved chat",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
        OpenFile(f.FullName);
    }
    void SaveLog(FileInfo existing){
        bool edit=existing!=null;
        using(var f=new Form{Text=edit?"Edit saved title":"Download chat",Font=Font,BackColor=BackColor,ForeColor=ForeColor,
            ClientSize=new Size(524,328),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            var player=new ComboBox{Left=25,Top=51,Width=472,BackColor=card,ForeColor=ForeColor,FlatStyle=FlatStyle.Flat,MaxLength=60};
            player.Items.AddRange(library.Characters().Concat(rows.SelectMany(r=>r.Characters)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x).ToArray());
            player.Text=edit?existing.Directory.Name:ownerName;
            player.Enabled=!edit;
            var name=new TextBox{Left=25,Top=127,Width=472,MaxLength=100,BackColor=card,ForeColor=ForeColor,
                Text=edit?Path.GetFileNameWithoutExtension(existing.Name):title.Text};
            var note=new Label{Left=25,Top=174,Width=472,Height=72,ForeColor=soft,Text=edit?"The saved file will be renamed. Its contents will stay unchanged.":"Only the visible conversation will be saved as a local text file. Choosing a character here does not filter out other speakers."};
            var ok=new ActionButton{Left=326,Top=263,Width=171,Height=39,Text=edit?"Save title":"Download",BackColor=gold,ForeColor=BackColor};
            var cancel=new ActionButton{Left=189,Top=263,Width=122,Height=39,Text="Cancel",BackColor=card,DialogResult=DialogResult.Cancel};
            f.Controls.AddRange(new Control[]{new Label{Text="Character   •   choose or type a name",Left=25,Top=22,Width=470,ForeColor=mint},player,
                new Label{Text="Chat title",Left=25,Top=99,Width=465,ForeColor=mint},name,note,ok,cancel});
            f.AcceptButton=ok;f.CancelButton=cancel;
            ok.Click+=delegate{
                try{
                    if(edit){
                        string path=library.Rename(existing,name.Text);
                        if(existing.FullName.Equals(source,StringComparison.OrdinalIgnoreCase)){source=path;title.Text=name.Text.Trim();}
                    }else{
                        library.Save(player.Text,name.Text,shown);
                        ownerName=player.Text.Trim();title.Text=name.Text.Trim();
                        info.Text="Saved to "+Path.Combine(library.Location,ownerName,title.Text+".txt");
                    }
                    f.DialogResult=DialogResult.OK;
                }catch(Exception e){note.ForeColor=gold;note.Text=e.Message;}
            };
            if(f.ShowDialog(this)==DialogResult.OK && edit){findLog.Clear();LoadDashboard();}
        }
    }
}

