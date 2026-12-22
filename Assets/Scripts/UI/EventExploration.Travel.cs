using CardGame.WhiteTide;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CardGame.UI
{
    public sealed partial class EventExploration
    {
        // The authored XZ floor and all reach checks stay in ChapterWorldView units.
        // Only the walker, velocity and camera use the pier's design pixels.
        private const float Pixels = 96f;
        private const float Reach = 1.2f;
        private readonly Vector2[] _path = new Vector2[3];
        private int _next, _count, _facing = -1;
        private Vector2 _velocity;
        private Point _target;
        private bool Travelling => _next < _count;
        private Vector2 Foot => _player.Position * Pixels;
        private Vector2 Destination(Point point) => _world.ToMap(point.approach.position);
        private Vector2 Marker(Point point) => _world.ToMap(point.marker.position) * Pixels;
        private bool Clear(Vector2 p) => _world.CanStand(p, _player.Radius);

        private Point Nearest()
        {
            Point nearest = null;
            float range = Reach;
            foreach (Point point in _points)
            {
                if (point.done) continue;
                float distance = Vector2.Distance(Destination(point), _player.Position);
                if (distance > range) continue;
                nearest = point;
                range = distance;
            }
            return nearest;
        }

        private void CancelPath()
        {
            _target = null;
            _next = _count = 0;
        }

        private void Halt()
        {
            CancelPath();
            _velocity = Vector2.zero;
        }

        private bool CanWalk(Vector2 start, Vector2 end)
        {
            int n = Mathf.CeilToInt(Vector2.Distance(start, end) / .08f);
            for (int i = 1; i <= n; ++i)
                if (!Clear(Vector2.Lerp(start, end, (float)i / n))) return false;
            return true;
        }

        // A table separates the two wings of the old house. The other rooms have
        // a narrow entrance. Try a direct line, one corner, then a corridor through
        // a walkway. Waypoints never trigger an investigation on their own.
        private bool Plan(Vector2 start, Vector2 end)
        {
            if (!Clear(end)) return false;
            if (CanWalk(start, end))
            {
                _path[0] = end;
                _count = 1;
                return true;
            }
            float shortest = float.MaxValue;
            void Via(Vector2 a, Vector2 b)
            {
                float distance = (start - a).magnitude + (a - b).magnitude + (b - end).magnitude;
                if (distance >= shortest || !CanWalk(start, a) || !CanWalk(a, b) || !CanWalk(b, end)) return;
                shortest = distance;
                _count = 0;
                if (a != start) _path[_count++] = a;
                if (a != b && b != end) _path[_count++] = b;
                _path[_count++] = end;
            }
            Via(new Vector2(start.x, end.y), end);
            Via(new Vector2(end.x, start.y), end);
            foreach (Transform floor in _world.Walkways)
            {
                if (!floor || !floor.gameObject.activeInHierarchy) continue;
                Vector2 c = _world.ToMap(floor.position);
                Via(new Vector2(start.x, c.y), new Vector2(end.x, c.y));
                Via(new Vector2(c.x, start.y), new Vector2(c.x, end.y));
            }
            // Staggered platforms (the altar stairs) may need a diagonal through
            // adjoining walkways when there is no clear horizontal corridor.
            if (_count == 0)
            {
                foreach (Transform from in _world.Walkways)
                {
                    if (!from || !from.gameObject.activeInHierarchy) continue;
                    Vector2 a = _world.ToMap(from.position);
                    foreach (Transform to in _world.Walkways)
                    {
                        if (!to || !to.gameObject.activeInHierarchy) continue;
                        Via(a, _world.ToMap(to.position));
                    }
                }
            }
            return _count > 0;
        }

        private void Go(Point point, Vector2 floor)
        {
            if (_journal.Open || point?.done == true) return;
            if (point != null && Nearest() == point)
            {
                Interact(point);
                return;
            }
            Vector2 end = point == null ? floor : Destination(point);
            if (!Clear(end)) return;
            CancelPath();
            if (!Plan(_player.Position, end)) return;
            _target = point;
            _audio.Play(TideCue.Page, point == null ? 0 : 1, end.x / 12);
        }

        private void Walk(float dt, Keyboard keys, bool cancel)
        {
            Vector2 d = TideControls.Direction(keys, out bool run);
            if (cancel || d != Vector2.zero) CancelPath();
            Vector2 start = _player.Position;
            if (Travelling)
            {
                if (_next < _count - 1 && CanWalk(start, _path[_count - 1]))
                    _next = _count - 1;
                d = (_path[_next] - start) * Pixels;
                if (d.sqrMagnitude < TideControls.Arrival * TideControls.Arrival && CanWalk(start, _path[_next]))
                {
                    _player.transform.position = _world.ToWorld(_path[_next++]);
                    _velocity = Vector2.zero;
                    if (!Travelling)
                    {
                        Point target = _target;
                        CancelPath();
                        if (target != null && Nearest() == target) Interact(target);
                    }
                    return;
                }
            }

            _velocity = TideControls.Drive(_velocity, d, Travelling, run, dt);
            if (dt <= 0 || _velocity == Vector2.zero) return;
            Vector2 delta = _velocity * (dt / Pixels);
            int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / .085f));
            Vector2 p = start;
            for (int i = 0; i < steps; i++)
            {
                Vector2 h = p + new Vector2(delta.x / steps, 0);
                if (Clear(h)) p = h;
                Vector2 v = p + new Vector2(0, delta.y / steps);
                if (Clear(v)) p = v;
            }
            _player.transform.position = _world.ToWorld(p);
            _velocity = (p - start) * (Pixels / dt);
            _facing = TideControls.Face(_facing, _velocity.x);
            // A fast reversal near a corner can invalidate the original straight line.
            if (Travelling && _velocity.sqrMagnitude < 1)
            {
                Vector2 end = _path[_count - 1];
                _next = _count = 0;
                if (!Plan(p, end)) CancelPath();
            }
        }
    }
}
