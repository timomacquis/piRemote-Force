// πRemote: the π facade style (light plates, outlined buttons, Titillium Web).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Theme {
    public static readonly Color Back=C(0xB6C4CF),PlateTop=C(0xDAE4EA),PlateBottom=C(0xCAD7E0),PlateEdge=C(0x8FA4B2),ScreenFill=C(0xC4D2DD),Ink=C(0x203745),LitText=C(0xF4F7F8),RestTop=C(0xE4ECF0),RestBottom=C(0xC6D4DE);
    public enum Role{Blue,Green,Grey,Red}
    static Color C(int v){return Color.FromArgb(v>>16&255,v>>8&255,v&255);}
    static readonly PrivateFontCollection fonts=new PrivateFontCollection();
    static readonly FontFamily regular,semi;
    [DllImport("gdi32.dll")]static extern IntPtr AddFontMemResourceEx(IntPtr p,uint n,IntPtr r,out uint c);
    static Theme() {
        foreach(string name in new[]{"titillium.ttf","titillium_semi.ttf"})using(Stream s=typeof(Theme).Assembly.GetManifestResourceStream(name)){
            byte[] raw=new byte[s.Length];int n=0;while(n<raw.Length)n+=s.Read(raw,n,raw.Length-n);
            IntPtr p=Marshal.AllocCoTaskMem(raw.Length);Marshal.Copy(raw,0,p,raw.Length);uint count;AddFontMemResourceEx(p,(uint)raw.Length,IntPtr.Zero,out count);fonts.AddMemoryFont(p,raw.Length); // memory kept: the fonts use it
        }
        regular=semi=fonts.Families[0];foreach(FontFamily f in fonts.Families)if(f.Name.Contains("SemiBold"))semi=f;else regular=f;
    }
    public static bool FontsReady{get{return regular!=semi;}}
    public static Font Text(float points){return new Font(regular,points,FontStyle.Regular);}
    public static Font Bold(float points){return new Font(semi,points,FontStyle.Regular);}
    public static Color Edge(Role r){return r==Role.Blue?C(0x2F5F7A):r==Role.Green?C(0x6E8C77):r==Role.Red?C(0xA8564B):C(0x7D858C);}
    static Color LitTop(Role r){return r==Role.Blue?C(0x4B7C96):r==Role.Green?C(0x5F8069):r==Role.Red?C(0xC8685A):C(0x8C959C);}
    static Color LitBottom(Role r){return r==Role.Blue?C(0x2F5F7A):r==Role.Green?C(0x4B6A55):r==Role.Red?C(0xA8493D):C(0x6F787F);}
    public static Color Mix(Color a,Color b,float t){return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));}
    public static GraphicsPath Round(RectangleF r,float radius) {
        float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));var p=new GraphicsPath();p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    static void Fill(Graphics g,RectangleF r,float radius,Color top,Color bottom,Color edge,float pen) {
        using(var path=Round(r,radius))using(var b=new LinearGradientBrush(new RectangleF(r.X,r.Y-1,r.Width,r.Height+2),top,bottom,90f))using(var p=new Pen(edge,pen)){g.FillPath(b,path);g.DrawPath(p,path);}
    }
    static void Shadow(Graphics g,RectangleF r,float radius,float drop,int alpha){r.Offset(0,drop);using(var path=Round(r,radius))using(var b=new SolidBrush(Color.FromArgb(alpha,0x31,0x47,0x57)))g.FillPath(b,path);}
    public static void Plate(Graphics g,RectangleF r,float k){Shadow(g,r,8*k,1.5f*k,34);Fill(g,r,8*k,PlateTop,PlateBottom,PlateEdge,k);}
    public static void Field(Graphics g,RectangleF r,float k){Fill(g,r,6*k,ScreenFill,ScreenFill,Ink,1.3f*k);}
    public static void Button(Graphics g,RectangleF r,float k,Role role,bool lit,bool enabled,bool hover,bool down) {
        Color top=lit?LitTop(role):RestTop,bottom=lit?LitBottom(role):RestBottom,edge=Edge(role);
        if(!enabled){top=Mix(top,PlateBottom,.6f);bottom=Mix(bottom,PlateBottom,.6f);edge=Mix(edge,PlateBottom,.55f);}
        else{if(hover){top=Mix(top,Color.White,.18f);bottom=Mix(bottom,Color.White,.18f);}if(!down)Shadow(g,r,6*k,1.5f*k,56);}
        Fill(g,r,6*k,top,bottom,edge,1.4f*k);
    }
    public static Color ButtonText(bool lit,bool enabled){Color c=lit?LitText:Ink;return enabled?c:Mix(c,PlateBottom,lit?.3f:.45f);}
}

sealed class PiButton : Control {
    bool hover,down;
    public bool Lit;
    public Theme.Role Role=Theme.Role.Blue;
    public string Glyph="";   // play, stop, rec, left, right, up, down: Titillium has no such signs
    public PiButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable|ControlStyles.StandardClick,true);SetStyle(ControlStyles.StandardDoubleClick,false);Font=Theme.Bold(8.5f);Cursor=Cursors.Hand;TabStop=true;AccessibleRole=AccessibleRole.PushButton;}
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();down=true;}base.OnMouseDown(e);Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){down=false;base.OnMouseUp(e);Invalidate();}
    protected override void OnMouseEnter(EventArgs e){hover=true;base.OnMouseEnter(e);Invalidate();}
    protected override void OnMouseLeave(EventArgs e){hover=down=false;base.OnMouseLeave(e);Invalidate();}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);Invalidate();}
    protected override void OnKeyDown(KeyEventArgs e){if(Enabled&&(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter)){e.Handled=true;e.SuppressKeyPress=true;OnClick(EventArgs.Empty);}else base.OnKeyDown(e);}
    protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g=e.Graphics;float k=g.DpiX/96f;var form=FindForm() as PlateForm;
        if(form!=null){Point o=form.PointToClient(PointToScreen(Point.Empty));g.TranslateTransform(-o.X,-o.Y);form.PaintPlates(g);g.ResetTransform();}else g.Clear(Theme.PlateBottom);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.TextRenderingHint=TextRenderingHint.AntiAlias;
        RectangleF r=new RectangleF(k,k,Width-2*k,Height-3.5f*k);if(down&&Enabled)r.Offset(0,k);
        Theme.Button(g,r,k,Role,Lit,Enabled,hover,down);
        if(Focused&&ShowFocusCues)using(var path=Theme.Round(RectangleF.Inflate(r,-2.5f*k,-2.5f*k),4*k))using(var p=new Pen(Color.FromArgb(0xD9,0x8A,0x1F),1.4f*k))g.DrawPath(p,path);
        using(var brush=new SolidBrush(Theme.ButtonText(Lit,Enabled)))using(var f=new StringFormat(StringFormat.GenericTypographic)) {
            SizeF t=Text.Length>0?g.MeasureString(Text,Font,PointF.Empty,f):SizeF.Empty;float s=Text.Length>0?8*k:11*k,gap=Glyph!=""&&Text.Length>0?4*k:0,w=t.Width+(Glyph!=""?s+gap:0),x=r.Left+(r.Width-w)/2,cy=r.Top+r.Height/2;
            bool after=Glyph=="right"&&Text.Length>0;
            if(Glyph!="")Sign(g,brush,new RectangleF(after?x+t.Width+gap:x,cy-s/2,s,s));
            if(Text.Length>0)g.DrawString(Text,Font,brush,after||Glyph==""?x:x+s+gap,cy-t.Height/2,f);
        }
    }
    void Sign(Graphics g,Brush b,RectangleF r) {
        float l=r.Left,t=r.Top,w=r.Width,h=r.Height,m=w/2;
        if(Glyph=="stop")g.FillRectangle(b,r.X+w*.06f,r.Y+h*.06f,w*.88f,h*.88f);
        else if(Glyph=="rec")g.FillEllipse(b,r);
        else if(Glyph=="play"||Glyph=="right")g.FillPolygon(b,new[]{new PointF(l+w*.1f,t),new PointF(l+w,t+m),new PointF(l+w*.1f,t+h)});
        else if(Glyph=="left")g.FillPolygon(b,new[]{new PointF(l+w*.9f,t),new PointF(l,t+m),new PointF(l+w*.9f,t+h)});
        else if(Glyph=="up")g.FillPolygon(b,new[]{new PointF(l,t+h*.9f),new PointF(l+m,t),new PointF(l+w,t+h*.9f)});
        else g.FillPolygon(b,new[]{new PointF(l,t+h*.1f),new PointF(l+m,t+h),new PointF(l+w,t+h*.1f)});
    }
}

// A window with plates given in 96 dpi units.
class PlateForm : Form {
    public Rectangle[] Plates=new Rectangle[0];public Rectangle Screen96;public int Width96=1;
    public PlateForm(){SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);BackColor=Theme.Back;ForeColor=Theme.Ink;}
    static RectangleF Scale(Rectangle r,float k){return new RectangleF(r.X*k,r.Y*k,r.Width*k,r.Height*k);}
    public void PaintPlates(Graphics g) {
        float k=ClientSize.Width/(float)Width96;g.Clear(Theme.Back);g.SmoothingMode=SmoothingMode.AntiAlias;
        foreach(Rectangle r in Plates)Theme.Plate(g,Scale(r,k),k);if(!Screen96.IsEmpty)Theme.Field(g,Scale(Screen96,k),k);
    }
    protected override void OnPaintBackground(PaintEventArgs e){PaintPlates(e.Graphics);}
}

// Question in the same style. NO is the default answer.
sealed class PiDialog : PlateForm {
    readonly string message;
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);float k=ClientSize.Width/420f;e.Graphics.TextRenderingHint=TextRenderingHint.AntiAlias;
        using(var b=new SolidBrush(Theme.Ink))e.Graphics.DrawString(message,Font,b,new RectangleF(20*k,18*k,380*k,ClientSize.Height-80*k));
    }
    public PiDialog(string title,string text,string yes,string no,int height) {
        SuspendLayout();Text=title;message=text;AccessibleDescription=text;Font=Theme.Text(9.5f);Width96=420;ClientSize=new Size(420,height);Plates=new[]{new Rectangle(8,8,404,height-62)};FormBorderStyle=FormBorderStyle.FixedToolWindow;StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        var n=new PiButton(){Text=no,Role=Theme.Role.Grey,Bounds=new Rectangle(8,height-44,198,36)};n.Click+=delegate{DialogResult=DialogResult.No;};Controls.Add(n);
        var y=new PiButton(){Text=yes,Bounds=new Rectangle(214,height-44,198,36)};y.Click+=delegate{DialogResult=DialogResult.Yes;};Controls.Add(y);
        ActiveControl=n;KeyPreview=true;KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Escape)DialogResult=DialogResult.No;};ResumeLayout(false);
    }
    public static bool Ask(IWin32Window owner,string title,string text,string yes,string no,int height){using(var d=new PiDialog(title,text,yes,no,height))return d.ShowDialog(owner)==DialogResult.Yes;}
}
