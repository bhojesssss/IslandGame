using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>Draws the pixel-art menu graphics: window frame, buttons, sliders, checkbox, background, and the pixel font.</summary>
static class MenuArt
{
    const string Folder = AssetsBuilder.Generated;
    const string FontSource = BuilderUtil.Root + "/Art/Fonts/PulauKristalPixel.ttf";
    const string FontAssetPath = BuilderUtil.Root + "/Art/Fonts/PulauKristalPixel SDF.asset";

    /// <summary>One texture pixel covers this many canvas units (canvas is 1920x1080).</summary>
    public const int Scale = 4;

    public static TMP_FontAsset Font => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
    public static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/{name}.png");

    public static void Build()
    {
        var outline = Rgb(0x070E15);
        Save("UiPanel", Frame(16, outline, Rgb(0xFFD45C), Rgb(0xB07A22), Rgb(0x13242F)), 4);
        Save("UiButton", ButtonFace(), 4);
        Save("UiSlot", Frame(12, outline, Rgb(0x2B4256), Rgb(0x1A2B39), Rgb(0x0B151D)), 4);
        Save("UiFill", Bar(), 2);
        Save("UiKnob", Knob(), 0);
        Save("UiCheck", Check(), 0);
        Save("MenuBackground", Background(), 0);
        Save("MenuCloud", Cloud(), 0);
        BuildFont();
    }

    static void Save(string name, Texture2D texture, int border)
    {
        string path = $"{Folder}/{name}.png";
        BuilderUtil.SaveSprite(texture, path, 100f / Scale, new Vector2(0.5f, 0.5f));
        if (border == 0) return;
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.spriteBorder = Vector4.one * border;
        importer.SaveAndReimport();
    }

    static void BuildFont()
    {
        if (Font != null) return; // keep the asset (and its GUID) once it exists
        AssetDatabase.ImportAsset(FontSource, ImportAssetOptions.ForceSynchronousImport);
        var source = AssetDatabase.LoadAssetAtPath<UnityEngine.Font>(FontSource);
        var font = TMP_FontAsset.CreateFontAsset(source, 80, 8, GlyphRenderMode.SDFAA, 1024, 1024);
        string characters = new(Enumerable.Range(32, 95).Select(i => (char)i).ToArray());
        font.TryAddCharacters(characters, out _);
        font.atlasPopulationMode = AtlasPopulationMode.Static;
        font.fallbackFontAssetTable = new() { TMP_Settings.defaultFontAsset }; // characters the pixel font lacks

        AssetDatabase.CreateAsset(font, FontAssetPath);
        font.atlasTexture.name = "Atlas";
        font.material.name = "Material";
        AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
        AssetDatabase.AddObjectToAsset(font.material, font);
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();
    }

    // ===================================================================== Widgets

    static Color32 Rgb(int hex) => new((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

    static void Fill(Texture2D t, int x, int y, int w, int h, Color32 color)
    {
        for (int j = y; j < y + h; j++)
        for (int i = x; i < x + w; i++)
            if (i >= 0 && j >= 0 && i < t.width && j < t.height) t.SetPixel(i, j, color);
    }

    /// <summary>RPG dialog frame: dark outline, border, darker inner border, fill, with stepped corners.</summary>
    static Texture2D Frame(int size, Color32 outline, Color32 border, Color32 inner, Color32 fill)
    {
        var t = PixelArt.New(size, size);
        Fill(t, 0, 0, size, size, outline);
        Fill(t, 1, 1, size - 2, size - 2, border);
        Fill(t, 2, 2, size - 4, size - 4, inner);
        Fill(t, 3, 3, size - 6, size - 6, fill);
        foreach (int x in new[] { 0, size - 1 })
        foreach (int y in new[] { 0, size - 1 })
        {
            t.SetPixel(x, y, Color.clear);
            t.SetPixel(x == 0 ? 1 : size - 2, y == 0 ? 1 : size - 2, outline);
        }
        t.Apply();
        return t;
    }

    /// <summary>Grey button with a lit top and a thick bottom edge; the Button component tints it.</summary>
    static Texture2D ButtonFace()
    {
        const int size = 12;
        var t = PixelArt.New(size, size);
        Fill(t, 0, 0, size, size, new Color32(25, 28, 34, 255));
        Fill(t, 1, 1, size - 2, size - 2, new Color32(215, 215, 215, 255));
        Fill(t, 1, size - 2, size - 2, 1, new Color32(255, 255, 255, 255));
        Fill(t, 1, 1, size - 2, 2, new Color32(135, 135, 140, 255));
        foreach (int x in new[] { 0, size - 1 })
        foreach (int y in new[] { 0, size - 1 }) t.SetPixel(x, y, Color.clear);
        t.Apply();
        return t;
    }

    static Texture2D Bar()
    {
        var t = PixelArt.New(6, 6);
        Fill(t, 0, 0, 6, 6, Rgb(0x4FD3E8));
        Fill(t, 0, 5, 6, 1, Rgb(0xB5F3FB));
        Fill(t, 0, 0, 6, 2, Rgb(0x2A8CA0));
        t.Apply();
        return t;
    }

    static Texture2D Knob() => PixelArt.FromPattern(new[]
    {
        ".oooooo.", "ohhhhhho", "ohggggdo", "ohggggdo", "ohggggdo", "ohggggdo",
        "ohggggdo", "ohggggdo", "ohggggdo", "ohggggdo", "oddddddo", ".oooooo.",
    }, new()
    {
        ['o'] = Rgb(0x070E15), ['h'] = Rgb(0xFFF0B0), ['g'] = Rgb(0xFFD45C), ['d'] = Rgb(0xB07A22),
    });

    static Texture2D Check() => PixelArt.FromPattern(new[]
    {
        "r.....r", "rr...rr", ".rr.rr.", "..rrr..", ".rr.rr.", "rr...rr", "r.....r",
    }, new() { ['r'] = Rgb(0xFF6A5C) });

    // ===================================================================== Main menu background

    const int W = 480, H = 270, Horizon = 104;

    static readonly int[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

    /// <summary>Picks a palette step for 0..1, mixing neighbouring steps with a dither pattern.</summary>
    static Color32 Ramp(Color32[] steps, float value, int x, int y)
    {
        float scaled = Mathf.Clamp01(value) * (steps.Length - 1);
        int index = (int)scaled;
        float threshold = (Bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
        if (scaled - index > threshold) index++;
        return steps[Mathf.Min(index, steps.Length - 1)];
    }

    static void Blend(Texture2D t, int x, int y, Color32 color, float amount)
    {
        if (x >= 0 && y >= 0 && x < W && y < H) t.SetPixel(x, y, Color.Lerp(t.GetPixel(x, y), color, amount));
    }

    /// <summary>The island at dusk seen from the beach, with the portal glowing on the far hill.</summary>
    static Texture2D Background()
    {
        var t = PixelArt.New(W, H);
        var random = new System.Random(12);

        // Sky and stars.
        var sky = new[] { 0xF2A65E, 0xD9776A, 0x9C5580, 0x5F4482, 0x37346E, 0x212752, 0x141B3C, 0x0D142C }.Select(Rgb).ToArray();
        for (int y = Horizon; y < H; y++)
        for (int x = 0; x < W; x++)
            t.SetPixel(x, y, Ramp(sky, Mathf.Pow((y - Horizon) / (float)(H - Horizon), 0.75f), x, y));
        for (int i = 0; i < 110; i++)
            Blend(t, random.Next(W), 178 + random.Next(H - 178), Rgb(0xFFFFFF), 0.25f + 0.6f * (float)random.NextDouble());

        // Moon.
        const int moonX = 438, moonY = 222, moonR = 19;
        for (int y = -moonR - 9; y <= moonR + 9; y++)
        for (int x = -moonR - 9; x <= moonR + 9; x++)
        {
            float d = Mathf.Sqrt(x * x + y * y);
            if (d <= moonR) t.SetPixel(moonX + x, moonY + y, x + y < -13 ? Rgb(0xD8CFA8) : Rgb(0xF7F0CF));
            else if (d <= moonR + 9) Blend(t, moonX + x, moonY + y, Rgb(0xF7F0CF), d <= moonR + 4 ? 0.16f : 0.07f);
        }
        foreach (var (x, y, r) in new[] { (-6, 5, 4), (7, -3, 3), (2, 10, 2), (-3, -9, 3) })
            for (int j = -r; j <= r; j++)
            for (int i = -r; i <= r; i++)
                if (i * i + j * j <= r * r) t.SetPixel(moonX + x + i, moonY + y + j, Rgb(0xE0D6AE));

        // Sea with the sunset glow and moonlight on it.
        var sea = new[] { 0x123349, 0x1A4A62, 0x2A6A7E, 0x5F7F8C, 0xC08A78 }.Select(Rgb).ToArray();
        for (int y = 0; y < Horizon; y++)
        for (int x = 0; x < W; x++) t.SetPixel(x, y, Ramp(sea, Mathf.Pow(y / (float)Horizon, 2.2f), x, y));
        for (int i = 0; i < 230; i++)
        {
            int y = 36 + random.Next(Horizon - 40), length = 2 + random.Next(4 + (Horizon - y) / 8), x = random.Next(W);
            for (int k = 0; k < length; k++) Blend(t, x + k, y, Rgb(0x9FD9DE), 0.28f);
        }
        for (int y = 38; y < Horizon; y += 2)
        {
            int half = 4 + (Horizon - y) / 6 + random.Next(4), shift = random.Next(5) - 2;
            for (int x = -half; x <= half; x++) Blend(t, moonX + shift + x, y, Rgb(0xF7F0CF), 0.5f);
        }

        // Far island: hills with a tree line, and the portal's light on the left one.
        int Hill(int x)
        {
            float left = 44f * Mathf.Exp(-Mathf.Pow((x - 112) / 62f, 2f)), right = 26f * Mathf.Exp(-Mathf.Pow((x - 318) / 74f, 2f));
            float middle = 13f * Mathf.Exp(-Mathf.Pow((x - 215) / 90f, 2f));
            return Mathf.RoundToInt(left + right + middle + 1.4f * Mathf.Sin(x * 0.35f) + 1.1f * Mathf.Sin(x * 0.83f)) - 3;
        }
        int peak = Horizon + Hill(112);
        for (int y = peak; y < H; y++)
        for (int x = -7; x <= 7; x++)
        {
            float fade = 1f - (y - peak) / (float)(H - peak);
            Blend(t, 112 + x, y, Rgb(0x6FE9F7), fade * (Mathf.Abs(x) <= 1 ? 0.75f : Mathf.Abs(x) <= 3 ? 0.4f : 0.15f));
        }
        for (int x = 0; x < W; x++)
        {
            int top = Hill(x);
            for (int y = 0; y < top; y++)
                t.SetPixel(x, Horizon + y, y > top - 3 ? Rgb(0x2C4A4C) : y < 3 ? Rgb(0x5A5560) : Rgb(0x1E363F));
            if (top <= 0) continue;
            for (int y = 1; y <= 4; y++) Blend(t, x, Horizon - y, Rgb(0x1E363F), 0.55f - y * 0.1f); // reflection
        }
        Fill(t, 106, peak - 1, 3, 9, Rgb(0x16272E)); // portal pillars
        Fill(t, 116, peak - 1, 3, 9, Rgb(0x16272E));

        // Beach in front, with foam along the water line.
        var sand = new[] { 0x8C7452, 0xA88C62, 0xC2A676, 0xCDB384 }.Select(Rgb).ToArray();
        for (int x = 0; x < W; x++)
        {
            int shore = 37 + Mathf.RoundToInt(3f * Mathf.Sin(x * 0.028f) + 1.5f * Mathf.Sin(x * 0.09f + 1f));
            for (int y = 0; y < shore; y++) t.SetPixel(x, y, Ramp(sand, y / 34f, x, y));
            t.SetPixel(x, shore, Rgb(0x86704F));
            t.SetPixel(x, shore + 1, Rgb(0xE6F4F1));
            if ((x / 3) % 3 != 0) t.SetPixel(x, shore + 2, Rgb(0xA8D6DA));
        }
        for (int i = 0; i < 90; i++) t.SetPixel(random.Next(W), random.Next(31), i % 3 == 0 ? Rgb(0xE2CB9E) : Rgb(0x7D6747));

        Palm(t, 26, 14, 76, 16);
        Palm(t, 452, 12, 88, -18);
        t.Apply();
        return t;
    }

    static void Palm(Texture2D t, int x, int y, int height, int lean)
    {
        int top = 0;
        for (int i = 0; i < height; i++)
        {
            float k = i / (float)height;
            top = x + Mathf.RoundToInt(lean * k * k);
            int half = k < 0.12f ? 4 : k < 0.5f ? 3 : 2;
            for (int j = -half; j <= half; j++)
                t.SetPixel(top + j, y + i, Mathf.Abs(j) == half ? Rgb(0x23170F) : i % 6 == 0 ? Rgb(0x4A3220) : j < 0 ? Rgb(0x8A6240) : Rgb(0x6B4A2E));
        }

        // Fronds: arcs that rise, then droop, with leaflets hanging from them.
        int crown = y + height;
        foreach (var (reach, rise) in new[] { (-44f, 8f), (44f, 8f), (-36f, 24f), (36f, 24f), (-20f, 34f), (20f, 34f) })
            for (int i = 0; i <= 46; i++)
            {
                float k = i / 46f;
                int px = top + Mathf.RoundToInt(reach * k), py = crown + Mathf.RoundToInt(rise * Mathf.Sin(k * 2.6f) - 26f * k * k);
                int leaf = Mathf.RoundToInt(9f * Mathf.Sin(Mathf.Clamp01(k * 1.05f) * Mathf.PI)) - (i % 3);
                for (int j = 1; j <= leaf; j++) Fill(t, px, py - j, 1, 1, j == leaf ? Rgb(0x10241D) : Rgb(0x24513A));
                Fill(t, px, py, 1, 2, Rgb(0x4C8A4A));
            }
        foreach (var (dx, dy) in new[] { (-4, -3), (2, -4), (-1, -7) })
        {
            Fill(t, top + dx, crown + dy, 5, 5, Rgb(0x3A2616));
            Fill(t, top + dx + 1, crown + dy + 2, 2, 2, Rgb(0x7A5434));
        }
    }

    static Texture2D Cloud()
    {
        var t = PixelArt.New(76, 20);
        var puffs = new[] { (14, 6, 7), (28, 9, 10), (43, 8, 9), (57, 6, 7), (66, 4, 5) };
        for (int y = 2; y < 20; y++)
        for (int x = 0; x < 76; x++)
            foreach (var (cx, cy, r) in puffs)
            {
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) > r * r) continue;
                bool lit = (x - cx) * (x - cx) + (y - cy + 3) * (y - cy + 3) > r * r;
                t.SetPixel(x, y, lit ? Rgb(0xC98F9C) : Rgb(0x7E5C86));
                if (lit) break;
            }
        t.Apply();
        return t;
    }
}
