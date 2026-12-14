using UnityEngine;

namespace CardGame.UI
{
    /// <summary>短音效均为本项目合成素材；音量与片段可在 Inspector 替换。</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class BattleFeedback : MonoBehaviour
    {
        [Range(0f, 1f)] public float Volume = 0.42f;
        public AudioClip Hover, Select, Cancel, Draw, Land, Hit, Death, Fuse, EndTurn, Denied, Shield;
        private AudioSource _source;
        private float _lastHover = -1f;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
        }

        public void Play(string cue)
        {
            if (Volume <= 0f || !isActiveAndEnabled) return;
            AudioClip clip = null;
            switch (cue)
            {
                case "hover":
                    if (Time.unscaledTime - _lastHover < 0.075f) return;
                    _lastHover = Time.unscaledTime; clip = Hover; break;
                case "select": clip = Select; break;
                case "cancel": clip = Cancel; break;
                case "draw": clip = Draw; break;
                case "land": clip = Land; break;
                case "hit": clip = Hit; break;
                case "death": clip = Death; break;
                case "fuse": clip = Fuse; break;
                case "end": clip = EndTurn; break;
                case "denied": clip = Denied; break;
                case "shield": clip = Shield; break;
            }
            if (clip == null) return;
            if (_source == null) Awake();
            _source.pitch = Random.Range(0.97f, 1.03f);
            _source.PlayOneShot(clip, Volume);
        }

        private void OnDisable()
        {
            if (_source != null) _source.Stop();
        }
    }
}
