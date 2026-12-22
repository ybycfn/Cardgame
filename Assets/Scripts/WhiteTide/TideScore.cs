using UnityEngine;
using Cue = CardGame.WhiteTide.TideCue;
using static UnityEngine.Mathf;

namespace CardGame.WhiteTide
{
    internal enum TideCue { Page, Step, Welcome, Give, Guard, Pair, Undo, Error, Bell, Break, Sail, Last }

    // One arrangement per host. The host owns the bus and decides when to fade or rest.
    internal sealed class TideScore
    {
        private const int Rate=24000, Voices=15;
        private enum Tone { Zither, Halo, Temple, River, Surf, Wood, Breath, Drop }
        private readonly AudioClip[] _clips=new AudioClip[8];
        private readonly AudioSource[] _voices=new AudioSource[Voices];
        private readonly float[] _level=new float[Voices];
        private AudioSource _wind,_surf;
        private int _voice,_beat;
        private float _beatTime,_volume;
        private readonly System.Random _noise=new(717);

        // Sparse phrases in D pentatonic. Empty beats leave space for the on-screen events.
        private static readonly int[] Notes={
            0,-1,7,12,  14,-1,12,7,   9,-1,-1,4,   2,-1,-1,-1,
            0,-1,4,7,   9,7,-1,4,     2,-1,4,-1,   7,-1,-1,-1,
            12,14,16,-1,19,-1,16,14, 12,-1,-1,9,   7,-1,4,-1,
            9,-1,7,4,   2,-1,0,-1,    7,-1,4,2,    0,-1,-1,-1
        };
        private static readonly int[] Bass={0,9,4,7,0,9,7,0};
        private static readonly int[] Scale={0,4,7,9};
        private static float Pitch(float semitones)=>Pow(2,semitones/12);

        internal bool Silent => _volume<=0;

        internal TideScore(Transform host,float initialVolume)
        {
            Bells(Tone.Zither,3.27f,293.665f,new[]{1f,2,3.005f,4.02f,5.01f,7.05f},
                new[]{.44f,.241f,.1f,.052f,.053f,.03f},.004f,1.49f);
            Bells(Tone.Halo,5.13f,146.832f,new[]{1f,1.003f,2,3.001f,4.008f},
                new[]{.36f,.26f,.156f,.083f,.053f},.42f,.54f);
            Bells(Tone.Temple,6.2f,146.832f,new[]{.5f,1f,1.004f,1.204f,1.5f,2.007f,2.57f,3.041f,4.1f,5.68f,8.2f},
                new[]{.22f,.19f,.16f,.084f,.089f,.123f,.063f,.052f,.03f,.03f,.015f},.006f,.52f);
            Bells(Tone.Drop,1.29f,587.33f,new[]{1f,2.01f,3.03f,5.1f},
                new[]{.44f,.18f,.08f,.033f},.006f,3.94f);
            Wash(Tone.River,8.43f);
            Wash(Tone.Surf,6.19f);
            Wash(Tone.Wood,.196f);
            Wash(Tone.Breath,.53f);

            var bus=new GameObject("渡曲 · 三声钟");
            bus.transform.SetParent(host,false);
            for(int i=0;i<Voices;i++)_voices[i]=Speaker(bus);
            _wind=Loop(bus,Tone.River,.88f);
            _surf=Loop(bus,Tone.Surf,.67f);
            _beatTime=1.74f;
            _volume=initialVolume;
        }

        private static AudioSource Speaker(GameObject parent)
        {
            AudioSource src=parent.AddComponent<AudioSource>();
            src.playOnAwake=false;
            src.spatialBlend=0;
            src.dopplerLevel=0;
            src.volume=0;
            return src;
        }

        private AudioSource Loop(GameObject parent,Tone tone,float pitch)
        {
            var source=Speaker(parent);
            source.loop=true;
            source.clip=_clips[(int)tone];
            source.pitch=pitch;
            source.Play();
            return source;
        }

        private void Upload(Tone tone,float[] samples)
        {
            var clip=AudioClip.Create(tone.ToString(),samples.Length,1,Rate,false);
            clip.hideFlags=HideFlags.DontSave;
            clip.SetData(samples,0);
            _clips[(int)tone]=clip;
        }

        private float Noise()=>(float)_noise.NextDouble()*2-1;

        // Sine recurrence and independent decay let high partials fade before the body of each note.
        private void Bells(Tone tone,float duration,float freq,float[] ratio,float[] gain,float attack,float fade)
        {
            float[] samples=new float[RoundToInt(Rate*duration)];
            for(int j=0;j<ratio.Length;j++)
            {
                double a=2*System.Math.PI*freq*ratio[j]/Rate;
                double step=2*System.Math.Cos(a),x=System.Math.Sin(a),y=0;
                double envelope=gain[j];
                double decay=System.Math.Exp(-(fade*(1+.168f*j+.063f*j*j))/Rate);
                for(int i=0;i<samples.Length;i++)
                {
                    samples[i]+=(float)(x*envelope);
                    double next=step*x-y;
                    y=x; x=next;
                    envelope*=decay;
                }
            }
            float noise=0;
            float impact=tone==Tone.Halo ? 0:tone==Tone.Temple?.21f:.14f;
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/(float)Rate;
                if(t<.071f)
                {
                    noise=Lerp(noise,Noise(),.63f);
                    samples[i]+=noise*impact*Exp(-94*t);
                }
                samples[i]*=SmoothStep(0,1,t/attack)*Clamp01((duration-t)*4.3f);
                if(tone==Tone.Zither&&i>2063)samples[i]+=samples[i-2063]*.116f;
            }
            Upload(tone,samples);
        }

        private void Wash(Tone tone,float duration)
        {
            int length=RoundToInt(Rate*duration);
            int extra=tone==Tone.Surf||tone==Tone.River ? Rate/2:0;
            var s=new float[length];
            float high=0,mid=0,low=0,hum=0;
            for(int i=0;i<length+extra;i++)
            {
                float t=i/(float)Rate;
                float white=Noise();
                high+=.49f*(white-high);
                mid+=.14f*(high-mid);
                low+=.041f*(mid-low);
                hum+=.009f*(low-hum);
                float q=low*1.08f+hum*2.42f+.19f*mid;
                if(tone==Tone.Wood)
                    q=(q+mid*.3f+Sin((157-t*122)*2*PI*t)*.41f)*SmoothStep(0,1,t*368)*Exp(-32*t);
                if(tone==Tone.Breath)
                    q=(mid*.72f+high*.15f+low+hum)*Sin(PI*Pow(t/duration,.69f));
                if(tone==Tone.Surf)
                    q=(q+.41f*mid+.05f*white)*(.78f+.18f*Sin(t*4.32f));
                if(tone==Tone.River)
                    q=(q+.13f*mid+.14f*high)*(.74f+.14f*Sin(t*1.7f)+.11f*Cos(t*3.61f));
                if(i<length)s[i]=Clamp(q,-.98f,.98f);
                else s[i-length]=Lerp(q,s[i-length],(i-length)/(float)extra);
            }
            Upload(tone,s);
        }

        private void Strike(Tone tone,float pitch,float gain,float pan=0,float delay=0)
        {
            // Leave the bell and sustained bass out of the fast pool of UI/step voices.
            int slot=tone==Tone.Temple?Voices-1:tone==Tone.Halo?Voices-2:_voice++%(Voices-2);
            var source=_voices[slot];
            source.Stop();
            source.clip=_clips[(int)tone];
            source.volume=(_level[slot]=gain)*_volume;
            source.pitch=Pitch(pitch);
            source.panStereo=pan;
            if(delay>0)source.PlayDelayed(delay);else source.Play();
        }

        internal void Play(Cue kind,int note=0,float pan=0)
        {
            if(_wind==null)return;
            int key=Scale[note%4];
            switch(kind)
            {
                case Cue.Page: Strike(Tone.Drop,key,.111f,pan);break;
                case Cue.Step: Strike(Tone.Wood,Noise()*2-3,.184f,pan);break;
                case Cue.Welcome:
                    Strike(Tone.Zither,key,.24f,-.28f);
                    Strike(Tone.Zither,key+7,.18f,.32f,.142f);break;
                case Cue.Give:
                    Strike(Tone.Zither,key+12,.29f,pan);
                    Strike(Tone.Drop,key+7,.144f,pan,.21f);break;
                case Cue.Guard:
                    Strike(Tone.Breath,0,.31f,pan);
                    Strike(Tone.Zither,key,.26f,pan,.17f);break;
                case Cue.Pair:
                    Strike(Tone.Breath,-4,.43f,pan);
                    Strike(Tone.Zither,7,.22f,pan);
                    Strike(Tone.Drop,2,.192f,pan,.14f);
                    Strike(Tone.Drop,7,.215f,pan,.27f);
                    Strike(Tone.Drop,12,.27f,pan,.37f);
                    Strike(Tone.Zither,0,.24f,pan,.4f);break;
                case Cue.Error: Strike(Tone.Wood,-7,.31f);Strike(Tone.Zither,-12,.18f);break;
                case Cue.Undo: Strike(Tone.Breath,8,.25f);break;
                case Cue.Bell: Strike(Tone.Temple,note==2?-5:0,.59f);break;
                case Cue.Break:
                    Strike(Tone.Breath,-10,.41f);
                    Strike(Tone.Halo,note==0?-8:0,.32f);
                    if(note>0)Strike(Tone.Drop,7,.26f,0,.16f);break;
                case Cue.Sail:
                    Strike(Tone.Halo,note==3?7:0,.28f);
                    Strike(Tone.Zither,0,.27f,-.23f,.37f);
                    Strike(Tone.Zither,7,.21f,.4f,.64f);
                    Strike(Tone.Zither,note==3?12:2,.26f,.15f,.98f);break;
                case Cue.Last:
                    Strike(Tone.Temple,7,.34f);
                    Strike(Tone.Drop,12,.18f,.27f,.228f);break;
            }
        }

        internal void Mix(float dt, float time, float volume, float storm=0, bool rest=false,
            bool speaking=false, bool tactics=false, bool finale=false, bool atBell=false,
            float wind=1, float fadeSpeed=6)
        {
            _volume=MoveTowards(_volume,volume,dt*fadeSpeed);
            _wind.volume=_volume*wind*(.145f+.035f*Sin(time*.61f));
            _surf.volume=_volume*(.047f+storm*.56f);
            for(int i=0;i<Voices;i++)_voices[i].volume=_level[i]*_volume;
            if(rest||(_beatTime-=dt)>0)return;
            _beatTime+=tactics?.53f:finale?.78f:.712f;
            float gain=atBell?.12f:speaking?.48f:.82f;
            if(_beat%8==0&&!atBell)Strike(Tone.Halo,Bass[_beat/8]-12,gain*.18f,-.13f);
            int key=Notes[_beat];
            if(key>=0)
            {
                float pan=.29f*Sin(_beat*1.62f);
                Strike(Tone.Zither,key-12,gain*(_beat%4==0?.204f:.14f),pan);
                if(_beat%4==0)Strike(Tone.Zither,key,gain*.086f,-pan,.31f);
            }
            _beat=(_beat+1)%Notes.Length;
        }

        internal void Suspend()
        {
            _wind.Pause();
            _surf.Pause();
            foreach(var src in _voices)src.Stop();
        }

        internal void Resume()
        {
            _wind.UnPause();
            _surf.UnPause();
        }

        internal void Dispose()
        {
            if(_wind)Object.Destroy(_wind.gameObject);
            foreach(var clip in _clips)if(clip)Object.Destroy(clip);
        }
    }
}
