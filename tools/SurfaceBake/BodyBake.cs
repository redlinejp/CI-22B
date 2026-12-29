// Only a registration mask is emitted for the unchanged airframe. It is
// evaluated against the four installed, positively identified base finishes.
// All reference UVs are in bottom-up texture space here.
using System;
using System.IO;

internal static partial class SurfaceBake
{
    const int FrameSize=2048,Stride=6;

    static Face Surface(Tri t,double x,double y,double z)
    {
        if(t.part==Part.Root){
            double a=x<0?FrameSize-(t.x0+t.x1)*.5:(t.x0+t.x1)*.5;
            double b=FrameSize-(t.y0+t.y1)*.5;
            if((b>1990 && (a<248 || a>701 && a<775)) || a>=700 && a<776 && b>1701 && b<1827)
                return Face.Boot;
            return Face.Root;
        }
        if(t.part==Part.Boom)return z< -3.33?Face.Stern:Face.Boom;
        if(t.part==Part.Cowl)return Math.Abs(t.n.y)>.66?Face.Roof:Face.Cowl;
        if(Math.Abs(t.n.y)>=Math.Max(Math.Abs(t.n.x),Math.Abs(t.n.z)))return Face.Roof;
        return Math.Abs(t.n.z)>Math.Abs(t.n.x)?Face.Front:Face.Body;
    }
    static void Mask(int i,Tri t,Vector a,byte[] data)
    {
        double x=a.x,y=a.y,z=a.z;
        Face region=Surface(t,x,y,z);
        bool boot=region==Face.Boot;
        bool top=region==Face.Root || boot;
        int digital=0,coat=0;
        const int n=3;
        for(int j=-1;j<=1;j++)
        for(int l=-1;l<=1;l++){
            Vector s=a+t.du*(j/3.0)+t.dv*(l/3.0);
            digital+=Digital(top?Face.Root:region,s.x,s.y,s.z);
            if(boot)coat+=Quant(255*Transition(-.0009,.0009,Boot(s.y,s.z)));
        }
        int o=i*Stride;
        data[o]=(byte)region;
        data[o+1]=(byte)((digital+4)/(n*n));
        if(region==Face.Stern){
            data[o+2]=Quant(255*Woodland(region,x,y,z));
            data[o+3]=Quant(255*Transition(-3.64,-4.061,z));
        }else if(top){
            data[o+2]=Quant(255*Woodland(t.n.y>=0?Face.Top:Face.Belly,x,y,z));
            data[o+3]=boot?(byte)255:Quant(255*Transition(1.865,2.093,Math.Abs(x)));
            if(boot){
                data[o+4]=(byte)((coat+4)/9);
                data[o+5]=Quant(Rubber(x,y,z,Grain(x,y,z,58,49864),Grain(x,y,z,155,72931)));
            }
        }
    }
    static void BodyLayers()
    {
        int count=FrameSize*FrameSize;
        int[] ids=new int[count];
        int conflicts=0,prepared=0,boots=0;
        for(int i=0;i<body.Count;i++){
            var t=body[i];
            for(int y=t.y0;y<t.y1;y++)
            for(int x=t.x0;x<t.x1;x++){
                if(!t.Inside(x+.5,y+.5))continue;
                int j=y*FrameSize+x;
                if(ids[j]==0)ids[j]=i+1;
                else {ids[j]=-1;conflicts++;}
            }
        }
        var data=new byte[Stride*count];
        for(int i=0;i<count;i++){
            if(ids[i]<=0)continue;
            var t=body[ids[i]-1];
            Mask(i,t,t.At(i%FrameSize+.5,i/FrameSize+.5),data);
            if(data[Stride*i]==(byte)Face.Boot)boots++;
            prepared++;
        }
        Clock(prepared+" registered body texels, "+boots+" nose strip, "+conflicts+" shared texels reserved");
        if(boots<11000 || boots>34000)throw new InvalidDataException("Unrecognized inboard strip layout");
        // Pad only the newly unrolled boot. Give independent details
        // elsewhere on the body priority over a pad at every resolution.
        int[] step={-1,1,-FrameSize,FrameSize};
        for(int pass=1;pass<=3;pass++){
            for(int i=FrameSize;i<count-FrameSize;i++){
                if(ids[i]!=0)continue;
                foreach(int d in step){
                    if(ids[i+d]==-1-pass || data[(i+d)*Stride]!=(byte)Face.Boot)continue;
                    ids[i]=-1-pass;
                    Buffer.BlockCopy(data,(i+d)*Stride,data,i*Stride,Stride);break;
                }
            }
        }
        for(int level=0;level<=2;level++){
            int width=FrameSize>>level,n=1<<level;
            var mask=new byte[Stride*width*width];
            var sums=new int[Stride];
            int used=0;
            for(int r=0;r<width;r++)
            for(int c=0;c<width;c++){
                byte face=0;
                int samples=0;
                Array.Clear(sums,0,Stride);
                for(int j=r*n;j<r*n+n;j++)
                for(int i=c*n;i<c*n+n;i++){
                    int k=(j*FrameSize+i)*Stride;
                    if(data[k]==0)continue;
                    if(data[k]!=face){
                        if(face!=0 && data[k]!=(byte)Face.Boot)continue;
                        face=data[k];samples=0;Array.Clear(sums,0,Stride);
                    }
                    for(int ch=1;ch<Stride;ch++)sums[ch]+=data[k+ch];
                    samples++;
                }
                if(samples==0 || (samples*2<n*n && face!=(byte)Face.Boot))continue;
                int o=(r*width+c)*Stride;
                mask[o]=face;
                for(int ch=1;ch<Stride;ch++)mask[o+ch]=(byte)((sums[ch]+samples/2)/samples);
                used++;
            }
            using(var w=new BinaryWriter(File.Create(Path.Combine(folder,"Body"+level+".bin")))){
                w.Write(width);w.Write(Stride);w.Write(used);
                for(int i=0;i<width*width;){
                    if(mask[i*Stride]==0){i++;continue;}
                    int start=i;
                    do{i++;}while(i%width!=0 && mask[i*Stride]!=0);
                    w.Write(start);w.Write((ushort)(i-start));w.Write(mask,start*Stride,(i-start)*Stride);
                }
                w.Write(-1);
            }
        }
    }
}
