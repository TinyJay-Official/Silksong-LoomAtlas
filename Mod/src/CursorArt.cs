using System;
namespace Loom {
    // This drawing code is also compiled into the offline visual check.
    internal static class CursorArt {
        internal const int Size=288;
        internal enum State { Drift, Focus, Pan, Destination, Spark }
        sealed class Ink {
            const int scale=4;
            readonly byte[] body=new byte[Size*Size],shadow=new byte[Size*Size],bright=new byte[Size*Size];
            int sx=1,sy=1;
            public void Mirror(int x,int y){sx=x;sy=y;}
            void Stamp(double x,double y,double radius,double white,double opacity){
                x=Size*.5+scale*sx*x;y=Size*.5+scale*sy*y;
                radius*=scale;
                double spread=radius+scale*1.32+1;
                int l=Math.Max(0,(int)(x-spread)),u=Math.Min(Size-1,(int)(x+spread));
                int t=Math.Max(0,(int)(y-spread)),b=Math.Min(Size-1,(int)(y+spread));
                for(int j=t;j<=b;j++)for(int i=l;i<=u;i++){
                    double a=i+.5-x,q=j+.5-y,d=Math.Sqrt(a*a+q*q)-radius;
                    int k=j*Size+i;
                    double solid=Math.Min(1,.54-d)*opacity;
                    if(solid*255>body[k]){body[k]=(byte)(solid*255);bright[k]=(byte)(white*255);}
                    double dark=Math.Min(1,1.29-d/(scale*.86))*opacity;
                    if(dark*226>shadow[k])shadow[k]=(byte)(dark*226);
                }
            }
            public void Dot(double x,double y,double radius){Stamp(x,y,radius,1,1);}
            public void Stroke(double x,double y,double a,double b,double c,double d,double u,double v,double w,double light=1,double opacity=1){
                int steps=(int)(4*(Math.Abs(a-x)+Math.Abs(b-y)+Math.Abs(c-a)+Math.Abs(d-b)+Math.Abs(u-c)+Math.Abs(v-d))+6);
                for(int i=0;i<=steps;i++){
                    double t=(double)i/steps,q=1-t,m=q*q*q,n=t*t*t;
                    Stamp(m*x+n*u+3*q*t*(q*a+t*c),m*y+n*v+3*q*t*(q*b+t*d),.095+w*4*q*t,light,opacity);
                }
            }
            public void Star(double x,double y,double w,double h,double r){
                for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                    Stroke(x+i*w,y,x+i*w*.25,y,x,y+j*h*.25,x,y+j*h,r);
                Dot(x,y,r*1.8);
            }
            public byte[] Buffer(bool warm){
                byte[] output=new byte[body.Length*4];
                for(int k=0;k<body.Length;k++){
                    double top=body[k]/255.0,bottom=shadow[k]/255.0*(1-top),a=top+bottom;
                    if(a<.001)continue;
                    double v=bright[k]/255.0;
                    output[4*k]=(byte)((top*(warm?238+17*v:172+83*v)+bottom*17)/a);
                    output[4*k+1]=(byte)((top*(warm?152+79*v:195+58*v)+bottom*13)/a);
                    output[4*k+2]=(byte)((top*(warm?67+105*v:231+14*v)+bottom*28)/a);
                    output[4*k+3]=(byte)Math.Round(255*a);
                }
                return output;
            }
        }
        public static byte[] Paint(State state,bool simple){
            var m=new Ink();
            bool warm=state==State.Focus||state==State.Destination;
            if(state==State.Spark){
                m.Star(0,0,3.65,4.65,.57);
                return m.Buffer(false);
            }
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                m.Mirror(i,j);
                if(state==State.Pan){
                    m.Stroke(0,20,1,16,3,15,5,14,.87);
                    m.Stroke(20,0,16,1,15,3,14,5,.87);
                    m.Stroke(2,9,6,8,8,6,9,2,.60,.76);
                }else if(state==State.Destination){
                    m.Stroke(3,22,17,20,22,10,22,3,.84);
                    m.Stroke(0,21,0,25,3,26,0,31,1.05,.64);
                    m.Dot(26,0,1.45);
                }else if(simple){
                    m.Stroke(6,21,16,18,20,12,21,6,1.10,.96);
                    m.Stroke(20,0,24,0,25,0,29,0,.74,.74);
                    m.Stroke(0,20,0,24,0,25,0,29,.74,.74);
                }else{
                    // Four calligraphic wings. Leave the centre open for the actual pin.
                    m.Stroke(3,21.6,12,21.8,21.4,14,22.5,2,.95,.99);
                    m.Stroke(12.5,22,22.5,18,21.8,7.5,31,0,.82,.86);
                    m.Stroke(31,0,23.5,1.7,21.8,9.7,22.5,3,.62,.94);
                    m.Stroke(14.5,16.8,20,14.9,23.9,8.5,25,6,.42,.45);
                    m.Stroke(1.4,23,4.6,24.3,3.7,26.4,0,31.4,1.00,.94);
                    m.Stroke(1,23.3,8.6,23.2,12.6,19.8,15.6,16.8,.50,.54);
                    m.Dot(9,24,1.1);m.Dot(13.6,23.1,.64);
                }
            }
            m.Mirror(1,1);
            if(!simple && state!=State.Pan&&state!=State.Destination){
                m.Dot(0,-23.6,1.18);m.Dot(0,23.6,1.18);
                m.Dot(33,0,.84);m.Dot(-33,0,.84);
            }
            if(state==State.Pan)m.Dot(0,0,1.85);
            return m.Buffer(warm);
        }
    }
}
