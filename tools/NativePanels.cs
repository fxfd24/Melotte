// A native, noninteractive fixture. PrintWindow is called only on this form's
// own HWND. No file names, window handles or commands are accepted as input.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using Forms=System.Windows.Forms;

namespace Orbit {
    sealed class NativePanels : Forms.Form {
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override Forms.CreateParams CreateParams {
            get {
                var value=base.CreateParams;
                value.ExStyle|=0x08000000|0x80; // NOACTIVATE | TOOLWINDOW
                return value;
            }
        }
        // Six different permutations, dark/light, horizontal/vertical, 1x/1.5x.
        readonly int[][] boxes=new int[6][];
        static readonly int[,] layouts={
            {0,2,4,1,3,5},{3,0,2,5,4,1},{5,3,1,4,0,2},
            {1,4,3,0,5,2},{2,5,0,3,1,4},{4,1,5,2,0,3}
        };
        sealed class IconButton : Forms.Button {
            internal int Glyph;
            protected override void OnPaint(Forms.PaintEventArgs e) {
                var g=e.Graphics;
                g.Clear(BackColor);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.ScaleTransform(Width/44f,Height/44f);
                using(var p=new Pen(ForeColor,2.1f)) {
                    p.StartCap=p.EndCap=LineCap.Round;
                    p.LineJoin=LineJoin.Round;
                    switch(Glyph) {
                    case 0:
                        g.DrawEllipse(p,10,9,18,18);g.DrawLine(p,26,25,34,33);break;
                    case 1:
                        g.DrawLines(p,new[]{new Point(9,20),new Point(22,9),new Point(35,20)});
                        g.DrawLines(p,new[]{new Point(12,18),new Point(12,34),new Point(19,34),
                            new Point(19,25),new Point(25,25),new Point(25,34),new Point(32,34),new Point(32,18)});break;
                    case 2:
                        g.DrawLine(p,22,9,22,27);g.DrawLine(p,15,20,22,27);g.DrawLine(p,29,20,22,27);
                        g.DrawLines(p,new[]{new Point(10,27),new Point(10,34),new Point(34,34),new Point(34,27)});break;
                    case 3:
                        g.DrawPolygon(p,new[]{new Point(14,9),new Point(30,9),new Point(30,35),
                            new Point(22,29),new Point(14,35)});break;
                    case 4:
                        g.DrawLine(p,9,22,35,22);g.DrawLine(p,22,9,22,35);break;
                    case 5:
                        g.DrawRectangle(p,9,13,26,18);
                        g.DrawLines(p,new[]{new Point(10,14),new Point(22,23),new Point(34,14)});break;
                    }
                }
            }
        }
        NativePanels(int index) {
            var desk=Forms.SystemInformation.VirtualScreen;
            ShowInTaskbar=false;
            StartPosition=Forms.FormStartPosition.Manual;
            FormBorderStyle=Forms.FormBorderStyle.None;
            AutoScaleMode=Forms.AutoScaleMode.None;
            bool vertical=index==2 || index==3;
            bool dark=(index%2)==1;
            int k=index>=4?3:2;
            Width=332*k;Height=201*k;
            Location=new Point(desk.Left-Width-160,desk.Top-Height-160);
            BackColor=dark?Color.FromArgb(24,30,44):Color.FromArgb(243,246,252);
            var paper=dark?Color.FromArgb(43,51,70):Color.White;
            var ink=dark?Color.FromArgb(223,241,255):Color.FromArgb(29,52,80);
            for(int i=0;i<6;i++) {
                int glyph=layouts[index,i];
                int x=(vertical?10:12+30*i)*k,y=(vertical?14+30*i:index>=4?166:10)*k;
                var item=new IconButton {Glyph=glyph,ForeColor=ink,BackColor=paper,TabStop=false};
                item.SetBounds(x,y,22*k,22*k);
                Controls.Add(item);
                boxes[glyph]=new[]{x,y,item.Width,item.Height};
            }
            int left=(vertical?46:12)*k,top=(vertical||index>=4?14:44)*k;
            for(int i=0;i<3;i++) {
                var card=new Forms.Panel {Left=left,Top=top+i*48*k,Width=Width-left-12*k,Height=41*k,BackColor=paper};
                var label=new Forms.Label {Text=new[]{"North wind","Last summer","A day in the hills"}[i],
                    Left=15*k,Top=8*k,Width=card.Width-30*k,Height=24*k,ForeColor=ink,
                    TextAlign=ContentAlignment.MiddleLeft};
                card.Controls.Add(label);
                Controls.Add(card);
            }
        }
        object Snapshot(int index) {
            Show();
            Refresh();Forms.Application.DoEvents();Update();
            if(Bounds.IntersectsWith(Forms.SystemInformation.VirtualScreen) || ContainsFocus)
                throw new InvalidDataException("Expected an offscreen fixture");
            using(var image=new Bitmap(Width,Height,PixelFormat.Format32bppRgb))
            using(var stream=new MemoryStream()) {
                using(var g=Graphics.FromImage(image)) {
                    var dc=g.GetHdc();
                    try {
                        // Ask WinForms to paint its own widgets. The compositor
                        // need not retain any content for an offscreen window.
                        if(!PrintWindow(Handle,dc,0)) throw new IOException("Fixture unavailable");
                    } finally {g.ReleaseHdc(dc);}
                }
                // Refuse to score a blank window, even if PrintWindow returned TRUE.
                foreach(var b in boxes) {
                    int min=255,max=0;
                    for(int i=b[0];i<b[0]+b[2];i++) for(int j=b[1];j<b[1]+b[3];j++) {
                        int v=image.GetPixel(i,j).G;
                        min=Math.Min(min,v);max=Math.Max(max,v);
                    }
                    if(max-min<100) throw new InvalidDataException("Missing glyph "+index+" at "+b[0]+","+b[1]+
                        " of "+image.Width+"x"+image.Height+" from "+min+" to "+max);
                }
                image.Save(stream,ImageFormat.Png);
                return new {index=index,width=Width,height=Height,boxes=boxes,png=Convert.ToBase64String(stream.ToArray())};
            }
        }
        internal static int Render() {
            try {
                var json=new JavaScriptSerializer();
                for(int i=0;i<6;i++) using(var f=new NativePanels(i))
                    Console.WriteLine(json.Serialize(f.Snapshot(i)));
                return 0;
            } catch(Exception e) {Console.Error.WriteLine(e.Message);return 1;}
        }
    }
}
