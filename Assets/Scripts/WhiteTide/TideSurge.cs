using UnityEngine;
using static UnityEngine.Mathf;

namespace CardGame.WhiteTide
{
    internal sealed class TideSurge
    {
        private const int Slices=248, Count=3;
        private readonly Vector3[] _v=new Vector3[(Slices+1)*Count*2];
        private readonly Color32[] _col=new Color32[(Slices+1)*Count*2];
        private readonly Mesh _mesh;
        private bool _visible;

        internal TideSurge(Mesh mesh)
        {
            _mesh=mesh;
            mesh.MarkDynamic();
            Vector2[] uv=new Vector2[_v.Length];
            int[] indices=new int[Slices*Count*6];
            int k=0;
            for(int l=0;l<Count;l++)
            for(int i=0;i<=Slices;i++)
            {
                int a=(l*(Slices+1)+i)*2;
                uv[a]=new Vector2((float)i/Slices,0);
                uv[a+1]=new Vector2((float)i/Slices,1);
                if(i==Slices) continue;
                indices[k++]=a; indices[k++]=a+1; indices[k++]=a+2;
                indices[k++]=a+2; indices[k++]=a+1; indices[k++]=a+3;
            }
            mesh.vertices=_v;
            mesh.uv=uv;
            mesh.triangles=indices;
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(3300,1700,50));
        }

        internal void Draw(TideParticles spray,float t,float elapsed,float gale)
        {
            if(gale<.0001f)
            {
                if(_visible)
                {
                    System.Array.Clear(_col,0,_col.Length);
                    _mesh.colors32=_col;
                    _visible=false;
                }
                return;
            }
            _visible=true;
            for(int layer=0;layer<Count;layer++)
            {
                float time=elapsed-.163f*layer;
                float surge=TideWorld.Ease(.02f,.99f,time)*(1-TideWorld.Ease(.97f,1.94f,time));
                float alpha=Clamp01(gale*2f)*(.28f+surge*.7f);
                float h=65+surge*169;
                float origin=205+411*layer-time*226;
                Vector2 last=default;
                const float wavelength=784;
                for(int i=0;i<=Slices;i++)
                {
                    int a=(layer*(Slices+1)+i)*2;
                    float column=(i/(float)Slices-.5f)*2700;
                    float d=(column-origin)/wavelength*2*PI;
                    float scan=Cos(d)*.5f+.5f;
                    float peak=scan*scan*scan;
                    float ripple=Sin(d*3+t*6)*9+Cos(d*7-t*3.4f+layer)*6+Sin(d*17+t*3)*4;
                    float swell=peak*111+scan*32+39*Sin(d*.47f+t*2+layer)+ripple;
                    float x=column-surge*peak*52;
                    float y=-206+65*gale-layer*17+surge*(67+swell)+ripple;
                    Vector2 crest=new(x,y);
                    _v[a]=new Vector3(column+92*surge,-227-h*.43f,-layer*5);
                    _v[a+1]=new Vector3(x,y,-layer*5);
                    _col[a]=_col[a+1]=new Color32(255,255,255,(byte)(255*alpha));
                    if(i>0)
                    {
                        spray.Stroke(last,crest,2.2f,TideParticles.Snow,alpha*.46f);
                        spray.Stroke(last,crest,8,TideParticles.Blue,.16f*alpha);
                    }
                    last=crest;
                    if(surge<=0)continue;
                    float p=Repeat(t*(1.99f+.64f*Cos(i*8))+i*.37f+layer*.31f,1);
                    Vector2 vel=new(-p*82,4*p*(1-p)*(22+22*Cos(i*37)+peak*39));
                    spray.Dot(crest+vel,1.9f,2+3*p,TideParticles.Snow,(1-p)*surge,1,-.8f);
                    spray.Dot(crest,17,12,TideParticles.Snow,.08f*surge);
                }
                if(surge<.03f)continue;
                for(int j=-4;j<=4;j++)
                {
                    float peakX=origin+wavelength*j;
                    if(Abs(peakX)>1130)continue;
                    float high=39*Sin(2*PI*j*.47f+t*2+layer);
                    Vector2 peak=new(peakX-surge*52,-206+65*gale-layer*17+surge*(210+high));
                    for(int k=0;k<4;k++)
                    {
                        float length=(1-k*.14f)*surge;
                        Vector2 v=peak+new Vector2(33+k*16,-9-k*6);
                        Vector2 prev=v;
                        for(int m=1;m<=17;m++)
                        {
                            float u=m/17f;
                            float angle=u*3.46f+.77f;
                            float r=length*(76-u*41);
                            Vector2 p=v+new Vector2(Cos(angle)*r-54*length-u*62,Sin(angle)*r-36*length+7*Sin(t*6+k)*u);
                            float w=(1-u)*6.7f+1.3f;
                            spray.Stroke(prev,p,w,TideParticles.Snow,.38f*surge);
                            spray.Dot(p,4+u*4,4+u*4,TideParticles.Blue,.25f*surge);
                            prev=p;
                        }
                        spray.Dot(prev,2.9f,6,TideParticles.Snow,surge*.8f,1,.35f);
                    }
                }
            }
            _mesh.vertices=_v;
            _mesh.colors32=_col;
        }
    }
}
