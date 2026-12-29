using System;
using HarmonyLib;
using UnityEngine;

namespace CI22B
{
    // One real servo per control. Its aerodynamic normal, both render
    // distances and the moving damage envelope use the same hinge frame.
    [DefaultExecutionOrder(9100)]
    public sealed class WingHinge : MonoBehaviour
    {
        [SerializeField] Transform driver;
        [SerializeField] Vector3 rest;
        [SerializeField] Quaternion inverse;
        [SerializeField] Vector3 hinge;
        [SerializeField] Quaternion neutral;
        [SerializeField] UnitPart support,part;
        [SerializeField] Vector3 pivot;
        [SerializeField] Quaternion basis;

        internal static void Bind(Transform root, Transform control,UnitPart support,Vector3 axis, Quaternion frame)
        {
            var surface = control.GetComponent<AeroPart>();
            var visual = control.Find(control.name+"_visible");
            var proxy = control.Find(control.name+"_LOD1");
            if (!visual || visual.parent!=control || !proxy || !visual.GetComponent<MeshFilter>() ||
                !proxy.GetComponent<MeshFilter>() || proxy.GetComponent<Collider>())
                throw new InvalidOperationException("Bad control rig " + control.name);

            var driver = new GameObject(control.name + "_flight").transform;
            driver.SetParent(control,false);
            driver.localPosition = visual.localPosition;
            driver.localRotation = visual.localRotation;
            var lift=surface.LiftNormal;
            if(lift==visual) AccessTools.Field(typeof(AeroPart),"liftNormal").SetValue(surface,driver);
            else if(lift && lift.parent==visual) lift.SetParent(driver,false);
            else throw new InvalidOperationException("Unrecognized lift reference on "+control.name);
            var servo = control.GetComponent<ControlSurface>();
            var flap = control.GetComponent<HighLiftDevice>();
            int found=0;
            if (servo)
            {
                var target=AccessTools.Field(typeof(ControlSurface),"visibleMesh");
                if ((GameObject)target.GetValue(servo) == visual.gameObject)
                {
                    target.SetValue(servo,driver.gameObject);
                    found++;
                }
            }
            if (flap)
            {
                foreach(var entry in (Array)AccessTools.Field(typeof(HighLiftDevice),"movingParts").GetValue(flap))
                {
                    var target=AccessTools.Field(entry.GetType(),"transform");
                    if ((Transform)target.GetValue(entry) == visual)
                    {
                        target.SetValue(entry,driver);
                        found++;
                    }
                }
            }
            if (found!=1) throw new InvalidOperationException("Unexpected actuator on " + control.name);
            driver.SetPositionAndRotation(root.TransformPoint(axis),root.rotation*frame);
            Aerodynamics.BindControl(root,surface,driver,flap);
            var follow=visual.gameObject.AddComponent<WingHinge>();
            follow.driver=driver;
            if(control.name=="elevator")follow.elevator=surface;
            follow.inverse=Quaternion.Inverse(driver.localRotation);
            follow.rest=driver.localPosition;
            follow.hinge=control.InverseTransformPoint(root.TransformPoint(axis));
            visual.localPosition=follow.hinge;
            follow.neutral=Quaternion.Inverse(control.rotation)*root.rotation*frame;
            follow.part=control.GetComponent<UnitPart>();
            follow.support=support;
            if(!follow.part || !support || follow.part==support)
                throw new InvalidOperationException("Missing fixed panel for "+control.name);
            follow.pivot=support.transform.InverseTransformPoint(root.TransformPoint(axis));
            follow.basis=Quaternion.Inverse(support.transform.rotation)*root.rotation*frame;
            visual.localRotation=follow.neutral;
            proxy.SetParent(visual,false);
            proxy.localPosition=Vector3.zero;
            proxy.localRotation=Quaternion.identity;
        }

        [SerializeField] MeshCollider hit;
        [SerializeField] Mesh[] envelope;
        [SerializeField] int first;
        int loaded=-1;

        internal void Install(MeshCollider c,Mesh[] library,int low)
        {
            hit=c;
            envelope=library;
            first=low;
            hit.sharedMesh=library[-low];
        }

        // The game queries IDamageable on the collider's own GameObject.
        // Retain that exact object and part ID at every servo position.
        // These hulls are shared, pre-cooked templates. No mesh creation
        // or readback in the physics loop.
        void TrackHit()
        {
            if (!hit || !driver || envelope==null) return;
            Quaternion turn=inverse*driver.localRotation;
            float angle=2f*Mathf.Atan2(turn.x,turn.w)*Mathf.Rad2Deg;
            int i=Mathf.Clamp(Mathf.RoundToInt(Mathf.DeltaAngle(0,angle))-first,0,envelope.Length-1);
            if(loaded==i) return;
            loaded=i;
            if(hit.sharedMesh!=envelope[i])hit.sharedMesh=envelope[i];
        }

        // The elevator on the wider tail is more effective near full
        // deflection. Reduce the attached-flow contribution smoothly at
        // larger angles. Keep the pilot input, servo and limits untouched.
        // Follow only our private elevator's measured hinge rotation.
        [SerializeField] AeroPart elevator;
        bool active,externalChange;
        float referenceArea,appliedArea;

        static float Curve(float angle)
        {
            float t=Mathf.Clamp01((Mathf.Abs(angle)-14f)/11f);
            return 1f-0.080f*t*t*(3-2*t);
        }

        void RestoreArea()
        {
            if(active && elevator && elevator.WingArea==appliedArea)
                elevator.SetWingArea(referenceArea);
            active=false;
        }

        void OnDisable(){RestoreArea();}

        void TrackElevator()
        {
            if(!elevator || !driver || !support || support.IsDetached() || elevator.IsDetached())
            {
                RestoreArea();
                return;
            }
            var rotation=inverse*driver.localRotation;
            float angle=Mathf.DeltaAngle(0,2f*Mathf.Atan2(rotation.x,rotation.w)*Mathf.Rad2Deg);
            float effectiveness=Curve(angle);
            if(effectiveness>=1f)
            {
                RestoreArea();
                externalChange=false;
                return;
            }
            if(externalChange)return;
            // Never replace a later area change made by the game. Reacquire
            // the current reference only on the next excursion from trim.
            float current=elevator.WingArea;
            if(active && current!=appliedArea)
            {
                active=false;
                externalChange=true;
                return;
            }
            if(!active)
            {
                if(!(current>0f))return;
                referenceArea=current;
                active=true;
            }
            appliedArea=referenceArea*effectiveness;
            if(appliedArea!=current)elevator.SetWingArea(appliedArea);
        }

        void FixedUpdate()
        {
            TrackHit();
            if(elevator)TrackElevator();
        }

        void LateUpdate()
        {
            if (!driver) return;
            TrackHit();
            var offset=inverse*(driver.localPosition-rest);
            var turn=inverse*driver.localRotation;
            // Use the live supporting panel as the hinge reference, even
            // when the two rigid bodies flex under different loads. Keep
            // the unmodified actuator travel and let damage separate them.
            if(part && support && !part.IsDetached() && !support.IsDetached())
            {
                var reference=support.transform;
                var at=reference.TransformPoint(pivot+basis*offset);
                if((at-driver.parent.TransformPoint(hinge)).sqrMagnitude<.0064f)
                {
                    transform.SetPositionAndRotation(at,reference.rotation*(basis*turn));
                    return;
                }
            }
            transform.localPosition=hinge+neutral*offset;
            transform.localRotation=neutral*turn;
        }
    }
}
