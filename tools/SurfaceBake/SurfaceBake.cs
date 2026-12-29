// Generate the flight-surface sheet from the actual neutral geometry.
// No source pixels enter this compiler. One projection controls pigment,
// tangent-space relief, gloss, occlusion and the two damage layers.
using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Diagnostics;

internal static partial class SurfaceBake
{
    const int Side=4096,Pixels=Side*Side;
    static readonly int[] owner=new int[Pixels];
    static readonly uint[][] livery={new uint[Pixels],new uint[Pixels],new uint[Pixels],new uint[Pixels]};
    static readonly uint[] bare=new uint[Pixels],broken=new uint[Pixels];
    static readonly float[] depth=new float[Pixels],dent=new float[Pixels];
    static readonly byte[] ao=new byte[Pixels],gloss=new byte[Pixels],metal=new byte[Pixels];
    static readonly List<Tri> field=new List<Tri>{default(Tri)};
    static readonly List<Tri> body=new List<Tri>();
    static string folder;
    static Stopwatch watch=Stopwatch.StartNew();
    static void Clock(string msg){Console.WriteLine("{0,7:F2} s  {1}",watch.Elapsed.TotalSeconds,msg);}
    enum Part { Cabin,Nose,Cowl,Root,Boom,Shoulder,Outer,Flap,Aileron,Tip,Rack,Bridge,Elevator,Fin,Rudder,Keel }
    struct Vector
    {
        public double x,y,z;
        internal Vector(double x,double y,double z){this.x=x;this.y=y;this.z=z;}
        public static Vector operator +(Vector a,Vector b){return new Vector(a.x+b.x,a.y+b.y,a.z+b.z);}
        public static Vector operator -(Vector a,Vector b){return new Vector(a.x-b.x,a.y-b.y,a.z-b.z);}
        public static Vector operator *(Vector a,double f){return new Vector(a.x*f,a.y*f,a.z*f);}
        public double Norm(){return Math.Sqrt(x*x+y*y+z*z);}
    }
    struct Point
    {
        internal Vector p,n;
        internal double u,v;
        internal Point(BinaryReader r)
        {
            p=new Vector(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            n=new Vector(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            for(int k=0;k<4;k++)r.ReadSingle();
            u=r.ReadSingle();v=r.ReadSingle();
        }
    }
    struct Tri
    {
        internal Vector p,du,dv,n;
        internal Part part;
        internal double u,v,rx,ry,sx,sy,invU,invV;
        internal int x0,y0,x1,y1;
        internal bool Bind(int size,Part kind,Point a,Point b,Point c)
        {
            u=a.u*size;v=a.v*size;p=a.p;
            part=kind;
            n=(a.n+b.n+c.n)*(1.0/3);
            double x=b.u*size-u,y=b.v*size-v,w=c.u*size-u,h=c.v*size-v;
            double det=x*h-y*w;
            if(Math.Abs(det)<.000001)return false;
            rx=h/det;ry=-w/det;sx=-y/det;sy=x/det;
            du=(b.p-a.p)*rx+(c.p-a.p)*sx;
            dv=(b.p-a.p)*ry+(c.p-a.p)*sy;
            invU=1.0/Math.Max(.0005,du.Norm());
            invV=1.0/Math.Max(.0005,dv.Norm());
            x0=Math.Max(0,(int)Math.Floor(u+Math.Min(0,Math.Min(x,w))));
            y0=Math.Max(0,(int)Math.Floor(v+Math.Min(0,Math.Min(y,h))));
            x1=Math.Min(size,(int)Math.Ceiling(u+Math.Max(0,Math.Max(x,w))));
            y1=Math.Min(size,(int)Math.Ceiling(v+Math.Max(0,Math.Max(y,h))));
            return x1>x0 && y1>y0;
        }
        internal Vector At(double a,double b){return p+du*(a-u)+dv*(b-v);}
        internal bool Inside(double a,double b)
        {
            double r=(a-u)*rx+(b-v)*ry,s=(a-u)*sx+(b-v)*sy;
            return r>=-1e-10 && s>=-1e-10 && r+s<=1.0+1e-10;
        }
    }
    static Part Which(string key,int i)
    {
        switch(key)
        {
            case "wing1":return Part.Root;
            case "wing2":return i>=112 && i<180?Part.Rack:Part.Shoulder;
            case "wing3":return i>=95 && i<169?Part.Rack:Part.Outer;
            case "flap":return Part.Flap;
            case "aileron":return Part.Aileron;
            case "wingtip":return Part.Tip;
            case "hstab":return Part.Bridge;
            case "elevator":return Part.Elevator;
            case "vstab1":return Part.Fin;
            case "rudder":return Part.Rudder;
            case "vstab2":return Part.Keel;
            case "nacelle":return Part.Cowl;
            case "tailboom":return Part.Boom;
            case "nose":return Part.Nose;
            default:return Part.Cabin;
        }
    }
    static void Atlas(string file)
    {
        int occupied=0,overlap=0,panels=0;
        using(var r=new BinaryReader(File.OpenRead(file))){
            if(r.ReadInt32()!=0x43494931 || r.ReadInt32()!=33)throw new InvalidDataException("Expected the installed CI-22B exterior");
            for(int k=0;k<33;k++){
                string raw=r.ReadString();
                string name=raw.Replace("COIN_","").Replace("_CI-22B","");
                int n=r.ReadInt32(),slots=r.ReadInt32();
                var points=new Point[n];
                for(int j=0;j<n;j++)points[j]=new Point(r);
                string key=name.Split('_')[0];
                bool panel=Which(key,0)>=Part.Shoulder;
                if(panel){
                    panels++;
                    if(!raw.EndsWith("_CI-22B"))throw new InvalidDataException("Unmodified panel "+raw);
                }
                for(int s=0;s<slots;s++){
                    int m=r.ReadInt32();
                    if(m%3!=0)throw new InvalidDataException("triangle count");
                    for(int i=0;i<m;i+=3){
                        int a=r.ReadUInt16(),b=r.ReadUInt16(),c=r.ReadUInt16();
                        if(s!=0 || !name.EndsWith("_LOD0"))continue;
                        var t=new Tri();
                        if(!t.Bind(panel?Side:2048,Which(key,a),points[a],points[b],points[c])){
                            if(panel)throw new InvalidDataException("Empty triangle "+raw+" "+i);
                            continue;
                        }
                        if(!panel){if(key!="pylon" && key!="propHub")body.Add(t);continue;}
                        int tag=field.Count;
                        field.Add(t);
                        for(int v=t.y0;v<t.y1;v++)
                        for(int u=t.x0;u<t.x1;u++){
                            if(!t.Inside(u+.5,v+.5))continue;
                            int j=v*Side+u;
                            if(owner[j]==0)occupied++;
                            else overlap++;
                            owner[j]=tag;
                        }
                    }
                }
            }
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("Trailing data");
        }
        Clock(panels+" surfaces, "+(field.Count-1)+" facets, "+occupied+" print samples, "+overlap+" edge ties");
        if(panels!=18 || field.Count!=66477 || occupied<11800000 || occupied>12100000 || overlap>1500)
            throw new InvalidDataException("Unexpected panel layout");
    }
    static uint Color(double r,double g,double b,double a=255)
    {
        return (uint)Quant(r)|((uint)Quant(g)<<8)|((uint)Quant(b)<<16)|((uint)Quant(a)<<24);
    }
    static void Paint()
    {
        Parallel.For(0,Side,new ParallelOptions{MaxDegreeOfParallelism=12},row=>{
            for(int col=0;col<Side;col++){
                int k=row*Side+col,id=owner[k];
                if(id==0)continue;
                Tri tri=field[id];
                Coat(k,tri,tri.At(col+.5,row+.5));
            }
        });
        Clock("Projected surfaces");
    }

    static readonly double[] linearTable=new double[256];
    static readonly byte[] gammaTable=new byte[65537];
    static void Transfer()
    {
        for(int i=0;i<256;i++){
            double u=i/255.0;
            linearTable[i]=u<=.04045 ? u/12.92 : Math.Pow((u+.055)/1.055,2.4);
        }
        for(int i=0;i<gammaTable.Length;i++){
            double v=i/65536.0;
            gammaTable[i]=Quant(255*(v<=.0031308?12.92*v:1.055*Math.Pow(v,1/2.4)-.055));
        }
    }
    static byte Average(uint a,uint b,uint c,uint d,bool srgb)
    {
        a&=255;b&=255;c&=255;d&=255;
        if(!srgb)return (byte)((a+b+c+d+2)>>2);
        return gammaTable[(int)(16384*(linearTable[a]+linearTable[b]+linearTable[c]+linearTable[d])+.5)];
    }
    static uint[] Reduce(uint[] data,int n,bool srgb)
    {
        uint[] next=new uint[n*n/4];
        Parallel.For(0,n/2,y=>{
            for(int i=y*2*n,j=y*(n/2);i<(2*y+1)*n;i+=2,j++){
                uint a=data[i],b=data[i+1],c=data[i+n],d=data[i+n+1];
                next[j]=(uint)Average(a,b,c,d,srgb)|
                    ((uint)Average(a>>8,b>>8,c>>8,d>>8,srgb)<<8)|
                    ((uint)Average(a>>16,b>>16,c>>16,d>>16,srgb)<<16)|
                    ((uint)Average(a>>24,b>>24,c>>24,d>>24,false)<<24);
            }
        });
        return next;
    }
    // Dilate at full density before making even the first mip. A negative
    // label is the nearest covered texel, independent of the printed colour.
    static void Gutter()
    {
        var todo=new Queue<int>();
        for(int j=Side;j<Pixels-Side;j++){
            if(owner[j]==0)continue;
            if(owner[j-1]==0 || owner[j+1]==0 || owner[j-Side]==0 || owner[j+Side]==0)todo.Enqueue(j);
        }
        int[] delta={-1,1,-Side,Side};
        for(int step=0;step<40 && todo.Count!=0;step++){
            for(int n=todo.Count;n>0;n--){
                int i=todo.Dequeue();
                int id=owner[i]<0?owner[i]:-i-1;
                foreach(int d in delta){
                    int j=i+d;
                    if(j<0 || j>=Pixels || owner[j]!=0)continue;
                    if((d==1 && j%Side==0) || (d==-1 && i%Side==0))continue;
                    owner[j]=id;
                    todo.Enqueue(j);
                }
            }
        }
    }
    static void Sheet(string name,uint[] data,bool full,bool srgb,uint empty)
    {
        for(int i=0;i<Pixels;i++){
            int o=owner[i];
            if(o<0)data[i]=data[-o-1];
            else if(o==0)data[i]=empty;
        }
        using(var dst=File.Create(Path.Combine(folder,name+".rgba"))){
            var raw=new byte[1024*512];
            for(int n=Side;n>=1;n/=2){
                if(full || n<Side){
                    for(int i=0;i<n*n*4;i+=raw.Length){
                        int k=Math.Min(raw.Length,n*n*4-i);
                        Buffer.BlockCopy(data,i,raw,0,k);dst.Write(raw,0,k);
                    }
                }
                if(n>1)data=Reduce(data,n,srgb);
            }
        }
    }
    static double Slope(float[] h,int i,int off)
    {
        if(owner[i+off]>0 && owner[i-off]>0)return (h[i+off]-h[i-off])*.0005;
        if(owner[i+off]>0)return (h[i+off]-h[i])*.001;
        if(owner[i-off]>0)return (h[i]-h[i-off])*.001;
        return 0;
    }
    static uint Normal(float[] h,int i,Tri t)
    {
        // Solve the actual UV metric, including the shear on the rolled
        // edges. du is the tangent direction. dv has a component along it.
        double dot=(t.du.x*t.dv.x+t.du.y*t.dv.y+t.du.z*t.dv.z)*t.invU;
        double width=Math.Sqrt(Math.Max(2.5e-7,1/(t.invV*t.invV)-dot*dot));
        double u=-Slope(h,i,1)*t.invU;
        double v=(-Slope(h,i,Side)-u*dot)/width;
        double q=127/Math.Sqrt(1+u*u+v*v);
        return Color(255,128+v*q,128+v*q,128+u*q);
    }
    static void SaveSheets()
    {
        Gutter();
        uint[] empty={Color(104,104,104),Color(99,106,88),Color(127,102,81),Color(21,18,16)};
        for(int i=0;i<4;i++)Sheet("Livery"+i,livery[i],true,true,empty[i]);
        Sheet("Basecolor",bare,false,true,empty[0]);
        Sheet("BasecolorDmg",broken,false,true,Color(225,225,225,160));
        Parallel.For(1,Side-1,y=>{
            for(int i=y*Side;i<(y+1)*Side;i++){
                int tag=owner[i];
                if(tag<=0)continue;
                livery[0][i]=Normal(depth,i,field[tag]);
                livery[1][i]=Normal(dent,i,field[tag]);
                livery[2][i]=Color(ao[i],ao[i],ao[i]);
                livery[3][i]=Color(metal[i],metal[i],metal[i],gloss[i]);
            }
        });
        Sheet("Normal",livery[0],false,false,Color(255,128,128,128));
        Sheet("NormalDmg",livery[1],false,false,Color(255,128,128,128));
        Sheet("AO",livery[2],false,false,Color(252,252,252));
        Sheet("Metallic",livery[3],false,true,Color(0,0,0,134));
        Clock("Baked maps and mip chains");
    }
    public static void Main(string[] args)
    {
        if(args.Length!=2 || !BitConverter.IsLittleEndian)throw new ArgumentException("Need neutral shell and output folder on x64");
        folder=args[1];Directory.CreateDirectory(folder);
        Transfer();
        Atlas(args[0]);
        BodyLayers();
        Paint();
        SaveSheets();
    }
}
