using UnityEngine;

namespace CardGame.UI
{
    [DisallowMultipleComponent]
    public sealed class ChapterWorldView : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [Header("将路面方块拖入对应列表，路面尺寸同时决定可行走范围")]
        [SerializeField] private Transform[] _walkways, _shortcutWalkways;
        [SerializeField] private Rect _mapBounds = Rect.MinMaxRect(-23, -16, 23, 19);
        [Header("随进度变化的场景物件")]
        [SerializeField] private GameObject _shortcut, _barrier, _keyVisual;
        [SerializeField] private Transform _marker, _shrineVisual, _cacheVisual;
        [SerializeField] private Renderer[] _shrineLamps;
        [SerializeField] private Material _litLamp, _unlitLamp;

        private Vector2 _cameraLead;

        internal Transform[] Walkways => _walkways;
        internal Transform[] ShortcutWalkways => _shortcutWalkways;
        internal Rect MapBounds => _mapBounds;

        internal Vector3 ToWorld(Vector2 point) => transform.TransformPoint(point.x, 0f, point.y);

        internal Vector2 ToMap(Vector3 point)
        {
            Vector3 local = transform.InverseTransformPoint(point);
            return new Vector2(local.x, local.z);
        }

        internal bool CanStand(Vector2 point, float radius)
        {
            return Contains(point + Vector2.right * radius) &&
                Contains(point - Vector2.right * radius) &&
                Contains(point + Vector2.up * radius) &&
                Contains(point - Vector2.up * radius);
        }

        private bool Contains(Vector2 point)
        {
            Vector3 world = ToWorld(point);
            return OnWalkway(world, _walkways) || OnWalkway(world, _shortcutWalkways);
        }

        private static bool OnWalkway(Vector3 point, Transform[] walkways)
        {
            foreach (Transform walkway in walkways)
            {
                if (!walkway || !walkway.gameObject.activeInHierarchy) continue;
                Vector3 local = walkway.InverseTransformPoint(point);
                if (Mathf.Abs(local.x) <= .5f && Mathf.Abs(local.z) <= .5f) return true;
            }
            return false;
        }

        internal Rect BoundsOf(Transform walkway)
        {
            Vector2 min = Vector2.positiveInfinity;
            Vector2 max = Vector2.negativeInfinity;
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector2 corner = ToMap(walkway.TransformPoint(x * .5f, 0f, z * .5f));
                    min = Vector2.Min(min, corner);
                    max = Vector2.Max(max, corner);
                }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        internal void ShowGoal(ChapterInteractionPoint goal)
        {
            _marker.gameObject.SetActive(goal);
            if (goal) _marker.position = goal.transform.position;
        }

        internal void TakeShrineReward() => _shrineVisual.localScale *= .76f;
        internal void TakeCacheReward() => _cacheVisual.localScale *= .76f;
        internal void TakeKey() => _keyVisual.SetActive(false);

        internal void OpenShortcut()
        {
            _shortcut.SetActive(true);
            _barrier.SetActive(false);
        }

        internal void ShowShrineLamps(int lit)
        {
            for (int i = 0; i < _shrineLamps.Length; i++)
                _shrineLamps[i].sharedMaterial = i < lit ? _litLamp : _unlitLamp;
        }

        internal void Follow(Vector2 point, Vector2 motion, float step, bool snap)
        {
            Vector2 ahead = Vector2.ClampMagnitude(motion * .19f, 1.55f);
            _cameraLead = snap ? Vector2.zero : Vector2.Lerp(_cameraLead, ahead, 1f - Mathf.Exp(-9f * step));
            Vector3 target = ToWorld(point + _cameraLead) - _camera.transform.forward * 22f;
            _camera.transform.position = snap ? target : Vector3.Lerp(_camera.transform.position, target, 1f - Mathf.Exp(-12f * step));
        }

        internal Vector3 ScreenPoint(Vector3 point) => _camera.WorldToScreenPoint(point);
    }
}
