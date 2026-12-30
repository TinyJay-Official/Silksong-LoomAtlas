using System;
using System.IO;
using System.IO.Compression;
using Loom;

// Only our procedural cursor strokes. No game files are opened by this program.
internal static class Bake {
    public static void Main(string[] args){
        const int w=CursorArt.Size;
        for(int i=0;i<7;i++){
            byte[] a=CursorArt.Paint((CursorArt.State)(i%5),i>=5);
            using(var file=File.Create(Path.Combine(args[0],"tip"+i+".gz")))
            using(var zip=new GZipStream(file,CompressionMode.Compress))
                for(int y=w-1;y>=0;y--)zip.Write(a,w*y*4,w*4);
        }
    }
}
