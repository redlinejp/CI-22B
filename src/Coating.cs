using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using UnityEngine;

namespace CI22B
{
    // CFB4 stores all texture levels separately. Skip the larger levels
    // when the native LiveryBehaviour is running at reduced quality.
    internal sealed class Coating
    {
        const int Stride=6, Root=11, Boot=12, Stern=15;
        internal readonly int level;
        readonly int size;
        readonly byte[] layout;
        readonly List<Row> rows=new List<Row>();
        struct Row {internal int first,end;}
        static byte Clamp(int x){return x<0?(byte)0:x>255?(byte)255:(byte)x;}
        internal enum Layer { Normal,Occlusion,Damage,Gloss }

        static void Read(Stream src,byte[] data,int start,int n)
        {
            for(int at=0;at<n;){
                int count=src.Read(data,start+at,n-at);
                if(count==0)throw new EndOfStreamException("Truncated CI-22B finish");
                at+=count;
            }
        }
        // Registration must fail cleanly if the machine cannot use the
        // fitted charts. A CI-22 albedo has different islands on these UVs.
        internal static void VerifyCatalog()
        {
            if(!SystemInfo.SupportsTextureFormat(TextureFormat.BC7) || SystemInfo.maxTextureSize<4096)
                throw new NotSupportedException("CI-22B requires BC7 and 4096 pixel texture support.");
            var stream=typeof(Plugin).Assembly.GetManifestResourceStream("CI-22B.Finishes");
            if(stream==null)throw new InvalidDataException("Missing CI-22B paint catalog");
            using(var r=new BinaryReader(stream)){
                if(r.ReadInt32()!=0x34424643 || r.ReadInt32()!=133)
                    throw new InvalidDataException("CI-22B catalog revision");
                long cursor=8+12*133;
                for(int j=0;j<133;j++){
                    int pos=r.ReadInt32(),size=r.ReadInt32(),raw=r.ReadInt32();
                    if(j>=52 && j<130 && j%13==12){
                        if((pos|size|raw)!=0)throw new InvalidDataException("Extra material mip");
                        continue;
                    }
                    int n=(j<52?4096:2048)>>(j%13);
                    if(pos!=cursor || size<=0 || size>raw || raw>16777216 ||
                       (j<130 && raw!=Math.Max(16,n*n)))
                        throw new InvalidDataException("Bad CI-22B finish entry "+j);
                    cursor+=size;
                }
                if(cursor!=stream.Length)throw new InvalidDataException("CI-22B catalog size");
            }
        }

        static byte[] Entry(int key,byte[] dst,int start,int size)
        {
            var stream=typeof(Plugin).Assembly.GetManifestResourceStream("CI-22B.Finishes");
            if(stream==null)throw new InvalidDataException("Missing CI-22B paints");
            using(var r=new BinaryReader(stream)){
                if(r.ReadInt32()!=0x34424643 || r.ReadInt32()!=133 || key<0 || key>=133)
                    throw new InvalidDataException("CI-22B finish header");
                stream.Position=8+key*12;
                int pos=r.ReadInt32(),bytes=r.ReadInt32(),len=r.ReadInt32();
                if(pos<1604 || bytes<=0 || bytes>len || len>16777216 || pos+bytes>stream.Length ||
                    (size>0 && len!=size))throw new InvalidDataException("CI-22B texture bounds");
                if(dst==null)dst=new byte[len];
                stream.Position=pos;
                if(bytes==len)Read(stream,dst,start,len);
                else using(var z=new DeflateStream(stream,CompressionMode.Decompress,true))Read(z,dst,start,len);
                return dst;
            }
        }

        internal static Texture2D Sheet(int part,int level,string name,bool linear)
        {
            int size=(part<4?4096:2048)>>level;
            int len=0;
            for(int i=size;i>0;i/=2)len+=Math.Max(16,i*i);
            var raw=new byte[len];
            int bank=13*part+level,at=0;
            for(int n=size;n>0;n/=2){
                int count=Math.Max(16,n*n);
                Entry(bank++,raw,at,count);
                at+=count;
            }
            if(!SystemInfo.SupportsTextureFormat(TextureFormat.BC7))throw new NotSupportedException("BC7 textures required");
            var result=new Texture2D(size,size,TextureFormat.BC7,true,linear);
            try{
                result.name=name;
                result.wrapMode=TextureWrapMode.Clamp;
                result.filterMode=FilterMode.Trilinear;
                result.anisoLevel=8;
                result.LoadRawTextureData(raw);
                result.Apply(false,true);
                return result;
            }
            catch{UnityEngine.Object.Destroy(result);throw;}
        }

        internal Coating(int mip)
        {
            size=2048>>mip;level=mip;
            layout=new byte[Stride*size*size];
            using(var r=new BinaryReader(new MemoryStream(Entry(130+mip,null,0,0),false))){
                if(r.ReadInt32()!=size || r.ReadInt32()!=Stride)throw new InvalidDataException("CI-22B fuselage mask");
                int target=r.ReadInt32(),end=0,used=0;
                for(;;){
                    int first=r.ReadInt32();
                    if(first==-1)break;
                    int n=r.ReadUInt16();
                    if(n<=0 || first<end || first>size*size-n || first%size+n>size)
                        throw new InvalidDataException("Invalid body mask extent");
                    Read(r.BaseStream,layout,first*Stride,n*Stride);
                    end=first+n;
                    rows.Add(new Row{first=first,end=end});used+=n;
                }
                if(used!=target || used*3<size*size-100000 || used*2>size*size)
                    throw new InvalidDataException("Inconsistent airframe coverage");
            }
        }

        // All donor details belong to the retained fuselage and the fixed
        // inner glove. The second, pilotable airframe has private maps.
        internal void Relief(Texture2D texture,Layer layer)
        {
            if(layer==Layer.Damage)return;
            var dst=texture.GetRawTextureData<Color32>();
            foreach(var row in rows){
                for(int i=row.first,k=i*Stride;i<row.end;i++,k+=Stride){
                    if(layout[k]!=Boot)continue;
                    int value=layout[k+5];
                    if(layer==Layer.Normal){
                        byte a=Clamp(128+(value-15)/6);
                        dst[i]=new Color32(255,128,128,a);
                    }else if(layer==Layer.Occlusion){
                        dst[i]=new Color32(252,252,252,255);
                    }else{
                        byte gloss=Clamp(134-layout[k+4]*21/255+(value-15)/2);
                        dst[i]=new Color32(0,0,0,gloss);
                    }
                }
            }
        }

        static byte Mix(int left,int right,int w)
        { return Clamp((left*(255-w)+right*w+127)/255); }

        internal int Paint(Texture2D texture,Texture2D neutral,int skin)
        {
            var dst=texture.GetRawTextureData<Color32>();
            var basecoat=neutral.GetRawTextureData<Color32>();
            int count=0;
            var ramp=new Color32[256];
            for(int j=0;j<256;j++){
                if(skin==0)ramp[j]=new Color32(112,112,112,255);
                if(skin==1)ramp[j]=new Color32((byte)(138-(j*66+127)/255),(byte)(133-(j*49+127)/255),
                    (byte)(127-(j*71+127)/255),255);
                if(skin==2)ramp[j]=new Color32((byte)(146-(j*45+93)/186),(byte)(126-(j*56+93)/186),
                    (byte)(107-(j*60+93)/186),255);
                if(skin==3)ramp[j]=new Color32(21,18,16,255);
            }
            foreach(var run in rows){
                for(int i=run.first,k=i*Stride;i<run.end;i++,k+=Stride){
                    int face=layout[k];
                    bool green=(face==Stern || face==Root) && skin==1;
                    if(face!=Boot && !green && skin!=2)continue;
                    var p=dst[i];
                    var grey=basecoat[i];
                    int light=(grey.r+2*grey.g+grey.b+2)>>2;
                    var dye=ramp[skin==1?layout[k+2]:layout[k+1]];
                    if(face==Boot){
                        int a=layout[k+4],d=layout[k+5];
                        dst[i]=new Color32(Mix(dye.r,d,a),Mix(dye.g,d+2,a),Mix(dye.b,d+4,a),255);
                    }else{
                        if(green){
                            if(light<54 || light>155 || p.g<48 || p.a!=255)continue;
                        }else{
                            // The light primer is the paint mask. Spare cockpit
                            // print, hazard stripes, steel, chips and black seals.
                            if(light<43 || light>155 || p.r<70 || p.g<51 || p.b<28 || p.r*5>p.g*9 ||
                                p.r-p.g>43 || p.g-p.b>36 || p.r-p.b<18 || p.g<=p.b || p.a!=255)continue;
                        }
                        int w=green?layout[k+3]:255;
                        dst[i]=new Color32(Mix(p.r,dye.r*light/112,w),Mix(p.g,dye.g*light/112,w),
                            Mix(p.b,dye.b*light/112,w),p.a);
                    }
                    count++;
                }
            }
            if((count<<(2*level))<10000)throw new InvalidDataException("Missing inboard wing skin");
            return count;
        }
    }
}
