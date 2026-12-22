using CardGame.Core;
using CardGame.WhiteTide;
using UnityEngine;

namespace CardGame.UI
{
    // The map camera's listener stays active. This bus lives with GameRoot, so closing
    // a page, hiding the room for a battle or unloading the prefab never cuts a tail.
    [DisallowMultipleComponent]
    internal sealed class EventAmbience : MonoBehaviour
    {
        private TideScore _score;
        private EventExploration _owner;
        private float _clock, _wind, _wash;
        private bool _suspended;

        internal bool Muted { get; set; }
        internal bool Reduced { get; set; }
        internal bool Reading { get; set; }
        internal bool Guide { get; set; }

        internal static EventAmbience Enter(GameRoot app, EventExploration owner, ChapterEvent story)
        {
            if (!app.TryGetComponent(out EventAmbience bus))
                bus = app.gameObject.AddComponent<EventAmbience>();
            bus._owner = owner;
            bus._score ??= new TideScore(app.transform, 0);
            bus.enabled = true;
            bus.Reading = bus.Guide = false;
            if (bus._suspended)
            {
                bus._score.Resume();
                bus._suspended = false;
            }
            // Open courtyard, draughty nursery, then the insulated, frozen dining room.
            bus._wind = story == ChapterEvent.Altar ? 1.12f : story == ChapterEvent.Echo ? .39f : .79f;
            bus._wash = story == ChapterEvent.Altar ? .084f : story == ChapterEvent.Echo ? -.047f : .006f;
            bus.Play(TideCue.Welcome, (int)story - 1);
            return bus;
        }

        internal void Play(TideCue cue, int note = 0, float pan = 0)
        {
            if (!Muted) _score.Play(cue, note, pan);
        }

        private void Update()
        {
            float dt = TideControls.Delta;
            _clock += dt;
            bool inBattle = _owner && !_owner.isActiveAndEnabled;
            float gain = !_owner || Muted ? 0 : inBattle ? .24f : Guide ? .42f : 1;
            // Keep the score's clock running underneath the encounter. No second Play on return.
            _score.Mix(dt, _clock, gain, _wash, rest: !_owner || Guide,
                speaking: Reading, wind: _wind, fadeSpeed: Muted ? 6 : 1.62f);
            if (!_owner && _score.Silent)
            {
                _score.Suspend();
                _suspended = true;
                enabled = false;
            }
        }

        private void OnDestroy() => _score?.Dispose();
    }
}
