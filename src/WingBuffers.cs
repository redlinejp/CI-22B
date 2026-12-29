using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CI22B
{
    internal static class WingBuffers
    {
        // Read the installed geometry once. Preserve native colours (including
        // 0xffffffff), material slots and the supported vertex layouts.
        internal static Mesh Rebuild(Mesh original, Piece part, bool coarse,
                                     Matrix4x4 toPlane, Matrix4x4 toLocal)
        {
            int n = original.vertexCount;
            int stride = original.GetVertexBufferStride(0);
            int count = Expected(part, coarse);
            if (n != count && !(part == Piece.Light && n == 12))
                throw new InvalidOperationException("Unrecognized panel " + original.name + " (" + n + " vertices).");
            if ((stride != 48 && stride != 52) || original.vertexBufferCount != 1 ||
                original.indexFormat != IndexFormat.UInt16 ||
                original.GetVertexAttributeOffset(VertexAttribute.Position) != 0 ||
                original.GetVertexAttributeOffset(VertexAttribute.Normal) != 12 ||
                original.GetVertexAttributeOffset(VertexAttribute.Tangent) != 24 ||
                original.GetVertexAttributeOffset(VertexAttribute.TexCoord0) != stride-8 ||
                original.GetVertexAttributeFormat(VertexAttribute.Position) != VertexAttributeFormat.Float32)
                throw new InvalidOperationException("Unexpected vertex layout on " + original.name);

            float[] buffer = new float[n * (stride / 4)];
            ushort[] indices;
            using (var v = original.GetVertexBuffer(0)) v.GetData(buffer);
            using (var b = original.GetIndexBuffer())
            {
                indices = new ushort[b.count * b.stride / 2];
                b.GetData(indices);
            }
            if (indices.Length < 3) throw new InvalidOperationException("No indices on " + original.name);
            // The nacelle retains its exterior shape and paint. A
            // readable copy lets its open upper perimeter follow the same
            // anchor as the two wing panels when the bodies separate.
            if(part==Piece.Nacelle || part==Piece.Glove)
            {
                var surfaces=new SubMeshDescriptor[original.subMeshCount];
                for(int j=0;j<surfaces.Length;j++)surfaces[j]=original.GetSubMesh(j);
                FitSupport(part,toLocal,stride/4,buffer,indices,surfaces);
                // Replace the inboard boot and the nacelle mating edges.
                // Leave the original vertex records, edge connections and
                // interior draw call intact, including the original tangents.
                if(part==Piece.Glove){
                    Surfaces.Finish(original.name,toLocal,stride/4,surfaces,ref indices,ref buffer);
                    if(buffer.Length<=n*(stride/4))throw new InvalidOperationException("Missing inboard strip");
                    return Upload(original,stride,buffer,indices,surfaces,true,n);
                }
                return Upload(original,stride,buffer,indices,surfaces,false);
            }
            int step=stride/4;
            int start=Planform.FirstRail(part);
            int rails=coarse ? 0 : Planform.RailCount(part);
            var before=new Vector3[rails];
            var after=new Vector3[rails];
            for (int i = 0; i < n; i++)
            {
                int k=i*step;
                var p=toPlane.MultiplyPoint3x4(Read(buffer,k));
                bool tail = part>=Piece.Fin;
                if (!(tail ? Mathf.Abs(p.x)<2.3f && Mathf.Abs(p.y)<1.7f && p.z < -3.1f && p.z > -5.9f :
                      Mathf.Abs(p.x) > 1.9f && Mathf.Abs(p.x) < 6.2f && Mathf.Abs(p.y) < 1.1f && Mathf.Abs(p.z) < 1.6f))
                    throw new InvalidOperationException("Incompatible coordinates in " + original.name + " at " + i);
                int j=i-start;
                if(j<0 || j>=rails)continue;
                before[j]=Read(buffer,k);
                Planform.Mount(part,i,ref p.x,ref p.y,ref p.z);
                after[j]=toLocal.MultiplyPoint3x4(p);
                Write(buffer,k,after[j]);
            }
            // Authored skins and frames include their own split normals.
            // Carry normals only on the retained native pylon islands.
            var oldNormals=new Vector3[rails];
            var newNormals=new Vector3[rails];
            var pieces = new SubMeshDescriptor[original.subMeshCount];
            for (int s=0; s<pieces.Length; s++)
            {
                var desc = original.GetSubMesh(s);
                if (desc.topology!=MeshTopology.Triangles || desc.indexCount%3!=0 ||
                    desc.indexStart+desc.indexCount>indices.Length)
                    throw new InvalidOperationException("Unsupported section in " + original.name);
                pieces[s]=desc;
                if(rails==0 || s!=0)continue;
                for(int j=desc.indexStart;j<desc.indexStart+desc.indexCount;j+=3)
                {
                    int a=indices[j]-start, b=indices[j+1]-start, c=indices[j+2]-start;
                    if(a<0 || a>=rails || b<0 || b>=rails || c<0 || c>=rails)continue;
                    var u=Vector3.Cross(before[b]-before[a],before[c]-before[a]);
                    var v=Vector3.Cross(after[b]-after[a],after[c]-after[a]);
                    oldNormals[a]+=u;oldNormals[b]+=u;oldNormals[c]+=u;
                    newNormals[a]+=v;newNormals[b]+=v;newNormals[c]+=v;
                }
            }
            for(int i=0;i<rails;i++)
            {
                int k=(i+start)*step;
                Quaternion change = oldNormals[i].sqrMagnitude>1e-15f && newNormals[i].sqrMagnitude>1e-15f ?
                    Quaternion.FromToRotation(oldNormals[i]*1000f, newNormals[i]*1000f) : Quaternion.identity;
                Write(buffer,k+3,change*Read(buffer,k+3));
            }

            // Whole-span parts (elevator and horizontal stabilizer) carry
            // both halves. Reflect only the paired internal structure.
            float mirror=original.name.Contains("_L_")?-1f:1f;
            Surfaces.Loft(original.name,part,coarse,mirror,
                          toLocal,stride/4,pieces,ref indices,ref buffer);
            return Upload(original,stride,buffer,indices,pieces,true);
        }

        static void FitSupport(Piece part,Matrix4x4 local,int step,float[] v,ushort[] ids,SubMeshDescriptor[] slots)
        {
            if(slots.Length!=2 || slots[1].baseVertex!=0)
                throw new InvalidOperationException("Missing internal structure");
            if(part==Piece.Glove){
                // Keep the complete spanwise tube round. The offset takes
                // it clear of the lower skin at both nacelle fillets.
                var move=local.MultiplyVector(new Vector3(0,.008f,.048f));
                for(int i=788;i<808;i++)Write(v,i*step,Read(v,i*step)+move);
                return;
            }
            // The two-sided rear brace followed the old outer wing bend.
            // Fit just its outer edge and the preceding row. No changes
            // to the nacelle surface, rim, landing gear or physical body.
            var shift=new float[]{.014f,.021f,.067f,.098f};
            // Upper flange of the transverse web and forward bulkhead.
            // Give each a little more room for normal flex on the left.
            var plane=local.inverse;
            int count=0;
            for(int i=1508;i<1564;i++){
                int k=i*step;
                var point=Read(v,k);
                var coord=plane.MultiplyPoint3x4(point);
                if(Mathf.Abs(coord.x)<2.30f || coord.y<.25f)continue;
                Write(v,k,point-local.MultiplyVector(Vector3.up*(i<1548?.014f:.009f)));
                count++;
            }
            if(count!=10)throw new InvalidOperationException("Incompatible upper flange");
            var normals=new Vector3[16];
            for(int row=1568;row<=1576;row+=8)
                for(int i=0;i<4;i++){
                    int pos=(row+i)*step;
                    Write(v,pos,Read(v,pos)-local.MultiplyVector(Vector3.up*shift[i]));
                }
            var d=slots[1];
            for(int k=d.indexStart;k<d.indexStart+d.indexCount;k+=3){
                int a=ids[k],b=ids[k+1],c=ids[k+2];
                if(a<1564 || b<1564 || c<1564)continue;
                Vector3 p=Read(v,a*step);
                Vector3 cross=Vector3.Cross(Read(v,b*step)-p,Read(v,c*step)-p);
                normals[a-1564]+=cross;
                normals[b-1564]+=cross;
                normals[c-1564]+=cross;
            }
            for(int row=1568;row<=1576;row+=8)
                for(int i=row;i<row+4;i++){
                    int pos=i*step;
                    Vector3 normal=normals[i-1564].normalized;
                    Vector3 old=Read(v,pos+3);
                    if(Vector3.Dot(old,normal)<.30f)throw new InvalidOperationException("Incompatible brace");
                    Write(v,pos+3,normal);
                    Write(v,pos+6,Quaternion.FromToRotation(old,normal)*Read(v,pos+6));
                }
        }

        // Generate the frame for the same chart and normal the relief bake
        // uses. Work in texels, with a scale-independent corner weight.
        // The engine's default tangent can point backward on tiny beveled
        // faces. Summing before projection can also bias the next corner.
        // Every hard edge, chart boundary and UV hand is already split.
        static void TangentFrames(float[] v,int step,ushort[] indices,
                                  SubMeshDescriptor[] pieces,int preserve)
        {
            var total=new Vector4[v.Length/step];
            foreach(var piece in pieces){
                int end=piece.indexStart+piece.indexCount;
                for(int i=piece.indexStart;i<end;i+=3){
                    int a=indices[i]+piece.baseVertex,b=indices[i+1]+piece.baseVertex,
                        c=indices[i+2]+piece.baseVertex;
                    if(a<preserve && b<preserve && c<preserve)continue;
                    if(a<preserve || b<preserve || c<preserve)
                        throw new InvalidOperationException("Unsplit root boundary");
                    var p=Read(v,a*step);
                    var ab=Read(v,b*step)-p;
                    var ac=Read(v,c*step)-p;
                    int u=(a+1)*step-2,s=(b+1)*step-2,t=(c+1)*step-2;
                    float bu=(v[s]-v[u])*4096f,bv=(v[s+1]-v[u+1])*4096f;
                    float cu=(v[t]-v[u])*4096f,cv=(v[t+1]-v[u+1])*4096f;
                    float det=bu*cv-cu*bv;
                    if(!(Math.Abs(det)>.00001f))
                        throw new InvalidOperationException("Collapsed texture triangle");
                    float sign=det<0?-1:1;
                    var du=sign*(cv*ab-bv*ac);
                    float area=Vector3.Cross(ab,ac).magnitude;
                    var bc=ac-ab;
                    float wa=(float)Math.Atan2(area,Vector3.Dot(ab,ac));
                    float wb=(float)Math.Atan2(area,-Vector3.Dot(ab,bc));
                    float wc=(float)Math.PI-wa-wb;
                    AddCorner(ref total[a],Read(v,a*step+3),du,sign,wa);
                    AddCorner(ref total[b],Read(v,b*step+3),du,sign,wb);
                    AddCorner(ref total[c],Read(v,c*step+3),du,sign,wc);
                }
            }
            for(int i=preserve;i<total.Length;i++){
                Vector4 f=total[i];
                if(f.w==0)continue; // native pylon's unused buffer slots
                int k=i*step+6;
                var tangent=new Vector3(f.x,f.y,f.z);
                if(!(tangent.sqrMagnitude>1e-10f))
                    throw new InvalidOperationException("Conflicting UV frames");
                Write(v,k,tangent.normalized);
                v[k+3]=f.w;
            }
        }

        static void AddCorner(ref Vector4 sum,Vector3 n,Vector3 du,float sign,float weight)
        {
            if(sum.w!=0 && sum.w!=sign)
                throw new InvalidOperationException("Mirrored UV boundary requires split normals");
            Vector3 flat=du-Vector3.Dot(du,n)*n;
            float len=flat.sqrMagnitude;
            if(!(len>1e-18f))throw new InvalidOperationException("Invalid tangent slope");
            float m=weight/(float)Math.Sqrt(len);
            sum.x+=flat.x*m;
            sum.y+=flat.y*m;
            sum.z+=flat.z*m;
            sum.w=sign;
        }

        static Mesh Upload(Mesh original,int stride,float[] buffer,ushort[] indices,
                           SubMeshDescriptor[] pieces,bool tangents,int preserve=0)
        {
            if(tangents)TangentFrames(buffer,stride/4,indices,pieces,preserve);
            var mesh = new Mesh { name = original.name + "_CI-22B" };
            try
            {
                mesh.SetVertexBufferParams(buffer.Length/(stride/4),original.GetVertexAttributes());
                mesh.SetVertexBufferData(buffer,0,0,buffer.Length);
                mesh.SetIndexBufferParams(indices.Length,IndexFormat.UInt16);
                mesh.SetIndexBufferData(indices,0,0,indices.Length);
                mesh.subMeshCount=pieces.Length;
                for(int s=0;s<pieces.Length;s++) mesh.SetSubMesh(s,pieces[s]);
                mesh.RecalculateBounds();
                if (!(mesh.bounds.size.sqrMagnitude>.00001f && mesh.bounds.size.sqrMagnitude<25f))
                    throw new InvalidOperationException("Invalid panel bounds " + mesh.name);
                return mesh;
            }
            catch { UnityEngine.Object.Destroy(mesh); throw; }
        }

        static Vector3 Read(float[] a, int i) { return new Vector3(a[i],a[i+1],a[i+2]); }
        static void Write(float[] a, int i, Vector3 v) { a[i]=v.x; a[i+1]=v.y; a[i+2]=v.z; }
        static int Expected(Piece kind, bool coarse)
        {
            switch (kind)
            {
                case Piece.Fairing: return 36;
                case Piece.Shoulder: return coarse?36:1366;
                case Piece.Nacelle: return 1580;
                case Piece.Glove: return 947;
                case Piece.Outer: return coarse?36:765;
                case Piece.Cap: return coarse?36:361;
                case Piece.Aileron: return coarse?18:314;
                case Piece.Flap: return coarse?18:324;
                case Piece.Fin: return coarse?24:458;
                case Piece.Skeg: return coarse?28:316;
                case Piece.Rudder: return coarse?24:435;
                case Piece.Tailplane: return coarse?36:1992;
                case Piece.Elevator: return coarse?24:756;
                case Piece.Light: return 20;
                default: throw new ArgumentException("Unknown wing part");
            }
        }
    }
}
