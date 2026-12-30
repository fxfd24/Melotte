using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace Orbit {
    static class IconBuilder {
        [STAThread] static void Main(string[] args) {
            if(args.Length==2 && args[0]=="--store-assets") {
                foreach(int n in new[]{44,50,150}) {
                    string name=n==50?"StoreLogo":"Square"+n+"x"+n+"Logo";
                    var png=new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(Artwork.Logo(n,false)));
                    using(var stream=File.Open(Path.Combine(args[1],name+".png"),FileMode.CreateNew,FileAccess.Write)) png.Save(stream);
                }
                return;
            }
            var sizes = new int[] {16,24,32,48,64,128,256};
            using (var file = new BinaryWriter(File.Create(args[0]))) {
                file.Write((short)0); file.Write((short)1);
                file.Write((short)sizes.Length);
                int offset=6+sizes.Length*16;
                foreach (int side in sizes) {
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(Artwork.Logo(side,true)));
                    using (var stream = new MemoryStream()) {
                        enc.Save(stream);
                        file.Write((byte)side); file.Write((byte)side); file.Write((short)0);
                        file.Write((short)1); file.Write((short)32);
                        file.Write((int)stream.Length); file.Write(offset);
                        long pos=file.BaseStream.Position;
                        file.Seek(offset,SeekOrigin.Begin);
                        file.Write(stream.ToArray());
                        offset+=(int)stream.Length;
                        file.Seek((int)pos,SeekOrigin.Begin);
                    }
                }
            }
        }
    }
}
