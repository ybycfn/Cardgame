using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace CardGame.WhiteTide
{
    // A small skinned-by-code travelling figure. Distances in the local rig are in centimetres.
    internal sealed class TideWalker
    {
        private readonly Mesh _body;
        private readonly Transform _rig;
        private readonly Material _ink;
        private readonly List<Vector3> _verts = new(8500), _normals = new(8500);
        private readonly List<Color> _colors = new(8500);
        private readonly List<int> _indices = new(26000);
        private readonly Vector3[] _hem = new Vector3[13];
        private readonly Vector3[] _feet = new Vector3[2];
        private static readonly Color Midnight = Dye(0x102336), Blue = Dye(0x214557), Jade = Dye(0x326267);
        private static readonly Color Sash = Dye(0xc5311d), Silk = Dye(0xf54c22), Leather = Dye(0x3a2928);
        private static readonly Color Hair = Dye(0x151424), Skin = Dye(0xcb8c62), Rim = Dye(0xf1bd65);
        private static readonly Color Brass = Dye(0xac7133), Cream = Dye(0xffe7b4), Black = Dye(0x101527);
        private readonly Color _lantern = new(.95f,.64f,.14f,.12f);
        private float _phase, _motion, _facing=PI-.26f, _swing, _swingV;
        private int _lastStep;

        internal Vector3 Light { get; private set; }
        internal float Look => Cos(_facing);
        internal bool Step { get; private set; }

        internal TideWalker(Transform rig, Mesh body, Material ink)
        {
            _body = body;
            _rig = rig;
            _ink = ink;
            body.MarkDynamic();
        }

        private static Color Dye(int rgb) =>
            ((Color)new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255)).linear;

        private int Point(Vector3 p,Vector3 normal,Color col)
        {
            int index=_verts.Count;
            _verts.Add(p);
            _normals.Add(normal);
            _colors.Add(col);
            return index;
        }

        private void Face(int a,int b,int c)
        {
            _indices.Add(a); _indices.Add(b); _indices.Add(c);
        }

        private void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            Vector3 n=Vector3.Cross(b-a,d-a).normalized;
            int i=Point(a,n,color);
            Point(b,n,color);Point(c,n,color);Point(d,n,color);
            Face(i,i+1,i+2);Face(i,i+2,i+3);
        }

        // Shared rings provide smooth cloth normals. Caps have separate normals to keep the rim sharp.
        private void Pipe(Vector3 a,Vector3 b,float width,float end,Color c,int n=8,float wide=1)
        {
            Vector3 axis=b-a;
            float length=Max(.001f,axis.magnitude);
            Vector3 dir=axis/length;
            Vector3 h=Vector3.Cross(dir,Abs(dir.z)>.92f ? Vector3.up:Vector3.forward).normalized;
            Vector3 v=Vector3.Cross(h,dir);
            bool bottom=width>.1f,top=end>.1f;
            int baseA=bottom?Point(a,-dir,c):-1,baseB=top?Point(b,dir,c):-1;
            int offset=_verts.Count;
            int stride=2+(bottom?1:0)+(top?1:0);
            for(int i=0;i<n;i++)
            {
                float angle=i*(2*PI/n);
                float x=Cos(angle),y=Sin(angle);
                Vector3 normal=(h*(x/wide)+v*y+dir*((width-end)/length)).normalized;
                Vector3 ray=h*(x*wide)+v*y;
                Vector3 u=a+ray*width,w=b+ray*end;
                int j=Point(u,normal,c);
                Point(w,normal,c);
                if(bottom)Point(u,-dir,c);
                if(top)Point(w,dir,c);
                int k=offset+((i+1)%n)*stride;
                Face(j,j+1,k+1); Face(j,k+1,k);
                if(bottom)Face(baseA,j+2,k+2);
                if(top)Face(baseB,k+stride-1,j+stride-1);
            }
        }

        private void Button(Vector3 p, float r, Color col)
        {
            Pipe(p-Vector3.up*r,p,0,r,col,6);
            Pipe(p,p+Vector3.up*r,r,0,col,6);
        }

        internal void Animate(float t, float dt, Vector2 foot, Vector2 velocity, int facing, float gust, float salute, float? depth=null)
        {
            _motion = MoveTowards(_motion,Clamp01(velocity.magnitude/213),dt*6);
            if (_motion > .02f) _phase = Repeat(_phase+velocity.magnitude*dt*.047f,2*PI);
            int step = FloorToInt(_phase/PI);
            Step = _motion > .46f && _lastStep != step;
            _lastStep = step;
            // Positive map Y goes away from the viewer. The pier has no depth turn.
            float yaw = facing > 0 ? .26f : PI-.26f;
            if (depth.HasValue)
            {
                yaw -= facing*depth.Value*1.02f;
                _facing = MoveTowardsAngle(_facing*Rad2Deg,yaw*Rad2Deg,dt*11*Rad2Deg)*Deg2Rad;
            }
            else _facing = MoveTowards(_facing,yaw,dt*11);
            float lean = _motion * .13f;
            _swingV += (-37*_swing-7*_swingV+Sin(_phase*2)*_motion*8+gust*4.6f)*dt;
            _swing += _swingV*dt;
            _rig.localPosition = new Vector3(foot.x,foot.y,0);
            _rig.localRotation = Quaternion.Euler(8,_facing*Rad2Deg,0);
            _rig.localScale = Vector3.one * (.97f+(-foot.y-252)*.0007f);
            _verts.Clear(); _normals.Clear(); _colors.Clear(); _indices.Clear();
            float bob = 2.4f*Abs(Sin(_phase))*_motion + 1.15f*Sin(t*2.15f);
            Vector3 hip = new(-2,77+bob,0);
            Vector3 shoulder = hip + new Vector3(3+lean*46,49,0);
            for (int i=0;i<2;i++)
            {
                int side = i*2-1;
                float phase = _phase+i*PI;
                float rise = Max(0,Sin(phase));
                Vector3 sock = new(-side*6f-Cos(phase)*26*_motion,9+rise*16*_motion,side*8);
                _feet[i] = sock;
                Vector3 thigh = hip + new Vector3(0,-1,side*7);
                Vector3 leg=sock-thigh;
                Vector3 knee=(thigh+sock)*.5f+new Vector3(-leg.y,leg.x,0).normalized*
                    Sqrt(Max(1,35.2f*35.2f-leg.sqrMagnitude*.25f));
                Pipe(thigh,knee,10,8,Midnight,8);
                Pipe(knee,sock,7,5,Black,8);
                Pipe(sock,sock+new Vector3(0,14,0),6,7.8f,Leather);
                Pipe(sock+new Vector3(0,11,0),sock+new Vector3(0,14,0),7.9f,7.9f,Brass);
                Vector3 toe = sock+new Vector3(13,-3,0);
                Pipe(sock-Vector3.right*4, toe,7,4,Leather);
                Pipe(sock + new Vector3(-5,-6,0),toe-Vector3.up*3,2.7f,2.2f,Black,6);
            }

            Pipe(hip-Vector3.up*5,shoulder,14,20,Blue,12,.85f);
            float wind = .36f + _motion*.85f + gust*.6f;
            // Pleated lower coat follows the two feet. The far edge is longer in back.
            for (int i=0;i<=12;i++)
            {
                float a=i*(PI/6);
                float y = Sin(a)*.5f+.5f;
                Vector3 mid=Vector3.Lerp(_feet[0],_feet[1],y);
                _hem[i] = new Vector3(-10 + Cos(a)*28 + mid.x*.5f - wind*5,
                    33+Cos(a)*7 + mid.y*.26f + Sin(t*3+a)*wind*3,Sin(a)*26);
            }
            for (int i=0;i<12;i++)
            {
                float a=i*PI/6, b=(i+1)*PI/6;
                Vector3 l=hip+new Vector3(Cos(a)*15,9,Sin(a)*17);
                Vector3 r=hip+new Vector3(Cos(b)*15,9,Sin(b)*17);
                Vector3 hl=_hem[i],hr=_hem[i+1];
                Panel(l,r,hr,hl, i%3==0 ? Jade : Blue);
                Panel(hl,hr,hr-Vector3.up*2.2f,hl-Vector3.up*2.2f,Brass);
                Panel(hl-Vector3.up*2.2f,hr-Vector3.up*2.2f,hr-Vector3.up*6,hl-Vector3.up*6,Midnight);
            }
            // Short travel cape and crossed leather harness.
            for(int j=0;j<8;j++)
            {
                float a=(j-4)*.47f, b=(j-3)*.47f;
                Vector3 h=shoulder+new Vector3(-Cos(a)*12,6,Sin(a)*16);
                Vector3 k=shoulder+new Vector3(-Cos(b)*12,6,Sin(b)*16);
                Vector3 l=hip+new Vector3(-Cos(a)*30-12-wind*13,-17+Sin(t*3+a)*4,Sin(a)*32);
                Vector3 r=hip+new Vector3(-Cos(b)*30-12-wind*13,-17+Sin(t*3+b)*4,Sin(b)*32);
                Panel(h,k,r,l, j%2==0 ? Dye(0x112032) : Dye(0x182b3d));
                Panel(l,r,r-Vector3.up*2,l-Vector3.up*2,Brass);
            }
            Pipe(hip+Vector3.up*4,hip+Vector3.up*12,18,17,Leather,12);
            Pipe(hip+Vector3.up*11,hip+Vector3.up*13,18,17,Brass,12);
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 bag = hip+new Vector3(-9,-3,s*19);
                Pipe(bag,bag+Vector3.up*14,10,9,Leather,8);
                Pipe(bag+Vector3.up*9,bag+Vector3.up*14,10.5f,10,Brass,8);
                Button(bag+Vector3.forward*(s*9)+Vector3.up*6,2,Rim);
            }

            Vector3 wrist = shoulder+new Vector3(36+_motion*Sin(_phase)*6,-16+salute*17,-18);
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 pos=shoulder+Vector3.forward*(s*15);
                Vector3 hand=s<0 ? wrist : shoulder+new Vector3(4-23*_motion*Sin(_phase),-43,20);
                Vector3 elbow=Vector3.Lerp(pos,hand,.53f)+new Vector3(-6,s<0?-12:0,s*5);
                Pipe(pos,elbow,12,11,Jade);
                Pipe(elbow,hand,12,6,Blue);
                Pipe(Vector3.Lerp(elbow,hand,.76f),hand,8.3f,6.8f,Brass);
                Button(hand,6.2f,Leather);
            }
            Vector3 grip = wrist+new Vector3(13,0,0);
            Vector3 lamp = grip+new Vector3(5+Sin(_swing)*36,-36*Cos(_swing),0);
            Pipe(wrist-Vector3.right*12,grip,1.6f,1.6f,Rim,5);
            Pipe(grip,lamp+Vector3.up*14,1,1,Brass,5);
            Pipe(lamp-Vector3.up*11,lamp+Vector3.up*10,9,10,_lantern,8);
            Pipe(lamp+Vector3.up*10,lamp+Vector3.up*16,13,3,Brass);
            Pipe(lamp-Vector3.up*14,lamp-Vector3.up*11,7,12,Brass);
            for(int j=0;j<6;j++)
            {
                Vector3 off=new(Cos(j*PI/3),0,Sin(j*PI/3));
                Pipe(lamp+off*10-Vector3.up*11,lamp+off*10+Vector3.up*10,.73f,.64f,Leather,4);
            }
            Pipe(lamp-Vector3.up*14,lamp+new Vector3(-3,-27,0),.7f,2.5f,Sash,5);
            // Head shadow, face, hair, high scarf, braided hat with snow on the rim.
            Vector3 head = shoulder+new Vector3(4,19,0);
            Pipe(head+new Vector3(4,-10,0),head+new Vector3(2,10,0),10,13,Skin,10);
            Pipe(head+new Vector3(-6,-16,0),head+new Vector3(-3,13,0),14,16,Hair,12);
            Button(head+new Vector3(14,-3,0),2.2f,Skin);
            for(int s=-1;s<=1;s+=2)
            {
                var temple=head+new Vector3(6,6,s*12);
                Pipe(temple,temple+new Vector3(0,-16,-s*1),4,1,Hair,6);
                Pipe(head+new Vector3(12,-1,s*6),head+new Vector3(12,-1,s*9),1.1f,.6f,Hair,5);
            }
            Pipe(shoulder-Vector3.up*4,shoulder+Vector3.up*3,23,21,Midnight,18);
            Pipe(shoulder+Vector3.up*1,shoulder+Vector3.up*10,21,17,Sash,18);
            Pipe(shoulder+Vector3.up*7,shoulder+Vector3.up*12,18,16,Silk,18);
            for(int j=0;j<18;j++)
            {
                float a=j*2*PI/18;
                Vector3 tuft=shoulder+new Vector3(21*Cos(a),-2+Sin(a)*1.6f,20*Sin(a));
                Pipe(tuft-Vector3.up*3,tuft+Vector3.up*3,3.6f,4.8f,j%3==0?Dye(0x9f8b74):Dye(0xe2cc9b),6);
            }
            Vector3 hat=head+new Vector3(0,8,0);
            Vector3 normal=new Vector3(-.047f+.06f*gust,.99f,.015f).normalized;
            Vector3 apex=hat+normal*25;
            Pipe(hat-normal,hat+normal,42,43,Leather,24);
            Pipe(hat+normal,apex,42.5f,5,Dye(0x674026),24);
            Pipe(hat+normal,hat+normal*3,42.6f,40.8f,Rim,24);
            Pipe(apex,apex+normal*3,6,4,Sash);
            for(int j=0;j<24;j++)
            {
                float a=j*PI/12;
                Vector3 off=Quaternion.FromToRotation(Vector3.up,normal)*new Vector3(Cos(a),0,Sin(a));
                Pipe(hat+normal+off*43,apex+off*5,.48f,.26f,Brass,4);
                if(j%5!=1)Pipe(hat+normal*3+off*39,hat+normal*4+off*39,2.6f,1.1f,Cream,5);
            }
            // Two wind-driven silk tails, tapered and twisting about the neck.
            for(int j=0;j<2;j++)
            {
                Vector3 prev=default, prev2=default;
                for(int i=0;i<=15;i++)
                {
                    float s=i/15f;
                    float spin=t*5.4f-s*6.7f;
                    Vector3 p=shoulder+new Vector3(-12-s*(43+wind*44-j*12),12+s*(-37+wind*21+j*13)+s*Sin(spin+j)*8, (j*2-1)*17+5*Sin(spin));
                    Vector3 q=p+new Vector3(0,Lerp(12-j*4,3,s)*(.8f+.24f*Cos(spin)),3*Sin(spin));
                    if(i>0) Panel(prev,prev2,q,p,j==1?Sash:Silk);
                    prev=p;prev2=q;
                }
            }
            _body.Clear();
            _body.SetVertices(_verts);
            _body.SetColors(_colors);
            _body.SetTriangles(_indices,0,false);
            _body.SetNormals(_normals);
            _body.bounds = new Bounds(Vector3.up*82,new Vector3(410,270,175));
            Light = _rig.TransformPoint(lamp);
            _ink.SetVector("_Lamp",new Vector4(Light.x,Light.y,Light.z,1+.05f*Sin(t*11)));
            _ink.SetVector("_Mood",new Vector4(gust,salute,0,0));
        }
    }
}
