using UnityEngine;
using UnityEngine.UI;

namespace CardGame.WhiteTide
{
    // Common lettering, ink ornaments and reference frame used by the pier and chapter interiors.
    internal abstract class TidePaper
    {
        protected readonly RectTransform _root,_canvas;
        private readonly Font _title,_serif;
        private readonly bool _freeTitle,_freeBody;

        protected static readonly Color Gold=Rgb(0xf5c682), Pale=Rgb(0xffebbc), Milk=Rgb(0xfff2d9),
            Dim=Rgb(0xbbcaca), Cool=Rgb(0x9de5ef), Bronze=Rgb(0xb89a6a), Blue=Rgb(0x528a9d),
            Base=Rgb(0x091923), Night=Rgb(0x040e17), Shadow=Rgb(0x020a10),
            Lake=Rgb(0x102f39), Red=Rgb(0x9e3724), Ember=Rgb(0xff9d71), Ghost=Rgb(0x879ca4);
        protected const TextAnchor Left=TextAnchor.MiddleLeft, Centre=TextAnchor.MiddleCenter, Right=TextAnchor.MiddleRight;
        protected static Color Rgb(int c) => new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
        protected static Color A(Color c,float alpha){c.a=alpha;return c;}
        protected static void Show(Component item,bool on)
        {
            if(item.gameObject.activeSelf!=on)item.gameObject.SetActive(on);
        }
        protected static void Place(RectTransform r,Vector2 pos)
        {
            if((r.anchoredPosition-pos).sqrMagnitude>.0005f)r.anchoredPosition=pos;
        }
        protected static RectTransform Group(Transform parent,string name,float x,float y,float w=0,float h=0)
        {
            var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(parent,false);
            t.anchoredPosition=new Vector2(x,y);
            t.sizeDelta=new Vector2(w,h);
            return t;
        }
        protected static CanvasGroup Fader(RectTransform root)
        {
            var cg=root.gameObject.AddComponent<CanvasGroup>();
            cg.interactable=false;
            cg.blocksRaycasts=false;
            return cg;
        }
        protected static TideGlyph Mark(Transform parent,InkMark mark,float x,float y,float w,float h,Color color)
        {
            var g=Group(parent,mark.ToString(),x,y,w,h).gameObject.AddComponent<TideGlyph>();
            g.raycastTarget=false;g.Mark=mark;g.color=color;
            return g;
        }
        protected static TideGlyph Box(Transform parent,float x,float y,float w,float h,Color color)
            => Mark(parent,InkMark.Fill,x,y,w,h,color);
        protected static void Rule(Transform parent,float x,float y,float w,Color color)
            => Mark(parent,InkMark.Rule,x,y,w,12,color);
        protected static RawImage Art(Transform parent,Texture tex,float x,float y,float w,float h,Rect uv)
        {
            var image=Group(parent,tex.name,x,y,w,h).gameObject.AddComponent<RawImage>();
            image.raycastTarget=false;
            image.texture=tex;
            image.uvRect=uv;
            return image;
        }
        protected Text Words(Transform parent,string value,float x,float y,float w,int size,Color color,
            TextAnchor align=Centre,bool brush=false,int height=0,bool shadow=false)
        {
            var rt=Group(parent,value.Length>0?value:"字",x,y,w,height==0?size*1.68f:height);
            var t=rt.gameObject.AddComponent<Text>();
            t.raycastTarget=false;
            t.font=brush?_title:_serif;
            t.alignment=align;t.alignByGeometry=true;
            t.supportRichText=false;
            t.horizontalOverflow=HorizontalWrapMode.Overflow;
            t.verticalOverflow=VerticalWrapMode.Overflow;
            t.fontSize=size;
            t.color=color;
            t.text=value;
            t.lineSpacing=1.2f;
            if(shadow)
            {
                var s=rt.gameObject.AddComponent<Shadow>();
                s.effectColor=new Color(0,0,.02f,.96f);
                s.effectDistance=new Vector2(1.8f,-2);
            }
            return t;
        }
        protected void Keycap(Transform parent,string key,float x,float y,float w=34,int size=19)
        {
            Mark(parent,InkMark.Key,x,y,w,31,A(Gold,.74f));
            Words(parent,key,x,y,w,size,Pale);
        }
        protected static void Panel(Transform par,float x,float y,float w,float h,Color fill,Color edge,bool ornate=true)
        {
            Mark(par,InkMark.Fillet,x+2,y-5,w+3,h+4,A(Shadow,.67f));
            Mark(par,InkMark.Fillet,x,y,w,h,fill);
            Mark(par,ornate?InkMark.Frame:InkMark.Edge,x,y,w,h,edge);
        }

        private static Font Typeface(string[] wanted,int size,out bool own)
        {
            var fonts=Font.GetOSInstalledFontNames();
            foreach(string f in wanted)
                if(System.Array.IndexOf(fonts,f)>=0)
                {
                    var trial=Font.CreateDynamicFontFromOSFont(f,size);
                    if(trial && trial.HasCharacter('灯')&&trial.HasCharacter('鸢'))
                    {own=true;return trial;}
                    if(trial)Object.Destroy(trial);
                }
            own=false;
            return CardGame.UI.Ui.Font;
        }

        protected TidePaper(Transform parent,string caption)
        {
            _title=Typeface(new[]{"STXingkai","华文行楷","STKaiti","KaiTi","Kaiti SC"},72,out _freeTitle);
            _serif=Typeface(new[]{"STZhongsong","华文中宋","Songti SC","STSong","SimSun"},30,out _freeBody);
            _canvas=Group(parent,caption,0,0);
            var canvas=_canvas.gameObject.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=170;
            var scaler=_canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            _root=Group(_canvas,"纸面",0,0,1920,1080);
        }

        protected void Letterbox()
        {
            for(int side=-1;side<=1;side+=2)
            {
                Box(_root,side*2960,0,4000,10000,Night);
                Box(_root,0,side*2540,1920,4000,Night);
            }
        }

        internal void Dispose()
        {
            if(_canvas)Object.Destroy(_canvas.gameObject);
            if(_freeTitle&&_title)Object.Destroy(_title);
            if(_freeBody&&_serif)Object.Destroy(_serif);
        }
    }
}
