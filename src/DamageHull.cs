using System;
using System.Collections.Generic;
using UnityEngine;

namespace CI22B
{
    // An actual convex envelope, not a span-length box around a tapered
    // surface. Grow a tetrahedron to a bounded number of supports. A mesh
    // keeps only support points from the fitted exterior (or a cut edge).
    // All of this runs once on the inactive private aircraft.
    internal sealed class DamageHull
    {
        readonly List<Vector3> points;
        List<Face> faces=new List<Face>();
        readonly List<Edge> boundary=new List<Edge>();
        readonly Vector3 inside;
        internal readonly Vector3[] vertex;
        internal readonly int[] index;
        // Use extra supports at the rolled tip to follow its trailing
        // corner. Even the denser hull stays under 255 triangular faces.
        struct Face{internal int a,b,c;internal double x,y,z,offset,excess;internal int extreme;}
        struct Edge{internal int a,b;}

        int Extreme(Vector3 origin,Vector3 dir,bool line)
        {
            float max=-1;
            int imax=-1;
            for(int i=0;i<points.Count;i++)
            {
                Vector3 r=points[i]-origin;
                float d=line?Vector3.Cross(r,dir).sqrMagnitude:Mathf.Abs(Vector3.Dot(r,dir));
                if(d>max){imax=i;max=d;}
            }
            if(max<1e-8f)throw new InvalidOperationException("Collapsed damage hull");
            return imax;
        }

        void AddFace(int a,int b,int c)
        {
            var q=points[a];
            // Do the orientation predicates in double precision. Long
            // near-coplanar ribs at a clip station share the same horizon.
            double u=(double)points[b].x-q.x,v=(double)points[b].y-q.y,w=(double)points[b].z-q.z;
            double l=(double)points[c].x-q.x,m=(double)points[c].y-q.y,r=(double)points[c].z-q.z;
            double x=v*r-w*m,y=w*l-u*r,z=u*m-v*l;
            double length=Math.Sqrt(x*x+y*y+z*z);
            if(length<1e-16)throw new InvalidOperationException("Zero-area damage face");
            if(x*(inside.x-q.x)+y*(inside.y-q.y)+z*(inside.z-q.z)>0){length=-length;int swap=b;b=c;c=swap;}
            x/=length;y/=length;z/=length;
            var f=new Face{a=a,b=b,c=c,x=x,y=y,z=z,offset=x*q.x+y*q.y+z*q.z,excess=0,extreme=-1};
            for(int i=0;i<points.Count;i++){
                Vector3 p=points[i];
                double d=x*p.x+y*p.y+z*p.z-f.offset;
                if(d>f.excess){f.extreme=i;f.excess=d;}
            }
            faces.Add(f);
        }
        void EdgeOf(int a,int b)
        {
            for(int i=0;i<boundary.Count;i++)
            {
                var e=boundary[i];
                if(e.a==b && e.b==a){boundary.RemoveAt(i);return;}
            }
            boundary.Add(new Edge{a=a,b=b});
        }

        internal DamageHull(List<Vector3> candidates,bool rounded=false)
        {
            int budget=rounded?120:88;
            float epsilon=rounded?.00014f:.00035f;
            if(candidates.Count<4)throw new InvalidOperationException("Incomplete damage outline");
            points=candidates;
            var bounds=new Bounds(points[0],Vector3.zero);
            foreach(var v in points)bounds.Encapsulate(v);
            int a=Extreme(bounds.center,bounds.size.normalized,false);
            int b=Extreme(points[a],(bounds.center-points[a]).normalized,false);
            int c=Extreme(points[a],(points[b]-points[a]).normalized,true);
            int d=Extreme(points[a],Vector3.Cross(points[b]-points[a],points[c]-points[a]).normalized,false);
            inside=(points[a]+points[b]+points[c]+points[d])*.25f;
            AddFace(a,b,c);AddFace(a,c,d);AddFace(a,d,b);AddFace(b,d,c);
            for(int i=4;i<budget;i++){
                double gap=epsilon;int k=-1;
                foreach(var f in faces)if(f.excess>gap){gap=f.excess;k=f.extreme;}
                if(k<0)break;
                boundary.Clear();
                for(int j=faces.Count-1;j>=0;j--){
                    var f=faces[j];
                    var p=points[k];
                    if(f.x*p.x+f.y*p.y+f.z*p.z-f.offset<=1e-13)continue;
                    EdgeOf(f.a,f.b);EdgeOf(f.b,f.c);EdgeOf(f.c,f.a);
                    faces.RemoveAt(j);
                }
                if(boundary.Count<3)throw new InvalidOperationException("Incomplete damage boundary");
                foreach(var e in boundary)AddFace(e.a,e.b,k);
            }
            var vtx=new List<Vector3>();
            var ids=new Dictionary<int,int>();
            var idx=new List<int>();
            foreach(var f in faces)
            {
                if(f.excess>.003f)throw new InvalidOperationException("Damage hull over tolerance "+f.excess);
                foreach(int i in new[]{f.a,f.b,f.c}){
                    int mapped;
                    if(!ids.TryGetValue(i,out mapped)){mapped=vtx.Count;ids.Add(i,mapped);vtx.Add(points[i]);}
                    idx.Add(mapped);
                }
            }
            if(vtx.Count>budget || faces.Count>236 || faces.Count!=2*vtx.Count-4)
                throw new InvalidOperationException("Non-manifold damage hull "+vtx.Count+" / "+faces.Count);
            vertex=vtx.ToArray();
            index=idx.ToArray();
        }
    }
}
