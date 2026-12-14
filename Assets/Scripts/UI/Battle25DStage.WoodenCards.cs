using System.Collections.Generic;
using UnityEngine;

namespace CardGame.UI
{
    public sealed partial class Battle25DStage
    {
        private const float WoodenCardWidth = 1.30f;
        private const float WoodenCardHeight = 1.14f;
        private const float WoodenArtworkDepth = .013f;
        private Mesh _woodenCardMesh;
        private Material[] _woodenCardMaterials;

        private void BuildWoodenCard(Transform portrait, Material allegiance)
        {
            if (!_woodenCardMesh)
            {
                _woodenCardMesh = Own(CreateWoodenCardMesh());
                _woodenCardMaterials = new[]
                {
                    StageMaterial(new Color32(145, 101, 65, 255), .24f, Own(CreateWoodGrain())),
                    StageMaterial(new Color32(81, 78, 73, 255), .34f),
                    StageMaterial(new Color32(164, 134, 97, 255), .47f),
                    StageMaterial(new Color32(36, 30, 25, 255))
                };
            }

            portrait.rotation = _camera.transform.rotation * Quaternion.Euler(-14f, 0f, 0f);
            portrait.localPosition = Vector3.up * .105f + portrait.up * (WoodenCardHeight * .5f)
                - portrait.forward * .045f;

            var shell = Surface(portrait, "Beveled wood and iron", _woodenCardMesh, _woodenCardMaterials[0],
                Vector3.zero, Vector3.one);
            shell.sharedMaterials = _woodenCardMaterials;
            Slab(portrait, "Allegiance inlay", allegiance, new Vector3(0f, -.52f, -.018f),
                new Vector3(.30f, .044f, .023f));
        }

        private static Mesh CreateWoodenCardMesh()
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            Vector3[] back = CardOutline(1.22f, 1.06f, .075f, .120f);
            Vector3[] backBevel = CardOutline(WoodenCardWidth, WoodenCardHeight, .087f, .092f);
            Vector3[] shoulder = CardOutline(WoodenCardWidth, WoodenCardHeight, .087f, .022f);
            Vector3[] front = CardOutline(1.250f, 1.088f, .070f, -.017f);
            Vector3[] lip = CardOutline(1.171f, .997f, .025f, -.017f);
            Vector3[] recess = CardOutline(1.145f, .972f, .011f, .025f);

            AddBand(back, backBevel, 0);
            AddBand(backBevel, shoulder, 0);
            AddBand(shoulder, front, 2);
            AddBand(front, lip, 1);
            AddBand(lip, recess, 3);
            AddCap(back, 0, false);
            AddCap(recess, 3, true);

            var mesh = new Mesh { name = "Beveled battle card shell" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = triangles.Length;
            for (int material = 0; material < triangles.Length; material++)
                mesh.SetTriangles(triangles[material], material);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;

            void AddVertex(Vector3 position)
            {
                vertices.Add(position);
                uv.Add(new Vector2(position.x / WoodenCardWidth + .5f, position.y / WoodenCardHeight + .5f));
            }

            void AddBand(Vector3[] from, Vector3[] to, int material)
            {
                var indices = triangles[material];
                for (int i = 0; i < from.Length; i++)
                {
                    int next = (i + 1) % from.Length;
                    int first = vertices.Count;
                    AddVertex(from[i]);
                    AddVertex(from[next]);
                    AddVertex(to[next]);
                    AddVertex(to[i]);
                    indices.Add(first);
                    indices.Add(first + 2);
                    indices.Add(first + 1);
                    indices.Add(first);
                    indices.Add(first + 3);
                    indices.Add(first + 2);
                }
            }

            void AddCap(Vector3[] outline, int material, bool frontFacing)
            {
                int first = vertices.Count;
                foreach (Vector3 position in outline) AddVertex(position);
                for (int i = 1; i < outline.Length - 1; i++)
                {
                    triangles[material].Add(first);
                    triangles[material].Add(first + (frontFacing ? i + 1 : i));
                    triangles[material].Add(first + (frontFacing ? i : i + 1));
                }
            }
        }

        private static Vector3[] CardOutline(float width, float height, float corner, float depth)
        {
            float x = width * .5f, y = height * .5f;
            return new[]
            {
                new Vector3(-x + corner, -y, depth), new Vector3(x - corner, -y, depth),
                new Vector3(x, -y + corner, depth), new Vector3(x, y - corner, depth),
                new Vector3(x - corner, y, depth), new Vector3(-x + corner, y, depth),
                new Vector3(-x, y - corner, depth), new Vector3(-x, -y + corner, depth)
            };
        }

        private static Texture2D CreateWoodGrain()
        {
            const int width = 128, height = 64;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = "Weathered card wood grain",
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float bend = Mathf.PerlinNoise(x * .018f, y * .048f);
                    float streak = Mathf.PerlinNoise(x * .014f, y * .42f + bend * 1.8f);
                    byte shade = (byte)Mathf.RoundToInt(Mathf.Lerp(145f, 253f, streak));
                    pixels[y * width + x] = new Color32(shade, shade, shade, 255);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
