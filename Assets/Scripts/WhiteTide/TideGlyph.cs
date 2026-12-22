using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace CardGame.WhiteTide
{
    internal enum InkMark
    {
        Fill, FadeDown, FadeUp, FadeRight, FadeLeft, Frame, Fillet, Edge, Tip, Rule, Leaf,
        Seal, Key, Kite, Bell, Stitch, Flame, Wick, Burner, Sound, Mute, Book, Eye, Medal, Arrow,
        Hour, Lines
    }

    // Thin ornament, including the three travellers' personal marks. All strokes share the UI atlas.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class TideGlyph : MaskableGraphic
    {
        private InkMark _mark;
        private VertexHelper _vh;
        private Color _line;
        private float _sx,_sy;

        internal InkMark Mark
        {
            get=>_mark;
            set {if(value==_mark)return; _mark=value;SetVerticesDirty();}
        }

        private int V(Vector2 p,Color c)
        {
            int i=_vh.currentVertCount;
            _vh.AddVert(p,c,Vector2.zero);
            return i;
        }

        private void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color c1,Color c2,Color c3,Color c4)
        {
            int i=V(a,c1); V(b,c2); V(c,c3); V(d,c4);
            _vh.AddTriangle(i,i+1,i+2);
            _vh.AddTriangle(i,i+2,i+3);
        }

        private void Poly(Vector2 a,Vector2 b,Vector2 c,Vector2 d)
            => Quad(a,b,c,d,_line,_line,_line,_line);

        private void Stroke(Vector2 a,Vector2 b,float width)
        {
            Vector2 normal=new Vector2(a.y-b.y,b.x-a.x).normalized;
            Vector2 inner=normal*Max(.15f,width*.5f-.36f);
            if(Abs(normal.x)<.002f||Abs(normal.y)<.002f)
            {
                inner=normal*(width*.5f);
                Poly(a-inner,a+inner,b+inner,b-inner);
                return;
            }
            Vector2 outer=normal*(width*.5f+.51f);
            Color edge=_line;
            edge.a=0;
            Poly(a-inner,a+inner,b+inner,b-inner);
            Quad(a+inner,a+outer,b+outer,b+inner,_line,edge,edge,_line);
            Quad(a-inner,b-inner,b-outer,a-outer,_line,_line,edge,edge);
        }

        private void L(float x1,float y1,float x2,float y2,float w=1.6f)
            => Stroke(new Vector2(x1*_sx,y1*_sy),new Vector2(x2*_sx,y2*_sy),w);

        private void Gem(float x,float y,float w,float h)
            => Poly(new Vector2(x-w,y),new Vector2(x,y+h),new Vector2(x+w,y),new Vector2(x,y-h));

        private void Bow(float x,float y,float w,float h,float start,float end,float stroke=1.65f,int n=24)
        {
            Vector2 prev=default;
            for(int i=0;i<=n;i++)
            {
                float a=Lerp(start,end,(float)i/n)*Deg2Rad;
                Vector2 p=new((x+Cos(a)*w)*_sx,(y+Sin(a)*h)*_sy);
                if(i!=0)Stroke(prev,p,stroke);
                prev=p;
            }
        }

        private void Face(float x,float y,float cut,bool fill,float weight)
        {
            Vector2 first=new(-x+cut,-y), prev=first;
            for(int i=0;i<4;i++)
            {
                float h=i==0||i==1?x:-x,v=i==1||i==2?y:-y;
                Vector2 a=new(h-(i%2==0?Sign(h)*cut:0),v-(i%2==0?0:Sign(v)*cut));
                Vector2 b=new(h-(i%2==0?0:Sign(h)*cut),v-(i%2==0?Sign(v)*cut:0));
                if(fill)Poly(Vector2.zero,prev,a,b);
                else {Stroke(prev,a,weight); Stroke(a,b,weight);}
                prev=b;
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            _vh=vh;
            vh.Clear();
            float x=rectTransform.rect.width*.5f,y=rectTransform.rect.height*.5f;
            _sx=x*.05f;
            _sy=y*.05f;
            _line=color;
            Color empty=color;
            empty.a=0;
            switch(_mark)
            {
                case InkMark.Fill:
                case InkMark.FadeUp:
                case InkMark.FadeDown:
                case InkMark.FadeLeft:
                case InkMark.FadeRight:
                    bool t=_mark==InkMark.FadeUp;
                    bool b=_mark==InkMark.FadeDown;
                    bool l=_mark==InkMark.FadeLeft;
                    bool r=_mark==InkMark.FadeRight;
                    Quad(new(-x,-y),new(-x,y),new(x,y),new(x,-y),
                        b||l?empty:color,t||l?empty:color,t||r?empty:color,b||r?empty:color);
                    break;
                case InkMark.Frame:
                case InkMark.Fillet:
                case InkMark.Edge:
                    float cut=Min(14,y*.37f);
                    if(_mark==InkMark.Fillet)Face(x,y,cut,true,0);
                    else
                    {
                        Face(x,y,cut,false,1.55f);
                        if(_mark==InkMark.Frame)
                        {
                            _line.a*=.46f;
                            Face(x-5,y-5,Max(1,cut-3),false,1);
                            _line=color;
                            for(int a=-1;a<=1;a+=2)
                            for(int j=-1;j<=1;j+=2)
                            {
                                float u=a*(x-8),v=j*(y-8);
                                Gem(u-a*5,v-j*5,3,3);
                                Stroke(new Vector2(u-a*8,v),new Vector2(u-a*Min(63,x*.7f),v),1.25f);
                                Stroke(new Vector2(u,v-j*8),new Vector2(u,v-j*Min(43,y*.6f)),1.25f);
                            }
                        }
                    }
                    break;
                case InkMark.Rule:
                    for(int i=-1;i<=1;i+=2)
                    {
                        float span=x*.65f;
                        Stroke(new Vector2(12*i,0),new Vector2(i*span,0),1);
                        Quad(new Vector2(span*i,-.5f),new Vector2(span*i,.5f),new Vector2(x*i,.5f),
                            new Vector2(x*i,-.5f),color,color,empty,empty);
                        Gem(i*10,0,2,2);
                    }
                    Gem(0,0,5.4f,5.4f);
                    break;
                case InkMark.Leaf:
                    Gem(0,0,x,y);break;
                case InkMark.Seal:
                    Face(x,y,3,true,0);
                    break;
                case InkMark.Key:
                    Face(x,y,4,false,1.35f);break;
                case InkMark.Medal:
                    Bow(0,0,19,19,0,360,1.7f,44);
                    Bow(0,0,16,16,20,160,1);
                    Bow(0,0,16,16,200,340,1);
                    Gem(-16*_sx,0,2.7f,2.7f);
                    Gem(16*_sx,0,2.7f,2.7f);
                    break;
                case InkMark.Tip:
                    L(-20,17,0,-1,1.8f); L(20,17,0,-1,1.8f);
                    L(0,0,0,-15,1.5f);
                    Gem(0,-y*.56f,3.8f,5.7f);
                    break;
                case InkMark.Kite:
                    L(0,18,16,7,2); L(16,7,0,-10,2); L(0,-10,-16,7,2); L(-16,7,0,18,2);
                    L(0,18,0,-10,1.4f); L(-16,7,0,3); L(0,3,16,7);
                    L(0,-10,-3,-14); L(-3,-14,3,-17); L(3,-17,1,-20);
                    L(16,7,17,-2); L(-16,7,-17,-2);
                    break;
                case InkMark.Bell:
                    Bow(0,14,3.8f,4.6f,-12,192,2);
                    Bow(0,3,10,9,0,180,2);
                    L(-10,3,-11,-6,2); L(10,3,11,-6,2);
                    L(-11,-6,-15,-11,2); L(11,-6,15,-11,2);
                    L(-15,-11,15,-11,2);L(-11,-6,11,-6);
                    Bow(0,-12,4,5,180,360,2);
                    Gem(0,_sy*2,3,5);
                    break;
                case InkMark.Stitch:
                    Bow(0,0,14,14,77,361,1.75f);
                    L(-8,-11,10,7,1.5f); L(-8,-11,6,12,1.6f);
                    Bow(11,12,5.1f,5.1f,-101,184,2); L(0,0,-3,4);
                    Bow(-4,4,5,4,24,333); L(-3,-1,9,-10);L(9,-10,18,-14);
                    break;
                case InkMark.Flame:
                    L(-12,-6,-10,4,2);L(-10,4,-6,0,2);L(-6,0,-1,9,2);L(-1,9,-2,19,2);
                    L(-2,19,6,11,2);L(6,11,8,4,2);L(8,4,11,7,2);L(11,7,13,-6,2);
                    Bow(.5f,-6,12.5f,11.5f,180,360,2);
                    Gem(0,-y*.34f,x*.27f,y*.49f);
                    break;
                case InkMark.Wick:
                    L(-17,9,0,15,2);L(17,9,0,15,2);L(0,16,0,20,2);
                    L(-17,9,17,9,2);L(-11,9,-9,-11,2);L(11,9,9,-11,2);
                    L(-12,-11,12,-11,2);L(0,-11,0,-19,2);
                    Gem(0,-y*.01f,x*.24f,y*.37f); break;
                case InkMark.Burner:
                    Bow(0,-4,15,12,169,371,2);
                    L(-15,-2,15,-2,2);L(-17,2,17,2,2);L(-9,-13,-10,-18,2);L(9,-13,10,-18,2);
                    for(int i=-1;i<=1;i++)
                    {
                        float z=i*7;
                        L(z,5,z-2,9); L(z-2,9,z+2,13);L(z+2,13,z,17);
                    }
                    Gem(0,-y*.43f,3,4);
                    break;
                case InkMark.Sound:
                case InkMark.Mute:
                    L(-17,-6,-10,-6,2);L(-17,6,-10,6,2);L(-17,-6,-17,6,2);
                    L(-10,6,-1,14,2);L(-1,14,-1,-14,2);L(-1,-14,-10,-6,2);
                    if(_mark==InkMark.Sound) { Bow(0,0,8,9,-56,56,2); Bow(0,0,15,16,-54,54,2); }
                    else {L(5,6,17,-6,2); L(17,6,5,-6,2);}
                    break;
                case InkMark.Book:
                    for(int i=-1;i<=1;i+=2)
                    {
                        L(0,10,i*6,13,2);L(i*6,13,i*17,13,2);
                        L(i*17,13,i*17,-10,2);L(i*17,-10,i*6,-10,2);L(i*6,-10,0,-13,2);
                        L(5*i,5,12*i,6);L(5*i,-1,12*i,0);
                    }
                    L(0,-13,0,10,2);
                    break;
                case InkMark.Eye:
                    Bow(0,-9,20,20,29,151,2);Bow(0,9,20,20,209,331,2);
                    Bow(0,0,6,6,0,360,2);Gem(0,0,2,2);break;
                case InkMark.Arrow:
                    L(-16,0,15,0,2);L(4,10,16,0,2);L(4,-10,16,0,2);break;
                case InkMark.Hour:
                    L(-14,15,14,15,2);L(-14,-15,14,-15,2);
                    L(-10,15,10,-15,2);L(10,15,-10,-15,2);
                    L(-6,7,6,7,2);L(-6,-10,6,-10,2);break;
                case InkMark.Lines:
                    for(int i=0;i<3;i++)Bow(0,0,9+i*5,9+i*5,180,358,1.6f);
                    break;
            }
        }
    }
}
