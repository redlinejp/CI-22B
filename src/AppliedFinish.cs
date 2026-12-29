using System;
using HarmonyLib;
using UnityEngine;

namespace CI22B
{
    public sealed partial class Plugin
    {
        // Unity changes the resident mip of a loaded addressable in place.
        // Our packed textures are immutable, so they need the corresponding
        // chart and material set. Ask the owning behaviour to apply the SAME
        // loaded data again. Never change the key or reload the addressable.
        internal static void RefreshPaint(LiveryBehaviour owner,LiveryData data)
        {
            if(!registered || !LocalFlight())return;
            try{
                AccessTools.Method(typeof(LiveryBehaviour),"SetLivery").Invoke(owner,new object[]{data});
            }
            catch(Exception e){log.LogWarning("Could not refresh CI-22B finish. "+e);}
        }
    }

    // Only attached to variant instances using a recognized built-in skin.
    // It shares the lifetime of the behaviour owning the addressable handle.
    public sealed class AppliedFinish : MonoBehaviour
    {
        LiveryBehaviour owner;
        LiveryData source;
        int current;

        internal void Track(LiveryBehaviour behaviour,LiveryData data,int level)
        {
            owner=behaviour;
            source=data;
            current=level;
            enabled=true;
        }

        void LateUpdate()
        {
            if(!owner || owner.IsLoading || !source || !source.Texture)return;
            int level=source.Texture.activeMipmapLimit;
            if(level==current || level<0 || level>2)return;
            // The fitting hook re-enables tracking only on success.
            enabled=false;
            Plugin.RefreshPaint(owner,source);
        }
    }
}
