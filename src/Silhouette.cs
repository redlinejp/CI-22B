using UnityEngine;

namespace CI22B
{
    public sealed partial class Plugin
    {
        static Texture2D silhouette;
        static Sprite symbol;

        // Original monochrome plan view. Draw the twin booms slightly thicker so
        // the aft opening and the horizontal wing read at aircraft-picker scale.
        static bool Inside(float x,float z)
        {
            if (z>=Planform.Trailing && z<=Planform.Leading && x<=5.8f)
                return z>=-.36f || x<5.63f;
            if (x<.6f && z> -2.22f && z<4.54f)
            {
                float r=z>2.94f ? (z-2.94f)/1.60f : z<-1.34f ? (z+1.34f)/.88f : 0;
                if(x*x<=.36f*(1f-r*r)) return true;
            }
            if(z> -5.91f && z<1.46f && Mathf.Abs(x-1.953f)<(z<-1.53f?.213f:.40f)) return true;
            if(z> -5.84f && z<-4.77f && x<2.105f)return true;
            if(z>1.06f && z<1.44f && x<1.23f-(z-1.06f)*.67f)return true;
            return false;
        }

        static Sprite MakeIcon()
        {
            const int n=128, aa=4;
            var pixels=new Color32[n*n];
            for(int iy=0;iy<n;iy++)for(int ix=0;ix<n;ix++)
            {
                int count=0;
                for(int v=0;v<aa;v++)for(int u=0;u<aa;u++)
                {
                    float x=(ix+(u+.5f)/aa-n*.5f)*(12.14f/n);
                    float z=(iy+(v+.5f)/aa-n*.5f)*(12.14f/n)-.67f;
                    if(Inside(Mathf.Abs(x),z))count++;
                }
                pixels[iy*n+ix]=new Color32(255,255,255,(byte)((255*count+8)/16));
            }
            silhouette=new Texture2D(n,n,TextureFormat.RGBA32,true);
            silhouette.name="CI-22B silhouette";
            silhouette.filterMode=FilterMode.Trilinear;
            silhouette.wrapMode=TextureWrapMode.Clamp;
            silhouette.SetPixels32(pixels);
            silhouette.Apply(true,true);
            symbol=Sprite.Create(silhouette,new Rect(0,0,n,n),new Vector2(.5f,.5f),
                stock.mapIcon ? stock.mapIcon.pixelsPerUnit*n/stock.mapIcon.rect.width : 100f,0,SpriteMeshType.FullRect);
            symbol.name="CI-22B";
            return symbol;
        }
    }
}
