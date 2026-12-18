using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Library {
    const string StorageKey=@"HKEY_CURRENT_USER\Software\ChampionsChatArchive\Preferences";
    string DefaultLogs { get{return Path.Combine(logs,"Logs");} }
    bool StartStorage(){
        string message=null;
        try{
            var saved=Registry.GetValue(StorageKey,"LibraryFolder",null) as string;
            if(!string.IsNullOrWhiteSpace(saved)){
                library=LogStore.At(saved,false);
                return true;
            }
        }catch(Exception){message="Your saved folder is unavailable. Reconnect the drive or select another folder. Your logs have not been moved.";}
        return ChooseStorage(true,message);
    }
    bool ChooseStorage(bool first,string warning){
        using(var f=new Form{Text="Champions Chat Archive  •  Log storage",Font=Font,BackColor=BackColor,ForeColor=ForeColor,
            ClientSize=new Size(644,425),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Icon=Icon}){
            var heading=new Label{Left=24,Top=19,Width=595,Height=44,Font=new Font("Segoe UI",17,FontStyle.Bold),Text="Where should your logs go?"};
            var detail=new Label{Left=26,Top=70,Width=591,Height=57,ForeColor=soft,Text="Choose a dedicated folder. Each character gets a subfolder inside it. Switching folders leaves previous chats where they are."};
            var path=new TextBox{Left=27,Top=131,Width=466,Height=32,BackColor=card,ForeColor=ForeColor,Text=first?DefaultLogs:library.Location};
            var browse=new ActionButton{Text="Browse…",Left=503,Top=126,Width=114,Height=36,BackColor=card};
            var reset=new ActionButton{Text="Use default",Left=27,Top=175,Width=137,Height=35,BackColor=card};
            var create=new CheckBox{Text="Create a new folder here",Left=180,Top=179,Width=225,Height=28};
            var child=new TextBox{Text="Logs",MaxLength=60,Left=411,Top=179,Width=206,Enabled=false,BackColor=card,ForeColor=ForeColor};
            var example=new Label{Left=26,Top=231,Width=592,Height=55,ForeColor=mint,AutoEllipsis=true};
            var note=new Label{Left=26,Top=289,Width=592,Height=57,ForeColor=gold,Text=warning??"Only the folder location is remembered for your Windows account."};
            var ok=new ActionButton{Text="Use this folder",Left=446,Top=360,Width=171,Height=41,BackColor=gold,ForeColor=BackColor};
            var cancel=new ActionButton{Text=first?"Exit":"Cancel",Left=310,Top=360,Width=122,Height=41,BackColor=card,DialogResult=DialogResult.Cancel};
            Action update=delegate{
                child.Enabled=create.Checked;
                ok.Text=create.Checked?"Create and use":"Use this folder";
                example.Text="Example save location\n"+path.Text.Trim().TrimEnd('\\')+"\\"+(create.Checked?child.Text.Trim()+"\\":"")+"Character\\Chat title.txt";
            };
            browse.Click+=delegate{
                using(var picker=new FolderBrowserDialog{Description="Choose the logs folder, or a parent folder for a new one.",ShowNewFolderButton=false}){
                    if(Directory.Exists(path.Text.Trim()))picker.SelectedPath=path.Text.Trim();
                    if(picker.ShowDialog(f)==DialogResult.OK)path.Text=picker.SelectedPath;
                }
            };
            reset.Click+=delegate{create.Checked=false;path.Text=DefaultLogs;};
            path.TextChanged+=delegate{update();};child.TextChanged+=delegate{update();};
            create.CheckedChanged+=delegate{update();if(create.Checked){child.Focus();child.SelectAll();}};
            ok.Click+=delegate{
                try{
                    string target=path.Text.Trim();
                    if(create.Checked)target=LogStore.NewFolder(target,child.Text);
                    var candidate=LogStore.At(target,create.Checked||target.Equals(DefaultLogs,StringComparison.OrdinalIgnoreCase));
                    candidate.Probe();
                    Registry.SetValue(StorageKey,"LibraryFolder",candidate.Location,RegistryValueKind.String);
                    library=candidate;
                    f.DialogResult=DialogResult.OK;
                }catch(Exception ex){note.Text=ex.Message;}
            };
            f.Controls.AddRange(new Control[]{heading,detail,path,browse,reset,create,child,example,note,ok,cancel});
            f.AcceptButton=ok;f.CancelButton=cancel;update();
            return f.ShowDialog(this)==DialogResult.OK;
        }
    }
}
