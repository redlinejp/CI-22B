// Independent colour fields for the four CI-22B finishes. Coordinates are in
// metres in the neutral airframe. No player textures are inputs to this bake.
using System;

internal static partial class SurfaceBake
{
    enum Face : byte { None, Top, Belly, Fin, Inner, Skeg, Bridge, BridgeUnder, Boom, Body, Cowl, Root, Boot, Roof, Front, Stern }
    static double Sat(double t){return t<0?0:t>1?1:t;}
    static double Smooth(double t){t=Sat(t);return t*t*(3-2*t);}
    static double Transition(double a,double b,double x){return Smooth((x-a)/(b-a));}
    static double Lerp(double a,double b,double t){return a+(b-a)*Sat(t);}
    static byte Quant(double x){return x<=0?(byte)0:x>=255?(byte)255:(byte)(x+.5);}
    static double MixWave(double x,double y)
    {
        return .052*Math.Sin(8*x+4*y)+.032*Math.Sin(13*y-7*x)+.019*Math.Sin(20*x+19*y)+.008*Math.Cos(29*x-37*y);
    }
    static uint Hash(int x,int y,uint seed)
    {
        unchecked{
            uint n=seed^(uint)x*0x9e3779b1u^(uint)y*0x85ebca6bu;
            n^=n>>16;n*=0x7feb352du;n^=n>>15;n*=0x846ca68bu;
            return n^(n>>16);
        }
    }
    static double Rand(int x,int y,uint seed){return Hash(x,y,seed)*(2.0/4294967296.0)-1;}
    static double Noise(double x,double y,uint seed)
    {
        int i=(int)Math.Floor(x),j=(int)Math.Floor(y);
        double u=Smooth(x-i),v=Smooth(y-j);
        return Lerp(Lerp(Rand(i,j,seed),Rand(i+1,j,seed),u),
                    Lerp(Rand(i,j+1,seed),Rand(i+1,j+1,seed),u),v);
    }

    // A screen-printed pattern of stepped blocks on a 21 mm grid. One
    // projection crosses the tailboom, lower fin, upper fin and rudder.
    // The same wing field runs all the way over the rolled tip.
    sealed class Desert
    {
        const int W=768,H=768;
        readonly byte[] grid=new byte[W*H];
        uint id;
        int Draw(int n){return (int)(Hash((int)++id,122,7450099)%(uint)n);}
        void Stamp(int x,int y,int w,int h,int v)
        {
            for(int j=y;j<y+h;j++)
            for(int i=x;i<x+w;i++)
                if(i>=0 && j>=0 && i<W && j<H)grid[i+W*j]=(byte)v;
        }
        internal Desert(uint seed)
        {
            id=seed;
            int[] palette={0,0,0,12,24,41,52,60,75,98,125,154,173,186};
            // Offset laps and notches avoid a tiled checkerboard at altitude.
            for(int pass=0;pass<3;pass++)
            for(int n=0;n<(pass==0?1250:pass==1?2770:1830);n++){
                int x=Draw(W+40)-20,y=Draw(H+40)-20;
                int w=pass==0?12+Draw(31):pass==1?5+Draw(20):2+Draw(9);
                int h=pass==0?10+Draw(21):pass==1?4+Draw(12):2+Draw(6);
                int c=palette[Draw(palette.Length)];
                Stamp(x,y,w,h,c);
                if(pass<2 && Draw(5)!=0){
                    int j=Draw(h);
                    Stamp(x+w-Draw(3),y+j-1,2+Draw(8),2+Draw(7),c);
                }
                if(pass==1 && Draw(3)==0)
                    Stamp(x+Draw(w)-1,y-Draw(5),2+Draw(4),h+3,c);
            }
        }
        internal byte Lookup(double u,double v)
        {
            int col=(int)Math.Floor(u/.021)+W/2,row=(int)Math.Floor(v/.021)+H/2;
            if(col<0 || col>=W || row<0 || row>=H)throw new InvalidOperationException("outside pattern");
            return grid[row*W+col];
        }
    }
    static readonly Desert sand=new Desert(220893u),portSand=new Desert(824295u),starSand=new Desert(329739u);
    static int Digital(Face region,double x,double y,double z)
    {
        double s=Math.Abs(x);
        if(region==Face.Stern || region==Face.Boom || region==Face.Fin || region==Face.Inner || region==Face.Skeg)
            return (x<0?portSand:starSand).Lookup(z,y);
        if(region==Face.Front)return sand.Lookup(x,y);
        if(region==Face.Cowl || region==Face.Body)
            return (x<0?portSand:starSand).Lookup(z,y+2.25);
        if(region==Face.Top || region==Face.Belly || region==Face.Root){
            // Preserve the open field below each small stencil. The last
            // digital blocks now continue all the way onto the cap.
            if(s>2.68 && s<3.36 && z>-.714 && z<-.498)return 8;
            if(s>3.78 && s<4.38 && z>-.672 && z<-.504)return 18;
            if(s>4.116 && s<4.62 && z>-.483 && z<-.336)return 160;
        }
        return sand.Lookup(x,z);
    }

    // The woodland pattern follows the CI-22's asymmetry. Evaluate soft
    // boundaries in plane space, including on both halves of the hinge.
    static double Woodland(Face region,double x,double y,double z)
    {
        double s=Math.Abs(x);
        if(region==Face.Top || region==Face.Belly){
            double noise=MixWave(x,z);
            if(region==Face.Belly){
                if(x>0)return 1;
                double tip=s-5.475+.09*Math.Cos(3*z);
                double inboard=2.295-s+.13*Math.Cos(4*z);
                return Smooth(.5+(Math.Max(tip,inboard)+noise)*14);
            }
            if(x<0){
                double green=s-(3.842-.42*z+.15*Math.Sin(-4*z-.05))+noise*.65;
                double root=(z-.296)*.48-(s-2.113)+noise*Transition(2.095,2.235,s);
                return Smooth(.5+Math.Max(root,green)*15);
            }
            double edge=.225-.077*(s-2.7)+.044*Math.Cos(8.5*s);
            double root2=Math.Min(edge-z,3.44+.10*Math.Cos((z-.07)*5)-s)+noise;
            root2=Lerp(.324-z,root2,Transition(2.111,2.235,s));
            double outer=s-5.21-.32*z+.155*Math.Cos(4.4*z)-noise;
            double cut=.829-z+.023*Math.Cos(7*s);
            double fillet=Math.Max(.16-Math.Abs(cut-outer),0);
            outer=Math.Min(outer,cut)-fillet*fillet/.64;
            return Smooth(.5+Math.Max(root2,outer)*16);
        }
        if(region==Face.Fin || region==Face.Inner || region==Face.Skeg || region==Face.Boom || region==Face.Stern){
            double d=z+4.947-.20*Math.Cos(3.7*y)-.083*Math.Sin(7*y+1)+MixWave(z,y);
            // One continuous field across the rudder, the lower fin and
            // the boom between them. Join the unchanged paint at the next panel.
            d+=.60*Transition(.09,-.225,y);
            if(x<0)d=Math.Max(-d+.09,z+3.976+.68*(y-.07)+MixWave(z,y)*.5);
            return Smooth(.5+d*15);
        }
        if(region==Face.Bridge || region==Face.BridgeUnder){
            double boundary= -5.30+.395*Math.Pow(x/1.82,2)+.113*Math.Cos(4.5*x+.1)+MixWave(x,z)*.53;
            return Smooth(.5+15*(z-boundary));
        }
        return 1;
    }

    static double Edge(double x,double y,double w,double h,double r)
    {
        double u=Math.Abs(x)-w+r,v=Math.Abs(y)-h+r;
        double a=Math.Max(0,u),b=Math.Max(0,v);
        return Math.Min(Math.Max(u,v),0)+Math.Sqrt(a*a+b*b)-r;
    }
    static double Gaussian(double t){return Math.Exp(-.5*t*t);}

    static double Grain(double x,double y,double z,double freq,uint seed)
    {
        z*=freq;
        int i=(int)Math.Floor(z);
        uint h=unchecked(seed+0x2c1b3c6du*(uint)i);
        return Lerp(Noise(x*freq,y*freq,h),Noise(x*freq,y*freq,unchecked(h+0x2c1b3c6du)),Smooth(z-i));
    }
}
