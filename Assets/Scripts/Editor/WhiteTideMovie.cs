using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEditor;
using Process = System.Diagnostics.Process;
using Game = CardGame.WhiteTide.WhiteTide;
using Run = CardGame.WhiteTide.TideRun;

public static class WhiteTideMovie
{
    const string Folder="Library/TideTools/";
    const int Fps = 30;
    static Dictionary<int,Action> commands = new();
    static Dictionary<int,string> stills=new();
    static float time;
    static int frames;
    static Game game;
    static int frame;
    static Keyboard keyboard;
    static Mouse mouse;
    static string label;
    static string report;
    static Process ffmpeg;
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    public static bool Running;

    public static string Record(bool shortTest)
    {
        if(Running)return "running";
        if(!Application.isPlaying||Screen.width!=1920||Screen.height!=1080)return "not 1080";
        keyboard=InputSystem.GetDevice("TideVirtualKeys") as Keyboard;
        mouse=InputSystem.GetDevice("TideVirtualMouse") as Mouse;
        if(keyboard==null||mouse==null)return "test controls not available";
        keyboard.MakeCurrent();mouse.MakeCurrent();
        InputSystem.EnableDevice(keyboard);InputSystem.EnableDevice(mouse);
        game=UnityEngine.Object.FindAnyObjectByType<Game>();
        game.GetType().GetMethod("Begin",Flags).Invoke(game,new object[]{0});
        Application.runInBackground=true;
        Application.targetFrameRate=-1;
        label=shortTest?"check":"story";
        report=Folder+label+".txt";
        File.WriteAllText(report,"capture "+DateTime.Now.ToString("s")+"\n");
        BuildTimeline(shortTest);
        frame=0;
        Running=true;
        InputSystem.onBeforeUpdate+=ActionStep;
        game.StartCoroutine(Film());
        return label+" frames "+frames+" fps "+Fps;
    }

    static void ActionStep()
    {
        if(InputState.currentUpdateType!=InputUpdateType.Dynamic)return;
        if(commands.TryGetValue(frame,out var call)){call();commands.Remove(frame);}
    }
    static void KeyAt(float t,Key k)
    {
        int f=Mathf.RoundToInt(t*Fps);
        commands[f]=()=>InputSystem.QueueStateEvent(keyboard,new KeyboardState(k));
        commands[f+3]=()=>InputSystem.QueueStateEvent(keyboard,new KeyboardState());
    }
    static void MouseAt(float t,float x,float y,int b=0)
    {
        int f=Mathf.RoundToInt(t*Fps);
        commands[f]=()=>InputSystem.QueueStateEvent(mouse,new MouseState{position=new Vector2(x,1080-y),buttons=(ushort)b});
    }
    static void Click(float t,float x,float y)
    {
        MouseAt(t-.22f,x,y);
        MouseAt(t,x,y,1);
        MouseAt(t+.11f,x,y);
        MouseAt(t+.26f,1480,145);
    }
    static void Still(float t,string name){stills[Mathf.RoundToInt(t*Fps)]=name;}
    static void Drag(int beast,int lantern,float seconds=1.34f)
    {
        Vector2 a=new(621+beast*226,911),b=new(412+lantern*548,524);
        MouseAt(time,a.x,a.y);
        MouseAt(time+.19f,a.x,a.y,1);
        for(int i=1;i<=18;i++)
        {
            float u=i/18f;
            Vector2 p=Vector2.Lerp(a,b,Mathf.SmoothStep(0,1,u));
            MouseAt(time+.19f+i/(float)Fps,p.x,p.y,1);
        }
        MouseAt(time+1,b.x,b.y);
        MouseAt(time+1.13f,1480,145);
        time+=seconds;
    }
    static void BuildTimeline(bool shortTest)
    {
        commands.Clear();stills.Clear();
        MouseAt(.1f,1480,145);
        Still(1.14f,"01-雪夜");
        Click(1.77f,658,619);
        Still(3.47f,"02-潮谱");
        KeyAt(5.16f,Key.Q);
        Click(5.8f,430,440);
        Still(7.72f,"03-阿禾");
        Click(10.42f,1065,759);
        KeyAt(11.58f,Key.E);
        Still(13.49f,"04-裴川");
        Click(15.54f,1065,759);
        KeyAt(16.69f,Key.E);
        Still(19.18f,"05-许婆婆");
        Click(21.39f,1065,759);
        Still(23.2f,"06-第一潮");
        time=24.15f;
        Drag(0,0);Drag(1,2);Drag(2,1);
        Still(time+.53f,"07-火力");
        time+=1.36f;
        KeyAt(time,Key.Space);
        Still(time+.93f,"08-潮起");
        Still(time+2.62f,"09-留名");
        time+=5.3f;
        Drag(1,0);Drag(2,2);Drag(0,1);Drag(3,1);
        Still(time+.11f,"10-合守");
        Still(time+1.41f,"11-相邻");
        time+=2.29f;
        KeyAt(time,Key.Space);
        time+=5.26f;
        Drag(2,0);Drag(0,2);Drag(3,1);Drag(1,1);
        Still(time+1.16f,"12-终潮");
        time+=2.15f;
        KeyAt(time,Key.Space);
        Still(time+5.1f,"13-摆渡人");
        time+=7.91f;
        Click(time,737,924);
        Still(time+3.69f,"14-鲲过月");
        Still(time+4.01f,"15-渡灯");
        Still(time+8.63f,"16-第四个名字");
        time+=10.88f;
        frames=shortTest?Fps*9:Mathf.RoundToInt(time*Fps);
    }

    static string State()
    {
        object Get(string n)=>game.GetType().GetProperty(n,Flags).GetValue(game);
        var r=(Run)Get("Run");
        return $"{frame} {Get("Mode")} {Get("Age")} chart={Get("Chart")} met={r.Met} wave={r.Wave} saved={r.Remaining} formed={r.Placed} ferryman={r.Ferryman}";
    }
    static IEnumerator Film()
    {
        string root=Path.GetFullPath(Folder);
        string ff=Path.Combine(root,"imageio_ffmpeg","binaries","ffmpeg-win-x86_64-v9.0.2.exe");
        var info=new System.Diagnostics.ProcessStartInfo(ff){
            Arguments="-hide_banner -loglevel error -y -f rawvideo -pix_fmt rgb24 -s 1920x1080 -r 30 -i pipe:0 -an -vf vflip -vcodec libx264 -threads 6 -crf 17 -preset veryfast -pix_fmt yuv420p -movflags +faststart "+label+".mp4",
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,WorkingDirectory=root
        };
        var texture=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false,false);
        var rgb=new byte[Screen.width*Screen.height*3];
        var audio=new FileStream(root+label+".f32",FileMode.Create,FileAccess.Write,FileShare.Read);
        var done=new WaitForEndOfFrame();
        int prev=Time.captureFramerate;
        Time.captureFramerate=Fps;
        bool render=AudioRenderer.Start();
        File.AppendAllText(report,"Audio: "+render+" "+AudioSettings.outputSampleRate+" "+AudioSettings.speakerMode+"\n");
        long total=0;
        try
        {
            ffmpeg=Process.Start(info);
            var stream=ffmpeg.StandardInput.BaseStream;
            for(frame=0;frame<frames;frame++)
            {
                yield return done;
                if(!game||Screen.width!=1920||Screen.height!=1080)break;
                texture.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
                texture.GetRawTextureData<byte>().CopyTo(rgb);
                stream.Write(rgb,0,rgb.Length);
                int count=AudioRenderer.GetSampleCountForCaptureFrame();
                if(render&&count>0)
                {
                    var data=new NativeArray<float>(count*2,Allocator.Temp);
                    if(AudioRenderer.Render(data))
                    {
                        var bytes=data.Reinterpret<byte>(4).ToArray();
                        audio.Write(bytes,0,bytes.Length);
                        total+=count;
                    }
                    data.Dispose();
                }
                if(stills.TryGetValue(frame,out var mark))
                {
                    File.WriteAllBytes(root+mark+".png",texture.EncodeToPNG());
                    File.AppendAllText(report,mark+" "+State()+"\n");
                }
                if(frame%60==0||frame<9) File.AppendAllText(report,$"{State()} audio={count} total={total} dt={Time.deltaTime} u={Time.unscaledDeltaTime}\n");
            }
        }
        finally
        {
            InputSystem.onBeforeUpdate-=ActionStep;
            Time.captureFramerate=prev;
            Application.targetFrameRate=60;
            if(render)AudioRenderer.Stop();
            audio.Dispose();
            UnityEngine.Object.Destroy(texture);
            if(ffmpeg!=null)
            {
                ffmpeg.StandardInput.Close();
                if(ffmpeg.WaitForExit(9000)) File.AppendAllText(report,"Exit="+ffmpeg.ExitCode+"\n");
                ffmpeg.Dispose();ffmpeg=null;
            }
            Running=false;
            File.AppendAllText(report,"Finished frame "+frame+" audio samples="+total+"\n");
        }
    }
}

