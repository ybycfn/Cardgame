using UnityEngine;

namespace CardGame.UI
{
    [DisallowMultipleComponent]
    public sealed class ChapterPlayer : MonoBehaviour
    {
        [SerializeField] private Transform _art;
        [SerializeField] private ChapterPlayerSpriteAnimation _spriteAnimation;
        [SerializeField, Min(.01f)] private float _walkSpeed = 5.8f;
        [SerializeField, Min(.01f)] private float _runSpeed = 9f;
        [SerializeField, Min(.01f)] private float _acceleration = 58f;
        [SerializeField, Min(.01f)] private float _braking = 86f;
        [SerializeField, Min(0f)] private float _radius = .22f;

        private ChapterWorldView _world;
        private Vector3 _artPosition;
        private Vector3 _artScale;
        private Vector2 _velocity;
        private float _stride, _bob;

        internal float Radius => _radius;
        internal Vector2 Position => _world.ToMap(transform.position);

        internal void Initialize(ChapterWorldView world)
        {
            _world = world;
            _artPosition = _art.localPosition;
            _artScale = _art.localScale;
        }

        internal void Stop()
        {
            _velocity = Vector2.zero;
            if (_spriteAnimation) _spriteAnimation.Animate(Vector2.zero, 0f, _walkSpeed);
        }

        internal void Place(Vector2 point)
        {
            Stop();
            transform.position = _world.ToWorld(point);
            if (_spriteAnimation) _spriteAnimation.ResetFacing();
        }

        internal Vector2 Move(Vector2 direction, bool sprint, float step, Rect? area = null)
        {
            if (step <= 0f) return Vector2.zero;
            Vector2 start = Position;
            Vector2 desired = direction * (sprint ? _runSpeed : _walkSpeed);
            bool slowing = direction == Vector2.zero || Vector2.Dot(_velocity, desired) < 0f;
            _velocity = Vector2.MoveTowards(_velocity, desired, (slowing ? _braking : _acceleration) * step);
            Vector2 next = start;
            Vector2 x = next + Vector2.right * (_velocity.x * step);
            if ((!area.HasValue || area.Value.Contains(x)) && _world.CanStand(x, _radius)) next = x;
            else _velocity.x = 0f;
            Vector2 y = next + Vector2.up * (_velocity.y * step);
            if ((!area.HasValue || area.Value.Contains(y)) && _world.CanStand(y, _radius)) next = y;
            else _velocity.y = 0f;
            transform.position = _world.ToWorld(next);
            return (next - start) / step;
        }

        internal void Animate(Vector2 motion, float step)
        {
            if (_spriteAnimation)
            {
                _spriteAnimation.Animate(motion, step, _walkSpeed);
                return;
            }

            float speed = motion.magnitude;
            if (speed > .1f) _stride += speed * step * 3.3f;
            float lift = Mathf.Abs(Mathf.Sin(_stride)) * .065f * Mathf.Clamp01(speed / _walkSpeed);
            _bob = step > 0f ? Mathf.MoveTowards(_bob, lift, step * 1.5f) : 0f;
            _art.localPosition = _artPosition + Vector3.up * _bob;
            if (Mathf.Abs(motion.x) > .5f)
                _art.localScale = new Vector3(_artScale.x * Mathf.Sign(motion.x), _artScale.y, _artScale.z);
        }
    }
}
