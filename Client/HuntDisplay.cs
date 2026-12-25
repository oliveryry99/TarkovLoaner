using UnityEngine;

namespace TarkovLoaner.Client;

internal static class HuntDisplay
{
    private static Texture2D? sigil;
    private static GUIStyle? heading;
    private static GUIStyle? detail;
    private static float scale;
    private static float phase;
    private static readonly Color Red = new(1f, .16f, .14f);

    internal static void Load(string folder)
    {
        var path = Path.Combine(folder, "hunt.png");
        var texture = new Texture2D(2, 2);
        if (!File.Exists(path) || !ImageConversion.LoadImage(texture, File.ReadAllBytes(path)))
        {
            UnityEngine.Object.Destroy(texture);
            Hunt.Logger.LogWarning($"Cannot load {path}. Using text hunt alert.");
            return;
        }
        texture.hideFlags = HideFlags.HideAndDontSave;
        sigil = texture;
    }

    private static GUIStyle Style(int size, Color color) => new()
    {
        fontSize = Mathf.RoundToInt(size * scale),
        fontStyle = FontStyle.Bold,
        alignment = TextAnchor.MiddleLeft,
        normal = { textColor = color }
    };

    internal static void Draw(string warning, float? distance)
    {
        float next = Mathf.Clamp(Screen.height / 1080f, .85f, 2f);
        if (scale != next)
        {
            scale = next;
            heading = Style(22, Red);
            detail = Style(14, new Color(.96f, .94f, .87f));
        }
        float left = Screen.width * .5f - 124 * scale;
        float top = Screen.height * .105f;
        Rect Box(float x, float y, float w, float h) => new(left + x * scale, top + y * scale, w * scale, h * scale);
        void Paint(Rect area, Color tint, Texture? texture = null)
        {
            GUI.color = tint;
            GUI.DrawTexture(area, texture ?? Texture2D.whiteTexture);
        }

        float proximity = Mathf.Clamp01(1f - (distance ?? 150f) / 150f);
        int bars = distance.HasValue ? Mathf.Max(1, Mathf.RoundToInt(proximity * 12)) : 0;
        phase = Mathf.Repeat(phase + Time.unscaledDeltaTime / Mathf.Lerp(1.55f, .55f, proximity), 1f);
        float pulse = .5f + .5f * Mathf.Cos(phase * 2 * Mathf.PI);
        var previous = GUI.color;
        try
        {
            Paint(Box(0, 0, 248, 72), new Color(.035f, .04f, .045f, .83f));
            if (sigil)
            {
                float spread = 10 * phase;
                Paint(Box(3 - spread, 2 - spread, 68 + 2 * spread, 68 + 2 * spread),
                    new Color(1, .07f, .05f, .36f * (1 - phase)), sigil);
                Paint(Box(3, 2, 68, 68), new Color(1, .12f, .1f, .64f + pulse * .36f), sigil);
            }
            Paint(Box(72, 9, 1.5f, 54), Red);
            GUI.color = Color.white;
            GUI.Label(Box(85, 4, 160, 27), "HUNTED", heading);
            GUI.Label(Box(86, 30, 160, 21), warning, detail);
            for (int i = 0; i < 12; i++)
                Paint(Box(86 + 12.5f * i, 55, 11, 6), i < bars ? Red : new Color(.32f, .16f, .15f, .7f));
        }
        finally
        {
            GUI.color = previous;
        }
    }
}
