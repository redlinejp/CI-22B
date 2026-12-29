using System;
using System.Collections.Generic;
using UnityEngine;

namespace CI22B
{
    internal static class HitShape
    {
        // Split the shoulder at the flap cut-out. A single hull across
        // this concave outline would intercept hits meant for the flap.
        static bool Shoe(int i) { return Planform.Rail(Piece.Shoulder,i); }
        static void Split(Vector3[] v,int[] t,List<Vector3> inner,List<Vector3> outer,float side)
        {
            bool[] used=new bool[v.Length];
            const float cut=2.6774f;
            for(int i=0;i<t.Length;i+=3){
                if(Shoe(t[i]) || Shoe(t[i+1]) || Shoe(t[i+2]))continue;
                for(int j=0;j<3;j++){
                    int k=t[i+j];
                    var a=v[k];var b=v[t[i+(j+1)%3]];
                    float x=a.x*side-cut,y=b.x*side-cut;
                    if(!used[k]){
                        if(x<.0001f)inner.Add(a);
                        if(x>-.0001f && a.z>=-.2766f)outer.Add(a);
                        used[k]=true;
                    }
                    if(x*y<0){
                        var seam=Vector3.Lerp(a,b,x/(x-y));
                        inner.Add(seam);if(seam.z>=-.2766f)outer.Add(seam);
                    }
                }
            }
        }

        // A curved tailplane corner has an inside radius and a recessed
        // hinge lip. Splitting only by angle still bridges the recess. Use
        // two 45-degree sectors, each split through its local mid-thickness.
        // Clip the actual faces so both hulls receive each new edge.
        const float End=1.765f, Level=1.34263984f;
        internal const int BendPieces=4;

        static void Trim(List<Vector3> input,List<Vector3> output,Vector3 normal,float cutoff)
        {
            output.Clear();
            if(input.Count==0)return;
            const float eps=.000001f;
            var a=input[input.Count-1];
            float da=Vector3.Dot(a,normal)-cutoff;
            foreach(var b in input)
            {
                float db=Vector3.Dot(b,normal)-cutoff;
                if((da>eps && db< -eps) || (da< -eps && db>eps))
                    output.Add(Vector3.LerpUnclamped(a,b,da/(da-db)));
                if(db>=-eps)output.Add(b);
                a=b;da=db;
            }
        }

        static List<Vector3> Bend(Vector3[] v,int[] faces,int sign,int piece)
        {
            var center=new Vector3(sign*End,Level,0f);
            bool upper=piece>=2;
            float half=(piece&1)==0 ? -1f : 1f;
            // Project onto the bisector. The projected distance from
            // the bend centre at the divider is 52 mm on both sides.
            const float c=.92387953f,s=.38268343f;
            var axis=new Vector3(sign,0,0);
            var angle=new Vector3(-sign,1,0)*(upper?1f:-1f);
            var radial=new Vector3(sign*(upper?s:c),upper?c:s,0)*half;
            float first=Vector3.Dot(center,angle);
            float second=Vector3.Dot(center,radial)+half*.052f;
            var a=new List<Vector3>(8);
            var b=new List<Vector3>(8);
            var points=new List<Vector3>();
            for(int i=0;i<faces.Length;i+=3){
                var p=v[faces[i]];var q=v[faces[i+1]];var r=v[faces[i+2]];
                if(p.x*sign<End-.00001f && q.x*sign<End-.00001f && r.x*sign<End-.00001f)continue;
                a.Clear();a.Add(p);a.Add(q);a.Add(r);
                Trim(a,b,axis,End);
                Trim(b,a,angle,first);
                Trim(a,b,radial,second);
                points.AddRange(b);
            }
            if(points.Count<200)throw new InvalidOperationException("Incomplete tail bend "+piece);
            return points;
        }

        static Mesh Make(MeshCollider collider,DamageHull hull,Matrix4x4 convert,string tag,List<Mesh> meshes)
        {
            var points=new Vector3[hull.vertex.Length];
            for(int i=0;i<points.Length;i++)points[i]=convert.MultiplyPoint3x4(hull.vertex[i]);
            Mesh m=new Mesh{name="CI22B_hit_"+tag};
            meshes.Add(m);
            m.vertices=points;
            m.triangles=hull.index;
            Physics.BakeMesh(m.GetEntityId(),true,collider.cookingOptions);
            return m;
        }

        static MeshCollider Attach(AeroPart part,MeshCollider source)
        {
            var c=part.gameObject.AddComponent<MeshCollider>();
            c.convex=true;
            c.cookingOptions=source.cookingOptions;
            c.sharedMaterial=source.sharedMaterial;
            c.contactOffset=source.contactOffset;
            return c;
        }

        static void Fit(Transform root,AeroPart p,List<Mesh> meshes)
        {
            var t=p.transform;
            var c=t.GetComponents<MeshCollider>();
            var panel=p.name.Split('_')[0];
            bool inner=panel=="wing2";
            if(c.Length!=(inner?2:1))throw new InvalidOperationException("Bad collision assembly "+p.name);
            foreach(var hit in c)if(!hit.convex || hit.isTrigger || !hit.enabled || hit.sharedMesh==null)
                throw new InvalidOperationException("Bad collision shape "+p.name);
            var moving=t.Find(p.name+"_visible");
            var hinge=moving?moving.GetComponent<WingHinge>():null;
            var visual=hinge?hinge.transform:t;
            Mesh skin=visual.GetComponent<MeshFilter>().sharedMesh;
            var v=skin.vertices;
            var faces=skin.GetTriangles(0);
            var body=root.worldToLocalMatrix*visual.localToWorldMatrix;
            for(int i=0;i<v.Length;i++)v[i]=body.MultiplyPoint3x4(v[i]);
            var local=t.worldToLocalMatrix*root.localToWorldMatrix;
            var points=new List<Vector3>();
            var rail=new List<Vector3>();
            var type=Planform.Identify(skin.name);
            bool[] used=new bool[v.Length];
            foreach(int k in faces)
            {
                if(used[k])continue;
                used[k]=true;
                bool shoe=(inner && Planform.Rail(Piece.Shoulder,k)) ||
                           (panel=="wing3" && Planform.Rail(Piece.Outer,k));
                if(shoe)rail.Add(v[k]);else if(!inner)points.Add(v[k]);
            }
            MeshCollider main=c[0];
            if(inner)
            {
                var web=new List<Vector3>();
                Split(v,faces,web,points,p.name.EndsWith("_R")?1:-1);
                int a=c[0].sharedMesh.name.EndsWith("_a")?0:1;
                main=c[1-a];
                c[a].sharedMesh=Make(c[a],new DamageHull(web),local,p.name+"_in",meshes);
            }
            if(panel=="hstab"){
                foreach(int sign in new[]{-1,1}){
                    for(int cut=0;cut<BendPieces;cut++){
                        var elbow=Bend(v,faces,sign,cut);
                        var add=Attach(p,main);
                        add.sharedMesh=Make(add,new DamageHull(elbow,true),local,
                                            p.name+(sign<0?"_bend_L_":"_bend_R_")+cut,meshes);
                    }
                }
                points.RemoveAll(q=>Math.Abs(q.x)>End+.00001f);
            }
            if(panel=="wingtip"){
                // A single convex hull around the lamp and the tip chord
                // would make air beside the lens take damage. Isolate the
                // raised housing and glass on their original damage owner.
                const float wall=5.802f;
                var lens=new List<Vector3>();
                for(int i=0;i<faces.Length;i+=3){
                    var a=v[faces[i]];var b=v[faces[i+1]];var d=v[faces[i+2]];
                    if(Mathf.Abs(a.x)>wall+.00002f || Mathf.Abs(b.x)>wall+.00002f ||
                       Mathf.Abs(d.x)>wall+.00002f){
                        lens.Add(a);lens.Add(b);lens.Add(d);
                    }
                }
                points.RemoveAll(q=>Mathf.Abs(q.x)>wall+.00002f);
                var lamp=t.Find("navLight_"+p.name.Substring(p.name.Length-1));
                var glass=lamp.GetComponentsInChildren<MeshFilter>(true);
                int glasses=0;
                foreach(var light in glass){
                    var model=light.sharedMesh;
                    if(!model || Planform.Identify(model.name)!=Piece.Light)continue;
                    var tr=root.worldToLocalMatrix*light.transform.localToWorldMatrix;
                    foreach(var a in model.vertices)lens.Add(tr.MultiplyPoint3x4(a));
                    glasses++;
                }
                if(glasses!=1 || lens.Count<320)throw new InvalidOperationException("Missing wingtip light "+p.name);
                var bezel=Attach(p,main);
                bezel.sharedMesh=Make(bezel,new DamageHull(lens,true),local,p.name+"_lamp",meshes);
                // One convex shape bridges the concave return beside the
                // aileron. Cut the actual Blender triangles on the lip plane,
                // retaining the same contour in each of the two damage hulls.
                const float cut=-.2765f;
                int sections=0;
                for(int i=0;i<faces.Length;i+=3){
                    for(int j=0;j<3;j++){
                        var a=v[faces[i+j]];var b=v[faces[i+(j+1)%3]];
                        if(a.z>=cut || b.z<cut)continue;
                        var border=Vector3.LerpUnclamped(a,b,(cut-a.z)/(b.z-a.z));
                        border.z=cut;
                        points.Add(border);
                        sections++;
                    }
                }
                if(sections<12)throw new InvalidOperationException("Missing tip return");
                var aft=points.FindAll(q=>q.z<=cut+.00001f);
                points.RemoveAll(q=>q.z<cut-.00001f);
                var add=Attach(p,main);
                add.sharedMesh=Make(add,new DamageHull(aft,true),local,p.name+"_aft",meshes);
            }
            var hull=new DamageHull(points,panel=="wingtip");
            if(hinge)
            {
                // One degree bins. At the longest control's trailing edge
                // the rounding error is under 6 mm. Bake every shape once.
                int low,high;
                switch(panel){
                    case "flap":low=-23;high=0;break;
                    case "aileron":low=-22;high=22;break;
                    case "rudder":low=-20;high=20;break;
                    case "elevator":low=-25;high=25;break;
                    default:throw new InvalidOperationException("Unexpected moving panel "+type);
                }
                var library=new Mesh[high-low+1];
                var reference=body.inverse;
                for(int a=low;a<=high;a++)
                {
                    var turn=Matrix4x4.Rotate(Quaternion.AngleAxis(a,Vector3.right));
                    library[a-low]=Make(main,hull,local*body*turn*reference,p.name+"_"+a,meshes);
                }
                hinge.Install(main,library,low);
            }
            else main.sharedMesh=Make(main,hull,local,p.name,meshes);
            if(inner || panel=="wing3")
            {
                // A separate narrow web under the panel. Never broaden the
                // wing's damage hull down through empty air to the rack.
                var add=Attach(p,main);
                add.sharedMesh=Make(add,new DamageHull(rail),local,p.name+"_rail",meshes);
            }
        }

        internal static void Install(Transform root,List<Mesh> meshes)
        {
            foreach(var p in root.GetComponentsInChildren<AeroPart>(true)){
                if(!Aerodynamics.Changed(p.name))continue;
                try{ Fit(root,p,meshes); }
                catch(Exception ex){throw new InvalidOperationException("Cannot fit damage hull for "+p.name,ex);}
            }
        }
    }
}
