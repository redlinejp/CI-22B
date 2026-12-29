using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace CI22B
{
    // The wing, stabilizers, controls and structure use the authored lofts.
    // Keep the original centre panel at the airframe and fuselage mounts.
    internal static class Surfaces
    {
        internal struct Point
        {
            internal Vector3 p,n;
            internal Vector2 uv;
            internal Point(BinaryReader r)
            {
                p=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                n=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                uv=new Vector2(r.ReadSingle(),r.ReadSingle());
                if(!(p.sqrMagnitude<100f && n.sqrMagnitude>=.995f && n.sqrMagnitude<=1.005f) ||
                   !(uv.x>=0 && uv.x<=1 && uv.y>=0 && uv.y<=1))
                    throw new InvalidDataException("Invalid loop data");
            }
            internal void Write(float[] dst,int k,int step,Matrix4x4 local,float side)
            {
                Put(dst,k,local.MultiplyPoint3x4(new Vector3(p.x*side,p.y,p.z)));
                Put(dst,k+3,local.MultiplyVector(new Vector3(n.x*side,n.y,n.z)).normalized);
                dst[k+step-2]=side>0?uv.x:1f-uv.x;
                dst[k+step-1]=uv.y;
            }
        }
        internal sealed class Shell
        {
            internal readonly Point[] vertices;
            internal readonly ushort[] triangles;
            internal Shell(BinaryReader r)
            {
                vertices=new Point[r.ReadUInt16()];
                if(vertices.Length<3)throw new InvalidDataException("Empty skin shell");
                triangles=Allocate(r);
                for(int i=0;i<vertices.Length;i++)
                    vertices[i]=new Point(r);
                Indices(r,triangles,vertices.Length);
            }
        }
        struct Cut
        {
            internal int a,b;
            internal float f;
            internal Point point;
        }
        sealed class Net
        {
            internal readonly int before;
            internal readonly Cut[] changes;
            internal readonly ushort[] triangles;
            internal Net(BinaryReader r)
            {
                before=r.ReadUInt16();
                changes=new Cut[r.ReadUInt16()];
                triangles=Allocate(r);
                for(int i=0;i<changes.Length;i++){
                    var op=new Cut{a=r.ReadUInt16(),b=r.ReadUInt16()};
                    if(op.b==65535)op.point=new Point(r);
                    else op.f=r.ReadSingle();
                    if(op.a>=before+i || (op.b!=65535 && (op.b>=before+i || !(op.f>0 && op.f<1))))
                        throw new InvalidDataException("Invalid panel split");
                    changes[i]=op;
                }
                Indices(r,triangles,before+changes.Length);
            }
        }
        static readonly Dictionary<string,Net> panels=new Dictionary<string,Net>();
        internal static readonly Shell detail,distant;
        static readonly Dictionary<string,Shell> sets=new Dictionary<string,Shell>();
        static readonly Dictionary<string,Shell> skeleton=new Dictionary<string,Shell>();

        static void ReadShells(BinaryReader r,Dictionary<string,Shell> table,int expected)
        {
            int count=r.ReadByte();
            if(count!=expected)throw new InvalidDataException("Missing loft group");
            for(int i=0;i<count;i++)table.Add(r.ReadString(),new Shell(r));
        }

        // Positions and UVs of the stock rail are deliberately retained
        // until here. Only the private panel's exterior uses this atlas.
        static readonly float[] rackCharts=new float[28];
        static void Rack(float[] p,int k,bool inner)
        {
            float u=p[k]*2048f,v=2048f*(1f-p[k+1]);
            bool left=u>1024f;
            if(left)u=2048f-u;
            int i=7*((inner?0:2)+(u>(inner?55f:115f)?1:0));
            var c=rackCharts;
            float dx=(u-c[i])*c[i+2],dy=(v-c[i+1])*c[i+3];
            bool turn=c[i+6]>.5f;
            float x=c[i+4]+(turn?-dy:dx);
            p[k]=(left?4096f-x:x)/4096f;
            p[k+1]=1f-(c[i+5]+(turn?dx:dy))/4096f;
        }

        // Replace complete skins in both geometric LODs. Keep the
        // locally fitted pylons in their original index windows so that
        // the rail, collision and moving skin agree about their boundaries.
        internal static void Loft(string source,Piece part,bool coarse,float side,
                                  Matrix4x4 local,int step,SubMeshDescriptor[] slots,
                                  ref ushort[] order,ref float[] buffer)
        {
            string name=source.Replace("COIN_","");
            bool tip=part==Piece.Cap, framed=!coarse && part!=Piece.Light;
            if(slots.Length!=(framed?2:1) || slots[0].baseVertex!=0 ||
               slots[0].indexStart!=0 || (framed && slots[1].baseVertex!=0))
                throw new InvalidDataException("Unexpected surface layers "+name);
            Shell skin=tip?(coarse?distant:detail):sets[name];
            Shell frames=framed?skeleton[name.Split('_')[0]]:null;
            int start=coarse?0:Planform.FirstRail(part);
            int rail=coarse?0:Planform.RailCount(part);
            if(start>skin.vertices.Length || start+rail>buffer.Length/step)
                throw new InvalidDataException("Invalid pylon window "+name);
            int total=skin.vertices.Length+rail;
            int count=skin.triangles.Length;
            var points=new float[(total+(framed?frames.vertices.Length:0))*step];
            var ids=new ushort[count+(rail==0?0:192)+(framed?frames.triangles.Length:0)];
            for(int j=0;j<skin.vertices.Length;j++){
                int k=(j+(j>=start?rail:0))*step;
                Array.Copy(buffer,0,points,k,step);
                skin.vertices[j].Write(points,k,step,local,tip?side:1f);
            }
            for(int j=0;j<count;j++){
                int i=skin.triangles[tip && side<0?Mirror(j):j];
                ids[j]=checked((ushort)(i+(i>=start?rail:0)));
            }
            if(rail>0){
                Array.Copy(buffer,start*step,points,start*step,rail*step);
                for(int i=start;i<start+rail;i++)
                    Rack(points,(i+1)*step-2,part==Piece.Shoulder);
                int limit=count+192;
                for(int j=0;j<slots[0].indexCount;j+=3){
                    int a=order[j],b=order[j+1],c=order[j+2];
                    if(a<start || b<start || c<start ||
                       a>=start+rail || b>=start+rail || c>=start+rail)continue;
                    if(count+3>limit)throw new InvalidDataException("Extra rail faces "+name);
                    ids[count++]=(ushort)a;ids[count++]=(ushort)b;ids[count++]=(ushort)c;
                }
                if(count!=limit)throw new InvalidDataException("Incomplete rail "+name);
            }
            slots[0]=new SubMeshDescriptor(0,count);
            if(framed){
                int old=order[slots[1].indexStart]*step;
                for(int j=0;j<frames.vertices.Length;j++){
                    int k=(total+j)*step;
                    Array.Copy(buffer,old,points,k,step);
                    frames.vertices[j].Write(points,k,step,local,side);
                }
                for(int j=0;j<frames.triangles.Length;j++){
                    int i=frames.triangles[side<0?Mirror(j):j];
                    ids[count+j]=checked((ushort)(total+i));
                }
                slots[1]=new SubMeshDescriptor(count,frames.triangles.Length);
            }
            buffer=points;order=ids;
        }
        static int Mirror(int k){return k%3==0?k:k%3==1?k+1:k-1;}

        static Surfaces()
        {
            using(var stream=typeof(Surfaces).Assembly.GetManifestResourceStream("CI-22B.Surfaces"))
            using(var unzip=new DeflateStream(stream,CompressionMode.Decompress))
            using(var r=new BinaryReader(unzip)){
                if(r.ReadInt32()!=0x07494943)throw new InvalidDataException("Surface version");
                detail=new Shell(r);
                distant=new Shell(r);
                for(int i=0;i<rackCharts.Length;i++){
                    rackCharts[i]=r.ReadSingle();
                    if(!(Math.Abs(rackCharts[i])<8192))throw new InvalidDataException("Invalid rail UV");
                }
                ReadShells(r,sets,36);
                ReadShells(r,skeleton,10);
                int count=r.ReadByte();
                for(int i=0;i<count;i++)panels.Add(r.ReadString(),new Net(r));
                if(count!=2 || unzip.ReadByte()!=-1)throw new InvalidDataException("Incomplete panel set");
            }
        }
        static ushort[] Allocate(BinaryReader r)
        {
            int n=r.ReadInt32();
            if(n<3 || n>65535 || n%3!=0)throw new InvalidDataException("Surface index count");
            return new ushort[n];
        }
        static void Indices(BinaryReader r,ushort[] target,int count)
        {
            for(int i=0;i<target.Length;i++){
                ushort j=r.ReadUInt16();
                if(j>=count)throw new InvalidDataException("Surface index");
                target[i]=j;
            }
        }
        static void Put(float[] dst,int i,Vector3 p)
        {
            dst[i]=p.x;dst[i+1]=p.y;dst[i+2]=p.z;
        }
        static Vector3 Get(float[] src,int i)
        {
            return new Vector3(src[i],src[i+1],src[i+2]);
        }
        internal static void Finish(string name,Matrix4x4 toLocal,int step,SubMeshDescriptor[] slots,
                                    ref ushort[] order,ref float[] buffer)
        {
            Net net;
            if(!panels.TryGetValue(name.Replace("COIN_",""),out net))return;
            if(buffer.Length!=net.before*step || slots[0].indexStart!=0 || slots[0].baseVertex!=0 ||
               slots.Length>2 || (slots.Length==2 && slots[1].indexStart!=slots[0].indexCount))
                throw new InvalidDataException("Changed panel layout "+name);
            var vertices=new float[step*(net.before+net.changes.Length)];
            Array.Copy(buffer,vertices,buffer.Length);
            for(int j=0;j<net.changes.Length;j++){
                int k=(j+net.before)*step;
                Cut change=net.changes[j];
                int a=change.a*step;
                Array.Copy(vertices,a,vertices,k,step);
                if(change.b==65535){
                    change.point.Write(vertices,k,step,toLocal,1f);
                }else{
                    int b=change.b*step;
                    float f=change.f;
                    Put(vertices,k,Vector3.LerpUnclamped(Get(vertices,a),Get(vertices,b),f));
                    Put(vertices,k+3,Vector3.LerpUnclamped(Get(vertices,a+3),Get(vertices,b+3),f).normalized);
                    // Leave the packed colour intact. Detail tangents are
                    // recomputed by Unity on the finished UV triangles.
                    for(int t=step-2;t<step;t++)
                        vertices[k+t]=Mathf.LerpUnclamped(vertices[a+t],vertices[b+t],f);
                }
            }
            int old=slots[0].indexCount,next=net.triangles.Length;
            var result=new ushort[next+order.Length-old];
            Array.Copy(net.triangles,result,next);
            Array.Copy(order,old,result,next,order.Length-old);
            slots[0]=new SubMeshDescriptor(0,next);
            if(slots.Length==2)slots[1]=new SubMeshDescriptor(next,slots[1].indexCount);
            order=result;
            buffer=vertices;
        }
    }
}
