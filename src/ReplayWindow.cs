using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

sealed class ReplayWindow:Form {
 readonly LiveView view;
 readonly Panel strip=new Panel();
 readonly Timer keys=new Timer{Interval=35};
 readonly Button full,tools,shot;
 readonly Action dock;
 bool priorF11,priorEscape,previousTools,maximized;
 Rectangle normal;
 public bool FullScreen{get;private set;}
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 public Rectangle Area{get{return new Rectangle(0,strip.Visible?52:0,ClientSize.Width,Math.Max(1,ClientSize.Height-(strip.Visible?52:0)));}}
 Button Add(string name,int x,int width,Action action){
    var b=new ActionButton{Text=name,Left=x,Top=8,Width=width,Height=36,BackColor=Color.FromArgb(32,48,73),ForeColor=Color.WhiteSmoke};
    b.Click+=delegate{action();};
    strip.Controls.Add(b);return b;
 }
 internal ReplayWindow(LiveView player,Action onDock,Action camera,Action screenshot,Action toggle){
    view=player;dock=onDock;
    Text="Champion Companion  •  Live camera";Font=new Font("Segoe UI",10);
    StartPosition=FormStartPosition.Manual;MinimumSize=new Size(700,400);
    BackColor=Color.Black;KeyPreview=true;
    strip.Dock=DockStyle.Top;strip.Height=52;strip.BackColor=Color.FromArgb(10,18,33);Controls.Add(strip);
    Add("Dock",10,76,dock);
    tools=Add("Hide tools",94,108,toggle);
    Add("Free cam · F2",210,127,camera);
    shot=Add("Screenshot",345,123,screenshot);
    full=Add("Full screen · F11",476,184,ToggleFull);
    full.BackColor=Color.FromArgb(108,228,206);full.ForeColor=Color.FromArgb(10,18,33);
    RefreshTools();
    KeyDown+=delegate(object sender,KeyEventArgs e){
        if(e.KeyCode==Keys.F2){e.SuppressKeyPress=true;camera();}
    };
    keys.Tick+=delegate{
        // The game receives its own keyboard messages. Only check the two
        // view shortcuts while this player or its replay has the focus.
        if(!ContainsFocus&&!view.ReplayFocused){priorF11=priorEscape=false;return;}
        bool f=(GetAsyncKeyState((int)Keys.F11)&0x8000)!=0;
        bool esc=(GetAsyncKeyState((int)Keys.Escape)&0x8000)!=0;
        if((f&&!priorF11)||(esc&&!priorEscape&&FullScreen))ToggleFull();
        priorF11=f;priorEscape=esc;
    };
    FormClosing+=delegate(object sender,FormClosingEventArgs e){
        if(view.Parent==this){e.Cancel=true;dock();}
    };
 }
 internal void OpenAt(Form parent){
    var area=Screen.FromControl(parent).WorkingArea;
    int w=Math.Min(1280,area.Width-36),h=Math.Min(820,area.Height-36);
    Bounds=new Rectangle(area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h);
    if(parent.Icon!=null)Icon=parent.Icon;
    Show();
    view.MoveView(this,Area);
    priorF11=(GetAsyncKeyState((int)Keys.F11)&0x8000)!=0;
    keys.Start();
 }
 internal void RefreshTools(){tools.Text=view.Toolbar?"Hide tools":"Show tools";}
 internal void Saved(bool saved){shot.Text=saved?"Saved!":"Screenshot";}
 internal void ToggleFull(){
    if(view.Parent!=this)return;
    if(!FullScreen){
        var screen=Screen.FromControl(this);
        maximized=WindowState==FormWindowState.Maximized;
        normal=maximized?RestoreBounds:Bounds;
        if(maximized)WindowState=FormWindowState.Normal;
        previousTools=view.Toolbar;view.Toolbar=false;
        strip.Hide();FormBorderStyle=FormBorderStyle.None;
        Bounds=screen.Bounds;FullScreen=true;
    }else{
        FormBorderStyle=FormBorderStyle.Sizable;
        Bounds=normal;
        if(maximized)WindowState=FormWindowState.Maximized;
        strip.Show();view.Toolbar=previousTools;FullScreen=false;RefreshTools();
    }
    view.Bounds=Area;
 }
 protected override void Dispose(bool disposing){if(disposing)keys.Dispose();base.Dispose(disposing);}
}
