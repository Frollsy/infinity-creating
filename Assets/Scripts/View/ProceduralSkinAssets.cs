using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>Small code-generated effects used when external Content is absent.</summary>
    public static class ProceduralSkinAssets
    {
        static Sprite[] dust;
        static Sprite[] sparks;

        public static Sprite[] DustFrames()
        {
            if (dust != null) return dust;
            dust = new Sprite[4];
            for (int frame = 0; frame < dust.Length; frame++)
                dust[frame] = Diamond(frame);
            return dust;
        }

        public static Sprite[] SparkFrames()
        {
            if (sparks != null) return sparks;
            Color[] colors =
            {
                new Color32(0xFF, 0xFF, 0x00, 0xFF),
                new Color32(0xFF, 0xFF, 0x00, 0xFF),
                new Color32(0x00, 0xFF, 0x00, 0xFF),
                new Color32(0x00, 0xFF, 0xFF, 0xFF),
                new Color32(0xFF, 0x00, 0x00, 0xFF),
            };
            sparks = new Sprite[colors.Length];
            for (int i = 0; i < colors.Length; i++)
                sparks[i] = Square(colors[i]);
            return sparks;
        }

        static Sprite Diamond(int frame)
        {
            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var clear = new Color(1f, 1f, 1f, 0f);
            var white = Color.white;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int distance = Mathf.Abs(x - 4) + Mathf.Abs(y - 4);
                    bool edge = distance == 4 && ((x + y + frame) & 1) == 0;
                    tex.SetPixel(x, y, edge ? white : clear);
                }
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f);
        }

        static Sprite Square(Color color)
        {
            const int size = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f);
        }
    }
}
