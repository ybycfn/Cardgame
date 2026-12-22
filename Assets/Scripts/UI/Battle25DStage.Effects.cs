using System.Collections;
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardGame.UI
{
    public sealed partial class Battle25DStage
    {
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        private static readonly int PulseId = Shader.PropertyToID("_Pulse");
        private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        private MaterialPropertyBlock _effectBlock;
        private Material _goldRune, _iceRune, _ribbonCore, _ribbonGlow, _sparkGlow, _hitRibbon, _lampEmber;
        private Mesh _runeMesh;

        private void BuildEffects()
        {
            _effectBlock = new MaterialPropertyBlock();
            _runeMesh = CreateRuneMesh();
            _goldRune = GlowMaterial(Gold);
            _iceRune = GlowMaterial(Ice);
            _ribbonCore = GlowMaterial(new Color32(255, 225, 164, 255), 1);
            _ribbonGlow = GlowMaterial(new Color32(255, 155, 64, 255), 1);
            _sparkGlow = GlowMaterial(new Color32(255, 222, 157, 255), 2);
            _hitRibbon = GlowMaterial(new Color32(255, 194, 150, 255), 1);
        }

        private Material GlowMaterial(Color color, float mask = 0)
        {
            Material material = StageMaterial(color, blend: true);
            material.SetFloat("_DstBlend", (int)BlendMode.One);
            material.SetFloat("_GlowShape", mask);
            return material;
        }

        private void BuildSnow()
        {
            Transform snow = Child(_world, "Drifting snow");
            snow.localPosition = new Vector3(0, 5.4f, 0);
            var particles = snow.gameObject.AddComponent<ParticleSystem>();
            particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.maxParticles = 52;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(.04f, .115f);
            main.startSpeed = .25f;
            main.startColor = new Color(1, 1, 1, .55f);
            main.gravityModifier = .036f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(13, 1.1f, 10);
            var emission = particles.emission;
            emission.rateOverTime = 7f;
            var drift = particles.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = .42f;
            drift.y = 0;
            drift.z = .14f;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = GlowMaterial(new Color32(164, 203, 237, 255), 2);
            particles.Simulate(4f, false, true, true);
            particles.Play();
        }

        private void SetOpacity(Renderer renderer, float opacity)
        {
            _effectBlock.Clear();
            _effectBlock.SetFloat(OpacityId, Mathf.Clamp01(opacity));
            renderer.SetPropertyBlock(_effectBlock);
        }

        private void SetPieceLight(Piece piece, float dissolve, float pulse, Color edge)
        {
            _effectBlock.Clear();
            _effectBlock.SetFloat(DissolveId, dissolve);
            _effectBlock.SetFloat(PulseId, pulse);
            _effectBlock.SetColor(EdgeColorId, edge);
            foreach (MeshRenderer face in piece.Faces)
                if (face) face.SetPropertyBlock(_effectBlock);
        }

        internal void PlayLampScoreEffect(int lane)
        {
            if (!_layout || !_layout.PreviewLampScoreEffect) return;
            MeshRenderer objective = At((int)Side.Player, lane, 0).Objective;
            if (objective) StartCoroutine(LampScoreEffect(objective.transform));
        }

        private IEnumerator LampScoreEffect(Transform objective)
        {
            const float duration = .52f;
            Transform effect = Child(_effects, "Lamp score effect");
            effect.position = objective.position;
            Vector3 size = objective.lossyScale;

            MeshRenderer ring = Surface(effect, "Lamp score ring", _ring, _goldRune, Vector3.up * .010f, size);
            MeshRenderer glow = Surface(effect, "Lamp score warmth", _quad, _sparkGlow, Vector3.up * .006f,
                new Vector3(size.x * 1.20f, size.z * 1.20f, 1f));
            glow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            EmitLampEmbers(effect, size);

            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                const float peak = .07f;
                float strength = elapsed < peak
                    ? Mathf.SmoothStep(0f, 1f, elapsed / peak)
                    : 1f - Mathf.SmoothStep(0f, 1f, (elapsed - peak) / (duration - peak));
                SetOpacity(ring, strength * .92f);
                SetOpacity(glow, strength * .24f);
                yield return null;
            }
            Destroy(effect.gameObject);
        }

        private void EmitLampEmbers(Transform effect, Vector3 size)
        {
            const int count = 9;
            ParticleSystem particles = effect.gameObject.AddComponent<ParticleSystem>();
            particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = particles.emission;
            emission.enabled = false;
            var color = particles.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(.95f, 0f), new GradientAlphaKey(.85f, .34f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            if (!_lampEmber) _lampEmber = GlowMaterial(new Color(1.55f, .65f, .16f), 2);
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _lampEmber;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.30f;
            renderer.velocityScale = .05f;
            particles.Play(false);

            for (int i = 0; i < count; i++)
            {
                float variation = (i * 7 % count) / (float)(count - 1);
                float angle = Mathf.Lerp(-.86f, .78f, (i * 5 % count) / (float)(count - 1));
                float side = i % 2 == 0 ? -1f : 1f;
                var outward = new Vector3(side * Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float radius = Mathf.Lerp(.43f, .49f, variation);
                particles.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(outward.x * size.x * radius, .055f, outward.z * size.z * radius),
                    velocity = outward * .36f + Vector3.up * Mathf.Lerp(1.12f, 1.95f, variation),
                    startLifetime = Mathf.Lerp(.31f, .49f, variation),
                    startSize = Mathf.Lerp(.112f, .076f, variation)
                }, 1);
            }
        }

        internal IEnumerator AnimateFusion(Piece subject, Piece material)
        {
            Transform effect = Child(_effects, "Fusion channel");
            Vector3 sourcePad = material.Cell.Center + Vector3.up * .093f;
            Vector3 subjectPad = subject.Cell.Center + Vector3.up * .093f;
            MeshRenderer sourceSeal = Surface(effect, "Source rune", _runeMesh, _iceRune, sourcePad, Vector3.one);
            MeshRenderer subjectSeal = Surface(effect, "Subject rune", _runeMesh, _goldRune, subjectPad, Vector3.one);
            LineRenderer aura = Ribbon(effect, "Channel aura", _ribbonGlow, .39f);
            LineRenderer core = Ribbon(effect, "Channel core", _ribbonCore, .12f);
            LineRenderer strand = Ribbon(effect, "Channel strand", _ribbonCore, .048f);

            var motes = new MeshRenderer[11];
            for (int i = 0; i < motes.Length; i++)
                motes[i] = Surface(effect, "Traveling mote", _quad, _sparkGlow, Vector3.zero, Vector3.one);

            Vector3 from = material.Portrait.position;
            Vector3 to = subject.Portrait.position;
            Vector3 across = Vector3.Cross(Vector3.up, subjectPad - sourcePad).normalized;
            Quaternion faceCamera = _camera.transform.rotation;
            Vector3[] path = new Vector3[24];
            const float duration = .86f;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                float t = elapsed / duration;
                float charge = SmoothPhase(t, 0, .22f);
                float dissolve = SmoothPhase(t, .24f, .89f);
                float fade = 1f - SmoothPhase(t, .75f, 1f);
                float head = SmoothPhase(t, .12f, .91f);
                float tail = Mathf.Max(0, head - .65f);

                sourceSeal.transform.localRotation = Quaternion.Euler(0, -elapsed * 70, 0);
                subjectSeal.transform.localRotation = Quaternion.Euler(0, elapsed * 58, 0);
                sourceSeal.transform.localScale = Vector3.one * Mathf.Lerp(.65f, 1.43f, charge);
                subjectSeal.transform.localScale = Vector3.one * Mathf.Lerp(.76f, 1.92f, head);
                SetOpacity(sourceSeal, charge * (1f - .75f * dissolve));
                SetOpacity(subjectSeal, charge * Mathf.Lerp(.62f, 1f, head));

                SampleRibbon(path, tail, head, from, to, across, 0);
                aura.SetPositions(path);
                core.SetPositions(path);
                SampleRibbon(path, tail, head, from, to, across, .27f);
                strand.SetPositions(path);
                float stream = SmoothPhase(t, .12f, .29f) * fade;
                SetOpacity(aura, stream * .56f);
                SetOpacity(core, stream);
                SetOpacity(strand, stream * .80f);

                for (int i = 0; i < motes.Length; i++)
                {
                    float along = head - i * .052f;
                    MeshRenderer mote = motes[i];
                    SetOpacity(mote, along < 0 ? 0 : fade * Mathf.Lerp(.9f, .45f, i / (float)motes.Length));
                    mote.transform.SetPositionAndRotation(
                        ChannelPoint(from, to, across, Mathf.Clamp01(along), i % 2 * .24f), faceCamera);
                    mote.transform.localScale = Vector3.one * (i == 0 ? .32f : .14f);
                }

                SetPieceLight(material, dissolve * .96f, charge * (1 - dissolve) * .18f, Gold);
                SetPieceLight(subject, 0, head * .23f, Gold);
                yield return null;
            }
            Destroy(effect.gameObject);
        }

        internal IEnumerator RevealFusion(Piece result)
        {
            Transform effect = Child(_effects, "Fusion reveal");
            Vector3 pad = result.Cell.Center + Vector3.up * .105f;
            MeshRenderer seal = Surface(effect, "Result rune", _runeMesh, _goldRune, pad, Vector3.one);
            MeshRenderer glow = Surface(effect, "Result light", _quad, _sparkGlow,
                result.Portrait.position - _camera.transform.forward * .32f, Vector3.one);
            glow.transform.rotation = _camera.transform.rotation;
            StartCoroutine(Burst(result.Cell.Center, Gold, 16, .49f));
            const float duration = .38f;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                float t = elapsed / duration;
                float appear = SmoothPhase(t, 0, .68f);
                SetPieceLight(result, Mathf.Lerp(.70f, 0, appear), (1 - appear) * .32f, Gold);
                float scale = Mathf.Lerp(.91f, 1, t) + Mathf.Sin(t * Mathf.PI) * .14f;
                result.Root.localScale = Vector3.one * scale;
                seal.transform.localScale = Vector3.one * Mathf.Lerp(.74f, 2.25f, t);
                seal.transform.localRotation = Quaternion.Euler(0, 22 + t * 38, 0);
                glow.transform.localScale = Vector3.one * Mathf.Lerp(.4f, 2.28f, t);
                SetOpacity(seal, 1f - t);
                SetOpacity(glow, (1f - t) * (1f - t) * .88f);
                yield return null;
            }

            result.Root.localScale = Vector3.one;
            SetPieceLight(result, 0, 0, Gold);
            Destroy(effect.gameObject);
        }

        private static float SmoothPhase(float time, float start, float end)
        {
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, time));
        }

        private static void SampleRibbon(Vector3[] path, float tail, float head, Vector3 from, Vector3 to,
            Vector3 across, float offset)
        {
            for (int i = 0; i < path.Length; i++)
            {
                float along = Mathf.Lerp(tail, head, i / (float)(path.Length - 1));
                path[i] = ChannelPoint(from, to, across, along, offset);
            }
        }

        private static Vector3 ChannelPoint(Vector3 from, Vector3 to, Vector3 across, float along, float offset)
        {
            float arc = Mathf.Sin(Mathf.PI * along);
            return Vector3.Lerp(from, to, along) +
                Vector3.up * (arc * (.44f + offset)) +
                across * (arc * (.94f - offset) + Mathf.Sin(along * Mathf.PI * 2) * .19f);
        }

        private LineRenderer Ribbon(Transform effect, string name, Material material, float width)
        {
            var line = Child(effect, name).gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.alignment = LineAlignment.View;
            line.useWorldSpace = true;
            line.widthMultiplier = width;
            line.positionCount = 24;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private Mesh CreateRuneMesh()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            Vector3 Point(float angle, float radius)
            {
                return new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
            }

            void Stroke(Vector3 start, Vector3 end, float width)
            {
                Vector3 edge = Vector3.Cross(Vector3.up, (end - start).normalized) * (width * .5f);
                int index = vertices.Count;
                vertices.Add(start - edge);
                vertices.Add(start + edge);
                vertices.Add(end + edge);
                vertices.Add(end - edge);
                triangles.AddRange(new[] { index, index + 1, index + 2, index, index + 2, index + 3 });
            }

            for (int i = 0; i < 48; i++)
            {
                float angle = i * Mathf.PI / 24;
                float next = (i + 1) * Mathf.PI / 24;
                Stroke(Point(angle, .55f), Point(next, .55f), .023f);
                if (i % 6 < 4)
                    Stroke(Point(angle, .45f), Point(next, .45f), .014f);
            }

            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4;
                Vector3 tip = Point(angle, .64f);
                Stroke(Point(angle - .105f, .565f), tip, .025f);
                Stroke(tip, Point(angle + .105f, .565f), .025f);
            }

            var mesh = Own(new Mesh { name = "Etched rune" });
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        internal IEnumerator StrikeUntilContact(Transform attacker, Vector3 target, float impact = .17f, float recovery = .16f)
        {
            Vector3 home = attacker.position;
            Vector3 direction = target - home;
            direction.y = 0;
            Vector3 anticipation = home - direction.normalized * .17f;
            Vector3 reach = home + Vector3.ClampMagnitude(direction * .53f, 1.78f) + Vector3.up * .12f;
            for (float elapsed = 0; elapsed < impact; elapsed += Time.deltaTime)
            {
                if (!attacker) yield break;
                float t = elapsed / impact;
                attacker.position = t < .34f
                    ? Vector3.Lerp(home, anticipation, SmoothPhase(t, 0, .34f))
                    : Vector3.Lerp(anticipation, reach, Mathf.InverseLerp(.34f, 1, t));
                yield return null;
            }

            if (!attacker) yield break;
            attacker.position = reach;
            StartCoroutine(RecoverStrike(attacker, home, reach, recovery));
        }

        private static IEnumerator RecoverStrike(Transform attacker, Vector3 home, Vector3 reach, float duration)
        {
            for (float elapsed = 0; elapsed < duration && attacker; elapsed += Time.deltaTime)
            {
                attacker.position = Vector3.Lerp(reach, home, SmoothPhase(elapsed, 0, duration));
                yield return null;
            }
            if (attacker) attacker.position = home;
        }

        internal IEnumerator FlashHit(Piece hit, Color color)
        {
            const float duration = .17f;
            for (float elapsed = 0; elapsed < duration && hit.Root; elapsed += Time.deltaTime)
            {
                SetPieceLight(hit, 0, (1 - elapsed / duration) * .83f, color);
                yield return null;
            }
            if (hit.Root) SetPieceLight(hit, 0, 0, color);
        }

        internal IEnumerator FadeDefeat(int uid)
        {
            if (!TryPiece(uid, out Piece piece)) yield break;

            const float duration = .22f;
            for (float elapsed = 0; elapsed < duration && piece.Root; elapsed += Time.deltaTime)
            {
                float progress = elapsed / duration;
                SetPieceLight(piece, progress * .96f, 0, Impact);
                piece.Root.localScale = Vector3.one * Mathf.Lerp(1, .78f, progress);
                yield return null;
            }
            Remove(uid);
        }

        internal IEnumerator ImpactSlash(Vector3 point)
        {
            Vector3 center = LargeCards ? point : point + Vector3.up * .83f - _camera.transform.forward * .38f;
            Vector3 across = (_camera.transform.right * .76f + _camera.transform.up * .40f).normalized;
            LineRenderer slash = Ribbon(_effects, "Impact slash", _hitRibbon, .26f);
            slash.positionCount = 2;

            const float duration = .18f;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                float t = elapsed / duration;
                float length = Mathf.Lerp(.38f, .93f, t) * PortraitScale;
                slash.SetPosition(0, center - across * length);
                slash.SetPosition(1, center + across * length);
                SetOpacity(slash, (1f - t) * .91f);
                yield return null;
            }
            Destroy(slash.gameObject);
        }
    }
}
