using System;
using UnityEngine;
using Object=UnityEngine.Object;

namespace CI22B
{
    // Fixed UVs at all quality levels. Each skin has one compressed print,
    // sharing the six material maps with the other three prints. Bind only
    // submesh 0 so the fracture faces keep the game's interior material.
    internal sealed class SurfaceSheets
    {
        static readonly string[] Keys={"_Basecolor","_BasecolorDmg","_Normal","_AO","_NormalDmg","_Metallic"};
        readonly Texture2D[] shared=new Texture2D[Keys.Length];
        readonly Texture2D[] finishes=new Texture2D[4];
        readonly MaterialPropertyBlock block=new MaterialPropertyBlock();

        internal void Dispose()
        {
            foreach(var t in finishes)if(t)Object.Destroy(t);
            foreach(var t in shared)if(t)Object.Destroy(t);
        }

        internal void Prepare(int skin,int limit)
        {
            for(int i=0;i<Keys.Length;i++){
                if(shared[i])continue;
                shared[i]=Coating.Sheet(i+4,limit,"CI22B-panel"+Keys[i],i>=2 && i<=4);
            }
            if(!finishes[skin])finishes[skin]=Coating.Sheet(skin,limit,"CI22B-panel-"+skin,false);
        }

        static bool IsPanel(Renderer r)
        {
            var f=r.GetComponent<MeshFilter>();
            if(!f || !f.sharedMesh)return false;
            string name=f.sharedMesh.name;
            if(!name.EndsWith("_LOD0_CI-22B",StringComparison.Ordinal))return false;
            switch(name.Split('_')[1]){
                case "wing2":case "wing3":case "wingtip":case "aileron":case "flap":
                case "vstab1":case "vstab2":case "rudder":case "hstab":case "elevator":return true;
                default:return false;
            }
        }

        internal void Set(Renderer r,int skin)
        {
            if(!IsPanel(r))return;
            // Keep per-instance floats and damage. Never bind a private
            // texture to a shared renderer material or to another LOD.
            block.Clear();
            r.GetPropertyBlock(block,0);
            block.SetTexture("_Livery",finishes[skin]);
            for(int i=0;i<Keys.Length;i++)block.SetTexture(Keys[i],shared[i]);
            r.SetPropertyBlock(block,0);
        }
    }
}
