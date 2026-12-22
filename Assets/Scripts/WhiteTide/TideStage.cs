using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static CardGame.WhiteTide.TideParticles;

namespace CardGame.WhiteTide
{
    // Orthographic ink stage. Layers, projection and walking effects all share the same pixel space.
    internal abstract class TideStage
    {
        private readonly Transform _root;
        private readonly List<Object> _owned = new();
        private readonly Camera _camera;
        private readonly bool _preview;
        private readonly Mesh _plane;
        protected readonly Texture2D _field;
        protected Vector2 _centre;
        private float _size=540;
        protected float _t;
        protected TideWalker _player;
        protected TideParticles _near;
        private readonly StepMark[] _steps = new StepMark[14];
        private int _step;
        internal bool Step => _player.Step;
        internal Vector2 At(Vector2 world) => (world-_centre)*(540/_size);
        internal Vector2 ToWorld(Vector2 screen) => screen*(_size/540)+_centre;

        private struct StepMark { internal Vector2 Spot; internal float Time; }
        protected TideStage(Transform parent,Camera camera,string name,bool preview=false)
        {
            _camera = camera;
            _root = new GameObject(name).transform;
            _preview=preview;
            if(preview)
            {
                _root.gameObject.hideFlags=HideFlags.HideAndDontSave;
                if(_root.gameObject.scene!=parent.gameObject.scene)
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(_root.gameObject,parent.gameObject.scene);
            }
            else _root.SetParent(parent, false);
            _field = Noise();
            _plane = Own(new Mesh { name="画幅" });
            _plane.vertices=new[]{new Vector3(-.5f,-.5f),new Vector3(.5f,-.5f),
                new Vector3(.5f,.5f),new Vector3(-.5f,.5f)};
            _plane.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            _plane.triangles=new[]{0,2,1,0,3,2};
            _plane.UploadMeshData(true);
        }

        protected void AddWalker(Shader shader,Material dust)
        {
            Material ink = Own(new Material(shader) {name="蓑衣与斗笠"});
            Mesh body = Layer("执灯人",0,9,ink,out var rig);
            _player = new TideWalker(rig,body,ink);
            _near = new TideParticles(Layer("飞雪与流火",-170,10,dust,out _));
        }

        protected T Own<T>(T obj) where T : Object
        {
            obj.hideFlags = HideFlags.DontSave;
            _owned.Add(obj);
            return obj;
        }

        private Texture2D Noise()
        {
            const int n=128;
            Texture2D tex=Own(new Texture2D(n,n,TextureFormat.R8,true,true)
            {
                name="河雾", filterMode=FilterMode.Bilinear, wrapMode=TextureWrapMode.Repeat
            });
            byte[] grid=new byte[32*32], pixels=new byte[n*n];
            new System.Random(129).NextBytes(grid);
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                int a=x/4,b=y/4*32,c=(a+1)%32,d=(b+32)%1024;
                float u=SmoothStep(0,1,(x%4)*.25f), v=SmoothStep(0,1,(y%4)*.25f);
                pixels[y*n+x]=(byte)Lerp(Lerp(grid[b+a],grid[b+c],u),Lerp(grid[d+a],grid[d+c],u),v);
            }
            tex.SetPixelData(pixels,0);
            tex.Apply(true,true);
            return tex;
        }

        protected Mesh Layer(string name, float z, int order, Material mat, out Transform pose, bool plane=false)
        {
            var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            if(_preview)go.hideFlags=HideFlags.HideAndDontSave;
            pose=go.transform;
            pose.SetParent(_root,false);
            pose.localPosition=Vector3.forward*z;
            Mesh mesh=plane ? _plane : Own(new Mesh{name=name});
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;
            renderer.sortingOrder=order;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return mesh;
        }

        internal void Dispose()
        {
            if(_root) Release(_root.gameObject);
            foreach(Object item in _owned) if(item) Release(item);
            _owned.Clear();
        }

        private void Release(Object obj)
        {
            if(_preview) Object.DestroyImmediate(obj);
            else Object.Destroy(obj);
        }

        internal static float Ease(float a,float b,float x) => SmoothStep(0,1,InverseLerp(a,b,x));
        protected static float Damp(float speed,float dt) => 1-Exp(-speed*dt);

        protected void Follow(Vector2 goal,float size,float dt,Vector2 vibration=default,bool clampToPicture=false)
        {
            _size=Lerp(_size,size,Damp(4.5f,dt));
            _centre=Vector2.Lerp(_centre,goal,Damp(5.3f,dt));
            if(clampToPicture)
            {
                Vector2 limit=new Vector2(16f/9,1)*Max(0,539-_size);
                _centre=Vector2.Min(limit,Vector2.Max(-limit,_centre));
            }
            if(!_preview)
            {
                _camera.orthographicSize=_size*Max(1,16f/(9*_camera.aspect));
                _camera.transform.position=new Vector3(_centre.x+vibration.x,_centre.y+vibration.y,-1500);
            }
        }

        protected void ClearFootprints() => System.Array.Clear(_steps,0,_steps.Length);

        protected void PlayerGlow(Material ground,Vector2 foot,float gale,bool travelling,Vector2 destination,
            TideParticles behind=null)
        {
            Vector2 light = _player.Light;
            ground.SetVector("_Foot",new Vector4(light.x,light.y-33,foot.x,foot.y));
            var fire=behind!=null && _player.Light.z>24 ? behind : _near;
            fire.Fire(light,.61f,_t,.83f+Sin(_t*9)*.08f,Gold,gale*31);
            if(_player.Step)
            {
                _steps[_step%_steps.Length]=new StepMark{Spot=foot+Vector2.right*(13*_player.Look),Time=_t};
                _step++;
            }
            for(int i=0;i<_steps.Length;i++)
            {
                var s=_steps[i];
                float age=_t-s.Time;
                if(s.Time<=0||age>=2)continue;
                _near.Dot(s.Spot,10,3,Color.black,.7f*(1-age*.5f),4);
                for(int j=0;j<6 && age<.44f;j++)
                {
                    Vector2 p=s.Spot+new Vector2((j-3)*age*37,(j+2)*19*age-301*age*age);
                    _near.Dot(p,2.1f,1.9f,Snow,Max(0,.63f-1.52f*age),1);
                }
            }
            if(travelling)
            {
                Vector2 spot=destination;
                float wave=Repeat(_t*1.5f,1);
                _near.Loop(spot,19+30*wave,5+10*wave,Gold,1-wave,1.6f,32);
                _near.Star(spot,13,.84f,Gold,0);
            }
        }
    }
}
