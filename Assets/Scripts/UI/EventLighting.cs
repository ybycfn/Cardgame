using CardGame.Core;
using UnityEngine;

namespace CardGame.UI
{
    // Shader references ship with the Resources asset even when the test scene is excluded.
    // All offsets are relative to a prefab marker, in 1920 x 1080 design pixels.
    public sealed class EventLighting : ScriptableObject
    {
        public Shader interior, ink, spark;

        [System.Serializable]
        public struct Focus
        {
            public Vector2 artworkOffset, hitSize;
            public float tagOffset;
            public Focus(float x, float y, float width, float height, float tag)
            {
                artworkOffset = new Vector2(x, y);
                hitSize = new Vector2(width, height);
                tagOffset = tag;
            }
        }

        [System.Serializable]
        public struct Look
        {
            public Vector3 tint;
            public Focus main, left, right;
            public Focus At(int i) => i == 0 ? main : i == 1 ? left : right;
        }

        [Header("育婴堂")]
        public Look cradle = new()
        {
            tint = new Vector3(1.04f, 1.04f, 1.08f),
            main = new Focus(0, 0, 230, 200, 132),
            left = new Focus(0, 0, 170, 168, 116),
            right = new Focus(0, 0, 114, 188, 102)
        };

        [Header("山巅祭庭")]
        public Look altar = new()
        {
            tint = new Vector3(.97f, 1.03f, 1.07f),
            main = new Focus(0, 0, 260, 274, 162),
            left = new Focus(45, 15, 240, 165, 135),
            right = new Focus(34, 0, 158, 202, 110)
        };

        [Header("静滞旧屋")]
        public Look echo = new()
        {
            tint = new Vector3(.98f, 1.04f, .96f),
            main = new Focus(-7, 124, 443, 398, 4),
            left = new Focus(-5, -6, 323, 280, 107),
            right = new Focus(40, -10, 163, 505, 216)
        };

        internal Look For(ChapterEvent story) => story switch
        {
            ChapterEvent.Cradle => cradle,
            ChapterEvent.Altar => altar,
            _ => echo
        };
    }
}
