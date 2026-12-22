using CardGame.Core;
using CardGame.WhiteTide;
using UnityEngine;
using static CardGame.WhiteTide.TideParticles;
using static UnityEngine.Mathf;

namespace CardGame.UI
{
    public sealed partial class EventExploration
    {
        // Only the instantiated room switches to the orthographic stage. The prefab's
        // XZ transforms continue to define walkable areas, points and the player's feet.
        private sealed class Room : TideStage
        {
            private readonly EventExploration _g;
            private readonly EventLighting.Look _look;
            private readonly Material _ground;
            private readonly TideParticles _far;
            private readonly float[] _glow, _pulse;
            private float _settled, _drift, _depth;
            private bool Court => _g._story == ChapterEvent.Altar;
            private bool Frozen => _g._story == ChapterEvent.Echo;
            private bool Reduced => _g._audio.Reduced;

            internal Room(EventExploration game, EventLighting lighting)
                : base(game.transform, game._camera, "长夜 · 执灯探索")
            {
                _g = game;
                _look = lighting.For(game._story);
                _glow = new float[game._points.Length];
                _pulse = new float[game._points.Length];
                System.Array.Fill(_pulse, -10f);

                Camera cam = game._camera;
                cam.transform.rotation = Quaternion.identity;
                cam.nearClipPlane = 1;
                cam.farClipPlane = 3500;
                _ground = Own(new Material(lighting.interior) { name = game._place, mainTexture = game._backdrop.sprite.texture });
                _ground.SetTexture("_NoiseTex", _field);
                Vector3 tint = _look.tint;
                _ground.SetVector("_Grade", new Vector4(tint.x, tint.y, tint.z, Court ? -420 : Frozen ? 258 : 414));
                Layer("月色与灯影", 300, 1, _ground, out var sheet, true);
                sheet.localScale = new Vector3(1920, 1080, 1);
                var dust = Own(new Material(lighting.spark) { name = "飞雪与流萤", renderQueue = 3000 });
                _far = new TideParticles(Layer("远景与脚下", 160, 5, dust, out _));
                AddWalker(lighting.ink, dust);

                game._backdrop.enabled = false;
                foreach (var sprite in game._player.GetComponentsInChildren<SpriteRenderer>())
                    sprite.enabled = false;
            }

            internal Vector2 Tag(int i) => At(_g.Marker(_g._points[i]) + Vector2.up * _look.At(i).tagOffset);
            private Vector2 ObjectAt(int i) => _g.Marker(_g._points[i]) + _look.At(i).artworkOffset;
            internal Rect ArtArea(int i)
            {
                Vector2 size = _look.At(i).hitSize;
                return new Rect(ObjectAt(i) - size * .5f, size);
            }

            internal void Pulse(Point p) => _pulse[System.Array.IndexOf(_g._points, p)] = _t;

            internal void Animate(float dt)
            {
                _t = _g._time;
                Vector2 foot = _g.Foot;
                Vector2 velocity = _g._velocity;
                bool talk = _g._journal.Open;
                Vector2 goal = new(foot.x * .124f, (foot.y + 184) * .115f);
                if (talk && _g._inspecting != null)
                    goal = new Vector2(foot.x * .57f, _g.Marker(_g._inspecting).y * .32f);
                float factor = Reduced ? .24f : 1;
                Follow(goal * factor, 540 - factor * (talk ? 99 : 32), dt, clampToPicture: true);

                _settled = Lerp(_settled, _g._points[0].done ? 1 : 0, Damp(2.7f, dt));
                _drift += dt * (Court ? 55 + 19 * Sin(_t * .71f) : 12);
                float gust = Court ? .15f + .11f * Sin(_t * .81f) : 0;
                _ground.SetVector("_Weather", new Vector4(_t, Court ? 1 : 0, Frozen ? 1 : 0, _settled));
                if (velocity.sqrMagnitude > 64) _depth = velocity.normalized.y;
                else if (talk) _depth = 0;
                _player.Animate(_t, dt, foot, velocity, _g._facing, gust, talk ? .61f : .14f, _depth);
                PlayerGlow(_ground, foot, gust, _g.Travelling, _g.Travelling ? _g._path[_g._count - 1] * Pixels : foot, _far);

                if (!Frozen)
                {
                    _far.Winter(_t, _drift, gust, Court ? 0 : .47f, false);
                    if (!Reduced) _near.Winter(_t, _drift, gust, Court ? .18f : .85f, true);
                }
                if (Court) Courtyard();
                else if (Frozen) Dinner();
                else Nursery();
                for (int i = 0; i < _glow.Length; i++) Focus(i, dt);
                _far.Flush();
                _near.Flush();
            }

            private void Nursery()
            {
                // The twins huddle on the right side of the ruined nursery.
                Vector2 twins = ObjectAt(0) + Vector2.up * 20;
                _ground.SetVector("_Hearth", new Vector4(twins.x, twins.y - 45, .28f, 0));
                _far.Dot(twins, 140, 125, Snow, .11f + .04f * Cos(_t * 1.8f));
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 p = twins + Vector2.right * (side * 12);
                    float breath = .77f + .17f * Sin(_t * 2.6f + side);
                    _far.Fire(p, .3f, _t + side, breath * (1 - .74f * _settled), Snow, side * 5);
                    _far.Star(p + Vector2.up * 6, 17, .25f * breath, Snow, side * .36f);
                }
            }

            private void Courtyard()
            {
                Vector2 mouth = ObjectAt(0) - Vector2.up * 45;
                float hunger = .86f + Sin(_t * 2.1f) * .14f + _glow[0] * .32f - _settled * .48f;
                Vector2 candle = ObjectAt(1);
                _ground.SetVector("_Hearth", new Vector4(candle.x, candle.y, .32f, 0));
                _far.Dot(mouth, 156, 100, Blue, .2f * hunger);
                _far.Fire(mouth, .78f, _t, .65f * hunger, Blue, 22);
                _far.Fire(candle + new Vector2(-15, -11), .32f, _t, .72f, Gold, 14);
                _far.Fire(candle + new Vector2(120, 63), .38f, _t + .7f, .72f, Gold, 11);
            }

            private void Dinner()
            {
                // Time is frozen here. No moving snow, stove embers, steam or pendulum.
                Vector2 stove = ObjectAt(1) + Vector2.down * 24;
                _ground.SetVector("_Hearth", new Vector4(stove.x, stove.y, .51f, 0));
                _far.Dot(stove, 166, 110, Gold, .13f);
                _far.Star(stove + new Vector2(-6, 8), 18, .73f, White, .44f);
                _far.Dot(new Vector2(-14, 271), 115, 140, Gold, .16f);
                Vector2 guest = ObjectAt(0) + new Vector2(88, 87);
                _far.Dot(guest, 171, 233, Blue, .099f + .03f * Sin(_t * 1.43f));
                for (int j = 0; j < 104; ++j)
                {
                    Vector2 p = new(Sin(87 * j) * 461, 57 + Cos(39 * j) * 323);
                    _far.Dot(p, 1.51f, 1.63f, Snow, .14f + .106f * Sin(j * 41 + _t), 1);
                }
            }

            private void Focus(int i, float dt)
            {
                Point point = _g._points[i];
                Vector2 p = ObjectAt(i);
                bool hot = point == (_g._target ?? _g._hover ?? _g._near);
                float h = _glow[i] = Lerp(_glow[i], hot && !point.done ? 1 : 0, Damp(10, dt));
                Color light = i == 0 ? Gold : Blue;
                if (!point.done && !_g._journal.Hidden)
                {
                    Vector2 ground = _g.Destination(point) * Pixels;
                    _far.Dot(p, 150, 120, light, h * .10f);
                    _far.Loop(ground, 52 + 5 * h, 13 + h, light, .33f + h * .37f, 1.3f);
                }
                float age = _t - _pulse[i];
                if (age >= 1.24f) return;
                _far.RingBurst(p, age / .83f, Reduced ? 48 : 118, light, 27);
                if (Reduced) return;
                float u = age / .79f;
                for (int j = 0; j < 26; ++j)
                {
                    float t = u - j * .017f;
                    if (t < 0 || t > 1) continue;
                    Vector2 q = Vector2.Lerp(p, _player.Light, t) + Vector2.up * (220 * t * (1 - t));
                    float fade = 1 - j / 26f;
                    _near.Dot(q, 18, 19, light, fade * .34f);
                    _near.Dot(q, 3, 3, Snow, fade, 1);
                    if (j == 0) _near.Star(q, 43, .81f, light, _t * 3);
                }
            }
        }
    }
}
