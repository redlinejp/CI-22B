// The complete CI-22B lifting surfaces in aircraft-space coordinates.
// This file runs offline in the finish compiler. Units are metres.
using System;

internal static partial class SurfaceBake
{
    static readonly double[] FootY={-.120,-.340,-.510,-.560,-.583,-.602,-.616,-.622,-.622,-.616,-.607,-.588,-.553,-.440,-.333,-.292,-.263,-.220,-.155,-.025,.113};
    static readonly double[] FootZ={-3.828,-4.081,-4.275,-4.333,-4.363,-4.390,-4.418,-4.440,-4.456,-4.485,-4.511,-4.559,-4.642,-4.912,-5.165,-5.250,-5.290,-5.329,-5.372,-5.457,-5.546};
    static double Foot(double y,double z)
    {
        double d=.18;
        for(int k=1;k<FootY.Length;k++){
            double uy=FootY[k]-FootY[k-1],uz=FootZ[k]-FootZ[k-1];
            double v=y-FootY[k-1],w=z-FootZ[k-1];
            double u=Sat((v*uy+w*uz)/(uy*uy+uz*uz));
            v-=u*uy;w-=u*uz;
            d=Math.Min(v*v+w*w,d);
        }
        return Math.Sqrt(d);
    }

    static double FinLead(double x,double y)
    {
        // Invert the fall of the lower three section rows towards the
        // leading edge. Above the boom the sweep is exactly straight.
        double refY=.198310055+(x<0?.00607:0.0),level=y;
        double lead=-3.78006;
        for(int i=0;i<4;i++){
            lead=Lerp(-3.78006,-4.2257,(level-refY)/(1.34263984-refY));
            if(y>.401)break;
            level=y+.0467*(lead+4.99165)*Transition(.401,.212,level);
        }
        return lead;
    }
    static double Boot(double y,double z)
    {
        double edge=Lerp(1.0,.9523,Transition(.227,.274,y));
        return z-edge;
    }
    static double Bend(double s,double y)
    {
        if(s<=1.765)return Math.PI*.5;
        return Math.Atan2(Math.Max(0,y-1.34263984),s-1.765);
    }
    static double Across(double s,double y)
    {
        return 1.34263984+.055*Bend(s,y)+Math.Max(0,1.765-s);
    }
    static int PrintedBlock(Face surface,double x,double y,double z)
    {
        if(surface==Face.Bridge || surface==Face.BridgeUnder)
            return Digital(Face.Fin,x,Across(Math.Abs(x),y),z);
        return Digital(surface,x,y,z);
    }

    // Straight, coverage-filtered stencil edges. Sum in linear light.
    static readonly int[] RedInk={0,21,19,39,155,99,18,4,187,5,8};
    static readonly int[] GreenInk={0,20,40,74,154,18,16,4,143,5,8};
    static readonly int[] BlueInk={0,19,79,19,155,16,16,4,44,5,8};
    struct Ink
    {
        int r,g,b,n,light;
        internal void Dot(int c)
        {
            if(c==Clear)return;
            n++;
            r+=RedInk[c]*RedInk[c];g+=GreenInk[c]*GreenInk[c];b+=BlueInk[c]*BlueInk[c];
            if(c==Black || c==Serial || c==Center)light++;
        }
        internal uint Over(double x,double y,double z,double tone,bool reverse)
        {
            if(n==0)return Color(x,y,z);
            double w=(16-n)/16.0,t=tone*tone/16.0;
            double stencil=reverse?light*(135*135-25):0;
            return Color(Math.Sqrt(x*x*w+(r+stencil)*t),Math.Sqrt(y*y*w+(g+stencil)*t),
                Math.Sqrt(z*z*w+(b+stencil)*t));
        }
    }

    // Directional primer wear follows real edges. A shared three-dimensional
    // field keeps the weathering continuous at panel and chart boundaries.
    static double Rubber(double x,double y,double z,double grit,double speckle)
    {
        double coarse=Grain(x,y,z,15.2,1652);
        double m=.41*coarse+.49*grit+.45*speckle;
        return 16.6+4.7*coarse+3.1*grit+2.2*speckle+53*Transition(.324,.691,m);
    }
    static void Coat(int k,Tri tri,Vector v)
    {
        var p=new Press{gain=1,cover=1};
        double x=v.x,y=v.y,z=v.z,s=Math.Abs(x);
        Face region;
        bool mark=false;
        double tape=0,dirt=0,lead=0;
        Part part=tri.part;
        if(part<=Part.Rack){
            bool rack=part==Part.Rack;
            bool moving=part==Part.Aileron || part==Part.Flap;
            bool tip=part==Part.Tip;
            // At the rolled edge keep one field on both sides of the joint.
            bool high=!rack && (tri.n.y>.10 || (tri.n.y>=-.10 && y>.185+.064*z));
            region=high?Face.Top:Face.Belly;
            if(!rack){
                double edge=Boot(y,z);
                tape=Transition(-.00135,.00135,edge);
                if(tip && s>5.795 && Math.Abs(z-.714)<.14 && Math.Abs(y-.2285)<.09){
                    // Follow Lamp.base() in its own plane on BOTH sides of the
                    // joint. The bezel is raised geometry. A second height cut
                    // at its first texel produces a staircase in the normal map.
                    const double tilt=4.2*Math.PI/180;
                    double u=((z-.714)*Math.Cos(tilt)+(y-.2285)*Math.Sin(tilt))/.094;
                    double width=.045*(1+.26*u);
                    double w=((y-.2285)*Math.Cos(tilt)-(z-.714)*Math.Sin(tilt))/width;
                    double radius=Math.Sqrt(u*u+w*w);
                    // Convert elliptical radius to metres along the local normal.
                    double du=(u-.26*w*w/(1+.26*u))/.094;
                    double dw=w/width;
                    double seal=(radius-1)*radius/Math.Max(.0001,Math.Sqrt(du*du+dw*dw));
                    if(radius>.4 && radius<1.65)
                        p.Shadow(.115*Gaussian(seal/.0055)*Transition(5.795,5.802,s));
                    if(s>5.80212)tape=0;
                }
                if(!tip){
                    double d=high?.2765:.2645;
                    WingJoint(ref p,moving,s>3.85,s,moving?-d-z:z+d,high);
                    if(high && part==Part.Shoulder)Door(ref p,s,z);
                    p.Edge(Math.Abs(s-3.85)-(moving?.0015:0),.0038,moving?.40:.80);
                    if(part==Part.Shoulder && z<-.274)
                        p.Edge(2.677-s,.0032,.7*Transition(-.274,-.297,z));
                    if(part==Part.Flap)p.Edge(s-2.680,.0027,.48);
                    if(part==Part.Aileron)p.Edge(5.644-s,.0035,.53);
                    mark=(part==Part.Outer && s>4.11 && z<.832 && z>-.275 && Math.Abs(tri.n.y)>.42)
                        || (moving && high && z<-.318 && z>-.531 && s<4.58);
                }else if(z<-.2765){
                    p.Edge(s-5.647,.004,.7*Transition(-.2765,-.294,z));
                }
                if(!high){
                    double a=s<3.7?2.97:4.12;
                    // The rack narrows at its aft end. Keep its contact
                    // shadow on the fixed panel and off the moving skin.
                    if(!moving){
                        double aft=s<3.7?-.211:-.184;
                        double fore=s<3.7?.7307:.8215;
                        double w=Lerp(.026,.082,Transition(aft,aft+.174,z));
                        double pad=Edge(s-a,z-(aft+fore)*.5,w,(fore-aft)*.5,.026);
                        p.Shadow(.28*Transition(.055,-.025,pad));
                    }
                }
                dirt=7.65*Gaussian((s-2.07)/.26)+3*Gaussian((z+.277)/.054)*(tip?0:1);
                if(!high)dirt+=2.55;
                lead=edge;
            }else{
                dirt=9*Transition(-.16,.144,y)+5;
                p.Shadow(.28*Transition(.068,.159,y));
                region=Face.Cowl;
            }
        }else if(part==Part.Keel){
            region=Face.Skeg;
            double d=Foot(y,z);
            lead=.062-d;
            tape=Transition(-.0017,.0017,lead);
            dirt=2+6*Transition(-.298,-.128,y);
        }else if(part==Part.Fin || part==Part.Rudder){
            bool moving=part==Part.Rudder;
            region=s>1.820?Face.Fin:Face.Inner;
            mark=!moving && region==Face.Fin && z< -4.138 && z> -4.956 && y>.384 && y<1.261;
            lead=z-FinLead(x,y)+.085;
            tape=Transition(-.00135,.00135,lead);
            TailJoint(ref p,moving,false,y,moving?-4.97315-z:z+4.97315);
            dirt=4*Gaussian((z+4.97315)/.038)+7*Gaussian((y-.186)/.069);
            if(!moving)p.Edge(1.34263984-y,.0035,.59);
            if(moving)p.Edge(y-(.1987-.0467*(z+5)+(x<0?.00607:0)),.004,.42);
        }else{
            bool moving=part==Part.Elevator;
            double angle=Bend(s,y);
            double half=Math.Sin(angle);
            region=tri.n.y>0?Face.Bridge:Face.BridgeUnder;
            lead=z+4.2257+.02136*half+Lerp(.085,.080,half);
            tape=Transition(-.0014,.0014,lead);
            TailJoint(ref p,moving,true,s,moving?-4.95014979-z:z+4.95014979);
            if(!moving && s>1.765)p.Edge(Math.Max(0,y-1.34263984),.0035,.59);
            p.Edge(s,.0025,.23);
            dirt=3*Gaussian((z+4.95015)/.046)+(region==Face.BridgeUnder?2:0);
        }
        double wood=Woodland(region,x,y,z);
        if(region==Face.Bridge || region==Face.BridgeUnder)
            wood=Lerp(wood,Woodland(Face.Fin,x,y,z),Transition(1.534,1.765,s));
        double tone=Grain(x,y,z,2.7,374);
        double fleck=Grain(x,y,z,155,72931);
        double grit=Grain(x,y,z,58,49864);
        double drag=Noise((part>=Part.Fin?y:x)*47,z*3.15,121);
        double cord=part>=Part.Fin?y:x;
        double mist=Noise(cord*108,z*14,7366742);
        double scuff=Transition(.443,.82,Math.Abs(.53*grit+.42*fleck+.37*mist));
        double rub=Sat((1-p.gain)*3.2+Math.Abs(p.mm)*.42);
        double streak=Noise(cord*131,z*1.38,5132);
        double trail=0;
        if(part<=Part.Tip && s>2.67 && s<5.6){
            double d=s<3.263?2.939:s<3.85?3.607:s<4.72?4.153:5.291;
            trail=Gaussian((s-d)/.072)*Gaussian((z+.409)/.221);
            if(s<3.35)trail+=.44*Gaussian((s-3.008)/.198)*Gaussian((z-.436)/.142);
        }else if(part==Part.Rudder || part==Part.Fin){
            trail=Gaussian((y-(y<.78?.361:1.168))/.061)*Gaussian((z+5.08)/.191);
        }
        double soot=trail*(4.8-3.23*streak-2.32*mist);
        double paint=111.9+tone*3.46+drag*2.18+grit*1.78+fleck*3.53+streak*.77-dirt-soot;
        paint+=scuff*(grit>.0?1:-1)*(2.0+7*rub+5*trail);
        p.gain*=1+rub*(.080*grit+.126*fleck);
        p.roughness+=rub*(9*grit+5*fleck)+trail*5;
        double dark=0;
        if(tape>0){
            dark=Rubber(x,y,z,grit,fleck);
            double lip=Gaussian((lead-.0057)/.0034);
            double erosion=part==Part.Keel?1.4:part==Part.Fin?.89:.5;
            dark+=lip*erosion*(18+15*grit+12*fleck)+.7*(1+grit);
            if(lead<.005)p.Recess(lead,.0017,.40,.50);
            p.mm+=.57*tape;
        }
        double br=p.gain*Lerp(paint,dark,.99*tape);
        double bg=p.gain*Lerp(paint,dark+1.7,.99*tape);
        double bb=p.gain*Lerp(paint,dark+3.5,.99*tape);
        bare[k]=Color(br,bg,bb);

        Ink bdf=new Ink(),pala=new Ink();
        int digital=0,sub=mark?4:2;
        for(int j=0;j<sub;j++){
            Vector row=v+tri.dv*((j+.5)/sub-.5);
            for(int i=0;i<sub;i++){
                Vector pos=row+tri.du*((i+.5)/sub-.5);
                digital+=PrintedBlock(region,pos.x,pos.y,pos.z);
                if(mark){
                    bdf.Dot(Print(region,0,pos.x,pos.y,pos.z));
                    pala.Dot(Print(region,1,pos.x,pos.y,pos.z));
                }
            }
        }
        double dcam=digital/(sub*sub*186.0);
        double light=p.gain*paint*(1-tape)/112;
        double inv=tape*p.gain;
        double r=dark*inv,g=(dark+1.7)*inv,b=(dark+3.5)*inv;
        double ink=p.gain*(1.0+fleck*.016+tone*.009);
        livery[0][k]=bdf.Over(br,bg,bb,ink,false);
        livery[1][k]=bdf.Over((138-66*wood)*light+r,(133-49*wood)*light+g,(127-71*wood)*light+b,ink,false);
        livery[2][k]=pala.Over((146-45*dcam)*light+r,(126-56*dcam)*light+g,(107-60*dcam)*light+b,ink,false);
        double night=p.gain*(1-tape)*(.25*paint-28);
        livery[3][k]=pala.Over(21*light+r+night,18*light+g+night,16*light+b+night,ink,true);
        depth[k]=(float)(p.mm+.023*grit+.017*fleck+.054*drag+.015*streak+.21*scuff*rub);
        gloss[k]=Quant(134+grit*5.8+tone*4.3+fleck*4.3-p.roughness-21*tape);
        metal[k]=Quant(22*tape*Transition(31,57,dark));
        ao[k]=Quant(253*p.cover-dirt*.41+grit*.96);

        double hit=Grain(x,y,z,7.1,4571)+.42*Grain(x,y,z,21.4,235)+.15*grit;
        double rough=Grain(x,y,z,29.3,7551)+.46*fleck;
        double carbon=Transition(.178,.698,hit);
        double burn=238-157*carbon+10*rough;
        double backing=Transition(.014,.0,Math.Abs(z-.406))*10+15*(1-p.cover);
        broken[k]=Color(burn,burn-carbon*8,burn-carbon*13,156+backing+61*hit+15*rough);
        dent[k]=(float)(p.mm*.58+4.67*hit+1.2*rough+5.5*carbon);
    }
}
