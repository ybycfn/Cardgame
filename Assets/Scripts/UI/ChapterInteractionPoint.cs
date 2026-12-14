using UnityEngine;

namespace CardGame.UI
{
    public enum ChapterInteractionKind
    {
        Battle, Camp, Scribe, Shrine, Cache, Key, Shortcut, Registry,
        ShrineClue, ShoreLamp, MooringLamp, CabinLamp
    }

    [DisallowMultipleComponent]
    public sealed class ChapterInteractionPoint : MonoBehaviour
    {
        [SerializeField] private ChapterInteractionKind _kind;
        [SerializeField] private string _label;
        [SerializeField, Tooltip("主线战斗在封灯渡数值表中的节点 ID。")] private string _battleNode;
        [SerializeField, TextArea] private string _advice;
        [SerializeField] private float _promptHeight = 2.5f;
        [SerializeField] private RectTransform _discoveryMarker;

        public ChapterInteractionKind Kind => _kind;
        public string Label => _label;
        public string BattleNode => _battleNode;
        public string Advice => _advice;
        public Vector3 PromptPosition => transform.position + Vector3.up * _promptHeight;
        public RectTransform DiscoveryMarker => _discoveryMarker;

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, .7f, .25f);
            Gizmos.DrawWireSphere(transform.position, .3f);
            Gizmos.DrawLine(transform.position, PromptPosition);
        }
    }
}
