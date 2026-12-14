using System;
using UnityEngine;

namespace CardGame.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ChapterPlayerSpriteAnimation : MonoBehaviour
    {
        private enum Facing { Down, Up, Left, Right }

        [SerializeField] private Facing _initialFacing = Facing.Down;
        [SerializeField, Min(1f)] private float _walkFramesPerSecond = 8f;
        [SerializeField] private Sprite[] _down = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] _up = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] _left = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] _right = Array.Empty<Sprite>();

        private SpriteRenderer _renderer;
        private Facing _facing;
        private float _cycle;

        private Sprite[] Frames => _facing switch
        {
            Facing.Up => _up,
            Facing.Left => _left,
            Facing.Right => _right,
            _ => _down
        };

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            ResetFacing();
        }

        internal void ResetFacing()
        {
            _facing = _initialFacing;
            _cycle = 0f;
            PresentFrame();
        }

        internal void Animate(Vector2 motion, float step, float walkSpeed)
        {
            if (step <= 0f || motion.sqrMagnitude < .01f)
            {
                _cycle = 0f;
                PresentFrame();
                return;
            }

            _facing = Direction(motion);
            if (Frames.Length == 0) return;

            float pace = Mathf.Clamp(motion.magnitude / Mathf.Max(.01f, walkSpeed), .4f, 2.2f);
            _cycle = Mathf.Repeat(_cycle + step * _walkFramesPerSecond * pace, Frames.Length);
            PresentFrame();
        }

        private Facing Direction(Vector2 motion)
        {
            bool wasHorizontal = _facing == Facing.Left || _facing == Facing.Right;
            float threshold = wasHorizontal ? .85f : 1.15f;
            if (Mathf.Abs(motion.x) > Mathf.Abs(motion.y) * threshold)
                return motion.x > 0 ? Facing.Right : Facing.Left;
            return motion.y > 0 ? Facing.Up : Facing.Down;
        }

        private void PresentFrame()
        {
            Sprite[] frames = Frames;
            if (_renderer && frames.Length > 0)
                _renderer.sprite = frames[(int)_cycle];
        }
    }
}
