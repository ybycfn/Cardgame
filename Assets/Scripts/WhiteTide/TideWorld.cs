using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static CardGame.WhiteTide.TideParticles;

namespace CardGame.WhiteTide
{
    internal sealed class TideWorld : TideStage
    {
        internal const float Spacing = 548;
        internal static Vector2 Lamp(int i) => new((i - 1)*Spacing, -94);
        internal static Vector2 Approach(int i) => new((i - 1)*Spacing + (i==0 ? 148 : -148), -280);

        private readonly Transform _river, _boat, _reflection, _branch;
        private readonly WhiteTide _game;
        private readonly List<Material> _paint = new();
        private readonly Material[] _housing = new Material[3];
        private readonly Material _deck;
        private readonly TideParticles _far, _surface;
        private readonly TideSurge _wave;
        private readonly TideSpirit _kun;
        private readonly float[] _glow = new float[3], _hover = new float[3], _fail = new float[3];
        private readonly float[] _flare = { -20, -20, -20 }, _fusion = { -20, -20, -20 };
        private readonly Trail[] _trails = new Trail[14];
        private int _trail;
        private float _drift, _boatX=-299, _lastGong=-15, _lastSeal=-15;
        private float _sea, _day, _cover;
        private static readonly int Weather = Shader.PropertyToID("_Weather");
        private static readonly int LampState = Shader.PropertyToID("_State");
        internal Vector2 BoatLight => (Vector2)_boat.position + new Vector2(150,16);
        internal Vector2 Ferry => At(_boat.position);
        internal float Storm => _sea;
        internal float Flash => _cover;
        private struct Trail
        {
            internal Vector2 From, To;
            internal bool Cold;
            internal float Time;
        }

        internal TideWorld(WhiteTide game,bool preview=false) : base(game.transform,game.stage,"雪渡 · 舞台",preview)
        {
            _game = game;
            _river = Sheet(game.river, "WT_SKY", "一川月色", 0,12,900,2112,1188,1, out _);
            var dust = Own(new Material(game.spark) {name="萤火",renderQueue=3000});
            _far = new TideParticles(Layer("远雪与天灯",800,2,dust, out _));
            Material skin=Own(new Material(game.celestial){name="星海"});
            skin.SetTexture("_NoiseTex",_field);
            Mesh kun=Layer("负灯之鲲",745,3,skin,out var spine);
            _kun=new TideSpirit(kun,spine,skin);
            _reflection = Sheet(game.ferry, "WT_MIRROR", "倒影", -299,-197,680,332,109,3,out _);
            _boat = Sheet(game.ferry, "WT_BOAT", "无名摆渡人", -299,-87,670,332,138,4,out _);
            _wave = new TideSurge(Layer("逆流",530,5,Paint("WT_WAVE",null),out _));
            _surface = new TideParticles(Layer("浪花",430,6,dust,out _));
            Sheet(game.pier, "WT_DECK", "残雪栈桥", 0,-380,343,2320,704,7,out _deck);
            for(int i=0;i<3;i++)
                Sheet(game.beacon,"WT_LIGHT",TideRun.Names[i]+"的灯",Lamp(i).x,Lamp(i).y,190,124,248,8,out _housing[i]);

            AddWalker(game.ink,dust);
            _branch = Sheet(game.plum, "WT_FRINGE", "寒梅", 724,411,-230,590,295,11,out _);
        }

        private Material Paint(string feature, Texture tex)
        {
            var m=Own(new Material(_game.paint){ name=feature });
            m.EnableKeyword(feature);
            if(tex) m.mainTexture=tex;
            m.SetTexture("_NoiseTex",_field);
            _paint.Add(m);
            return m;
        }

        private Transform Sheet(Texture tex,string style,string name,float x,float y,float z,float width,float height,int order,out Material material)
        {
            material=Paint(style,tex);
            Layer(name,z,order,material,out var pose,true);
            pose.localPosition = new Vector3(x,y,z);
            pose.localScale = new Vector3(width,height,1);
            return pose;
        }

        internal void Pulse(int lamp,bool fused=false)
        {
            _flare[lamp]=_t;
            if(fused) _fusion[lamp]=_t;
        }

        internal void Send(Vector2 from,int lamp,bool cold=false)
        {
            _trails[_trail++%_trails.Length] = new Trail{From=ToWorld(from),To=Lamp(lamp),Time=_t,Cold=cold};
        }

        internal void Ring() => _lastGong=_t;
        internal void Seal() => _lastSeal=_t;
        internal void Skip() => _lastGong=-15;
        internal void Reset()
        {
            _boatX=-299;
            _lastGong=_lastSeal=-15;
            _day=0;
            for(int i=0;i<3;i++)
            {
                _glow[i]=_hover[i]=_fail[i]=0;
                _flare[i]=_fusion[i]=-20;
            }
            ClearFootprints();
            System.Array.Clear(_trails,0,_trails.Length);
        }

        internal void Animate(float time,float dt)
        {
            TideRun run=_game.Run;
            _t=time;
            float elapsed = _t-_lastGong;
            float tide = Ease(0,.97f,elapsed)*(1-Ease(1.41f,3.63f,elapsed));
            float hit = Ease(.93f,1.11f,elapsed)*(1-Ease(1.11f,1.76f,elapsed));
            _sea=tide;
            _cover=hit*hit;
            _day=Lerp(_day, _game.Finale ? 1 : 0, Damp(1.2f,dt));
            _drift+=dt*(18+Sin(_t*.81f)*7+tide*215);
            float walk=_game.Foot.x;
            float talk=_game.Speaking ? 1 : 0;
            float board=_game.Tactics ? 1 : 0;

            Vector2 goal=new(walk*.124f,-6);
            if(talk>0) goal=new Vector2(Clamp(_game.Foot.x*.57f,-196,196),-91);
            if(board>0) goal=new Vector2(0,-103);
            if(_game.AtBell || _game.Finale) goal=new Vector2(0,-14);
            if(_game.AtBell) goal.y-=27*hit;
            float factor = _game.Reduced ? .24f : 1;
            Vector2 vibration=_game.Reduced?Vector2.zero:new Vector2(Sin(_t*84)*5,Cos(_t*53)*7)*hit;
            Follow(goal,540-factor*(talk*99+_day*14+tide*33),dt,vibration);
            _river.localPosition=new Vector3(_centre.x*.81f,_centre.y*.89f+7,900);
            _branch.localPosition=new Vector3(723+_centre.x*.48f+5*Sin(_t),420+_centre.y*.62f,-230);
            _branch.localRotation=Quaternion.Euler(0,0,.46f*Sin(_t*1.2f)+tide*1.5f);

            Vector4 weather = new(_t,tide,_day,_drift);
            for(int j=0;j<_paint.Count;j++) _paint[j].SetVector(Weather,weather);
            float lift=_game.Speaking||_game.Tactics ? .61f : .14f;
            _player.Animate(_t,dt,_game.Foot,_game.Speed,_game.Facing,tide,Max(hit,lift));
            PlayerGlow(_deck,_game.Foot,_sea,_game.Travelling,_game.Destination);
            _far.Winter(_t,_drift,tide,_day,false);
            _far.Wishes(_t,_drift,tide,_day);
            River(run,elapsed,tide,dt);
            for(int i=0;i<3;i++) Lantern(run,i,dt);
            _deck.SetVector("_Lamps",new Vector4(_glow[0],_glow[1],_glow[2],Spacing));
            _deck.SetVector("_Beam",new Vector4(0,tide,0,0));
            Sparks(run);
            _near.Winter(_t,_drift,tide,_day,true);
            _far.Flush();
            _surface.Flush();
            _near.Flush();
        }

        private void River(TideRun run,float elapsed,float tide,float dt)
        {
            float goalX=run.Wave==0 ? -315 : run.Wave==1 ? -275 : -227;
            if(_game.Finale && !_game.Departed) goalX=-201;
            if(_game.Departed)goalX=1440;
            _boatX=MoveTowards(_boatX,goalX,(_game.Departed?196:60)*dt);
            float x=_boatX+_centre.x*.36f+7*Sin(_t*.42f);
            float water=-143+_centre.y*.21f+Sin(_t*1.3f)*2.6f+tide*(30+11*Sin(_t*6.7f));
            _boat.localPosition=new Vector3(x,water+55,670);
            _boat.localRotation=Quaternion.Euler(0,0,Sin(_t*1.12f)*(.69f+2.9f*tide));
            _reflection.localPosition=new Vector3(x,water-54,680);
            _surface.Fire(BoatLight,.44f,_t,.64f,Gold,tide*31);
            _surface.Dot(new Vector2(x+42,water+25),89,31,Gold,.3f);
            for(int i=0;i<18;i++)
            {
                float p=Repeat(i*.142f+_t*(.26f+.05f*Sin(i)),1);
                _surface.Dot(new Vector2(x+Sin(i*63)*130-p*55,water-1-23*p),8+p*35,1.2f,Snow,.18f*Sin(p*PI));
            }
            _kun.Flight(run.Ferryman&&_game.Mode==WhiteTide.Act.Departure ? _game.Age : -1,_far,_surface);
            _wave.Draw(_surface,_t,elapsed,tide);
            if(elapsed>=0&&elapsed<2.5f)
            {
                float u=elapsed/2.5f;
                _near.Loop(_player.Light,1650*u,1050*u,Gold,.65f*(1-u),2.8f,140);
                _near.RingBurst(_player.Light,u*2,144,Gold,48);
            }
            float seal=_t-_lastSeal;
            if(seal>=0&&seal<2.5f)
            {
                _near.RingBurst(BoatLight,seal/1.6f,205,Gold,81);
                _near.Loop(BoatLight,760*seal,570*seal,Gold,Max(0,.6f-seal*.35f),2.7f,110);
            }
        }

        private void Lantern(TideRun run,int i,float dt)
        {
            Vector2 p=Lamp(i);
            bool lost=run.Lost(i);
            bool unlit=run.Choice(i)==TideRun.Promise.Unknown;
            bool focused=_game.FocusLamp==i;
            float target=unlit ? 0 : .68f;
            if(run.Ready && _game.Tactics)
                target=run.Failing(i)?.26f*run.Power(i)/run.Demand(i) : 1;
            if(lost)target=0;
            _glow[i]=Lerp(_glow[i],target,Damp(6.8f,dt));
            _hover[i]=Lerp(_hover[i],focused ? 1 : 0,Damp(10,dt));
            _fail[i]=Lerp(_fail[i],lost ? 1 : 0,Damp(3.8f,dt));

            float h=_hover[i];
            float flare=_t-_flare[i],fusion=_t-_fusion[i];
            float intensity=_glow[i];
            float bright=1-Ease(.045f,.71f,flare);
            _housing[i].SetVector(LampState,new Vector4(intensity,_fail[i],h,bright));
            Color shade=Color.Lerp(Blue,Gold,intensity*1.5f);
            Vector2 ground=p-Vector2.up*114;
            _surface.Dot(p,205,222,shade,(.18f+h*.24f+intensity*.43f)*(1-_fail[i]));
            _near.Dot(p,119,126,shade,(.19f+h*.16f+intensity*.08f)*(1-_fail[i]));
            _near.Fire(p,.94f,_t+.37f*i,intensity*.6f,Gold,9+_sea*72,true);
            if(!lost)
            {
                _near.Loop(ground,76+7*h,17+2*h,shade,.24f+h*.42f,1.4f);
                _near.Loop(ground,84+7*h,20+2*h,shade,h*.5f,1.3f);
                for(int k=0;k<4;k++)
                {
                    float a=_t*1.5f+k*PI*.5f;
                    Vector2 q=ground+new Vector2(84*Cos(a),19*Sin(a));
                    _near.Star(q,7+8*h,h*.76f+.12f,shade,a);
                }
            }
            _near.RingBurst(p,flare/.84f,113,lost?Blue:Gold,42);
            _near.RingBurst(p,fusion/.37f,165,Gold,54,true);
            _near.RingBurst(p,(fusion-.35f)/1.07f,236,Gold,80);
            if(fusion>.34f&&fusion<1)
            {
                _near.Star(p,285,Pow(1-(fusion-.34f)/.66f,3)*2,White,.061f);
                _near.Dot(p,444,25,Gold,(1-fusion)*1.5f);
            }
        }

        private static Vector2 Curve(Vector2 a, Vector2 b, float u,float height)
            => Vector2.Lerp(a,b,u)+Vector2.up*(4*u*(1-u)*height);

        private void Sparks(TideRun run)
        {
            for(int i=0;i<_trails.Length;i++)
            {
                var s=_trails[i];
                float u=(_t-s.Time)*2.55f;
                if(s.Time<=0||u>=1.78f)continue;
                Color tone=s.Cold ? Blue : Gold;
                Vector2 p=Curve(s.From,s.To,Min(1,u),104);
                for(int j=1;j<=31;j++)
                {
                    float v=u-j*.023f;
                    if(v<0||v>1)continue;
                    Vector2 q=Curve(s.From,s.To,v,104);
                    float a=1-j*.031f;
                    _near.Stroke(p,q,4*a,tone,a);
                    _near.Dot(q,15,16,tone,a*.42f);
                    _near.Dot(q+new Vector2(Sin(j*51),Cos(j*153))*(j*.86f),2,2,tone,a,1);
                    p=q;
                }
                _near.Star(Curve(s.From,s.To,Min(1,u),104),61,Clamp01((1.3f-u)*4),White,_t*6);
            }
            if(!_game.Tactics||!run.Ready)return;
            int f=run.Station(TideRun.Falcon);
            if(f<0)return;
            for(int i=0;i<3;i++)
            {
                if(Abs(i-f)!=1||run.Lost(i))continue;
                Vector2 prev=Lamp(f);
                for(int k=1;k<=60;k++)
                {
                    float u=k/60f;
                    Vector2 w=Curve(Lamp(f),Lamp(i),u,58);
                    _near.Stroke(prev,w,1.47f,Blue,.41f);
                    _near.Stroke(prev,w,5,Blue,.07f);
                    prev=w;
                }
                for(int k=0;k<4;k++)
                {
                    float u=Repeat(_t*.51f+k*.25f,1);
                    _near.Star(Curve(Lamp(f),Lamp(i),u,58),12,Sin(PI*u)*.85f,Snow,.4f);
                }
            }
        }
    }
}
