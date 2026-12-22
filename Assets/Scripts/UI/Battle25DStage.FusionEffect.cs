using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace CardGame.UI
{
    public sealed partial class Battle25DStage
    {
        // Shared by battle event playback and the scrubbable test scene.
        internal sealed class FusionEffect
        {
            internal const float Swap = .74f, Land = .96f, Duration = 1.24f;
            private static readonly Color Cyan = new Color(.16f, .8f, 1f);
            private static readonly Color Amber = new Color(1f, .52f, .13f);
            private readonly Battle25DStage stage;
            private readonly Transform root;
            private readonly MeshRenderer sourceSeal, targetSeal, shock;
            private readonly Transform shade;
            private readonly Material shadeMaterial;
            private readonly Mesh mesh;
            private readonly List<Vector3> vertices = new(4096), shapes = new(4096);
            private readonly List<Color> colors = new(4096);
            private readonly List<int> triangles = new(6144);
            private readonly Vector3 right, up, front;
            private Vector3 source, target, restPose, bend;

            internal FusionEffect(Battle25DStage stage, Shader lightShader)
            {
                this.stage = stage;
                var camera = stage._camera.transform;
                right = camera.right;
                up = camera.up;
                front = -camera.forward;
                root = Child(stage._world, "Fusion effect");
                // Draw after the opaque stage, before seals and sparks. No level material edits.
                shadeMaterial = stage.Own(new Material(lightShader) { renderQueue = 2990 });
                shadeMaterial.EnableKeyword("FUSION_SHADE");
                shade = stage.Surface(root, "Fusion focus", stage._quad, shadeMaterial, Vector3.zero, Vector3.one).transform;
                sourceSeal = stage.Surface(root, "Source seal", stage._runeMesh, stage._iceRune, Vector3.zero, Vector3.one);
                targetSeal = stage.Surface(root, "Target seal", stage._runeMesh, stage._goldRune, Vector3.zero, Vector3.one);
                shock = stage.Surface(root, "Landing wave", stage.CreateCircleMesh(.975f), stage._goldRune, Vector3.zero, Vector3.one);
                mesh = stage.Own(new Mesh { name = "Fusion lights" });
                mesh.MarkDynamic();
                stage.Surface(root, "Ribbons and sparks", mesh, stage.Own(new Material(lightShader)), Vector3.zero, Vector3.one);
                root.gameObject.SetActive(false);
            }

            private void Dim(float amount, Vector3 from, Vector3 to)
            {
                Camera camera = stage._camera;
                shade.SetPositionAndRotation(camera.transform.position - front * (camera.nearClipPlane + .25f),
                    camera.transform.rotation);
                shade.localScale = new Vector3(camera.aspect, 1, 1) * (camera.orthographicSize * 2.5f);
                shadeMaterial.SetVector("_SourceCenter", from);
                shadeMaterial.SetVector("_TargetCenter", to);
                shadeMaterial.SetFloat("_Dim", (stage.LargeCards ? .73f : .58f) * amount);
                shadeMaterial.SetFloat("_FocusScale", stage.PortraitScale);
            }

            internal void Reset()
            {
                root.gameObject.SetActive(false);
            }

            private void Seal(MeshRenderer seal, Vector3 pad, float size, float angle, float alpha)
            {
                seal.transform.SetPositionAndRotation(pad + Vector3.up * .115f, Quaternion.Euler(0, angle, 0));
                seal.transform.localScale = Vector3.one * size;
                stage.SetOpacity(seal, alpha);
            }

            internal void Sample(float t, Piece material, Piece subject, Piece result)
            {
                bool fused = t >= Swap;
                material.Root.gameObject.SetActive(!fused && t < .68f);
                subject.Root.gameObject.SetActive(!fused);
                result.Root.gameObject.SetActive(fused);
                var hero = fused ? result : subject;
                float charge = SmoothPhase(t, 0, .18f);
                float focus = charge * (1 - SmoothPhase(t, Land, Duration));
                float consume = SmoothPhase(t, .18f, .68f);
                float drop = SmoothPhase(t, .84f, .99f);
                float lift = .10f * charge + .23f * SmoothPhase(t, .50f, .82f) - .33f * drop;
                float flash = SmoothPhase(t, .66f, Swap) * (1 - SmoothPhase(t, Swap, .84f));
                float wave = SmoothPhase(t, .95f, Duration);
                if (restPose == Vector3.zero) restPose = subject.Portrait.localPosition;
                material.Portrait.localPosition = restPose + up * (.10f * charge);
                hero.Portrait.localPosition = restPose + up * lift;
                if (stage.LargeCards)
                {
                    // Lift the card out of its lane for the reveal, then return to its original anchor.
                    Vector3 centerLine = stage._layout.CameraPose.position + up * 1.1f;
                    Vector3 towardCenter = Vector3.ProjectOnPlane(centerLine - hero.Cell.Center, front);
                    hero.Portrait.localPosition += (towardCenter * .37f + front * 1.4f) * focus;
                }
                hero.Portrait.localScale = Vector3.one * stage.PortraitScale * (1 + lift * (stage.LargeCards ? 1.05f : .61f) + .08f * Sin(wave * PI));
                stage.SetPieceLight(material, consume * .97f, charge * .33f, Ice);
                stage.SetPieceLight(hero, 0, .15f * focus + .85f * flash, Gold);
                if (t >= Duration) { Reset(); return; }
                root.gameObject.SetActive(true);
                Dim(focus, Vector3.Lerp(material.Portrait.position, hero.Portrait.position,
                    SmoothPhase(t, .59f, .78f)), hero.Portrait.position);
                Seal(sourceSeal, material.Cell.Center, .8f + charge, -135 * t, charge * (1 - consume));
                Seal(targetSeal, hero.Cell.Center, 1.1f + focus * .55f + flash * .22f, 147 * t, focus * .82f);
                Seal(shock, hero.Cell.Center, .6f + 2.7f * Sqrt(wave), 0, Sin(PI * Sqrt(wave)));

                vertices.Clear(); shapes.Clear(); colors.Clear(); triangles.Clear();
                source = material.Portrait.TransformPoint(0, .49f - consume, -.12f);
                target = stage.LargeCards ? hero.Portrait.TransformPoint(.32f, .27f, -.12f)
                    : hero.Portrait.TransformPoint(.43f, -.30f, -.12f);
                // A vertical pair needs a sideways arc so the stream clears the front card.
                bool sameLane = !stage.Paired && material.Cell.Lane == subject.Cell.Lane;
                bend = sameLane ? right * (subject.Cell.Lane == 2 ? -1.8f : 1.35f) : up;
                if (stage.Paired)
                    bend = up * (subject.Cell.Side == CardGame.Core.Side.Player ? 1.3f : -1.3f);
                if (sameLane || stage.Paired)
                {
                    // Project onto the nearer card's plane so the front row cannot occlude the stream.
                    float depth = Vector3.Dot(target - source, front);
                    source += front * Max(0, depth);
                    target -= front * Min(0, depth);
                }
                Vector3 center = hero.Portrait.position + front * .16f;
                Stream(t, consume);
                Reveal(t, center, flash, wave);
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, shapes);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
            }

            private Vector3 Path(float p, float phase)
            {
                float arc = Sin(PI * p);
                return Vector3.Lerp(source, target, p) + bend * (arc * (.72f + .19f * Sin(phase + p * 9)))
                    + front * (arc * (.28f + .14f * Cos(phase + p * 9)));
            }

            private void Stream(float t, float consume)
            {
                float alpha = SmoothPhase(t, .15f, .25f) * (1 - SmoothPhase(t, .70f, .77f));
                if (alpha <= 0) return;
                float head = SmoothPhase(t, .17f, Swap), tail = SmoothPhase(t, .56f, .76f);
                for (int j = 0; j < 3; j++)
                {
                    float phase = j * 2.094f - t * 14;
                    for (int i = 0; i <= 40; i++)
                    {
                        float p = Lerp(tail, head, i / 40f);
                        Vector3 point = Path(p, phase);
                        Vector3 side = Vector3.Cross(front, Path(p + .002f, phase) - Path(p - .002f, phase)).normalized;
                        Color color = Color.Lerp(Cyan, Amber, SmoothPhase(p, .25f, .8f));
                        Strip(point, side * .115f, color, alpha * .54f, i == 0 ? 0 : 4);
                        Strip(point, side * (j == 0 ? .030f : .016f), color, alpha * 2, i == 0 ? 0 : 4);
                    }
                    Star(Path(head, phase), .11f, Color.Lerp(Cyan, Amber, head), alpha);
                }
                for (int i = 0; i < 105; i++)
                {
                    float seed = i * 2.39996f;
                    float p = Lerp(tail, head, Repeat(t * 1.8f + i * .618f, 1));
                    Vector3 mote = Path(p, seed - t * 14) + up * (.15f * Sin(i * 13.7f + t * 15));
                    if (i < 35 && t < .68f)
                        mote = source + right * (.54f * Cos(seed)) + up * (.095f * Sin(i + t * 31));
                    Star(mote, .016f + .019f * (1 + Cos(seed * 4)), i < 35 || p < .53f ? Cyan : Amber, alpha);
                }
                Spot(target, .36f, .36f, 0, Amber, consume * alpha);
            }

            private void Reveal(float t, Vector3 center, float flash, float wave)
            {
                float orbit = SmoothPhase(t, .45f, .72f) * (1 - SmoothPhase(t, .91f, 1.15f));
                if (orbit <= 0 && t < Swap) return;
                for (int j = 0; j < 2 && orbit > 0; j++)
                {
                    Vector3 prev = center;
                    for (int i = 0; i <= 68; i++)
                    {
                        float a = t * 10 + j * PI + i * .077f;
                        float radius = (1.04f - flash * .34f + wave * .3f) * stage.PortraitScale;
                        Vector3 next = center + right * (Cos(a) * radius) + front * (.69f * Sin(a))
                            + up * (.39f * Sin(a) + (j == 0 ? .35f : -.35f) * Cos(a));
                        Vector3 tangent = -right * Sin(a) * radius +
                            up * (.39f * Cos(a) - (j == 0 ? .35f : -.35f) * Sin(a));
                        Strip(next, Vector3.Cross(front, tangent).normalized * .026f, Gold, orbit * i / 38f, i == 0 ? 0 : 2);
                        prev = next;
                    }
                    Star(prev, .13f, Gold, orbit);
                }
                Spot(center, 1.22f, 1.22f, 0, Amber, .12f * orbit + flash * 2);
                Spot(center, 1.9f, .09f, .06f, Gold, 2.5f * flash);
                Spot(center, .065f, .98f, .06f, Gold, 2 * flash);
                Star(target, .23f, Gold, orbit * (1 - SmoothPhase(t, .79f, .91f)));
                for (int i = 0; i < 115 && t > .68f; i++)
                {
                    float angle = i * 2.39996f;
                    float p = Clamp01((t - .68f - i % 9 * .013f) / (.29f + .027f * (i % 6)));
                    float alpha = Sin(PI * p);
                    float radius = .08f + (1 - Pow(1 - p, 3)) * (.6f + .083f * (i % 11));
                    Vector3 point = center + right * (Cos(angle) * radius) + up * (Sin(angle) * radius * .8f - .30f * p * p);
                    if (i % 4 == 0) Spot(point, .42f * (1 - p), .018f, angle, Amber, alpha * 2);
                    else Star(point, .015f + .012f * (i % 4), Gold, alpha);
                }
            }

            // Screen-facing quads share a single additive mesh, including soft spark halos.
            private void Star(Vector3 center, float r, Color color, float a)
            {
                Spot(center, r * 2.2f, r * 2.2f, 0, color, a * .36f);
                Spot(center, r, r, 0, color, a * 2);
                if (r > .04f) Spot(center, .012f, r * 2.4f, .12f, color, a * 1.2f);
            }

            private void Spot(Vector3 center, float w, float h, float angle, Color color, float alpha)
            {
                Vector3 x = (right * Cos(angle) + up * Sin(angle)) * w;
                Vector3 y = (up * Cos(angle) - right * Sin(angle)) * h;
                Quad(center, x, y, color, alpha, 1);
            }

            // Join adjacent samples at the same cross-section, even on tight curves.
            private void Strip(Vector3 center, Vector3 side, Color color, float alpha, int stride)
            {
                int n = vertices.Count;
                vertices.Add(center - side); vertices.Add(center + side);
                shapes.Add(Vector3.down); shapes.Add(Vector3.up);
                color.a = alpha;
                colors.Add(color); colors.Add(color);
                if (stride == 0) return;
                int prev = n - stride;
                triangles.Add(prev); triangles.Add(n); triangles.Add(n + 1);
                triangles.Add(prev); triangles.Add(n + 1); triangles.Add(prev + 1);
            }

            private void Quad(Vector3 c, Vector3 x, Vector3 y, Color color, float alpha, float round)
            {
                if (alpha <= .001f) return;
                int n = vertices.Count;
                vertices.Add(c-x-y); vertices.Add(c+x-y); vertices.Add(c+x+y); vertices.Add(c-x+y);
                shapes.Add(new Vector3(-1,-1,round)); shapes.Add(new Vector3(1,-1,round));
                shapes.Add(new Vector3(1,1,round)); shapes.Add(new Vector3(-1,1,round));
                color.a = alpha;
                for (int i = 0; i < 4; i++) colors.Add(color);
                triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
                triangles.Add(n); triangles.Add(n+2); triangles.Add(n+3);
            }
        }
    }
}
