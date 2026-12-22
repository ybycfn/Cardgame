using Cue = CardGame.WhiteTide.TideCue;

namespace CardGame.WhiteTide
{
    public sealed partial class WhiteTide
    {
        private TideScore _score;

        partial void BuildAudio() => _score=new TideScore(transform,mute?0:1);
        partial void DisposeAudio() => _score?.Dispose();
        partial void Play(Cue kind,int note,float pan) => _score?.Play(kind,note,pan);

        partial void Mix(float dt)
        {
            bool rest=Guide||Chart;
            _score.Mix(dt,TimeNow,mute?0:rest?.42f:1,_world.Storm,rest,Speaking,Tactics,Finale,AtBell);
        }
    }
}
