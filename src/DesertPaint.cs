using System;
using System.IO;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CI22B
{
    public sealed partial class Plugin
    {
        const int AtlasSize=2048;
        // Only change a loaded, positively identified built-in. Selection,
        // faction rules and release of the addressable are owned by the game.
        static readonly string[] DonorNames={"COIN_skin_matte_gray_b","COIN_skin_camo_temperate_b",
            "COIN_skin_digital_desert_b","COIN_skin_matte_black_b"};
        static readonly string[] PaintNames={"CI-22B_BDF_Gray","CI-22B_BDF_Temperate",
            "CI-22B_PALA_Desert","CI-22B_PALA_Black"};
        static readonly string[] ReliefKeys={"_Normal","_AO","_NormalDmg","_Metallic"};
        static readonly string[] ReliefNames={"COIN_skin_n","COIN_skin_ao","COIN_skin_dmg_n","COIN_skin_m"};
        static readonly Coating.Layer[] ReliefLayers={Coating.Layer.Normal,Coating.Layer.Occlusion,
            Coating.Layer.Damage,Coating.Layer.Gloss};
        sealed class FinishSet
        {
            internal readonly LiveryData[] Data=new LiveryData[4];
            internal readonly Texture2D[] Color=new Texture2D[4];
            internal readonly Texture2D[] Relief=new Texture2D[ReliefKeys.Length];
            internal Coating Sheets;
            internal readonly SurfaceSheets Panels=new SurfaceSheets();
            internal Texture2D Bare;
            internal readonly bool[] Failed=new bool[4];
            internal void Dispose()
            {
                if(Bare)Object.Destroy(Bare);
                Panels.Dispose();
                Sheets=null;
                foreach(var d in Data)if(d)Object.Destroy(d);
                foreach(var c in Color)if(c)Object.Destroy(c);
                foreach(var t in Relief)if(t)Object.Destroy(t);
            }
        }
        static readonly FinishSet[] Sets=new FinishSet[3];
        static void ReleasePaint()
        {
            for(int i=0;i<Sets.Length;i++){
                if(Sets[i]!=null)Sets[i].Dispose();
                Sets[i]=null;
            }
        }

        [HarmonyPatch(typeof(LiveryBehaviour),"SetLivery")]
        static class FittedPaint
        {
            static void Prefix(LiveryBehaviour __instance,Aircraft ___aircraft,LiveryKey ___key,ref LiveryData __0)
            {
                if(!registered || !___aircraft || !ReferenceEquals(___aircraft.definition,variant) || !LocalFlight())return;
                var monitor=__instance.GetComponent<AppliedFinish>();
                if(monitor)monitor.enabled=false;
                if(!__0 || !__0.Texture || ___key.Type!=LiveryKey.KeyType.Builtin)return;
                var src=__0.Texture;
                int skin=Array.IndexOf(DonorNames,src.name), limit=src.activeMipmapLimit;
                if(skin<0 || !___key.Equals(new LiveryKey(skin)) || limit<0 || limit>=Sets.Length)return;
                var set=Sets[limit]??(Sets[limit]=new FinishSet());
                if(set.Failed[skin] && !set.Data[skin])return;
                try
                {
                    if(!set.Data[skin] || (!set.Failed[skin] && !set.Color[skin])){
                        var timer=System.Diagnostics.Stopwatch.StartNew();
                        set.Panels.Prepare(skin,limit);
                        try { PrepareFinish(__0,skin,limit,set,timer); }
                        catch(Exception error){
                            // An unfamiliar body sheet must never put the
                            // old wing UV layout on the refitted panels.
                            set.Data[skin]=Object.Instantiate(__0);
                            set.Failed[skin]=true;
                            log.LogWarning("CI-22B body repair unavailable for "+PaintNames[skin]+". Kept fitted panel maps. "+error);
                        }
                    }
                    if(!monitor)monitor=__instance.gameObject.AddComponent<AppliedFinish>();
                    monitor.Track(__instance,__0,limit);
                    __0=set.Data[skin];
                }
                catch(Exception error)
                {
                    set.Failed[skin]=true;
                    log.LogError("Could not apply CI-22B finish "+PaintNames[skin]+". "+error);
                }
            }

        }

        // Independently simulated parts need not be transform children of
        // the airframe. Bind the relief at the same point the game assigns
        // each colour map. These are the material instances already owned by
        // MaterialCleanup. A private texture is never on a shared prefab.
        [HarmonyPatch(typeof(UnitPart),"SetLivery")]
        static class FittedRelief
        {
            static void Postfix(LiveryData __0,DamageMaterial ___damageMaterial)
            {
                if(!registered || ReferenceEquals(__0,null) || ___damageMaterial==null)return;
                for(int limit=0;limit<Sets.Length;limit++){
                    var set=Sets[limit];
                    if(set==null)continue;
                    for(int index=0;index<set.Data.Length;index++){
                        if(!ReferenceEquals(set.Data[index],__0))continue;
                        foreach(var r in ___damageMaterial.renderers){
                            if(!r)continue;
                            var mat=r.sharedMaterial;
                            if(!mat || !mat.HasProperty("_Livery") || mat.GetTexture("_Livery")!=__0.Texture ||
                               !mat.HasProperty("_Basecolor"))continue;
                            set.Panels.Set(r,index);
                            if(set.Failed[index])continue;
                            var neutral=mat.GetTexture("_Basecolor");
                            if(!neutral || neutral.name!="COIN_skin_b")continue;
                            for(int i=0;i<ReliefKeys.Length;i++)
                                if(mat.HasProperty(ReliefKeys[i]))mat.SetTexture(ReliefKeys[i],set.Relief[i]);
                        }
                        return;
                    }
                }
            }
        }

        static Material SkinMaterial()
        {
            foreach(var renderer in stock.unitPrefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mat=renderer.sharedMaterial;
                if(!mat || !mat.HasProperty("_Basecolor"))continue;
                var map=mat.GetTexture("_Basecolor") as Texture2D;
                if(map && map.name=="COIN_skin_b" && map.width==AtlasSize && map.height==AtlasSize)return mat;
            }
            throw new InvalidDataException("No matching neutral CI-22 finish.");
        }

        static void PrepareFinish(LiveryData source,int skin,int limit,FinishSet set,System.Diagnostics.Stopwatch timer)
        {
            int size=AtlasSize>>limit;
            var src=source.Texture;
            var mat=SkinMaterial();
            if(src.width!=AtlasSize || src.height!=AtlasSize || src.mipmapCount!=12 ||
               src.format!=TextureFormat.DXT1)throw new InvalidDataException("Unfamiliar skin layout.");
            if(set.Sheets==null)set.Sheets=new Coating(limit);
            if(!set.Bare){
                set.Bare=CopySkin((Texture2D)mat.GetTexture("_Basecolor"),"CI22B mechanical detail",size,false);
            }
            for(int i=0;i<ReliefKeys.Length;i++){
                if(set.Relief[i])continue;
                var map=mat.GetTexture(ReliefKeys[i]) as Texture2D;
                if(!map || map.width!=AtlasSize || map.height!=AtlasSize || map.name!=ReliefNames[i] ||
                   map.isDataSRGB!=(ReliefLayers[i]==Coating.Layer.Gloss))throw new InvalidDataException("Unfamiliar relief "+ReliefKeys[i]);
                var detail=CopySkin(map,"CI-22B"+ReliefKeys[i],size,!map.isDataSRGB);
                try {
                    set.Sheets.Relief(detail,ReliefLayers[i]);
                    detail.Apply(true,true);
                    set.Relief[i]=detail;
                }
                catch { Object.Destroy(detail); throw; }
            }
            long maps=timer.ElapsedMilliseconds;
            var finish=CopySkin(src,PaintNames[skin],size,false);
            try{
                int area=set.Sheets.Paint(finish,set.Bare,skin);
                finish.Apply(true,true);
                var local=Object.Instantiate(source);
                local.Texture=finish;
                set.Data[skin]=local;
                set.Color[skin]=finish;
                log.LogInfo("Prepared "+finish.name+" at "+size+" + "+(size*2)+" in "+timer.ElapsedMilliseconds+
                    " ms (shared detail "+maps+" ms, field "+area+" texels).");
                if(set.Color[0] && set.Color[1] && set.Color[2] && set.Color[3]){
                    Object.Destroy(set.Bare);set.Bare=null;set.Sheets=null;
                }
            }
            catch{if(finish)Object.Destroy(finish);throw;}
        }

        static Texture2D CopySkin(Texture2D src,string name,int size,bool linear)
        {
            var dest=new Texture2D(size,size,TextureFormat.RGBA32,true,linear);
            try {
                dest.name=name;
                dest.wrapMode=src.wrapMode;
                dest.filterMode=src.filterMode;
                dest.anisoLevel=src.anisoLevel;
                dest.mipMapBias=src.mipMapBias;
                ReadSkin(src,dest,linear);
                return dest;
            }
            catch { Object.Destroy(dest); throw; }
        }

        static void ReadSkin(Texture2D source,Texture2D output,bool linear)
        {
            var old=RenderTexture.active;
            int size=output.width;
            var tmp=RenderTexture.GetTemporary(size,size,0,RenderTextureFormat.ARGB32,linear?RenderTextureReadWrite.Linear:RenderTextureReadWrite.Default);
            try
            {
                Graphics.Blit(source,tmp);
                RenderTexture.active=tmp;
                output.ReadPixels(new Rect(0,0,size,size),0,0,false);
            }
            finally
            {
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(tmp);
            }
        }

    }
}
