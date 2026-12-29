using System;
using UnityEngine;

namespace CI22B
{
    // Connected neighbours without a direct FixedJoint. The moving visual
    // hinge uses its parent's pose, but the solver gives each convex hull
    // a separate body with small integration errors at high deflection.
    // Ignore exactly the matching pair while it belongs to one assembly.
    // Both sides still take external hits, even in the clearance slot.
    public sealed class NeighbourContact : MonoBehaviour
    {
        [SerializeField] UnitPart control,neighbour;
        [SerializeField] MeshCollider first,second;
        bool owned;

        internal static void Bind(UnitPart moving,UnitPart fixedPart,string suffix="")
        {
            var handle=moving.gameObject.AddComponent<NeighbourContact>();
            handle.control=moving;
            handle.neighbour=fixedPart;
            handle.first=moving.GetComponent<MeshCollider>();
            string tag="CI22B_hit_"+fixedPart.name+suffix;
            foreach(var c in fixedPart.GetComponents<MeshCollider>())
                if(c.sharedMesh && c.sharedMesh.name==tag)handle.second=c;
            if(!handle.first || !handle.second || handle.first==handle.second)
                throw new InvalidOperationException("Missing clearance pair "+moving.name+" to "+tag);
        }

        void OnEnable()
        {
            if(!control || !neighbour)return;
            control.OnDetach+=Released;
            neighbour.OnDetach+=Released;
        }
        void Released(UnitPart unused){Restore();}

        void FixedUpdate()
        {
            if(!first || !second || !control || !neighbour || control.IsDetached() || neighbour.IsDetached() ||
                !first.enabled || !second.enabled || !first.gameObject.activeInHierarchy || !second.gameObject.activeInHierarchy)
            {
                Restore();
                return;
            }
            // A collider can be reactivated or have its convex mesh swapped
            // by the hinge. Reapply only if the engine lost the filter.
            if(!Physics.GetIgnoreCollision(first,second))
            {
                Physics.IgnoreCollision(first,second,true);
                owned=true;
            }
        }

        void Restore()
        {
            if(!owned)return;
            if(first && second && first.gameObject.activeInHierarchy && second.gameObject.activeInHierarchy &&
                Physics.GetIgnoreCollision(first,second))Physics.IgnoreCollision(first,second,false);
            owned=false;
        }

        void OnDisable()
        {
            if(control)control.OnDetach-=Released;
            if(neighbour)neighbour.OnDetach-=Released;
            Restore();
        }
    }
}
