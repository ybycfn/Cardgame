using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace CardGame.WhiteTide
{
    // One dynamic mesh per depth layer. No per-flake objects, materials or coroutines.
    internal sealed class TideParticles
    {
        private readonly Mesh _mesh;
        private readonly List<Vector3> _v = new(8192), _uv = new(8192);
        private readonly List<Color> _c = new(8192);
        private readonly List<int> _idx = new(12288);
        private const float Tau = PI*2;

        internal static readonly Color Gold = new(1.18f,.47f,.074f);
        internal static readonly Color Snow = new(.66f,.86f,1f);
        internal static readonly Color Blue = new(.08f,.61f,.93f);
        internal static readonly Color White = new(1.2f,1f,.56f);

        internal TideParticles(Mesh mesh)
        {
            _mesh = mesh;
            mesh.MarkDynamic();
        }

        private static float Hash(int seed)
        {
            unchecked
            {
                uint x = (uint)seed;
                x ^= x >> 16;
                x *= 0x7feb352d;
                x ^= x >> 15;
                x *= 0x846ca68b;
                return (x ^ (x >> 16)) / (float)uint.MaxValue;
            }
        }

        internal void Dot(Vector2 p, float width, float height, Color c, float a, float shape = 0, float angle = 0)
        {
            if(a < .002f) return;
            float x=Cos(angle), y=Sin(angle);
            Vector2 d = new Vector2(x,y)*width;
            Vector2 e = new Vector2(-y,x)*height;
            Quad(p-d-e,p+d-e,p+d+e,p-d+e,c,a,shape);
        }

        internal void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col, float alpha, float shape)
        {
            int index = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            _uv.Add(new Vector3(-1,-1,shape)); _uv.Add(new Vector3(1,-1,shape));
            _uv.Add(new Vector3(1,1,shape)); _uv.Add(new Vector3(-1,1,shape));
            col.a = alpha;
            _c.Add(col); _c.Add(col); _c.Add(col); _c.Add(col);
            _idx.Add(index); _idx.Add(index+1); _idx.Add(index+2);
            _idx.Add(index+2); _idx.Add(index+3); _idx.Add(index);
        }

        internal void Stroke(Vector2 a, Vector2 b, float size, Color c, float alpha)
        {
            if(alpha <= .001f) return;
            Vector2 edge = new Vector2(a.y-b.y,b.x-a.x).normalized*size;
            Quad(a-edge,b-edge,b+edge,a+edge,c,alpha,2);
        }

        internal void Loop(Vector2 center, float rx, float ry, Color color, float intensity, float width, int n=56, float offset=0)
        {
            if(intensity < .004f) return;
            Vector2 prev=center+new Vector2(Cos(offset)*rx,Sin(offset)*ry);
            for(int i=1;i<=n;i++)
            {
                float a=Tau*i/n+offset;
                Vector2 pt=center+new Vector2(Cos(a)*rx,Sin(a)*ry);
                Stroke(prev,pt,width,color,intensity);
                prev=pt;
            }
        }

        internal void Star(Vector2 p, float radius, float strength, Color c, float angle)
        {
            Dot(p,radius,radius,c,strength*.39f);
            Dot(p,radius,.09f*radius,c,strength,0,angle);
            Dot(p,radius*.06f,radius*.58f,c,strength,0,angle);
        }

        internal void Winter(float t, float drift, float gale, float dawn, bool near)
        {
            int count = near ? 175 : 440;
            for(int i=0;i<count;i++)
            {
                int k=i*17+(near?9534:125);
                float d=Hash(k);
                float speed = near ? 74+d*86 : 20+d*42;
                float y = Repeat(1520*Hash(k+1) - t*speed - drift*(d*.3f+.03f),1400)-700;
                float x = Repeat(2850*Hash(k+3) - drift*(.25f+d*.8f) + 27*Sin(t*.84f+k+3*d),2800)-1400;
                float radius = near ? 2+3.5f*d : .8f+1.3f*d;
                float alpha = (near?.22f:.34f)*(.6f+.34f*Sin(k+t*1.6f))*(1-.69f*dawn);
                Dot(new Vector2(x,y),radius,radius*(1+gale*4.8f),Snow,alpha,near ? 0 : 1,-.24f-gale*.88f);
            }
        }

        internal void Wishes(float t, float drift, float gale, float dawn)
        {
            for(int i=0;i<75;i++)
            {
                int k=745+i*11;
                float u = Repeat(Hash(k)+t*(.014f+.017f*Hash(k+2)),1);
                float x = Repeat(Hash(k+4)*2340-drift*.097f,2340)-1170 + u*102;
                float y = -36 + u*735 + 8*Sin(i+t*.6f);
                float b = Hash(k+7);
                float s = 1.5f+4*b*b;
                float a=SmoothStep(0,1,Clamp01(u*10))*Clamp01((1-u)*4) * (.61f+.24f*b+.14f*Sin(t*3+i));
                a *= (1-.83f*gale)*(.79f+dawn*.48f);
                if(x>-150 && x<475)a*=.48f;
                Vector2 pos=new(x,y);
                Dot(pos,s*4.5f,s*5,Gold,a*.44f);
                Dot(pos,s,s*1.52f,Gold,a*1.2f,3,.17f*Sin(i+t));
                Dot(pos-Vector2.up*s*.53f,s*.45f,s*.6f,White,a*.9f,1);
            }
        }

        internal void Fire(Vector2 p, float scale, float t, float strength, Color light, float drift, bool tall = false)
        {
            Dot(p,93*scale,101*scale,light,.28f*strength);
            Dot(p,24*scale,43*scale,light,.72f*strength);
            Dot(p-Vector2.up*4,12*scale,14*scale,White,.76f*strength);
            for(int i=0;i<23;i++)
            {
                float f = Repeat(i*.1713f+t*(.61f+Hash(i)*.82f),1);
                float x = (Hash(i+82)-.5f)*(17+f*31) + 6*Sin(t*3+i)*f - drift*f*f;
                float y = f*(tall ? 146 : 47);
                if(tall && y>28 && y<73) continue;
                float a=(1-f)*strength;
                Vector2 q=p+new Vector2(x,y)*scale;
                Dot(q,1.4f,2.1f,light,a,1,-.4f);
                Dot(q,6,7,light,a*.51f);
            }
        }

        internal void RingBurst(Vector2 p, float u, float radius, Color c, int count, bool inward=false)
        {
            if(u<0 || u>=1) return;
            float ease=1-Pow(1-u,3);
            float r=(inward?1-ease:ease)*radius;
            float a=1-u;
            if(!inward)
            {
                Loop(p,r,.74f*r,c,a*a*1.2f,1+a*1.5f);
                Dot(p,radius,radius,c,Pow(a,6)*2.2f);
            }
            for(int i=0;i<count;i++)
            {
                float angle=Hash(i+77)*Tau + ease*(inward?2.6f:.4f);
                Vector2 v=new(Cos(angle),Sin(angle)*.88f);
                float dist = (Hash(i+82)*.81f+.29f)*r;
                Vector2 h=p+v*dist;
                if(!inward)h.y+=u*(74*Hash(i+19)-94*u);
                float f = (inward?Sin(PI*u):a)*(.4f+.75f*Hash(i))*1.2f;
                Stroke(h,h-v*(6+dist*.11f),1.4f,c,f*.83f);
                Dot(h,2,2,White,f,1);
                Dot(h,9,9,c,f*.8f);
            }
        }

        internal void Flush()
        {
            _mesh.Clear(false);
            _mesh.SetVertices(_v);
            _mesh.SetUVs(0,_uv);
            _mesh.SetColors(_c);
            _mesh.SetTriangles(_idx,0,false);
            _mesh.bounds = new Bounds(Vector3.zero,new Vector3(4800,3600,30));
            _v.Clear(); _uv.Clear(); _c.Clear(); _idx.Clear();
        }
    }
}
