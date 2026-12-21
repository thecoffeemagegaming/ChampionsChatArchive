using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Keep the viewport independent from both the renderer and transport.
sealed class ReplaySurface : Control {
    Bitmap frame;
    string waiting="";
    internal void Waiting(string text){if(waiting!=text){waiting=text;if(!HasFrame)Invalidate();}}
    internal Action Expand;
    protected override void OnDoubleClick(EventArgs e){if(HasFrame && Expand!=null)Expand();}
    float zoom=1;
    float dx,dy;
    Point drag;
    public bool HasFrame{get{return frame!=null;}}
    public ReplaySurface(){
        DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.Black;
        Cursor=Cursors.Hand;TabStop=true;
    }
    public void SetFrame(Bitmap next){var old=frame;frame=next;if(old!=null)old.Dispose();Invalidate();}
    protected override void Dispose(bool disposing){if(disposing&&frame!=null)frame.Dispose();base.Dispose(disposing);}
    internal void Fit(){zoom=1;dx=dy=0;Invalidate();}
    internal void Zoom(float step){zoom=Math.Max(1,Math.Min(4,zoom+step));if(zoom==1)Fit();Invalidate();}
    protected override void OnMouseWheel(MouseEventArgs e){Zoom(e.Delta>0?.2f:-.2f);}

    protected override void OnMouseDown(MouseEventArgs e){drag=e.Location;Focus();}
    protected override void OnMouseMove(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left||!Capture||!HasFrame)return;
        Pan(e.X-drag.X,e.Y-drag.Y);
        if(zoom>1)drag=e.Location;
    }
    internal Rectangle View {get{return BoundsFor(ClientSize,frame.Size,zoom,dx,dy);}}
    internal void Pan(int x,int y){
        if(!HasFrame)return;
        if(zoom==1){
            if(Math.Abs(x)+Math.Abs(y)<5)return;
            zoom=1.25f;
        }
        dx+=x;dy+=y;
        Rectangle view=View;
        dx=view.Left-(Width-view.Width)/2;
        dy=view.Top-(Height-view.Height)/2;
        Invalidate();
    }
    internal static Rectangle BoundsFor(Size viewport,Size source,float zoom,float x,float y){
        double scale=Math.Min((double)viewport.Width/source.Width,(double)viewport.Height/source.Height)*zoom;
        int w=(int)Math.Round(source.Width*scale),h=(int)Math.Round(source.Height*scale);
        int mx=Math.Max(0,(w-viewport.Width)/2),my=Math.Max(0,(h-viewport.Height)/2);
        return new Rectangle((viewport.Width-w)/2+Math.Max(-mx,Math.Min(mx,(int)x)),(viewport.Height-h)/2+Math.Max(-my,Math.Min(my,(int)y)),w,h);
    }
    protected override void OnPaint(PaintEventArgs e){
        e.Graphics.Clear(Color.Black);
        if(frame==null){
            Art.Crest(e.Graphics,Width/2-40,Height/2-84,1.55f);
            TextRenderer.DrawText(e.Graphics,waiting,Font,new Rectangle(25,Height/2+16,Math.Max(1,Width-50),76),Color.LightSteelBlue,TextFormatFlags.HorizontalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
            return;
        }
        e.Graphics.InterpolationMode=InterpolationMode.HighQualityBilinear;
        e.Graphics.DrawImage(frame,BoundsFor(ClientSize,frame.Size,zoom,dx,dy));
    }
    public void SaveImage(string path){
        if(frame==null)throw new InvalidOperationException("Wait for a frame first.");
        using(var file=new System.IO.FileStream(path,System.IO.FileMode.CreateNew,System.IO.FileAccess.Write,System.IO.FileShare.None))
            frame.Save(file,System.Drawing.Imaging.ImageFormat.Jpeg);
    }
}
