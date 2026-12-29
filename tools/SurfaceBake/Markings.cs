// Sheet-space stencils redrawn from the user's reference pictures. Units
// for the badge and letter layouts are independent of atlas resolution.
// Each mirrored station gets the same physical size and direction of reading.
using System;

internal static partial class SurfaceBake
{
    const int Clear=0, Edging=1, Blue=2, Grass=3, White=4, Red=5, Soot=6,
              Black=7, Ochre=8, Serial=9, Center=10;

    static double SignDistance(char ch,double x,double y)
    {
        // Distance from the centreline of each dark letter. Printing that
        // line inside a white keyline keeps the counters and square spines.
        switch(ch){
        case 'B':
            return Math.Min(Math.Abs(Edge(x-24.1,y-15.5,17.9,9.3,x<23?0:5.7)),
                            Math.Abs(Edge(x-25,y-34.5,18.8,9.3,x<23?0:5.9)));
        case 'D':
            return Math.Abs(Edge(x-25,y-25,18.8,18.8,x<23?0:9.5));
        case 'F':
            return Math.Min(
                Math.Max(Math.Abs(x-6.2),Math.Abs(y-25)-18.8),
                Math.Min(Math.Max(Math.Abs(y-6.2),Math.Abs(x-25)-18.8),
                Math.Min(Math.Max(Math.Abs(y-25),Math.Abs(x-21)-14.8),
                        Math.Max(Math.Abs(x-43.8),Math.Abs(y-10)-4.8))));
        default:return 100;
        }
    }
    // BDF shield in a 430 by 234 layout. Horizontal arms and horizontal
    // type are separate from the intentionally diagonal bands inside it.
    static int Shield(double u,double v)
    {
        double a=215+430*u,b=117-402*v;
        if(a<0 || b<0 || a>430 || b>234)return Clear;
        double x=a-215,d=Math.Abs(x);
        if(d<=119-.119*b && b>=36-.3025*d && b<=Math.Min(233.5,240-.912*d)){
            if(d>106.8-.119*b || b<48.5-.3025*d || b>Math.Min(221,224-.918*d))return Edging;
            if(b>=84 && b<=151 && d<93){
                double h=(b-117)/1.055+25,j=x/1.035;
                double g=Math.Min(SignDistance('B',j+86,h),
                    Math.Min(SignDistance('D',j+26,h), SignDistance('F',j-34,h)));
                if(g<=2.46)return Edging;
                if(g<7.05)return White;
            }
            if(x<99-.147*b && b>=53-.305*x && b<39+.296*x)return White;
            if(b<=46-.322*x && x<6)return Blue;
            if(b>179-.35*x && b<198+x && b<198-.94*x)return Grass;
            if(b>163-.329*x)return Blue;
            return Grass;
        }
        if(b<47 || b>198 || d>215-.312*(b-47))return Clear;
        if(d<200-.312*(b-58) && d>119-.119*b){
            if(b>=58 && b<=91)return White;
            if(b>=104 && b<=137)return Grass;
            if(b>=151 && b<=184)return Blue;
        }
        return Edging;
    }

    // Antialiased circular PALA roundel. All three tabs sit on the same
    // radius. The six white triangles share one equilateral grid.
    static int Roundel(double x,double y)
    {
        const double h=.86602540378443865;
        if(Math.Abs(x)>1.16 || y< -1.01 || y>1.29)return Clear;
        double r=x*x+y*y;
        if(r>.73*.73){
            double a=Math.Abs(x),b=y;
            if(b<.5*a/h){a=Math.Abs(-.5*Math.Abs(x)-h*y);b=h*Math.Abs(x)-.5*y;}
            if(b>=.756 && a<.15+.167*(b-.756) && b<=.984)return Soot;
            if(b>=.938 && a<=(1.284-b)*.57735026919+.004){
                if(b>=.987 && a<=(1.185-b)*.57735026919)return White;
                return Soot;
            }
            if(r>1)return Clear;
            if(r>.956*.956 || r<.808*.808)return Soot;
            return Red;
        }
        if(y>.443 || y< - .886 || Math.Abs(x)>(.886+y)*.57735026919)return Clear;
        if(y>.365 || y< - .730 || Math.Abs(x)>(.730+y)*.57735026919)return Soot;
        double q=(.365-y)/.27375;
        int row=(int)Math.Floor(q);
        if(row<3){
            double col=x/.3160992724+(2-row)*.5;
            int center=(int)Math.Floor(col+.5);
            if(center>=0 && center<3-row && Math.Abs(col-center)<=(q-row)*.5)return White;
        }
        return Red;
    }

    static bool Dash(double x,double y,double ax,double ay,double bx,double by,double rad)
    {
        double dx=bx-ax,dy=by-ay;
        double t=Sat(((x-ax)*dx+(y-ay)*dy)/(dx*dx+dy*dy));
        double u=x-ax-t*dx,v=y-ay-t*dy;
        return u*u+v*v<=rad*rad;
    }

    static bool Letter(char c,double x,double y)
    {
        const double t=.114;
        if(x<0 || x>1 || y<0 || y>1)return false;
        switch(c){
        case 'N':return x<.239 || x>.761 || Dash(x,y,.13,.083,.87,.917,.115);
        case 'O':return Math.Abs(Edge(x-.5,y-.5,.408,.408 ,.168))<.113;
        case 'S':return Math.Abs(y-.08)<t && x>.07 || Math.Abs(y-.92)<t && x<.93 ||
            Dash(x,y,.1,.1,.1,.4,.110) || Dash(x,y,.9,.6,.9,.9,.114) ||
            Dash(x,y,.1,.4,.9,.6,.108);
        case 'T':return y<.20 || Math.Abs(x-.5)<.114;
        case 'E':return x<.228 || y<.196 || y>.804 || (x<.86 && Math.Abs(y-.5)<.098);
        case 'P':return x<.228 || Math.Abs(Edge(x-.46,y-.30,.44,.21,.12))<.104;
        case 'L':return x<.163 || y>.863;
        case 'C':return Math.Abs(Edge(x-.5,y-.5,.417,.42,.15))<.078 && (x<.8 || y<.285 || y>.715);
        case 'K':return x<.173 || Dash(x,y,.13,.51,.88,.058,.076) || Dash(x,y,.41,.4,.908,.93,.081);
        case '2':
            // The two small breaks are part of the Cricket's serial stencil.
            if(x>.471 && x<.526 && (y<.291 || y>.752))return false;
            return Math.Abs(Edge(x-.50,y-.31,.38,.202,.128))<.109 && (x>.50 || y<.327) ||
                Dash(x,y,.796,.493,.189,.620,.108) || Dash(x,y,.120,.68,.120,.89,.11) ||
                Edge(x-.50,y-.89,.49,.11,.026)<0;
        default:return false;
        }
    }
    static bool Label(string s,double x,double y,double w,double h)
    {
        if(Math.Abs(y)>.5*h || Math.Abs(x)>.5*w)return false;
        double u=(x/w+.5)*(s.Length-.17);
        int col=(int)u;
        return col<s.Length && Letter(s[col],(u-col)/.83,.5-y/h);
    }

    static int Print(Face f,int faction,double x,double y,double z)
    {
        if(f==Face.Fin){
            // Use the neutral rudder's flat top as the baseline. Mirror
            // the location for the port face and keep all text legible.
            double k=x<0?-1:1;
            double u=k*(z+4.555);
            double v=y-.697;
            if(v>.387){
                if(Label("22",u+k*.078,v-.494,.258,.124))return Serial;
                return Clear;
            }
            return faction==0?Shield(u/.770,v/.770):Roundel(u/.292,v/.292);
        }
        if(f!=Face.Top && f!=Face.Belly)return Clear;
        bool lower=f==Face.Belly;
        double span=Math.Abs(x);
        if(!lower && z<-.280){
            // Mirror the location, never the text.
            double a=x-(x>0?1:-1)*(span<3.85?2.969:4.067);
            if(Label("NO STEP",a,z+.489,.368,.056))return Black;
            double c=x-(x>0?1:-1)*(span<3.85?3.260:4.323);
            if(Label("LOCK",c,z+.355,.163,.042))return span<3.85?Black:Ochre;
            return Clear;
        }
        if(span<4.1 || z<-.274 || z>.91)return Clear;
        if(lower && Math.Abs(span-5.175)<.0175 && z>-.264 && z<-.038)return Center;
        // Upper and lower panels have different useful widths. Place the
        // lower emblem outboard of the rail and inboard of the cap radius.
        double dx=(span-(lower?4.975:4.814))*(x<0?-1:1)*(lower?-1:1);
        double dz=z-(lower?.266:.247);
        return faction==0?Shield(dx/(lower?1.008:1.095),dz/(lower?1.008:1.095)):
                          Roundel(dx/(lower?.395:.402),dz/(lower?.395:.402));
    }
}
