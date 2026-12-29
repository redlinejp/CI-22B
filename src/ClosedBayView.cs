using UnityEngine;

namespace CI22B
{
    // The stock folded linkage can show through the inboard wall and wing.
    // Cull only the fully enclosed strut renderer on this variant. Never edit
    // the shared gear, its bones, door poses, wheel, collider or simulation.
    [DefaultExecutionOrder(9300)]
    public sealed class ClosedBayView : MonoBehaviour
    {
        [SerializeField] Aircraft plane;
        [SerializeField] LandingGear gear;
        [SerializeField] UnitPart nacelle;
        [SerializeField] SkinnedMeshRenderer strut;
        [SerializeField] MeshRenderer leftDoor, rightDoor;
        [SerializeField] Quaternion leftClosed, rightClosed;
        bool hidden;

        internal static void Bind(Aircraft aircraft)
        {
            foreach(var leg in aircraft.GetComponentsInChildren<LandingGear>(true))
            {
                var part=leg.GetComponentInParent<UnitPart>(true);
                if(!part || (part.name!="nacelle_L" && part.name!="nacelle_R"))continue;
                string side=part.name.Substring("nacelle_".Length);
                var skin=leg.GetComponentInChildren<SkinnedMeshRenderer>(true);
                // Both renderer objects have the same name. The mesh identifies the side.
                if(!skin || !skin.sharedMesh || skin.sharedMesh.name!="COIN_gear_"+side)continue;
                var l=part.transform.Find("geardoor_"+side+"L");
                var r=part.transform.Find("geardoor_"+side+"R");
                if(!l || !r)continue;
                var left=l.GetComponent<MeshRenderer>();
                var right=r.GetComponent<MeshRenderer>();
                if(!left || !right)continue;
                var view=aircraft.gameObject.AddComponent<ClosedBayView>();
                view.plane=aircraft;
                view.gear=leg;
                view.nacelle=part;
                view.strut=skin;
                view.leftDoor=left;
                view.rightDoor=right;
                view.leftClosed=l.localRotation;
                view.rightClosed=r.localRotation;
            }
        }

        static bool Closed(MeshRenderer door, Quaternion rest)
        {
            return door && door.enabled && !door.forceRenderingOff && door.gameObject.activeInHierarchy
                && Mathf.Abs(Quaternion.Dot(door.transform.localRotation,rest))>.999999f;
        }

        void LateUpdate()
        {
            if(!plane || plane.gearState!=LandingGear.GearState.LockedRetracted || plane.gearDeployed ||
               !gear || !gear.gameObject.activeInHierarchy || !strut ||
               !nacelle || nacelle.IsDetached() || nacelle.hitPoints<=0 ||
               !Closed(leftDoor,leftClosed) || !Closed(rightDoor,rightClosed))
            {
                Restore();
                return;
            }
            if(!strut.forceRenderingOff)
            {
                strut.forceRenderingOff=true;
                hidden=true;
            }
        }

        void Restore()
        {
            if(hidden && strut)strut.forceRenderingOff=false;
            hidden=false;
        }

        void OnDisable(){Restore();}
    }
}
