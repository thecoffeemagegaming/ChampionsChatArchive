using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed class MainHeader : Panel {
    readonly NavButton dashboard, editor, player;
    readonly ContextMenuStrip files = new ContextMenuStrip();
    public readonly Button Updates;
    static readonly Color Ink = Color.FromArgb(15,27,47);
    static readonly Color Mint = Color.FromArgb(107,231,210);
    static readonly Color Gold = Color.FromArgb(255,197,75);

    public MainHeader(int width, Action<bool> showBoard, Action play) {
        DoubleBuffered = ResizeRedraw = true;
        BackColor = Ink;
        Size = new Size(width,80);
        Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        dashboard = new NavButton("Dashboard",0,244,132,delegate { showBoard(true); });
        editor = new NavButton("Chat Recorder",1,380,154,delegate { showBoard(false); });
        player = new NavButton("Demo player",2,538,144,play);
        Controls.AddRange(new Control[]{dashboard,editor,player});
        player.SelectTab(true);
    }
    public MainHeader(int width, Action<bool> showBoard, Action play, Action<bool> pick, Action paste, Action check)
        : this(width,showBoard,play) {
        Updates = new ActionButton {Text="Updates", AccessibleName="Check for updates", BackColor=Ink,
            ForeColor=Color.FromArgb(183,201,226), Bounds=new Rectangle(width-395,21,134,38)};
        Updates.Click += delegate { check(); };
        var open = new ActionButton {Text="Open  ▾", AccessibleName="Open chat from a file", BackColor=Color.FromArgb(37,57,84),
            ForeColor=Color.White, Bounds=new Rectangle(width-254,21,98,38)};
        files.ShowImageMargin=false;
        files.Font=Font;
        files.Padding=new Padding(4);
        files.Items.Add("Read chat from demo (.demo)…",null,delegate { pick(false); });
        files.Items.Add("Open text log (.txt)…",null,delegate { pick(true); });
        foreach(ToolStripItem item in files.Items)item.Padding=new Padding(8,7,8,7);
        open.ContextMenuStrip=files;
        open.Click += delegate { files.Show(open,new Point(open.Width,open.Height+5),ToolStripDropDownDirection.BelowLeft); };
        var add = new ActionButton {Text="Paste chat", BackColor=Gold, ForeColor=Ink,
            Bounds=new Rectangle(width-144,21,122,38)};
        add.Click += delegate { paste(); };
        Updates.Anchor=open.Anchor=add.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        Controls.AddRange(new Control[]{Updates,open,add});
        SetDashboard(false);
    }
    protected override void Dispose(bool disposing) {
        if(disposing) files.Dispose();
        base.Dispose(disposing);
    }
    public void SetDashboard(bool show) {
        player.SelectTab(false);
        dashboard.SelectTab(show);
        editor.SelectTab(!show);
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        var g=e.Graphics;
        Art.Crest(g,17,9,1.2f);
        using(var f=new Font("Segoe UI",17,FontStyle.Bold))TextRenderer.DrawText(g,"CHAMPION",f,new Point(86,10),Color.White);
        using(var f=new Font("Segoe UI",9,FontStyle.Bold))TextRenderer.DrawText(g,"C O M P A N I O N",f,new Point(90,44),Gold);
        using(var pen=new Pen(Color.FromArgb(44,63,90))){
            g.DrawLine(pen,0,79,Width,79);
            g.DrawLine(pen,230,21,230,59);
        }
    }
    sealed class NavButton : Button {
        readonly int icon;
        bool active,hover;
        public NavButton(string title,int symbol,int x,int width,Action click) {
            Text=title; icon=symbol; Bounds=new Rectangle(x,18,width,44);
            Font=new Font("Segoe UI",10,FontStyle.Bold);
            Cursor=Cursors.Hand; FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0;
            Click+=delegate { click(); };
        }
        public void SelectTab(bool selected) {
            active=selected;
            AccessibleDescription=active?"Current section":"";
            Invalidate();
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(Ink);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var color=active?Mint:Color.FromArgb(220,231,248);
            using(var path=Art.Round(1,2,Width-3,39,9)){
                if(active||hover)using(var b=new SolidBrush(active?Color.FromArgb(22,65,76):Color.FromArgb(34,51,76)))g.FillPath(b,path);
                if(Focused&&ShowFocusCues)g.DrawPath(Pens.White,path);
            }
            using(var pen=new Pen(color,1.6f)){
                if(icon==0)for(int i=0;i<4;i++)g.DrawRectangle(pen,14+i%2*9,15+i/2*9,5,5);
                if(icon==1){
                    g.DrawPolygon(pen,new[]{new Point(14,15),new Point(29,15),new Point(29,26),new Point(21,26),new Point(17,30),new Point(17,26),new Point(14,26)});
                    g.DrawLine(pen,18,20,25,20);
                }
                if(icon==2){
                    g.DrawEllipse(pen,13,14,16,16);
                    using(var b=new SolidBrush(color))g.FillPolygon(b,new[]{new Point(19,18),new Point(25,22),new Point(19,26)});
                }
            }
            TextRenderer.DrawText(g,Text,Font,new Rectangle(35,0,Width-36,44),color,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
        }
    }
}
