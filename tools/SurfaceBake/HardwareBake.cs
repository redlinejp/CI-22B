// Rebuild the CI-22 hinge recesses in metres on each side of the moving
// joint. The native flap uses a twin tongue and a short common recess.
// Each aileron has a single long channel with two narrower lock straps.
// All components of a pressing share a centre on both sides of the seam.
using System;
using System.IO;

internal static partial class SurfaceBake
{
    struct Ridge
    {
        internal double distance,across,depth,amount;
        internal void Test(double d,double u,double v,double strength)
        {
            if(Math.Abs(d)>=Math.Abs(distance))return;
            distance=d;across=u;depth=v;amount=strength;
        }
        // Rounded rectilinear recess, open at the hinge side.
        internal void Rim(double u,double v,double width,double end,double radius,double strength)
        {
            double x=Math.Abs(u)-width+radius,y=v-end+radius;
            double a=Math.Max(0,x),b=Math.Max(0,y);
            double length=Math.Sqrt(a*a+b*b);
            if(length>0){a/=length;b/=length;}
            else {a=x>y?1:0;b=1-a;}
            Test(Math.Min(Math.Max(x,y),0)+length-radius,u<0?-a:a,b,strength);
        }
        internal void Strap(double u,double v,double halfWidth)
        {
            Test(Math.Abs(u)-halfWidth,Math.Sign(u),0,1);
            if(Math.Abs(u)<halfWidth)Test(v-.071,0,1,.98);
        }
        // Chamfered, narrower toe on the two small locking tongues.
        internal void Toe(double u,double v)
        {
            double x=Math.Abs(u);
            if(x>.065 || v>.084)return;
            if(v<.041){Test(x-.051,Math.Sign(u),0,.79);return;}
            double reach=Math.Max(0,Math.Min(1,((x-.033)*.018+(.063-v)*.022)/.000808));
            double px=x-(.033+.018*reach), py=v-(.063-.022*reach);
            if(x<.033)px=0;
            double length=Math.Sqrt(px*px+py*py);
            if(length>0)Test(length,Math.Sign(u)*px/length,py/length,.80);
        }
    }

    // Signed distance fields in metres. Pigment, ambient occlusion,
    // normal and smoothness all see the very same groove and contact line.
    struct Press
    {
        public double gain,mm,cover,roughness;
        public void Shadow(double w)
        {
            gain*=1-w;
            cover*=1-.78*w;
            roughness+=24*w;
        }
        public void Recess(double distance,double width,double amount,double height)
        {
            double d=Math.Abs(distance);
            if(d>width*4)return;
            double cut=Gaussian(distance/width)*amount;
            gain*=1-.53*cut;
            cover*=1-.28*cut;
            mm-=height*cut;
            roughness+=35*cut;
            double gleam=Gaussian((d-1.64*width)/(.57*width))*amount;
            gain*=1+.063*gleam;
            mm+=.19*gleam;
        }
        // Worn radii on a stamped cover. The reveal and a small line
        // of exposed primer sit on opposing sides of the tool mark.
        public void Stamp(Ridge h,double width,double height,bool rear)
        {
            double d=h.distance;
            if(Math.Abs(d)>.040)return;
            double n=h.across*.39+h.depth*(rear?.79:-.79);
            double face=n*Math.Sign(d);
            Recess(d,width,h.amount,height);
            double roll=Gaussian((Math.Abs(d)-1.59*width)/(.665*width));
            gain*=1+(.071+.23*face)*h.amount*roll;
            double stripe=Gaussian(d/.014)*h.amount;
            roughness+=stripe*9-roll*14;
            gain*=1-.061*stripe;
            cover*=1-.051*stripe;
        }
        public void Rivet(double u,double v)
        {
            double r=u*u+v*v;
            if(r>.000081)return;
            r=Math.Sqrt(r);
            Recess(r-.0038,.0012,.82,1.28);
            gain*=1-.18*Gaussian(r/.00155);
            mm+=.39*Transition(.0037,.0008,r);
        }
        public void Plate(double distance,double weight)
        {
            double w=Transition(.0016,-.0034,distance)*weight;
            mm+=.83*w;
            gain*=1+.038*w;
            roughness-=8*w;
            double lip=Gaussian((distance-.004)/.0056);
            cover*=1-.065*lip*weight;
            gain*=1-.078*lip*weight;
        }
        public void Edge(double distance,double width,double amount)
        {
            if(distance>=width*5)return;
            double v=amount*Gaussian(distance/width);
            gain*=1-.65*v;
            cover*=1-.49*v;
            roughness+=31*v;
            mm-=1.45*v;
        }
    }
    static void WingJoint(ref Press p,bool rear,bool outer,double s,double d,bool high)
    {
        if(s<2.676 || s>5.647 || d>(rear?.218:.129))return;
        if(d<-.006){
            p.Shadow(.56+.07*Transition(-.022,-.005,d));
            return;
        }
        // The flap press is a common tray under two offset tongues.
        // The aileron uses the long recessed channel and lock straps.
        var h=new Ridge{distance=.04};
        double center=outer?(s<4.72?4.153:5.291):(s<3.26?2.939:3.607);
        double u=s-center;
        if(high){
            if(!rear){
                if(!outer)u=Math.Abs(u)-.068;
                h.Rim(u,d,outer?.072:.065,.065,.012,.91);
                h.Rim(u,d,outer?.038:.034,.039,.005,.96);
                p.Plate(Edge(u,d,outer?.072:.065,.065,.012),.94);
                p.Rivet(Math.Abs(u)-(outer?.054:.049),d-.049);
            }else if(!outer){
                h.Rim(u,d,.135,.143,.009,1);
                double tab=Math.Abs(u)-.068;
                h.Toe(tab,d);
                double end=.063-.022*Transition(.033,.051,Math.Abs(tab));
                p.Plate(Math.Max(Math.Abs(tab)-.051,d-end),.91);
                p.Rivet(tab,d-.038);
                p.Rivet(Math.Abs(u)-.112,d-.119);
            }else{
                h.Rim(s-4.735,d,.748,.157,.009,.94);
                if(d<=.157)h.Strap(u,d,s<4.72?.038:.048);
                p.Plate(Edge(u,d,s<4.72?.038:.048,.071,.006),1);
                p.Rivet(Math.Abs(u)-.021,d-.051);
                p.Rivet(Math.Abs(s-4.735)-.719,d-.129);
            }
            p.Stamp(h,.00375,2.93,rear);
        }else{
            // Smaller underside bearing access plate. Both flange positions
            // come from the same hinge centres as the upper fittings.
            // Centre the flap access on the inboard tongue, clear of
            // the tapered aft foot of the inboard wing pylon.
            if(!outer)u+=.068;
            double half=outer?.052:.042;
            h.Rim(u,d,half,rear?.077:.055,.009,.81);
            if(d<.050)h.Test(Math.Abs(u)-.020,0,0,.75);
            p.Plate(Edge(u,d,half,rear?.077:.055,.009),.8);
            p.Rivet(Math.Abs(u)-(half-.015),d-.036);
            p.Stamp(h,.0033,1.92,rear);
        }
        double z=Math.Max(0,d);
        p.Shadow(rear?.56*Gaussian(z/.0075)+.22*Gaussian(z/.025):.36*Gaussian(z/.0043));
    }

    static void TailJoint(ref Press p,bool rear,bool pitch,double s,double d)
    {
        if(d>(rear?.217:.122))return;
        if(pitch && s>1.765)return;
        var h=new Ridge{distance=.032};
        // Each side of the shoulder is seated on the physical hinge axis.
        // The horizontal tail keeps the paired hinges and a shared channel.
        double offset=pitch?s-(s<1.056?.737:1.389):s-(s<.78?.361:1.168);
        if(d>-.004){
            if(!pitch){
                h.Rim(offset,d,.090,rear?.148:.067,.021,.94);
                h.Rim(offset,d,.061,rear?.116:.041,.011,.96);
                if(rear && d<.114 && Math.Abs(offset)<.054)h.Test(d-.094,0,0,.39);
            }else if(!rear){
                h.Rim(offset,d,.073,.081,.014,.95);
                h.Rim(offset,d,.043,.052,.008,.86);
            }else{
                h.Rim(s-1.052,d,.487,.154,.011,.95);
                h.Rim(offset,d,.073,.063,.011,.81);
                if(d<=.063)h.Strap(offset,d,.034);
            }
            double tip=pitch?(rear?.063:.081):(rear?.116:.041);
            p.Plate(Edge(offset,d,pitch?.073:.061,tip,.011),1);
            if(rear || pitch)p.Rivet(Math.Abs(offset)-.045,d-tip+.015);
            p.Stamp(h,pitch?.00395:.0042,2.94,rear);
        }
        d=Math.Max(0.0,d);
        p.Shadow(rear?.50*Gaussian(d/.0066)+.23*Gaussian(d/.022):.29*Gaussian(d/.004));
    }

    static void Door(ref Press p,double s,double z)
    {
        double u=s-3.008,v=z-.735;
        if(Math.Abs(u)>.25 || Math.Abs(v)>.25)return;
        double d=Edge(u,v,.207,.207,.042);
        p.Recess(d,.0037,.44,2.94);
        p.gain*=1+.10*Gaussian((Math.Abs(d)-.007)/.003);
        if(d<0){p.mm-=.19;p.gain*=1-.013*Transition(0,-.007,d);}
        // Flush fasteners visible at close range.
        double a=Math.Abs(u),b=Math.Abs(v);
        if(b>a){double t=a;a=b;b=t;}
        p.Rivet(a-.191,b-.151);
    }
}
