using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static CardGame.WhiteTide.TideParticles;

namespace CardGame.WhiteTide
{
    // A continuous, deforming body, a pair of pectoral fins, a dorsal fin and forked flukes.
    // It is built lazily, only when the fourth name returns to the register.
    internal sealed class TideSpirit
    {
        private readonly Transform _rig;
        private readonly Mesh _mesh;
        private readonly Material _skin;
        private Vector3[] _rest,_pos;
        private Vector3[] _uv;
        private float _phase;
        private static readonly float[] Radius={.017f,.627f,.832f,.934f,.99f,1,.965f,.905f,.818f,.73f,
            .633f,.524f,.422f,.326f,.253f,.206f,.17f,.142f,.117f,.102f,.003f};

        internal TideSpirit(Mesh mesh,Transform rig,Material skin)
        {
            _rig=rig; _mesh=mesh; _skin=skin;
            _rig.gameObject.SetActive(false);
        }

        private static Vector3 Body(float u,float a)
        {
            int k=Min(19,(int)(u*20));
            float f=u*20-k;
            float rad=k==0?Lerp(Radius[0],Radius[1],Sqrt(f)):
                Lerp(Radius[k],Radius[k+1],f);
            float center=Sin(2*PI*u)*8+4*Cos(u*PI*1.8f);
            return new Vector3(-670*u,center+rad*Cos(a)*91,rad*Sin(a)*83);
        }

        private static Vector3 Fin(int index,float u,float v)
        {
            int s=index%2==0?1:-1;
            float breadth=Sin(u*PI);
            if(index<3)
            {
                float x=-134-u*240+Sin(PI*u)*45-(1-u)*v*88;
                float y=-2-127*u-28*breadth+v*(19+44*breadth)*(1-u)+14*Sin(v*PI)*Exp(-4*u);
                float z=s*(36+u*185+29*breadth*Sin(v*PI));
                return new Vector3(x,y,z);
            }
            if(index<5)
            {
                float x=-578-u*204+24*breadth-v*(1-u)*(88+14*breadth);
                float y=4+s*(u*86+19*breadth)-11*Sin(v*PI)*(1-u);
                float z=s*(u*143+2)+17*breadth*v;
                return new Vector3(x,y,z);
            }
            return new Vector3(-355-u*107-v*(1-u)*124,6+u*56+breadth*18,
                14*Sin(v*PI)+u*7);
        }

        private void Shape()
        {
            var rest=new List<Vector3>();
            var uv=new List<Vector3>();
            var tris=new List<int>();
            for(int item=0;item<6;item++)
            {
                int start=rest.Count;
                int n=item==0?86:23,m=item==0?44:10;
                for(int j=0;j<=n;j++)
                for(int k=0;k<=m;k++)
                {
                    float u=j/(float)n,v=k/(float)m;
                    float a=(v-.5f)*PI*2;
                    if(item==0)
                    {
                        // Denser rings at the rounded nose.
                        u=Pow(u,1.35f);
                        rest.Add(Body(u,a));
                        uv.Add(new Vector3(u,Cos(a),0));
                    }
                    else
                    {
                        rest.Add(Fin(item,u,v));
                        uv.Add(new Vector3(u,v,item));
                    }
                    if(j==n||k==m)continue;
                    int i=start+j*(m+1)+k;
                    tris.Add(i);tris.Add(i+m+1);tris.Add(i+1);
                    tris.Add(i+1);tris.Add(i+m+1);tris.Add(i+m+2);
                }
            }
            _mesh.MarkDynamic();
            _rest=rest.ToArray();
            _pos=new Vector3[_rest.Length];
            _uv=uv.ToArray();
            _mesh.vertices=_rest;
            _mesh.SetUVs(0,uv);
            _mesh.SetTriangles(tris,0,false);
            _mesh.bounds=new Bounds(new Vector3(-361,0,0),new Vector3(1220,845,840));
        }

        private Vector3 Flex(Vector3 p,int limb=0,float position=0)
        {
            float u=-p.x/670;
            float bend=_phase-u*5.7f;
            float tip=Sin(bend);
            float lift=u*u*78*tip;
            float turn=Sin(bend+.79f)*.17f;
            if(limb==1||limb==2)
            {
                float flap=position*position;
                lift+=flap*Sin(_phase*.93f-position*1.14f)*76;
                p.x+=flap*20*Cos(_phase*.93f);
            }
            float y=p.y*Cos(turn)-p.z*Sin(turn);
            float z=p.z*Cos(turn)+p.y*Sin(turn);
            return new Vector3(p.x+u*22*tip,lift+y,z+Cos(bend)*u*34);
        }

        private Vector2 Project(Vector3 p,int limb=0,float u=0)
            => _rig.TransformPoint(Flex(p,limb,u));

        internal void Flight(float age,TideParticles behind,TideParticles front)
        {
            bool show=age>=0&&age<6.7f;
            if(_rig.gameObject.activeSelf!=show)_rig.gameObject.SetActive(show);
            if(!show)return;
            if(_pos==null)Shape();
            float progress=age/6.7f;
            _phase=age*2.47f;
            float x=Lerp(-1120,1990,progress);
            float y=150+137*Sin(progress*PI)+26*Sin(age*1.9f);
            _rig.localPosition=new Vector3(x,y,745);
            _rig.localRotation=Quaternion.Euler(Sin(_phase*.52f)*12,-10*Cos(age*1.12f),
                Cos(progress*PI)*8+6*Cos(age*1.9f));
            _rig.localScale=Vector3.one*(1+.093f*Sin(age*.86f-1.42f));
            for(int i=0;i<_pos.Length;i++)_pos[i]=Flex(_rest[i],(int)_uv[i].z,_uv[i].x);
            _mesh.vertices=_pos;
            _mesh.RecalculateNormals();
            _skin.SetVector("_Flight",new Vector4(age,0,0,0));
            Skies(age,behind,front);
        }

        private void Skies(float time,TideParticles behind,TideParticles front)
        {
            var eye=Project(Body(.151f,-1.58f));
            front.Dot(eye,15,11,Color.black,.98f,4);
            front.Dot(eye,8,5,Color.black,.95f,4);
            front.Loop(eye,7,4.9f,Gold,1.29f,1.8f,24);
            front.Dot(eye,3,3,White,1,1);
            front.Star(eye,28,.8f,Gold,.16f);
            behind.Dot(Project(Body(.37f,0)),592,294,Blue,.63f);
            for(int k=0;k<5;k++)
            {
                float sign=k%2==0?1:-1;
                Vector2 start=k<2?Project(Fin(k+3,.86f,.54f),k+3,.86f):
                    k==2?Project(Fin(1,1,0),1,1):Project(Body(.9f,-1.3f))+Vector2.up*(22*sign);
                var v=start;
                for(int i=1;i<=71;i++)
                {
                    float u=i/71f;
                    float a=time*2.88f-u*6.66f+k;
                    float yy=Sin(a)*(20+34*u)-Sin(time*2.88f+k)*20+u*sign*66;
                    var p=start+new Vector2(-u*(408+k*53),yy);
                    float power=1-u;
                    Color color=k==2||k==3?Gold:Blue;
                    behind.Stroke(v,p,2.7f*power,color,power*.82f);
                    behind.Stroke(v,p,12*power,color,.18f*power);
                    behind.Dot(p+Vector2.up*(Sin(k+i*79)*57*u),2,2,color,.45f*power,1);
                    v=p;
                }
            }
            for(int j=0;j<310;j++)
            {
                float u=Repeat(j*.183764f+time*.31f,1);
                float dx=-172-u*1050;
                float extent=61+u*173;
                Vector2 p=_rig.TransformPoint(new Vector3(dx,Sin(j*673.1f)*extent+22*Cos(_phase-u*6)));
                float a=Sin(u*PI)*(.61f+.34f*Cos(j*66+time*4));
                Color col=j%5==0?Gold:Snow;
                behind.Dot(p,13,13,col,a*.4f);
                behind.Dot(p,2.3f,2.3f,col,a,1);
                if(j%13==0)behind.Star(p,15,a,col,.32f);
            }
            // Four warm lights drift free of the moving back as the whale passes the moon.
            for(int i=0;i<4;i++)
            {
                float start=2.82f+i*.32f;
                float free=Max(0,time-start);
                Vector2 pos=Project(Body(.32f+i*.136f,.15f));
                pos.x-=free*448;
                pos.y+=42+free*(72+i*18)+6*Sin(time*4+i);
                float a=TideWorld.Ease(.7f,1.6f,time)*(1-TideWorld.Ease(1.16f,2,free));
                front.Dot(pos,68,77,Gold,a*.72f);
                front.Dot(pos,12,16,Gold,a*1.2f,3,Sin(_phase+i)*.15f);
                front.Star(pos-Vector2.up*5,28,a,White,-.17f);
            }
        }
    }
}
