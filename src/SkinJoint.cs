using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace CI22B
{
    // A spawned aircraft is a set of independent rigid bodies. At the seams
    // follow the adjoining panel's actual pose, fading to the local pose in
    // the surrounding skin. No changes to joints, transforms or collisions.
    [DefaultExecutionOrder(9200)]
    public sealed class SkinJoint : MonoBehaviour
    {
        [SerializeField] MeshFilter filter;
        [SerializeField] UnitPart part,anchor,bridge,reference;
        [SerializeField] Matrix4x4 toAnchor,toBridge,toBody;
        [SerializeField] Piece kind;

        Mesh original,skin;
        Vector3[] positions;
        Blend[] lowerBand,upperBand;
        int[] copies;
        Matrix4x4 prior,priorBridge;
        bool ready;

        struct Blend
        {
            public int index;
            public float x,y,z,weight;
        }

        internal static void Bind(Transform root,MeshFilter target,Piece which,UnitPart parent,UnitPart tail,UnitPart hinge=null)
        {
            var f=target.gameObject.AddComponent<SkinJoint>();
            f.kind=which;
            f.filter=target;
            f.part=target.GetComponentInParent<UnitPart>(true);
            f.anchor=parent;
            f.bridge=tail;
            if(!parent || !f.part || f.part==parent || (which==Piece.Fin && !tail))
                throw new InvalidOperationException("Incomplete wing or tail joint "+target.name);
            var space=target.transform.localToWorldMatrix;
            f.toBody=root.worldToLocalMatrix*space;
            maps.Add(target.sharedMesh,MakeMap(target.sharedMesh,which,f.toBody));
            f.reference=hinge;
            if(hinge)space=hinge.transform.localToWorldMatrix;
            f.toAnchor=parent.transform.worldToLocalMatrix*space;
            if(tail)f.toBridge=tail.transform.worldToLocalMatrix*space;
        }

        static float Falloff(float distance,float size)
        {
            float u=Mathf.Clamp01(1f-distance/size);
            return u*u*(3f-2f*u);
        }

        // Each template panel has one rest frame. Instances may share the
        // immutable map. A weak mesh key lets it go with the template.
        sealed class PanelMap
        {
            public Piece kind;
            public Matrix4x4 body;
            public Blend[] lower,upper;
            public int[] copies;
            public VertexAttributeDescriptor[] fields;
            public byte[] detail;
        }

        static readonly ConditionalWeakTable<Mesh,PanelMap> maps=new ConditionalWeakTable<Mesh,PanelMap>();

        // The reference mesh is interleaved. Move only positions on the
        // instance so a pose change never rewrites paint or lighting data.
        // Keep the index buffer and all material ranges on the cloned mesh.
        static PanelMap MakeMap(Mesh source,Piece kind,Matrix4x4 toBody)
        {
            var fields=source.GetVertexAttributes();
            int n=source.vertexCount, stride=source.GetVertexBufferStride(0);
            if(source.vertexBufferCount!=1 || (stride!=48 && stride!=52) ||
               fields.Length<2 || source.GetVertexAttributeOffset(VertexAttribute.Position)!=0 ||
               fields[0].attribute!=VertexAttribute.Position || fields[0].dimension!=3 ||
               fields[0].format!=VertexAttributeFormat.Float32)
                throw new InvalidOperationException("Unexpected movable layout "+source.name);
            for(int k=1;k<fields.Length;k++)fields[k].stream=1;
            var data=new byte[n*stride];
            using(var view=Mesh.AcquireReadOnlyMeshData(source))
                view[0].GetVertexData<byte>(0).CopyTo(data);
            var detail=new byte[n*(stride-12)];
            for(int i=0;i<n;i++)
                Buffer.BlockCopy(data,i*stride+12,detail,i*(stride-12),stride-12);
            var rest=source.vertices;
            var mapped=new Dictionary<Vector4,int>(rest.Length);
            var duplicate=new List<int>();
            var lowList=new List<Blend>();
            var highList=new List<Blend>();
            // Only the detailed wing carries the original pylon vertex ranges.
            bool rail=kind==Piece.Outer && source.name.Contains("_LOD0");
            // The reduced outer mount has its own welded skirt. Its lower
            // seat stays rigid with the station and its top follows the wing.
            bool distantRail=kind==Piece.Outer && source.name.Contains("_colmesh");
            for(int i=0;i<rest.Length;i++)
            {
                var p=toBody.MultiplyPoint3x4(rest[i]);
                float s=Math.Abs(p.x);
                bool high=false;
                float w=0;
                switch(kind)
                {
                    // Use wing 1 as the common reference for all three
                    // edges at the shoulder. Taper the adjustment out before
                    // the doors, wheels and aft boom attachment.
                    case Piece.Nacelle:
                        w=Falloff(.022f-p.y,.209f)*Falloff(-1.10f-p.z,.34f)*Falloff(p.z-1f,.34f);
                        break;
                    case Piece.Shoulder:
                    case Piece.Fairing: w=Falloff(s-2.245f,.37f);break;
                    case Piece.Aileron:
                    case Piece.Outer:
                        // The leading skin and the aileron both use long
                        // triangles. A small blend at the root twists their
                        // narrow corners during a rapid roll. Share an affine
                        // span interpolation on both sides of this hinge.
                        w=Mathf.Clamp01((Planform.TipSeam-s)/(Planform.TipSeam-3.85f));
                        // Keep the rack foot on the local station while its
                        // skirt follows the underside of the flexing panel.
                        if(rail && Planform.Rail(kind,i))
                            w*=Mathf.Clamp01((p.y+.09f)/.195f);
                        if(distantRail && i>=rest.Length-68 && p.y<0f)w=0f;
                        break;
                    case Piece.Cap: w=Falloff(s-Planform.TipSeam,.134f);break;
                    case Piece.Rudder:
                    case Piece.Fin:
                        high=p.y>.78f;
                        w=high ? Falloff(1.28f-p.y,.35f) : Falloff(p.y-.225f,.34f);
                        break;
                    case Piece.Skeg: w=Falloff(-p.y-.142f,.24f);break;
                }
                if(w>0)
                {
                    var r=rest[i];
                    // UV and normal islands reuse a point only if the
                    // displacement and the reference frame are also equal.
                    var key=new Vector4(r.x,r.y,r.z,high?-w:w);
                    int first;
                    if(mapped.TryGetValue(key,out first)){
                        duplicate.Add(first);
                        duplicate.Add(i);
                        continue;
                    }
                    mapped.Add(key,i);
                    (high?highList:lowList).Add(new Blend{index=i,weight=w,x=r.x,y=r.y,z=r.z});
                }
            }
            return new PanelMap{kind=kind,body=toBody,lower=lowList.ToArray(),upper=highList.ToArray(),
                                copies=duplicate.ToArray(),fields=fields,detail=detail};
        }

        static Mesh Movable(Mesh source,PanelMap map)
        {
            int n=source.vertexCount,stride=source.GetVertexBufferStride(0);
            var mesh=Instantiate(source);
            try
            {
                mesh.MarkDynamic();
                mesh.SetVertexBufferParams(n,map.fields);
                if(mesh.GetVertexBufferStride(0)!=12 || mesh.GetVertexBufferStride(1)!=stride-12 ||
                    mesh.subMeshCount!=source.subMeshCount)
                    throw new InvalidOperationException("Unexpected split layout "+source.name);
                mesh.SetVertexBufferData(map.detail,0,0,map.detail.Length,1);
                mesh.name=source.name;
                mesh.bounds=source.bounds;
                return mesh;
            }
            catch { Destroy(mesh);throw; }
        }

        void Prepare()
        {
            original=filter.sharedMesh;
            PanelMap map;
            if(!maps.TryGetValue(original,out map)){
                map=MakeMap(original,kind,toBody);
                maps.Add(original,map);
            }
            if(map.kind!=kind || !map.body.Equals(toBody))
                throw new InvalidOperationException("Mismatched rest frame "+original.name);
            copies=map.copies;
            lowerBand=map.lower;
            upperBand=map.upper;
            positions=original.vertices;
            skin=Movable(original,map);
            var bounds=skin.bounds;
            bounds.Expand(.16f);
            skin.bounds=bounds;
            filter.sharedMesh=skin;
        }

        // Subtract positions first. Multiplying two world matrices
        // directly loses submillimetre motion far from the local origin.
        static Matrix4x4 Relative(Matrix4x4 inv,Vector3 origin,Transform from)
        {
            var m=inv*from.localToWorldMatrix;
            var p=inv.MultiplyVector(from.position-origin);
            m.m03=p.x;m.m13=p.y;m.m23=p.z;
            return m;
        }

        // Each instance keeps its own vertex buffer. Templates and menu
        // previews without any relative movement share the unmodified mesh.
        void LateUpdate()
        {
            if(!part || !filter || !anchor || part.IsDetached() || anchor.IsDetached() ||
               ((kind==Piece.Rudder || kind==Piece.Aileron) && (!reference || reference.IsDetached()))){
                Restore();
                return;
            }
            Matrix4x4 inv=transform.worldToLocalMatrix;
            var origin=transform.position;
            Matrix4x4 lower=Relative(inv,origin,anchor.transform)*toAnchor;
            Matrix4x4 upper=bridge && !bridge.IsDetached() ?
                Relative(inv,origin,bridge.transform)*toBridge : Matrix4x4.identity;
            // The fin follows the boom at its foot and the bridge above.
            // Carry precisely that same displacement onto the rotating
            // rudder at each end and the aileron at its root, after the servo.
            if(reference)
            {
                var moving=Relative(reference.transform.worldToLocalMatrix,reference.transform.position,transform);
                lower=lower*moving;
                if(bridge && !bridge.IsDetached())upper=upper*moving;
            }
            if(ready && lower==prior && upper==priorBridge)return;
            if(!skin && lower==Matrix4x4.identity && upper==Matrix4x4.identity)return;
            // Never stretch to a discarded neighbour, even during breakup.
            if(!Plausible(lower))lower=Matrix4x4.identity;
            if(!Plausible(upper))upper=Matrix4x4.identity;
            if(!skin)Prepare();
            Bend(positions,lowerBand,ref lower);
            Bend(positions,upperBand,ref upper);
            for(int j=0;j<copies.Length;j+=2)
                positions[copies[j+1]]=positions[copies[j]];
            skin.SetVertexBufferData(positions,0,0,positions.Length,0,
                MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            prior=lower;priorBridge=upper;ready=true;
        }

        // Each region shares one rigid transform. Keep those twelve scalars
        // outside the hot loop and use the original multiply and interpolation
        // order. Only the positions referenced by this region are written.
        static void Bend(Vector3[] target,Blend[] span,ref Matrix4x4 m)
        {
            if(span.Length==0)return;
            float xx=m.m00,xy=m.m01,xz=m.m02,xt=m.m03;
            float yx=m.m10,yy=m.m11,yz=m.m12,yt=m.m13;
            float zx=m.m20,zy=m.m21,zz=m.m22,zt=m.m23;
            for(int j=0;j<span.Length;j++)
            {
                int i=span[j].index;
                float x=span[j].x,y=span[j].y,z=span[j].z,w=span[j].weight;
                float a=xx*x+xy*y+xz*z+xt;
                float b=yx*x+yy*y+yz*z+yt;
                float c=zx*x+zy*y+zz*z+zt;
                target[i].x=x+(a-x)*w;
                target[i].y=y+(b-y)*w;
                target[i].z=z+(c-z)*w;
            }
        }

        static bool Plausible(Matrix4x4 m)
        {
            return m.m00>.993f && m.m11>.993f && m.m22>.993f &&
                   m.m03*m.m03+m.m13*m.m13+m.m23*m.m23 < .0064f;
        }

        void Restore()
        {
            if(!skin)return;
            if(filter && filter.sharedMesh==skin)filter.sharedMesh=original;
            Destroy(skin);
            skin=null;
            positions=null;
            lowerBand=upperBand=null;
            copies=null;
            ready=false;
        }
        void OnDisable(){Restore();}
        void OnDestroy(){Restore();}
    }
}
