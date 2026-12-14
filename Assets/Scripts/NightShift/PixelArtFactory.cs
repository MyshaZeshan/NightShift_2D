using System.Collections.Generic;
using UnityEngine;

namespace NightShiftLastCheckout
{
    /// <summary>Small point-filtered fallback painter; authored sprite sheets are used for game art.</summary>
    public static class PixelArtFactory
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        const int Ppu = 32;

        static Sprite Make(string key, int width, int height, System.Action<Canvas> paint, Vector2 pivot = default)
        {
            if (cache.TryGetValue(key, out var sprite) && sprite) return sprite;
            var canvas = new Canvas(width, height); paint(canvas);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(canvas.pixels); texture.Apply(false, true);
            sprite = Sprite.Create(texture, new Rect(0, 0, width, height), pivot == default ? new Vector2(.5f, 0) : pivot, Ppu);
            sprite.name = key; cache[key] = sprite; return sprite;
        }

        public static Sprite Floor(int variant) => Make("Fallback floor " + (variant & 3), 32, 32, c =>
        {
            Color32 a = new Color32(69, 76, 79, 255), b = new Color32(56, 63, 67, 255), grout = new Color32(36, 43, 48, 255);
            c.Fill(0, 0, 32, 32, a); c.Fill(0, 0, 32, 1, grout); c.Fill(0, 31, 32, 32, grout); c.Fill(0, 0, 1, 32, grout); c.Fill(31, 0, 32, 32, grout);
            for (int y = 1; y < 31; y++) for (int x = 1; x < 31; x++) if (((x / 16 + y / 16 + variant) & 1) != 0) c.Set(x, y, b);
            for (int n = 0; n < 8; n++) c.Fill((n * 11 + variant * 3) % 28 + 2, (n * 17 + variant * 5) % 28 + 2, (n * 11 + variant * 3) % 28 + 3, (n * 17 + variant * 5) % 28 + 3, grout);
        }, new Vector2(.5f, .5f));

        public static Sprite Prop(string name)
        {
            if (name.Contains("wall")) return Make("Fallback brick", 32, 32, Brick, new Vector2(.5f, .5f));
            if (name == "Staff room") return Make("Fallback cold tile", 32, 32, c => { c.Fill(0, 0, 32, 32, new Color32(71, 103, 109, 255)); c.Fill(0, 15, 32, 16, new Color32(35, 56, 64, 255)); c.Fill(15, 0, 16, 32, new Color32(35, 56, 64, 255)); }, new Vector2(.5f, .5f));
            if (name == "Checkout counter") return Make("Fallback checkout", 64, 32, c => { c.Fill(0, 0, 64, 32, new Color32(36, 39, 46, 255)); c.Fill(2, 8, 62, 29, new Color32(94, 81, 70, 255)); c.Fill(4, 18, 60, 26, new Color32(137, 113, 85, 255)); c.Fill(4, 4, 60, 9, new Color32(180, 162, 130, 255)); });
            if (name == "Register") return Make("Fallback register", 32, 24, c => { c.Fill(2, 2, 30, 22, new Color32(42, 47, 53, 255)); c.Fill(6, 12, 26, 20, new Color32(107, 88, 67, 255)); c.Fill(8, 5, 24, 11, new Color32(116, 166, 156, 255)); });
            if (name == "Counter clutter") return Make("Fallback conveyor", 32, 16, c => { c.Fill(1, 2, 31, 14, new Color32(47, 53, 58, 255)); c.Fill(4, 5, 28, 11, new Color32(103, 112, 108, 255)); });
            if (name == "OPEN sign" || name == "CLOSED sign" || name == "EXIT sign") return Sign(name);
            if (name == "Staff room sign") return Make("Fallback staff sign", 64, 20, c => { c.Fill(0, 0, 64, 20, new Color32(35, 27, 33, 255)); c.Fill(3, 3, 61, 17, new Color32(124, 69, 59, 255)); c.Text("STAFF ONLY", 5, 7, new Color32(245, 201, 143, 255)); });
            return Make("Fallback " + name, 32, 32, Shelf);
        }

        static Sprite Sign(string name)
        {
            string text = name == "OPEN sign" ? "OPEN" : name == "EXIT sign" ? "EXIT" : "CLOSED";
            int width = name == "CLOSED sign" ? 48 : 32;
            return Make("Fallback " + name, width, 12, c => { c.Fill(0, 0, width, 12, new Color32(25, 26, 33, 255)); c.Fill(2, 2, width - 2, 10, name == "OPEN sign" ? new Color32(51, 131, 92, 255) : new Color32(155, 43, 47, 255)); c.Text(text, (width - text.Length * 6) / 2, 3, new Color32(255, 227, 169, 255)); });
        }
        static void Brick(Canvas c)
        {
            c.Fill(0, 0, 32, 32, new Color32(75, 64, 62, 255)); c.Fill(0, 0, 32, 2, new Color32(43, 44, 49, 255)); c.Fill(0, 16, 32, 17, new Color32(43, 44, 49, 255)); c.Fill(15, 2, 16, 16, new Color32(43, 44, 49, 255)); c.Fill(7, 17, 8, 32, new Color32(43, 44, 49, 255)); c.Fill(24, 17, 25, 32, new Color32(43, 44, 49, 255)); c.Fill(0, 0, 32, 3, new Color32(152, 120, 88, 255));
        }
        static void Shelf(Canvas c)
        {
            c.Fill(0, 0, 32, 32, new Color32(35, 33, 39, 255)); c.Fill(2, 2, 30, 30, new Color32(111, 77, 51, 255)); c.Fill(3, 13, 29, 15, new Color32(45, 43, 46, 255)); c.Fill(3, 25, 29, 27, new Color32(45, 43, 46, 255));
            for (int x = 5; x < 28; x += 4) { c.Fill(x, 5, x + 2, 11, new Color32((byte)(91 + x * 3), (byte)(75 + (x % 2) * 45), (byte)(132 - x), 255)); c.Fill(x, 17, x + 2, 23, new Color32((byte)(181 - x), (byte)(81 + x * 2), 62, 255)); }
            c.Fill(2, 28, 30, 30, new Color32(184, 139, 87, 255));
        }
        sealed class Canvas
        {
            readonly int width, height; public readonly Color32[] pixels; public Canvas(int width, int height) { this.width = width; this.height = height; pixels = new Color32[width * height]; }
            public void Set(int x, int y, Color color) { if (x >= 0 && x < width && y >= 0 && y < height) pixels[y * width + x] = color; }
            public void Fill(int x0, int y0, int x1, int y1, Color color) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) Set(x, y, color); }
            public void Text(string value, int x, int y, Color color) { foreach (char ch in value) { if (ch != ' ') for (int row = 0; row < 7; row++) for (int col = 0; col < 5; col++) if (((ch * 13 + row * 7 + col * 3) & 3) == 0) Set(x + col, y + row, color); x += 6; } }
        }
    }
}
