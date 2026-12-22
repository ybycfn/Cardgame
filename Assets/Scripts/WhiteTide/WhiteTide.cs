using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;
using Cue = CardGame.WhiteTide.TideCue;

namespace CardGame.WhiteTide
{
    /// <summary>独立试玩，进入本场景即开局。回合与镜头共用场景内的时钟，无需改动 Time.timeScale。</summary>
    [DisallowMultipleComponent]
#if UNITY_EDITOR
    [ExecuteAlways]
#endif
    public sealed partial class WhiteTide : MonoBehaviour
    {
        [Header("雪夜渡口")]
        [SerializeField] internal Camera stage;
        [SerializeField] internal Texture2D river, pier, ferry, plum, beacon;
        [Header("渡客与兽牌")]
        [SerializeField] internal Texture2D travelers, beasts, ferryman;
        [Header("舞台材质")]
        [SerializeField] internal Shader paint, ink, spark, celestial;
        [Header("试玩设置")]
        [SerializeField, Range(0,3)] private int startingRoute;
        [SerializeField] private bool reduceMotion;
        [SerializeField] private bool mute;

        internal enum Act { Walk, Story, Arrange, Warning, Surge, LastName, Departure, End }
        internal enum Hit
        {
            None, Guide, Sound, Motion, Quit, TideChart, Route, Resume, Retry, Back, Wick, Store, Undo, Reset, Bell,
            Decline, Rescue, Next, Skip, Hide, Continue, LampA, LampB, LampC,
            Card1, Card2, Card3, Card4, Consume
        }
        internal TideRun Run { get; private set; }
        internal Vector2 Foot { get; private set; }
        internal Vector2 Speed { get; private set; }
        internal Vector2 Destination { get; private set; }
        internal int Facing { get; private set; }
        internal bool Travelling { get; private set; }
        internal int FocusLamp { get; private set; }=-1;
        internal bool Speaking => Mode==Act.Story;
        internal bool Tactics => Mode==Act.Arrange||Mode==Act.Warning;
        internal bool AtBell => Mode==Act.Surge;
        internal bool Finale => Mode>=Act.LastName;
        internal bool Departed => Mode>=Act.Departure;
        internal bool Reduced => reduceMotion;
        internal Act Mode { get; private set; }
        internal int Visitor { get; private set; }=-1;
        internal int Selected { get; private set; }=-1;
        internal Vector2 Pointer { get; private set; }=new(-2000,-2000);
        internal Hit Hover { get; private set; }
        internal bool Chart { get; private set; }
        internal bool Guide { get; private set; }
        internal bool Muted => mute;
        internal bool Hidden { get; private set; }
        internal float TimeNow { get; private set; }
        internal float Age => TimeNow-_began;
        internal float ToastAge => TimeNow-_toasted;
        internal string Toast { get; private set; }
        internal bool Dragging { get; private set; }
        internal TideRun.Result Last { get; private set; }
        internal int Near { get; private set; }=-1;
        internal int Outgoing { get; private set; }=-1;
        internal bool Struck { get; private set; }
        internal static Vector2 Slot(int i) => new((i-1.5f)*226,-376);

        private int _walkingTo=-1, _held=-1, _prevCard=-1;
        private Vector2 _press;
        private float _began, _toasted=-50;
        private TideWorld _world;
        private TideHud _hud;
        private readonly Rect[] _buttons=new Rect[(int)Hit.Consume+1];
        private readonly Hit[] _order=new Hit[50];
        private int _buttonCount;
        private bool _touch;

#if UNITY_EDITOR
        [System.NonSerialized] private TideWorld _preview;

        private void OnEnable()
        {
            if(Application.isPlaying)return;
            UnityEditor.EditorApplication.update+=ShowScenePreview;
            UnityEditor.EditorApplication.playModeStateChanged+=PreviewPlayState;
        }

        private void PreviewPlayState(UnityEditor.PlayModeStateChange state)
        {
            if(state==UnityEditor.PlayModeStateChange.ExitingEditMode)ClearScenePreview();
            if(state==UnityEditor.PlayModeStateChange.EnteredEditMode)ShowScenePreview();
        }

        private void OnDisable()
        {
            UnityEditor.EditorApplication.update-=ShowScenePreview;
            UnityEditor.EditorApplication.playModeStateChanged-=PreviewPlayState;
            ClearScenePreview();
        }

        private void ClearScenePreview()
        {
            _preview?.Dispose();
            _preview=null;
        }

        private void ShowScenePreview()
        {
            if(this&&!gameObject.scene.isLoaded&&isActiveAndEnabled)return;
            UnityEditor.EditorApplication.update-=ShowScenePreview;
            if(!this||!isActiveAndEnabled||_preview!=null||
               UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode||
               UnityEditor.BuildPipeline.isBuildingPlayer||!stage||!paint||!spark||!ink||!celestial||
               !river||!ferry||!pier||!beacon||!plum)return;
            Run=new TideRun(startingRoute);
            Foot=new Vector2(262,-294);
            Facing=-1;
            _preview=new TideWorld(this,true);
            _preview.Animate(6.9f,.016f);
            UnityEditor.SceneView.RepaintAll();
        }
#endif

        private void Start()
        {
            if(!Application.isPlaying)return;
            _world=new TideWorld(this);
            _hud=new TideHud(this,_world);
            BuildAudio();
            Begin(startingRoute);
        }

        private void Begin(int route)
        {
            Run=new TideRun(route);
            Foot=new Vector2(262,-294);
            Destination=Foot;
            Speed=Vector2.zero;
            Facing=-1;
            Travelling=Struck=Guide=Chart=Hidden=false;
            Selected=Near=FocusLamp=Visitor=Outgoing=_walkingTo=-1;
            Last=default;
            Switch(Act.Walk);
            _world.Reset();
            Play(Cue.Welcome);
        }

        private void OnDestroy()
        {
            _world?.Dispose();
            _hud?.Dispose();
            DisposeAudio();
        }

        private void Switch(Act state)
        {
            Mode=state;
            _began=TimeNow;
            _toasted=-50;
            _held=-1;
            Dragging=false;
            _buttonCount=0;
        }

        private void Hint(string tip,bool error=false)
        {
            Toast=tip;
            _toasted=TimeNow;
            if(error)Play(Cue.Error);
        }

        private void Update()
        {
            if(!Application.isPlaying||_world==null)return;
            float dt=TideControls.Delta;
            ReadInput(dt);
            if(!Guide&&!Chart)
            {
                TimeNow+=dt;
                Sequence(dt);
                _world.Animate(TimeNow,dt);
                if(_world.Step)Play(Cue.Step,0,Foot.x/1200);
            }
            _buttonCount=0;
            _hud.Draw();
            Mix(dt);
        }

        internal void Register(Hit button,Vector2 center, float w,float h)
        {
            _buttons[(int)button]=new Rect(center-new Vector2(w,h)*.5f,new Vector2(w,h));
            _order[_buttonCount++]=button;
        }

        private Hit Pick()
        {
            for(int i=_buttonCount-1;i>=0;i--)
            {
                var id=_order[i];
                if(_buttons[(int)id].Contains(Pointer))return id;
            }
            if(Guide||Hidden||Chart||Mode!=Act.Walk&&Mode!=Act.Arrange)return Hit.None;
            for(int i=0;i<3;i++)
            {
                Vector2 offset=Pointer-_world.At(TideWorld.Lamp(i));
                if(Abs(offset.x)<(Tactics?204:106)&&offset.y>=-151&&offset.y<(Tactics?268:216))
                    return Hit.LampA+i;
            }
            return Hit.None;
        }

        private static bool Number(Keyboard k,int i) => k!=null&&k[Key.Digit1+i].wasPressedThisFrame;

        private void ReadInput(float dt)
        {
            Pointer=TideControls.ReadPointer(ref _touch,Pointer,out bool down,out bool up,out bool right);
            Keyboard k=Keyboard.current;
            Hover=Pick();
            int lamp=Hover>=Hit.LampA&&Hover<=Hit.LampC ? Hover-Hit.LampA : -1;
            int card=Hover>=Hit.Card1&&Hover<=Hit.Card4 ? Hover-Hit.Card1 : -1;
            bool close=k!=null&&k.escapeKey.wasPressedThisFrame;
            bool ok=k!=null&&(k.spaceKey.wasPressedThisFrame||k.enterKey.wasPressedThisFrame);
            Hit clicked=down ? Hover : Hit.None;
            if(k!=null&&k.mKey.wasPressedThisFrame||clicked==Hit.Sound) {mute=!mute;Play(Cue.Page);return;}
            if(clicked==Hit.Motion) {reduceMotion=!reduceMotion; Play(Cue.Page);return;}
            bool chart=k!=null&&k.qKey.wasPressedThisFrame;
            if(Chart)
            {
                if(close||ok||chart||right||clicked==Hit.Back){Chart=false;Play(Cue.Page);}
                else if(Mode==Act.Walk&&Run.Met==0&&(clicked==Hit.Route||k!=null&&k.rKey.wasPressedThisFrame))
                {
                    Run=new TideRun((Run.Route+1)%TideRun.RouteCount);
                    Play(Cue.Give,Run.Route);
                }
                return;
            }
            if(Guide)
            {
                if(clicked==Hit.Quit&&!Application.isEditor){Application.Quit();return;}
                if(clicked==Hit.Retry) {Begin(Run.Route);return;}
                if(close||clicked==Hit.Resume||k!=null&&k.f1Key.wasPressedThisFrame)
                {
                    Guide=false;
                    Play(Cue.Page);
                }
                return;
            }

            if(Hidden)
            {
                if(close||down||ok||k!=null&&k.hKey.wasPressedThisFrame)Hidden=false;
                return;
            }
            if(k!=null&&k.hKey.wasPressedThisFrame||clicked==Hit.Hide)
            {
                Hidden=true;
                _held=-1;
                Dragging=false;
                return;
            }
            if(k!=null&&k.f1Key.wasPressedThisFrame||clicked==Hit.Guide||
                close&&(Mode==Act.Walk||Mode==Act.Arrange&&Selected<0||Mode==Act.End))
            {
                Guide=true;
                Dragging=false;
                _held=-1;
                Play(Cue.Page);
                return;
            }
            if(Abs(Pointer.x)>960 || Abs(Pointer.y)>540)down=false;

            if((chart||clicked==Hit.TideChart)&&(Mode==Act.Walk||Mode==Act.Story||Mode==Act.Arrange))
            {
                _held=Selected=-1;
                Dragging=false;
                if(Mode==Act.Walk)
                {
                    _walkingTo=TideRun.Lamps;
                    Destination=new Vector2(-168,-250);
                    Travelling=true;
                }
                else {Chart=true;Play(Cue.Page);}
                return;
            }
            if(Mode==Act.Walk)
            {
                if(down)
                {
                    if(lamp>=0) Go(lamp);
                    else if(clicked==Hit.None)
                    {
                        Vector2 dest=_world.ToWorld(Pointer);
                        if(dest.y< -132 && dest.y> -404)
                        {
                            _walkingTo=-1;
                            Destination=ClampPier(dest);
                            Travelling=true;
                        }
                    }
                }
                if(k!=null&&(k.eKey.wasPressedThisFrame||ok))
                {
                    int aim=Near>=0&&Run.Choice(Near)==TideRun.Promise.Unknown ? Near : Nearest(true);
                    if(aim>=0)Go(aim);
                }
                if(right)Travelling=false;
                Walk(dt,k);
                Near=Nearest(false);
                if(Near>=0 && Abs(Foot.x-TideWorld.Lamp(Near).x)>202) Near=-1;
                FocusLamp=lamp>=0 ? lamp : Travelling&&_walkingTo>=0 ? _walkingTo : Near;
                return;
            }
            if(Mode==Act.Story)
            {
                if(close||right||clicked==Hit.Back){Switch(Act.Walk);return;}
                if(Age<.13f)return;
                if(Number(k,0)||clicked==Hit.Wick)Promise(TideRun.Promise.Wick);
                else if(Number(k,1)||clicked==Hit.Store)Promise(TideRun.Promise.Reserve);
                return;
            }
            if(Mode==Act.Arrange)
            {
                FocusLamp=lamp;
                if(close||right)
                {
                    if(right&&card>=0&&Run.Station(card)>=0)Assign(card,-1);
                    else if(right&&lamp>=0&&Selected<0&&Run.Occupants(lamp)!=0)
                    {
                        for(int j=3;j>=0;j--)if(Run.Station(j)==lamp){Assign(j,-1);break;}
                    }
                    Selected=_held=-1;
                    Dragging=false;
                    return;
                }
                if(down&&card>=0)
                {
                    _held=card;
                    _press=Pointer;
                    _prevCard=Selected;
                    Selected=card;
                    Play(Cue.Page,card);
                }
                if(_held>=0&&(Pointer-_press).sqrMagnitude>121) Dragging=true;
                if(up&&_held>=0)
                {
                    bool drag=Dragging;
                    Dragging=false;
                    int held=_held;
                    _held=-1;
                    if(drag)
                    {
                        if(lamp>=0)Assign(held,lamp);
                        else if(Pointer.y< -234 && Run.Station(held)>=0)Assign(held,-1);
                        else Selected=-1;
                    }
                    else if(_prevCard==held)Selected=-1;
                    return;
                }
                if(_held>=0)return;
                for(int i=0;i<4;i++) if(Number(k,i))
                {
                    Selected=Selected==i ? -1 : i;
                    Play(Cue.Page,i);
                    return;
                }
                int aim=down ? lamp : -1;
                if(k!=null)
                {
                    if(k.aKey.wasPressedThisFrame)aim=0;
                    if(k.sKey.wasPressedThisFrame)aim=1;
                    if(k.dKey.wasPressedThisFrame)aim=2;
                    if(k.backspaceKey.wasPressedThisFrame&&Selected>=0){Assign(Selected,-1);return;}
                }
                if(aim>=0)
                {
                    if(Selected>=0)Assign(Selected,aim);
                    else if(!Run.Lost(aim))
                    {
                        Run.Prioritize(aim);
                        Play(Cue.Page);
                        Hint(Run.Priority==aim ? "手炉将优先照看"+TideRun.Names[aim] : "手炉将先补最小的缺口");
                    }
                }
                else if(clicked==Hit.Undo||k!=null&&k.zKey.wasPressedThisFrame)
                {
                    if(Run.CanUndo){Run.Undo();Play(Cue.Undo);}
                    Selected=-1;
                }
                else if(clicked==Hit.Reset||k!=null&&k.rKey.wasPressedThisFrame)
                {
                    if(Run.HasFormation){Run.Clear();Play(Cue.Undo);}
                    Selected=-1;
                }
                else if((ok||clicked==Hit.Bell)&&Age>.24f)
                {
                    Selected=-1;
                    if(Run.AtRisk!=0){Switch(Act.Warning);Play(Cue.Error);}
                    else Ring();
                }
                else if(down)Selected=-1;
                return;
            }
            if(Mode==Act.Warning)
            {
                if(close||right||clicked==Hit.Back){ Switch(Act.Arrange);return; }
                if(Age>.25f&&(clicked==Hit.Bell||k!=null&&k.enterKey.wasPressedThisFrame))Ring();
                return;
            }
            if(Mode==Act.LastName&&Age>.28f)
            {
                if(Number(k,0)||clicked==Hit.Rescue)
                {
                    if(Run.BringFerryman())
                    {
                        _world.Seal();
                        Play(Cue.Last);
                        Depart();
                    }
                }
                else if(Number(k,1)||clicked==Hit.Decline)Depart();
                return;
            }
            if(Mode==Act.End&&Age>.24f)
            {
                if(clicked==Hit.Retry||k!=null&&k.rKey.wasPressedThisFrame)Begin(Run.Route);
                else if(clicked==Hit.Next||ok)Begin((Run.Route+1)%TideRun.RouteCount);
            }
            if((AtBell||Mode==Act.Departure)&&Age>.75f&&(ok||clicked==Hit.Skip))
            {
                _began=TimeNow-9;
                _world.Skip();
            }
        }

        private int Nearest(bool unseen)
        {
            int result=-1;
            float best=float.MaxValue;
            for(int i=0;i<3;i++)
            {
                if(unseen&&Run.Choice(i)!=TideRun.Promise.Unknown)continue;
                float d=Abs(Foot.x-TideWorld.Lamp(i).x);
                if(d<best){best=d;result=i;}
            }
            return result;
        }

        private void Go(int i)
        {
            if(Run.Choice(i)!=TideRun.Promise.Unknown)
            {
                Hint(TideRun.Names[i]+(Run.Choice(i)==TideRun.Promise.Wick ? "已系灯芯，每潮多一火" : "的两点余温已收入手炉"));
                return;
            }
            Travelling=true;
            _walkingTo=i;
            Destination=TideWorld.Approach(i);
        }

        private static Vector2 ClampPier(Vector2 p) => new(Clamp(p.x,-864,864),Clamp(p.y,-338,-238));

        private void Walk(float dt,Keyboard k)
        {
            Vector2 d=TideControls.Direction(k,out bool run);
            if(d!=Vector2.zero)Travelling=false;
            if(Travelling)
            {
                d=Destination-Foot;
                if(d.sqrMagnitude<TideControls.Arrival*TideControls.Arrival)
                {
                    Foot=Destination;
                    Speed=Vector2.zero;
                    Travelling=false;
                    if(_walkingTo==TideRun.Lamps)
                    {
                        Facing=-1;
                        _walkingTo=-1;
                        Chart=true;
                        Play(Cue.Welcome);
                    }
                    else if(_walkingTo>=0)
                    {
                        Visitor=_walkingTo;
                        Facing=Visitor==0 ? -1 : 1;
                        Switch(Act.Story);
                        Play(Cue.Welcome,Visitor+1);
                    }
                    return;
                }
            }
            Speed=TideControls.Drive(Speed,d,Travelling,run,dt);
            Vector2 p=ClampPier(Foot+Speed*dt);
            if(dt>.00001f)Speed=(p-Foot)/dt;
            Foot=p;
            Facing=TideControls.Face(Facing,Speed.x);
        }

        private void Promise(TideRun.Promise how)
        {
            if(!Run.Meet(Visitor,how))return;
            _world.Pulse(Visitor);
            Play(Cue.Give,Visitor,(Visitor-1)*.4f);
            Switch(Run.Ready ? Act.Arrange : Act.Walk);
            FocusLamp=-1;
            if(!Run.Ready)
                Hint(how==TideRun.Promise.Wick ? TideRun.Names[Visitor]+"的灯芯亮了，每潮多一火" : "手炉收入两点余温");
        }

        private void Assign(int card,int lamp)
        {
            switch(Run.CanSend(card,lamp))
            {
                case TideRun.Placement.Closed: Hint("这盏灯已熄灭",true);return;
                case TideRun.Placement.OldPair: Hint("它们已合守过。换一对兽牌吧。",true);return;
                case TideRun.Placement.AlreadyFused: Hint("一潮只能合守一盏灯",true);return;
                case TideRun.Placement.Full: Hint("这盏灯已有两只守兽",true);return;
            }
            if(Run.Send(card,lamp))
            {
                _toasted=-50;
                if(lamp<0)Play(Cue.Undo);
                else
                {
                    bool pair=TideRun.IsPair(Run.Occupants(lamp));
                    _world.Send(Slot(card),lamp,card==TideRun.Falcon);
                    _world.Pulse(lamp,pair);
                    Play(pair ? Cue.Pair : Cue.Guard,card,(lamp-1)*.47f);
                }
            }
            Selected=-1;
        }

        private void Ring()
        {
            Struck=false;
            FocusLamp=-1;
            Switch(Act.Surge);
            Outgoing=Run.Wave;
            _world.Ring();
            Play(Cue.Bell,Outgoing);
        }

        private void Sequence(float dt)
        {
            if(Tactics||AtBell)
            {
                Vector2 aim=new(269,-261);
                Vector2 next=Vector2.MoveTowards(Foot,aim,dt*485);
                Speed=dt>.0001f ? (next-Foot)/dt : Vector2.zero;
                Foot=next;
                Facing=Abs(Speed.x)>.1f ? (Speed.x<0 ? -1:1) : -1;
            }
            if(AtBell)
            {
                if(!Struck&&Age>=1.12f)
                {
                    Last=Run.Ring();
                    Struck=true;
                    for(int i=0;i<3;i++)if(!Run.Lost(i)||(Last.LostMask&(1<<i))!=0)_world.Pulse(i);
                    Play(Cue.Break,Last.LostMask==0 ? 1 : 0);
                }
                if(Age>=3.67f)
                {
                    if(!Run.Finished)Switch(Act.Arrange);
                    else if(Run.CanRescue){Switch(Act.LastName);Play(Cue.Welcome,3);}
                    else Depart();
                }
            }
            else if(Mode==Act.Departure && Age>(Run.Ferryman?7.08f:4.64f))Switch(Act.End);
        }

        private void Depart()
        {
            Switch(Act.Departure);
            Play(Cue.Sail,Run.Remaining);
        }

        private void OnApplicationFocus(bool active)
        {
            if(active)return;
            Dragging=false;
            _held=-1;
        }

        partial void BuildAudio();
        partial void DisposeAudio();
        partial void Play(Cue kind,int note=0,float pan=0);
        partial void Mix(float dt);
    }
}
