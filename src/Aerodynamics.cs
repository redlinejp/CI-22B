using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CI22B
{
    // Aircraft space is right, up, forward in metres. The game's wingArea
    // is an effective airfoil coefficient scale, NOT a surveyed area in m².
    // Start with the donor calibration multiplied by each panel's change
    // in projected outline. See Tools/CI-22B-131/qa/MeasureWings.py.
    // Calibrate the pitch pair against CI-22 control traces after projection.
    // Retain the full geometry for contact tests and frontal area.
    // Project the former turned-down tip and canted tails on their own axes.
    internal static class Aerodynamics
    {
        internal static bool Changed(string name)
        {
            switch(name.Split('_')[0]){
                case "wing2":case "wing3":case "wingtip":case "flap":case "aileron":
                case "vstab1":case "vstab2":case "rudder":case "hstab":case "elevator":return true;
                default:return false;
            }
        }

        // The wider tail tracks pitch differently under Stability Assist.
        // Adjust the native rate error response on this one private prefab.
        // Keep the real limiter, g envelope, damping and pilot toggle intact.
        internal static void FitResponse(Aircraft plane,Aircraft donor)
        {
            var law=plane.GetControlsFilter().GetFlyByWire();
            var original=donor.GetControlsFilter().GetFlyByWire();
            if(law==null || original==null || ReferenceEquals(law,original))
                throw new InvalidOperationException("Expected private flight controls");
            var gain=AccessTools.Field(law.GetType(),"pFactorFast");
            if(gain==null || (float)gain.GetValue(law)!=10f || (float)gain.GetValue(original)!=10f)
                throw new InvalidOperationException("Unexpected pitch settings");
            gain.SetValue(law,10.7f);
        }

        internal static void FitBodies(Transform root)
        {
            int count=0;
            foreach (var p in root.GetComponentsInChildren<AeroPart>(true))
            {
                if (!Changed(p.name))continue;
                var t=p.transform;
                float s=p.name.EndsWith("_L",StringComparison.Ordinal)?-1f:1f;
                // Average port and starboard projections to preserve a
                // symmetric trim despite the small offset of the two booms.
                // Put the shear transfer at the root or hinge, including for
                // the physics LOD that creates a rigid body for every part.
                Vector3 station,seat;
                float ratio,frontal=1f;
                bool fin=false,moving=false;
                string part=p.name.Split('_')[0];
                switch(part)
                {
                    case "wing2":
                        station=new Vector3(s*2.90166f,.195f,.26013f);
                        seat=new Vector3(s*2.159f,.193f,.152f);
                        // The original sections had different incidence and camber.
                        // After planform scaling, match the assisted 59 m/s
                        // pull, neutral coast and retrim with and without stores.
                        ratio=(2.72954f/3.02808f)*1.05f;break;
                    case "wing3":
                        station=new Vector3(s*4.7485f,.21154f,.39983f);
                        seat=new Vector3(s*3.85f,.21154f,.363f);
                        ratio=(2.43073f/2.59379f)*1.025f;break;
                    case "wingtip":
                        station=new Vector3(s*5.724185f,.18353f,.04045f);
                        seat=new Vector3(s*Planform.TipSeam,.204f,.335f);
                        ratio=.317842f/.86869f;frontal=.036857f/.04558f;break;
                    case "aileron":
                    case "flap":
                        bool flap=part=="flap";
                        station=new Vector3(s*(flap?3.26425f:4.74775f),.13009f,-.630965f);
                        seat=new Vector3(station.x,Planform.RollHeight,Planform.RollAxis);
                        // Measure only the exposed chord behind the upper lip.
                        // Leave the round leading nose out of the area sum.
                        // The aileron also has a small effectiveness gain.
                        ratio=flap?.828385f/.80237f:(1.270757f/1.21015f)*1.016f;
                        moving=true;break;
                    case "vstab1":
                        station=new Vector3(s*Planform.FinAxis,.7032f,-4.47028f);
                        seat=new Vector3(station.x,.169f,-4.55f);
                        ratio=1.15978f/1.26708f;frontal=.14152f/.13999f;fin=true;break;
                    case "vstab2":
                        station=new Vector3(s*Planform.FinAxis,-.22595f,-4.69425f);
                        seat=new Vector3(station.x,-.118f,-4.60f);
                        ratio=.64014f/.67677f;frontal=.06749f/.06313f;fin=true;break;
                    case "rudder":
                        station=new Vector3(s*Planform.FinAxis,.83054f,-5.29455f);
                        seat=new Vector3(station.x,.806f,Planform.YawHinge);
                        ratio=.78419f/.73103f;moving=true;break;
                    case "hstab":
                        station=new Vector3(0,1.39764f,-4.59915f);
                        seat=new Vector3(0,1.36f,-4.60f);
                        // At full projected scaling the longer tail gave an excessive
                        // initial pitch rate. Balance the fixed and moving lift
                        // response separately, preserving all original servo travel.
                        ratio=(2.61791f/2.23007f)*0.93700f;frontal=.32682f/.25179f;break;
                    case "elevator":
                        station=new Vector3(0,1.39764f,-5.28615f);
                        seat=new Vector3(0,1.39764f,Planform.PitchAxis);
                        ratio=(2.27346f/1.67459f)*0.76100f;moving=true;break;
                    default:throw new InvalidOperationException("Unsupported flight surface "+p.name);
                }

                float area=p.WingArea*ratio;
                if(!(area>.05f && area<6f))throw new InvalidOperationException("Bad lift calibration "+p.name);
                p.SetWingArea(area);
                p.dragArea*=frontal;
                MovePart(root,p,station);
                // Give the newly shortened fixed panels a more forward
                // load point. The outer station is at about 35% chord.
                // This is a trim adjustment within the game's flight model.
                if(part=="wing2" || part=="wing3")
                    AccessTools.Field(typeof(AeroPart),"centerOfLift").SetValue(p,new Vector3(0,0,0.2030f));
                if(!moving)
                {
                    // Awake fills a null normal with the local transform.
                    // Both fins and both lower skegs now produce side force.
                    var normal=p.LiftNormal;
                    if(normal && normal!=t)normal.SetPositionAndRotation(t.position,
                        root.rotation*(fin?Quaternion.Euler(0,0,-90*s):Quaternion.identity));
                    else if(fin)throw new InvalidOperationException("Missing fin reference "+p.name);
                }
                if(p.Joints==null || p.Joints.Length==0)throw new InvalidOperationException("Missing attachments "+p.name);
                Transform anchor=null;
                foreach(var j in p.Joints)
                {
                    if(j.anchor || j.solverIterations>=20)throw new InvalidOperationException("Incompatible attachment "+p.name);
                    Vector3 point=seat;
                    if((part=="hstab" || part=="elevator") && j.connectedPart &&
                       (j.connectedPart.name.EndsWith("_L") || j.connectedPart.name.EndsWith("_R")))
                        point.x=(j.connectedPart.name.EndsWith("_L")?-1:1)*(part=="hstab"?Planform.FinAxis:1.70f);
                    // Transfer shear to the fixed fin and the boom at
                    // the two hinge stations, both on the actual yaw axis.
                    if(part=="rudder" && j.connectedPart)
                    {
                        if(j.connectedPart.name.StartsWith("vstab1_"))point.y=1.168f;
                        else if(j.connectedPart.name.StartsWith("tailboom_"))point.y=.361f;
                        else throw new InvalidOperationException("Unexpected rudder attachment "+p.name);
                    }
                    if(anchor==null || point!=seat)
                    {
                        anchor=new GameObject(p.name+"_joint").transform;
                        anchor.SetParent(t,false);
                        anchor.position=root.TransformPoint(point);
                    }
                    j.anchor=anchor;
                    if(point!=seat)anchor=null;
                }
                count++;
            }
            if(count!=18)throw new InvalidOperationException("Expected 18 CI-22B aero surfaces, got "+count);
        }

        static void MovePart(Transform root,AeroPart part,Vector3 station)
        {
            Transform t=part.transform;
            Vector3 target=root.TransformPoint(station);
            var offset=t.InverseTransformPoint(target);
            var filter=part.GetComponent<MeshFilter>();
            if(filter)
            {
                var m=filter.sharedMesh;
                if(!m || !m.name.EndsWith("_CI-22B") || !m.isReadable)
                    throw new InvalidOperationException("Expected a private panel on "+part.name);
                var v=m.vertices;
                for(int i=0;i<v.Length;i++)v[i]-=offset;
                m.vertices=v;
                m.RecalculateBounds();
            }
            // The parts are still nested in the template. Moving a parent
            // must not carry another rigid part, the LOD mesh or a socket
            // along a second time. Visual drivers bind after this pass.
            foreach(Transform child in t)child.localPosition-=offset;
            t.position=target;
        }

        internal static void BindControl(Transform root,AeroPart p,Transform driver,HighLiftDevice flap)
        {
            Vector3 arm=p.CenterOfLift;
            float s=p.name.EndsWith("_L")?-1:1;
            if(flap)
            {
                // HighLiftDevice writes absolute local Euler angles, including
                // the original +/-9.944 degree sweep on every animation tick.
                // Change only the main travelling flap. The linkage stays native.
                bool found=false;
                foreach(var m in (Array)AccessTools.Field(typeof(HighLiftDevice),"movingParts").GetValue(flap))
                {
                    if((Transform)AccessTools.Field(m.GetType(),"transform").GetValue(m)!=driver)continue;
                    var a=AccessTools.Field(m.GetType(),"anglesRetracted");
                    var b=AccessTools.Field(m.GetType(),"anglesDeployed");
                    var travel=(Vector3)b.GetValue(m)-(Vector3)a.GetValue(m);
                    if(Mathf.Abs(travel.x+23)>.02f || (bool)AccessTools.Field(m.GetType(),"move").GetValue(m))
                        throw new InvalidOperationException("Unexpected flap motion");
                    a.SetValue(m,driver.localEulerAngles);
                    b.SetValue(m,driver.localEulerAngles+Vector3.right*travel.x);
                    found=true;
                }
                if(!found)throw new InvalidOperationException("Flap not bound");
                // The flap changes the loading of the complete section.
                // As in the donor, the equivalent lift point is ahead of
                // the flap itself. Register both moving pressures to the
                // deeper control chord and include a push-over check.
                arm=new Vector3(0,0,0.9430f);
            }
            else if(p.name.StartsWith("aileron_"))arm=new Vector3(0.8750f*s,0,0.2730f);
            else if(p.name.StartsWith("rudder_"))arm=new Vector3(-.47f,0,0);
            else if(p.name!="elevator")throw new InvalidOperationException("Unexpected control "+p.name);

            // The native job uses this offset as an extra torque in full
            // physics and as a TransformPoint offset in simple physics. Give
            // them the same reference point at neutral. Keep the right-hand
            // rudder's reversed sense and the game's original travel rates.
            Transform lift=p.LiftNormal;
            if(lift==driver)
            {
                lift=new GameObject(p.name+"_pressure").transform;
                lift.SetParent(driver,false);
                AccessTools.Field(typeof(AeroPart),"liftNormal").SetValue(p,lift);
            }
            lift.position=p.transform.position;
            lift.rotation=root.rotation*(p.name.StartsWith("rudder_")?Quaternion.Euler(0,0,90):Quaternion.identity);
            AccessTools.Field(typeof(AeroPart),"centerOfLift").SetValue(p,arm);
        }
    }
}
