using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CardGame.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardGame.UI
{
    public sealed partial class Battle25DStage : MonoBehaviour
    {
        internal const float PieceStandHeight = .10f;
        internal static readonly Color Gold = new Color32(255, 207, 117, 255);
        internal static readonly Color Ice = new Color32(125, 208, 227, 255);
        internal static readonly Color Impact = new Color32(255, 130, 106, 255);
        private readonly List<Object> _runtimeAssets = new List<Object>();
        private readonly Dictionary<string, Material> _portraits = new Dictionary<string, Material>();
        private Mesh _stone, _quad, _ring, _disc;
        private Material _playerRim, _enemyRim, _goldStone, _shadow, _pieceBack;
        private Material _iceEffect, _goldEffect, _impactEffect;
        private Transform _backdrop, _world, _effects;
        private Camera _camera;
        private Battle25DLayout _layout;
        internal bool Paired => _layout && _layout.PairedLanes;
        internal bool Grid => _layout && _layout.GridLanes;
        internal bool LargeCards => Paired || Grid;
        internal float PortraitScale => Grid ? 1.92f / CardWidth : Paired ? 2.22f / CardWidth : 1f;
        private Shader _shader;
        private readonly Cell[,,] _cells = new Cell[2, 3, 2];
        private readonly Dictionary<int, Piece> _pieces = new Dictionary<int, Piece>();
        private readonly Dictionary<Collider, Cell> _pickTargets = new Dictionary<Collider, Cell>();
        private readonly RaycastHit[] _pickHits = new RaycastHit[24];
        private readonly Dictionary<TerrainKind, Material> _terrainMaterials = new Dictionary<TerrainKind, Material>();
        private static readonly int TintId = Shader.PropertyToID("_Tint");

        internal sealed class Cell
        {
            internal Side Side;
            internal int Lane, Row;
            internal Vector3 Center;
            internal MeshRenderer Rim, LaneTerrain, RowTerrain, Objective;
            internal bool HideRimWhenIdle;
            internal int Occupants; // 融合切换时，原随从与产物短暂共用同一格。
        }

        internal sealed class Piece
        {
            internal Transform Root, Portrait;
            internal MeshRenderer[] Faces;
            internal Collider Collider;
            internal Cell Cell;
        }

        internal void Open(Camera camera, Shader shader, Texture backdrop, float lift = 0, bool boss = false,
            Battle25DLayout layout = null)
        {
            _camera = camera;
            _shader = shader;
            _layout = layout;
            BuildStage(backdrop, lift, boss);
        }

        internal void Close()
        {
            if (_layout)
            {
                ClearHighlights();
                foreach (Cell cell in _cells)
                {
                    cell.LaneTerrain.enabled = false;
                    cell.LaneTerrain.sharedMaterial = null;
                    cell.RowTerrain.enabled = false;
                    cell.RowTerrain.sharedMaterial = null;
                }
                _layout.Hide();
            }
            else if (_backdrop) _backdrop.gameObject.SetActive(false);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        internal Cell At(int side, int lane, int row) => _cells[side, lane, row];
        internal Cell[,,] Cells => _cells;

        internal Vector3 HeroTarget(int side, int lane)
        {
            Vector3 rear = _cells[side, lane, 1].Center;
            if (Paired)
            {
                Vector3 origin = _cells[side, lane, 0].Center;
                return new Vector3(origin.x, rear.y, rear.z + (side == 0 ? -2.4f : 2.4f));
            }
            Vector3 forward = (_cells[side, lane, 0].Center - rear).normalized;
            return rear - forward * 1.22f + Vector3.up * .14f;
        }

        internal Cell Pick(Vector2 screenPoint)
        {
            Ray ray = _camera.ScreenPointToRay(screenPoint);
            int count = Physics.RaycastNonAlloc(ray, _pickHits, _camera.farClipPlane);
            Cell cell = null;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _pickHits[i];
                if (hit.distance >= nearest || !_pickTargets.TryGetValue(hit.collider, out Cell target)) continue;
                nearest = hit.distance;
                cell = target;
            }
            return cell;
        }

        internal Piece Put(Unit unit)
        {
            if (!_pieces.TryGetValue(unit.uid, out Piece piece))
            {
                piece = CreatePiece(unit);
                _pieces.Add(unit.uid, piece);
                piece.Cell.Occupants++;
            }
            return piece;
        }

        internal bool TryPiece(int uid, out Piece piece) => _pieces.TryGetValue(uid, out piece);

        internal void Remove(int uid)
        {
            if (!_pieces.TryGetValue(uid, out Piece piece)) return;
            _pieces.Remove(uid);
            RemoveVisual(piece);
        }

        internal void ClearUnits()
        {
            foreach (Piece piece in _pieces.Values) RemoveVisual(piece);
            _pieces.Clear();
        }

        private void RemoveVisual(Piece piece)
        {
            piece.Cell.Occupants--;
            _pickTargets.Remove(piece.Collider);
            piece.Root.gameObject.SetActive(false);
            Destroy(piece.Root.gameObject);
        }

        internal void ClearEffects()
        {
            StopAllCoroutines();
            foreach (Transform child in _effects)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        internal void Highlight(Cell cell, Color? color)
        {
            if (!color.HasValue)
            {
                if (cell.Rim.HasPropertyBlock()) cell.Rim.SetPropertyBlock(null);
                if (cell.HideRimWhenIdle) cell.Rim.enabled = false;
                return;
            }
            _effectBlock.Clear();
            Color tint = color.Value;
            if (cell.HideRimWhenIdle)
            {
                tint.a = .62f;
                cell.Rim.enabled = true;
            }
            if (LargeCards) _effectBlock.SetFloat("_Pulse", 1f);
            _effectBlock.SetColor(TintId, tint);
            cell.Rim.SetPropertyBlock(_effectBlock);
        }

        internal void ClearHighlights()
        {
            foreach (Cell cell in _cells) Highlight(cell, null);
        }

        internal bool MarkObjective(int lane, bool marked)
        {
            MeshRenderer ring = _cells[(int)Side.Player, lane, 0].Objective;
            if (!ring) return false;
            ring.enabled = marked;
            return true;
        }

        internal static Vector3 StatPoint(Cell cell, Camera camera)
        {
            return cell.Center + Vector3.up * PieceStandHeight +
                camera.transform.rotation * new Vector3(0, .06f, -.55f);
        }

        internal void ApplyTerrain(TerrainState[] terrain)
        {
            foreach (Cell cell in _cells)
            {
                TerrainState side = terrain[(int)cell.Side];
                SetTerrain(cell.LaneTerrain, side.Lane(cell.Lane));
                SetTerrain(cell.RowTerrain, side.Row(cell.Row));
            }
        }

        private MeshRenderer TerrainSurface(Transform tile, string name, float height)
        {
            return TerrainSurface(tile, name, height, new Vector2(1.98f, 1.46f));
        }

        private MeshRenderer TerrainSurface(Transform tile, string name, float height, Vector2 size)
        {
            var surface = Surface(tile, name, _quad, _shadow, Vector3.up * height,
                new Vector3(size.x, size.y, 1));
            surface.transform.localRotation = Quaternion.Euler(90, 0, 0);
            surface.enabled = false;
            return surface;
        }

        private void SetTerrain(MeshRenderer surface, TerrainSlot slot)
        {
            surface.enabled = slot.has;
            if (!slot.has) return;
            if (!_terrainMaterials.TryGetValue(slot.kind, out Material material))
            {
                Color color;
                switch (slot.kind)
                {
                    case TerrainKind.Lava: color = new Color(1f, .28f, .09f, .52f); break;
                    case TerrainKind.Thorns: color = new Color(.40f, .82f, .32f, .44f); break;
                    default: color = new Color(1f, .82f, .42f, .48f); break;
                }
                material = GlowMaterial(color);
                material.SetFloat("_TerrainPattern", (int)slot.kind + 1);
                _terrainMaterials.Add(slot.kind, material);
            }
            surface.sharedMaterial = material;
        }

        private void OnDestroy()
        {
            if (!_layout && _backdrop && Application.isPlaying) Destroy(_backdrop.gameObject);
            foreach (Object asset in _runtimeAssets)
                if (asset && Application.isPlaying) Destroy(asset);
        }
        private T Own<T>(T asset) where T : Object
        {
            _runtimeAssets.Add(asset);
            return asset;
        }

        private Material StageMaterial(Color tint, float stone = 0f, Texture texture = null, bool blend = false)
        {
            var material = Own(new Material(_shader));
            material.SetColor("_Tint", tint);
            material.SetFloat("_Stone", stone);
            if (texture) material.SetTexture("_MainTex", texture);
            if (blend)
            {
                material.SetFloat("_SrcBlend", (int)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0);
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            return material;
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private MeshRenderer Surface(Transform parent, string name, Mesh mesh, Material material,
            Vector3 position, Vector3 scale)
        {
            Transform surface = Child(parent, name);
            surface.localPosition = position;
            surface.localScale = scale;
            surface.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = surface.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private void Slab(Transform parent, string name, Material surface, Vector3 position, Vector3 size)
        {
            Surface(parent, name, _stone, surface, position, size);
        }

        private void BuildStage(Texture panorama, float lift, bool boss)
        {
            _world = Child(transform, "Snowbound Ruins");
            _effects = Child(_world, "Battle effects");
            _stone = CreateStoneMesh();
            _quad = Own(new Mesh { name = "Card plane" });
            _quad.vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(.5f, .5f), new Vector3(-.5f, .5f) };
            _quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            _quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            _quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            _quad.RecalculateNormals();
            _ring = CreateCircleMesh(0.90f);
            _disc = CreateCircleMesh(0f);

            _camera.orthographic = true;
            if (!_layout || _layout.Panorama)
            {
                _camera.nearClipPlane = 0.1f;
                _camera.farClipPlane = 80f;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = new Color32(12, 18, 30, 255);
            }
            _playerRim = StageMaterial(new Color32(112, 169, 190, 255), 0.24f);
            _enemyRim = StageMaterial(new Color32(176, 129, 138, 255), 0.24f);
            _goldStone = StageMaterial(Gold);
            _pieceBack = StageMaterial(new Color32(21, 35, 47, 255), 0.3f);
            _shadow = StageMaterial(new Color32(4, 9, 20, 166), blend: true);
            _iceEffect = StageMaterial(Ice);
            _goldEffect = StageMaterial(Gold);
            _impactEffect = StageMaterial(Impact);
            BuildEffects();

            if (_layout)
            {
                var pose = _layout.CameraPose;
                _camera.transform.SetPositionAndRotation(pose.position, pose.rotation);
                _backdrop = _layout.Panorama;
                BindLayout();
                Frame();
                _layout.Show(boss);
                return;
            }

            _camera.transform.SetPositionAndRotation(new Vector3(0, 12f, -12.05f), Quaternion.Euler(46f, 0f, 0f));
            _camera.transform.position -= _camera.transform.up * lift;
            _backdrop = Surface(_camera.transform, "Snowbound panorama", _quad,
                StageMaterial(new Color32(142, 151, 182, 255), texture: panorama),
                new Vector3(0, 0, 45), Vector3.one).transform;
            Frame();
            BuildSnow();

            var rock = StageMaterial(boss ? new Color32(72, 64, 108, 255) : new Color32(64, 84, 108, 255), 1);
            var frost = StageMaterial(boss ? new Color32(107, 95, 151, 255) : new Color32(92, 116, 143, 255), .85f);
            var edge = StageMaterial(boss ? new Color32(134, 120, 176, 255) : new Color32(113, 147, 164, 255), .66f);
            var slate = StageMaterial(boss ? new Color32(38, 31, 59, 255) : new Color32(28, 45, 63, 255), .95f);
            var inlay = StageMaterial(boss ? new Color32(150, 127, 189, 255) : new Color32(104, 124, 155, 255), .65f);
            var pale = StageMaterial(boss ? new Color32(178, 160, 205, 255) : new Color32(156, 181, 191, 255), .6f);
            var beacon = StageMaterial(boss ? new Color32(196, 153, 255, 255) : new Color32(232, 164, 96, 255));
            var friend = StageMaterial(boss ? new Color32(50, 66, 98, 255) : new Color32(50, 75, 94, 255), .68f);
            var foe = StageMaterial(boss ? new Color32(92, 59, 95, 255) : new Color32(76, 68, 87, 255), .68f);
            Slab(_world, "Foundation", slate, new Vector3(0, -.52f, 0), new Vector3(8.85f, .47f, 8.46f));
            Slab(_world, "Hewn stone", rock, new Vector3(0, -.30f, 0), new Vector3(8.68f, .35f, 8.32f));
            Slab(_world, "Frosted coping", edge, new Vector3(0, -.106f, 0), new Vector3(8.52f, .13f, 8.20f));
            Slab(_world, "Slate platform", slate, new Vector3(0, -.018f, 0), new Vector3(8.33f, .12f, 8.05f));

            for (int side = 0; side < 2; side++)
            for (int lane = 0; lane < 3; lane++)
            for (int row = 0; row < 2; row++)
            {
                float depth = row == 0 ? 1.14f : 2.98f;
                Vector3 center = new Vector3((lane - 1) * 2.32f, 0.16f, side == 0 ? -depth : depth);
                var cell = new Cell { Side = (Side)side, Lane = lane, Row = row, Center = center };
                _cells[side, lane, row] = cell;
                Transform tile = Child(_world, $"{cell.Side} {lane + 1}/{row + 1}");
                tile.localPosition = center - Vector3.up * .06f;
                Slab(tile, "Stone base", rock, Vector3.zero, new Vector3(2.24f, .17f, 1.72f));
                cell.Rim = Surface(tile, "Carved rim", _stone, side == 0 ? _playerRim : _enemyRim,
                    Vector3.up * .077f, new Vector3(2.19f, .048f, 1.67f));
                Slab(tile, "Slate", side == 0 ? friend : foe, Vector3.up * .105f, new Vector3(2.09f, .05f, 1.57f));
                cell.LaneTerrain = TerrainSurface(tile, "Lane terrain", .135f);
                cell.RowTerrain = TerrainSurface(tile, "Row terrain", .140f);
                var mark = Surface(tile, "Carved diamond", _quad, inlay, Vector3.up * .145f, new Vector3(.20f, .20f, 1));
                mark.transform.localRotation = Quaternion.Euler(90, 45, 0);
                var target = tile.gameObject.AddComponent<BoxCollider>();
                target.center = Vector3.up * .10f;
                target.size = new Vector3(2.23f, .1f, 1.72f);
                _pickTargets.Add(target, cell);
            }

            Slab(_world, "Center channel", rock, new Vector3(0, .09f, 0), new Vector3(7.53f, .08f, .36f));
            Slab(_world, "Center inlay", pale, new Vector3(0, .137f, 0), new Vector3(7.7f, .025f, .035f));
            for (int lane = 0; lane < 3; lane++)
            {
                Transform diamond = Surface(_world, "Lane seal", _quad, beacon, _cells[0, lane, 0].Center - new Vector3(0, .006f, -1.14f),
                    new Vector3(.20f, .20f, 1)).transform;
                diamond.localRotation = Quaternion.Euler(90, 45, 0);
            }

            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 4.02f;
                Slab(_world, "Side rail", frost, new Vector3(x, .03f, 0), new Vector3(.30f, .21f, 7.75f));
                foreach (float z in new[] { -3.58f, 3.58f })
                {
                    Slab(_world, "Corner footing", rock, new Vector3(x, .15f, z), new Vector3(.56f, .32f, .55f));
                    Slab(_world, "Corner post", frost, new Vector3(x, .39f, z), new Vector3(.38f, .28f, .37f));
                    Slab(_world, "Frost on post", pale, new Vector3(x, .55f, z), new Vector3(.44f, .07f, .43f));
                    Slab(_world, "Beacon", beacon, new Vector3(x, .592f, z), new Vector3(.15f, .035f, .15f));
                }
            }
        }

        private void BindLayout()
        {
            for (int side = 0; side < 2; side++)
            for (int lane = 0; lane < 3; lane++)
            for (int row = 0; row < 2; row++)
            {
                Battle25DLayout.CellBinding binding = _layout.GetCell(side, lane, row);
                var cell = new Cell
                {
                    Side = (Side)side, Lane = lane, Row = row, Center = binding.Anchor.position,
                    Rim = binding.Rim, LaneTerrain = binding.LaneTerrain, RowTerrain = binding.RowTerrain
                };
                if (LargeCards)
                {
                    // 保留原有格位和碰撞体的绑定。空位底色与选中描边使用同一张面。
                    var pad = TerrainSurface(_world, "Deployment slot", 0, binding.SurfaceSize);
                    pad.transform.position = cell.Center;
                    var ink = StageMaterial(side == 0 ? new Color32(122, 199, 240, 255)
                        : new Color32(232, 157, 142, 255), blend: true);
                    ink.SetFloat("_Slot", 1);
                    ink.renderQueue = 2950;
                    pad.sharedMaterial = ink;
                    pad.enabled = true;
                    cell.Rim = pad;
                }
                _cells[side, lane, row] = cell;
                BoxCollider target = binding.Target ? binding.Target : BuildCellSurface(cell, binding.SurfaceSize);
                _pickTargets.Add(target, cell);
            }
        }

        private BoxCollider BuildCellSurface(Cell cell, Vector2 size)
        {
            Transform tile = Child(_world, $"{cell.Side} {cell.Lane + 1}/{cell.Row + 1} overlays");
            tile.position = cell.Center;
            Vector2 inset = size * .93f;
            cell.LaneTerrain = TerrainSurface(tile, "Lane terrain", .016f, inset);
            cell.RowTerrain = TerrainSurface(tile, "Row terrain", .022f, inset);
            cell.Rim = TerrainSurface(tile, "Selection highlight", .030f, inset);
            if (cell.Side == Side.Player && cell.Row == 0)
            {
                cell.Objective = Surface(tile, "Objective ring", _ring, _goldRune, Vector3.up * .038f,
                    new Vector3(inset.x * .74f, 1, inset.y * .81f));
                _effectBlock.Clear();
                _effectBlock.SetColor(TintId, new Color(1f, .76f, .40f, .58f));
                cell.Objective.SetPropertyBlock(_effectBlock);
                cell.Objective.enabled = false;
            }
            cell.HideRimWhenIdle = true;
            var target = tile.gameObject.AddComponent<BoxCollider>();
            target.size = new Vector3(size.x, .14f, size.y);
            return target;
        }

        internal void Frame(float scale = 1)
        {
            float aspect = _camera.aspect;
            float minimumHeight = _layout ? _layout.MinimumViewHeight : 5.05f;
            float minimumWidth = _layout ? _layout.MinimumViewWidth : 5.65f;
            _camera.orthographicSize = Mathf.Max(minimumHeight, minimumWidth / aspect) * scale;
            if (!_backdrop) return;
            if (Grid)
                _backdrop.position = _camera.transform.position + _camera.transform.forward * 45f;
            float height = _camera.orthographicSize * 2;
            float imageHeight = height * Mathf.Max(1f, aspect / (16f / 9f));
            _backdrop.localScale = new Vector3(imageHeight * 16f / 9f, imageHeight, 1);
        }

        private Mesh CreateStoneMesh()
        {
            const float cut = .085f;
            var corners = new[]
            {
                new Vector2(-.5f + cut, -.5f), new Vector2(.5f - cut, -.5f), new Vector2(.5f, -.5f + cut),
                new Vector2(.5f, .5f - cut), new Vector2(.5f - cut, .5f), new Vector2(-.5f + cut, .5f),
                new Vector2(-.5f, .5f - cut), new Vector2(-.5f, -.5f + cut)
            };
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            Vector3 At(int index, float height) => new Vector3(corners[index].x, height, corners[index].y);
            void Add(Vector3 point, Vector3 normal) { vertices.Add(point); normals.Add(normal); }
            for (int i = 0; i < corners.Length; i++)
            {
                int j = (i + 1) % corners.Length;
                int start = vertices.Count;
                Add(Vector3.up * .5f, Vector3.up);
                Add(At(j, .5f), Vector3.up);
                Add(At(i, .5f), Vector3.up);
                triangles.AddRange(new[] { start, start + 1, start + 2 });
                start = vertices.Count;
                Vector3 normal = Vector3.Cross(Vector3.up, At(j, 0) - At(i, 0)).normalized;
                Add(At(i, -.5f), normal);
                Add(At(j, -.5f), normal);
                Add(At(j, .5f), normal);
                Add(At(i, .5f), normal);
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            var mesh = Own(new Mesh { name = "Chamfered stone" });
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, new Vector2[vertices.Count]);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        private Mesh CreateCircleMesh(float inner)
        {
            const int segments = 48;
            var vertices = new Vector3[(segments + 1) * 2];
            var triangles = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * (2f * Mathf.PI / segments);
                Vector3 edge = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * .5f;
                vertices[i * 2] = edge;
                vertices[i * 2 + 1] = edge * inner;
                if (i == segments) continue;
                int v = i * 2;
                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 1;
                triangles[t + 4] = v + 3;
                triangles[t + 5] = v + 2;
            }
            var mesh = Own(new Mesh { name = inner > 0 ? "Rune ring" : "Contact disc", vertices = vertices, triangles = triangles });
            mesh.RecalculateNormals();
            return mesh;
        }

        // 模型与 104px 的随从信息层共用基准宽度，整体缩放也作用于碰撞体。
        internal const float CardWidth = 1.26f;
        private const float FaceScale = CardWidth / 1.04f;
        private const float CardHeight = CardWidth * 144f / 140f;

        private Piece CreatePiece(Unit unit)
        {
            Cell cell = _cells[(int)unit.side, unit.lane, unit.row];
            bool woodenCard = _layout && _layout.UseWoodenCards;
            Transform root = Child(_world, unit.name);
            root.position = cell.Center + Vector3.up * PieceStandHeight;
            Material rim = unit.fused ? _goldStone : unit.side == Side.Player ? _playerRim : _enemyRim;
            bool framed = _layout && !woodenCard;
            if (!framed)
            {
                Surface(root, "Contact shadow", _disc, _shadow, new Vector3(0, -.019f, .04f), new Vector3(1.48f, 1, .88f));
                Slab(root, "Stand", _pieceBack, Vector3.up * .027f, new Vector3(.99f, .13f, .51f));
                Slab(root, "Stand inlay", woodenCard ? _pieceBack : rim, Vector3.up * .094f, new Vector3(.92f, .035f, .46f));
            }
            Transform art = Child(root, "Portrait");
            if (framed)
            {
                art.rotation = _camera.transform.rotation;
                // 沿视线抬离棋盘，保持卡面朝向镜头且下沿不会被格子遮挡。
                art.localPosition = LargeCards ? art.up * .09f - art.forward * 1.42f
                    : art.up * .055f - art.forward * .85f;
                art.localScale = Vector3.one * PortraitScale;
            }
            else if (woodenCard)
            {
                BuildWoodenCard(art, rim);
            }
            else
            {
                art.rotation = _camera.transform.rotation;
                art.localPosition = Vector3.up * .78f + art.up * .09f;
                Surface(art, "Border", _quad, rim, new Vector3(0, 0, .018f), new Vector3(1.26f, 1.08f, 1));
                Surface(art, "Bezel", _quad, _pieceBack, new Vector3(0, 0, .009f), new Vector3(1.19f, 1.015f, 1));
            }
            Surface(art, "Artwork", _quad, Portrait(unit.artIds.FirstOrDefault()),
                Vector3.forward * (woodenCard ? WoodenArtworkDepth : 0f), framed ? new Vector3(.96f * FaceScale, .98f * FaceScale, 1) : new Vector3(1.12f, .945f, 1));
            if (!woodenCard)
                Surface(art, "Portrait frame", _quad, Portrait(ArtIds.PortraitFrame),
                    Vector3.back * .005f, framed ? new Vector3(CardWidth, CardHeight, 1) : new Vector3(1.23f, 1.055f, 1));
            if (unit.fused && unit.artIds.Length > 1)
            {
                var corner = framed ? new Vector3(.266f * FaceScale, .225f * FaceScale, -.016f) : new Vector3(.43f, -.30f, -.016f);
                Surface(art, "Material border", _quad, _goldStone, corner, new Vector3(.39f, .36f, 1));
                Surface(art, "Material portrait", _quad, Portrait(unit.artIds[1]), corner - Vector3.forward * .008f,
                    new Vector3(.32f, .29f, 1));
            }
            var hit = art.gameObject.AddComponent<BoxCollider>();
            if (woodenCard)
            {
                hit.center = Vector3.forward * .05f;
                hit.size = new Vector3(WoodenCardWidth, WoodenCardHeight, .18f);
            }
            else if (framed)
            {
                // 名字条也属于当前随从，避免点击下沿时落到相邻空格。
                const float labelHeight = .20f * FaceScale;
                hit.center = Vector3.down * (labelHeight * .5f);
                hit.size = new Vector3(CardWidth, CardHeight + labelHeight, .12f);
            }
            else hit.size = new Vector3(1.26f, 1.08f, .12f);
            _pickTargets.Add(hit, cell);

            return new Piece { Root = root, Portrait = art, Faces = art.GetComponentsInChildren<MeshRenderer>(), Collider = hit, Cell = cell };
        }

        private Material Portrait(string id)
        {
            id = id ?? "";
            if (!_portraits.TryGetValue(id, out Material material))
            {
                Texture texture = Ui.Spr(id)?.texture;
                material = StageMaterial(texture ? Color.white : new Color32(69, 107, 125, 255), texture: texture, blend: id == ArtIds.PortraitFrame);
                _portraits.Add(id, material);
            }
            return material;
        }

        internal static IEnumerator Settle(Transform target, float duration, float from)
        {
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                target.localScale = Vector3.one * Mathf.Lerp(from, 1f, Mathf.SmoothStep(0, 1, elapsed / duration));
                yield return null;
            }
            target.localScale = Vector3.one;
        }

        internal IEnumerator Burst(Vector3 center, Color color, int count, float duration)
        {
            center.y += .13f;
            Material glow = color == Gold ? _goldEffect : color == Ice ? _iceEffect : _impactEffect;
            Transform ring = Surface(_effects, "Impact ring", _ring, glow, center, Vector3.one).transform;
            var shards = new Transform[count];
            for (int i = 0; i < count; i++)
                shards[i] = Surface(_effects, "Ice shard", _quad, glow, center, Vector3.one).transform;

            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                float t = elapsed / duration;
                ring.localScale = Vector3.one * Mathf.Lerp(.32f, 1.72f, t);
                for (int i = 0; i < count; i++)
                {
                    float angle = i * 6.2832f / count;
                    Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    shards[i].position = center + radial * (.28f + t * (.78f + i % 3 * .12f)) +
                        Vector3.up * (Mathf.Sin(t * Mathf.PI) * (.20f + i % 3 * .14f));
                    shards[i].localScale = Vector3.one * (.10f * (1f - t));
                    shards[i].rotation = _camera.transform.rotation * Quaternion.Euler(0, 0, i * 43f);
                }
                yield return null;
            }
            Destroy(ring.gameObject);
            foreach (Transform shard in shards) Destroy(shard.gameObject);
        }

    }
}
