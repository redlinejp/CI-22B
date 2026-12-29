using UnityEngine;
using System.Collections.Generic;
using System;
namespace CI22B
{
    internal static class Airframe
    {
        // On the CI-22 both hinge mounts mirror correctly. The suspended
        // assembly below the left hinge sits inboard of its opposite number.
        // Match the deployed wheel stations without changing hinge travel,
        // cutting the axle, or separating the wheel from its contact collider.
        static void AlignMainGear(Transform root)
        {
            const string path="Rig 1/wheelAxle/wheelAxle_target/wheel_";
            Transform left=null,right=null;
            foreach(var leg in root.GetComponentsInChildren<LandingGear>(true)){
                if(leg.name=="COIN_gear_L" && leg.transform.parent.name=="gearhinge_L")left=leg.transform;
                if(leg.name=="COIN_gear_R" && leg.transform.parent.name=="gearhinge_R")right=leg.transform;
            }
            if(!left || !right)return;
            var port=left.Find(path+"L");
            var starboard=right.Find(path+"R");
            if(!port || !starboard)return;
            var l=root.InverseTransformPoint(port.position);
            var r=root.InverseTransformPoint(starboard.position);
            // Leave a revised or already corrected donor alone.
            if(Mathf.Abs(l.x+2.040993f)>.0001f || Mathf.Abs(r.x-2.056250f)>.0001f)return;
            left.position-=root.TransformVector(Vector3.right*(l.x+r.x));
        }

        internal static void Build(Aircraft plane, List<Mesh> meshes)
        {
            var root=plane.transform;
            AlignMainGear(root);
            var ctrls = new Dictionary<Transform,Vector3>();
            var frames = new Dictionary<Transform,Quaternion>();
            var attached=new Dictionary<string,UnitPart>();
            foreach(var p in root.GetComponentsInChildren<UnitPart>(true))
                if(p.name.StartsWith("wing") || p.name.StartsWith("tailboom") ||
                   p.name.StartsWith("rudder_") || p.name.StartsWith("aileron_") || p.name.StartsWith("flap_") ||
                   p.name.StartsWith("vstab1_") || p.name=="hstab")
                    attached[p.name]=p;
            var joins=new List<Action>();
            int total=0;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var source=filter.sharedMesh;
                if (!source) continue;
                var kind=Planform.Identify(source.name);
                if (kind==Piece.None) continue;
                bool proxy=source.name.Contains("_colmesh");
                var planeFrame=root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var local=planeFrame.inverse;
                if (kind==Piece.Flap || kind==Piece.Aileron || kind==Piece.Rudder || kind==Piece.Elevator)
                {
                    var part=filter.transform.parent;
                    float side=Mathf.Sign(planeFrame.m03);
                    var axis=new Vector3(side*(kind==Piece.Flap ? 3.28f : 4.72f),Planform.RollHeight,Planform.RollAxis);
                    Quaternion frame=Quaternion.identity;
                    if (kind==Piece.Rudder || kind==Piece.Elevator)
                    {
                        axis=root.InverseTransformPoint(part.Find(part.name+"_visible").position);
                        if(kind==Piece.Elevator)axis=new Vector3(0,1.39763984f,-4.96864979f);
                        if (kind==Piece.Rudder)
                        {
                            axis.x=side*Planform.FinAxis;
                            axis.z=Planform.YawHinge;
                            frame=Quaternion.Euler(0,0,-90f*side);
                        }
                    }
                    ctrls[part]=axis;
                    frames[part]=frame;
                    local=Matrix4x4.TRS(axis,frame,Vector3.one).inverse;
                }
                var output=WingBuffers.Rebuild(source,kind,proxy,planeFrame,local);
                meshes.Add(output);
                filter.sharedMesh=output;
                string suffix=planeFrame.m03<0?"_L":"_R";
                string neighbour=kind==Piece.Shoulder || kind==Piece.Fairing || kind==Piece.Nacelle ? "wing1" :
                                 kind==Piece.Outer ? "wing2" : kind==Piece.Cap ? "wing3" :
                                 kind==Piece.Fin || kind==Piece.Skeg ? "tailboom" : null;
                // The second coarse shoulder panel starts beyond the blend.
                // It has no points on the moving edge.
                if(kind==Piece.Shoulder && proxy)neighbour=null;
                if(neighbour!=null)
                {
                    UnitPart second=kind==Piece.Fin ? attached["hstab"] : null;
                    var panel=filter;
                    var anchor=attached[neighbour+suffix];
                    joins.Add(delegate { SkinJoint.Bind(root,panel,kind,anchor,second); });
                }
                total++;
            }
            if(total!=44 || ctrls.Count!=7) throw new InvalidOperationException("The installed wing or tail assembly differs from the CI-22.");
            // The mesh conversion above used the donor transforms. Only now
            // relocate the rigid parts, keeping the fitted skin in body space.
            Aerodynamics.FitBodies(root);
            foreach(var bind in joins)bind();
            foreach(var item in ctrls)
            {
                string name=item.Key.name;
                string fixedPart=name.Replace("aileron_","wing3_").Replace("flap_","wing2_")
                                     .Replace("rudder_","vstab1_").Replace("elevator","hstab");
                WingHinge.Bind(root,item.Key,attached[fixedPart],item.Value,frames[item.Key]);
                if(name.StartsWith("aileron_"))
                {
                    // The inboard lip of wing 3 follows wing 2 under load.
                    // Carry its flex across the root of the working hinge
                    // without changing the rotation commanded by the servo.
                    var inner=attached[name.Replace("aileron_","wing2_")];
                    foreach(var surface in item.Key.GetComponentsInChildren<MeshFilter>(true))
                        if(Planform.Identify(surface.sharedMesh.name)==Piece.Aileron)
                            SkinJoint.Bind(root,surface,Piece.Aileron,inner,null,attached[fixedPart]);
                }
                if(name.StartsWith("rudder_"))
                {
                    var boom=attached[name.Replace("rudder_","tailboom_")];
                    foreach(var surface in item.Key.GetComponentsInChildren<MeshFilter>(true))
                        if(Planform.Identify(surface.sharedMesh.name)==Piece.Rudder)
                            SkinJoint.Bind(root,surface,Piece.Rudder,boom,attached["hstab"],attached[fixedPart]);
                }
            }

            HitShape.Install(root,meshes);
            // 3 mm between opposite end ribs. Only connected, adjacent
            // surfaces share the exclusion. The nav light and rack hulls
            // remain independent, as do both wings and the two rudders.
            foreach(string side in new[]{"L","R"}){
                var a=attached["aileron_"+side];
                var flap=attached["flap_"+side];
                var cap=attached["wingtip_"+side];
                for(int k=0;k<HitShape.BendPieces;k++)
                    NeighbourContact.Bind(attached["rudder_"+side],attached["hstab"],"_bend_"+side+"_"+k);
                NeighbourContact.Bind(a,flap,"_0");
                NeighbourContact.Bind(a,attached["wing2_"+side]);
                NeighbourContact.Bind(flap,attached["wing3_"+side]);
                NeighbourContact.Bind(a,cap);
                NeighbourContact.Bind(a,cap,"_aft");
            }

            // Move only pylon1 and pylon2. The internal guns, ventral hardpoint
            // and both pylon_fuselage transforms stay on the original airframe.
            foreach(string side in new[]{"L","R"})
            {
                float sign=side=="R"?1f:-1f;
                var inner=root.Find("wing1_"+side+"/wing2_"+side);
                var outer=inner.Find("wing3_"+side);
                var tip=outer.Find("wingtip_"+side);
                SetStation(root,inner.Find("pylon1_"+side),sign*Planform.InnerStation);
                SetStation(root,outer.Find("pylon2_"+side),sign*Planform.OuterStation);
                var effect=tip.Find("navLight_"+side+"/navlight_"+side+"_effects");
                effect.position=root.TransformPoint(new Vector3(sign*5.850f,.23033f,.73893f));
                if(side=="R")KeepStarboardLens(plane,effect);
                var vortex=tip.Find("wingtipvortex_"+side);
                vortex.position=root.TransformPoint(new Vector3(sign*5.751f,.088f,Planform.Trailing));
            }
        }

        // In 0.35.4 the starboard switch hides the entire lens, exposing the
        // painted mount. The port switch toggles only the child effect. Match
        // that wiring on our inactive prefab, before NavLights caches its
        // materials. The game still owns both materials, power and damage.
        static void KeepStarboardLens(Aircraft plane, Transform effect)
        {
            var lights = plane.GetComponentInChildren<NavLights>(true);
            var lens = effect.parent.GetComponent<Renderer>();
            if (!lights || !lens || !lens.transform.IsChildOf(plane.transform)) return;
            var entries = HarmonyLib.AccessTools.Field(typeof(NavLights), "navLights");
            var list = entries == null ? null : entries.GetValue(lights) as Array;
            if (list == null) return;
            foreach (var light in list)
            {
                if (light == null) continue;
                var type = light.GetType();
                var renderer = HarmonyLib.AccessTools.Field(type, "renderer");
                if (renderer == null || (renderer.GetValue(light) as Renderer) != lens) continue;
                var objects = HarmonyLib.AccessTools.Field(type, "objects");
                var targets = objects == null ? null : objects.GetValue(light) as GameObject[];
                // Leave other versions and nonstandard setups alone.
                if (targets == null || targets.Length != 1 || targets[0] != lens.gameObject) return;
                bool lit = lens.gameObject.activeSelf && effect.gameObject.activeSelf;
                objects.SetValue(light, new GameObject[] { effect.gameObject });
                effect.gameObject.SetActive(lit);
                lens.gameObject.SetActive(true);
                return;
            }
        }

        static void SetStation(Transform root, Transform point, float x)
        {
            if (!point) throw new InvalidOperationException("Missing wing station");
            point.position=root.TransformPoint(new Vector3(x,Planform.RailHeight,Planform.RailZ));
            point.rotation=root.rotation;
        }
    }
}
