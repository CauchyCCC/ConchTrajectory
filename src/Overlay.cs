using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using ConchTrajectory.Core;
using Object = UnityEngine.Object;

namespace ConchTrajectory;

/// <summary>One dynamic mesh per style. Vertex alpha varies along the path, independent of dash count.</summary>
internal sealed class Overlay : IDisposable
{
    private const int AtlasWidth = 256, Row = 64;
    private readonly List<Vector3> positions = new(512);
    private readonly List<Vector2> uvs = new(512);
    private readonly List<Color32> colors = new(512);
    private readonly List<int> indices = new(768);
    private readonly Texture2D texture;
    private readonly Material material;
    private readonly GameObject root;
    private readonly MeshRenderer renderer;
    private readonly Mesh mesh;
    private readonly StrokeStyle options;
    private readonly float[] distances = new float[Route.Capacity + 2];
    private readonly bool bakeTint;
    private float width, dash, gap;
    private Color32 tint;
    private string? lastColor;
    private float lastAlpha;

    internal Mesh Mesh => mesh;
    internal Material Material => material;
    internal MeshRenderer Renderer => renderer;
    internal bool Visible => renderer.enabled;

    internal Overlay(StrokeStyle options)
    {
        this.options = options;
        Shader shader = Shader.Find("Sprites/Default");
        // Both shaders multiply the atlas by vertex colour, including its alpha.
        if (!shader || !shader.isSupported) shader = Shader.Find("UI/Default");
        if (!shader || !shader.isSupported) shader = Shader.Find("Unlit/Transparent");
        if (!shader || !shader.isSupported) throw new InvalidOperationException("No transparent sprite shader available.");
        bakeTint = shader.name == "Unlit/Transparent";
        texture = new Texture2D(AtlasWidth, Row * 2, TextureFormat.RGBA32, true)
        {
            name = "CT strokes", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave
        };
        material = new Material(shader)
        {
            name = "CT translucent strokes", hideFlags = HideFlags.HideAndDontSave,
            mainTexture = texture, renderQueue = 3195
        };
        mesh = new Mesh { name = "CT paths", hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
        mesh.MarkDynamic();
        root = new GameObject("ConchTrajectory Overlay") { hideFlags = HideFlags.HideAndDontSave };
        Object.DontDestroyOnLoad(root);
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        renderer = root.AddComponent<MeshRenderer>();
        renderer.enabled = false;
        renderer.sharedMaterial = material;
        // Silksong sorts opaque scenery, actors and fades into separate 2D sorting layers.
        // "Over" sits in front of world geometry and below the HUD and inventory.
        int over = SortingLayer.NameToID("Over");
        renderer.sortingLayerID = over;
        renderer.sortingOrder = over != 0 ? 20 : 30000;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.allowOcclusionWhenDynamic = false;
    }

    internal void Begin()
    {
        positions.Clear(); uvs.Clear(); colors.Clear(); indices.Clear();
        bool geometryChanged = width != options.Width.Value || dash != options.Dash.Value || gap != options.Gap.Value;
        if (geometryChanged ||
            lastColor != options.Color.Value || lastAlpha != options.Opacity.Value)
        {
            width = options.Width.Value; dash = options.Dash.Value; gap = options.Gap.Value;
            lastColor = options.Color.Value; lastAlpha = options.Opacity.Value;
            tint = options.Tint;
            if (geometryChanged || bakeTint) MakeAtlas();
        }
    }

    private void MakeAtlas()
    {
        // Lower half repeats a rounded dash. Upper half contains a circular marker.
        // A narrow dark rim keeps both legible against bright scenery.
        var data = new Color32[AtlasWidth * Row * 2];
        float period = dash + gap;
        float r = Mathf.Min(width / 2, dash / 2);
        float halfSegment = Mathf.Max(0, dash * .5f - r);
        for (int y = 0; y < 2 * Row; ++y)
        for (int x = 0; x < AtlasWidth; ++x)
        {
            bool dot = y >= Row;
            if (dot && Mathf.Abs(x - AtlasWidth/2) > Row/2) continue;
            float a = (x + .5f) / AtlasWidth - .5f;
            float b = ((y % Row) + .5f) / Row - .5f;
            // Square texel footprint for the marker. Unequal UV density blurs small
            // circles vertically when Unity selects a mip level for the longest axis.
            float dx = dot ? a * (AtlasWidth / Row) * 2.75f : Mathf.Max(0, Mathf.Abs(a) * period - halfSegment) / r;
            float dy = dot ? b * 2.75f : b * 4;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float edge = dot ? 1.25f : 1.61f;
            if (d >= edge) continue;
            float intensity = 1f - .9f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.88f, 1.06f, d));
            float alpha = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(edge - .16f, edge, d));
            alpha *= Mathf.Lerp(.77f, 1f, intensity);
            var col = new Color(intensity, intensity, intensity, alpha);
            if (bakeTint) col *= (Color)tint;
            data[y * AtlasWidth + x] = col;
        }
        texture.SetPixels32(data);
        texture.Apply(true, false);
    }

    internal void Add(Route path, float z, Vector2 start)
    {
        if (path.Count < 2 || tint.a == 0) return;
        float radius = Mathf.Min(width, dash);
        float dot = options.DotRadius.Value * 1.375f;
        float period = dash + gap;
        float strength = options.Fade;
        // Every shot starts its own distance scale at the visible (interpolated)
        // shell, including when the physics solver reuses a trimmed path.
        distances[0] = 0;
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 a = i == 1 ? start : path.Points[i - 1].Unity(), b = path.Points[i].Unity();
            Vector2 delta = b - a;
            float length = delta.magnitude;
            distances[i] = distances[i - 1] + (V.Finite(length) ? length : 0);
            if (length < .0001f || !V.Finite(length)) continue;
            var normal = new Vector2(-delta.y, delta.x) * (radius / length);
            float trimA = path.Turns[i-1] == Side.None ? 0 : options.DotRadius.Value;
            float trimB = path.Turns[i] == Side.None ? 0 : options.DotRadius.Value;
            if (trimA + trimB >= length) continue;
            a += delta * (trimA / length);
            b -= delta * (trimB / length);
            length -= trimA + trimB;
            // Keep UVs anchored at the same endpoint across fade stops. The
            // distance metric includes the gaps trimmed around the bounce dots.
            float from = distances[i - 1] + trimA, to = distances[i] - trimB;
            float u = .5f - length / period;
            Color32 colour = At(tint, from, strength);
            if (strength > 0)
            {
                Vector2 startPoint = a;
                for (float stop = PathFade.NextStop(from); stop < to; stop = PathFade.NextStop(stop))
                {
                    var cut = Vector2.Lerp(startPoint, b, (stop - from) / length);
                    float cutU = .5f - (to - stop) / period;
                    var next = At(tint, stop, strength);
                    Quad(a, cut, normal, z, u, cutU, 0, colour, next);
                    a = cut; u = cutU; colour = next;
                }
            }
            Quad(a, b, normal, z, u, .5f, 0, colour, At(tint, to, strength));
        }
        if (dot <= 0) return;
        Color32 accent = tint;
        accent.a = (byte)Math.Min(255, (int)(tint.a * 1.27f));
        for (int i = 1; i < path.Count; ++i)
        {
            if (path.Turns[i] == Side.None) continue;
            Vector2 p = path.Points[i].Unity();
            const float halfU = Row * .5f / AtlasWidth;
            var marker = At(accent, distances[i], strength);
            Quad(p - Vector2.right * dot, p + Vector2.right * dot, Vector2.up * dot, z - .001f,
                .5f - halfU, .5f + halfU, .5f, marker, marker);
        }
    }

    private static Color32 At(Color32 tint, float distance, float strength)
    {
        tint.a = PathFade.Alpha(tint.a, distance, strength);
        return tint;
    }

    private void Quad(Vector2 a, Vector2 b, Vector2 n, float z, float u0, float u1, float v, Color32 start, Color32 end)
    {
        int k = positions.Count;
        positions.Add(new Vector3(a.x - n.x, a.y - n.y, z));
        positions.Add(new Vector3(a.x + n.x, a.y + n.y, z));
        positions.Add(new Vector3(b.x + n.x, b.y + n.y, z));
        positions.Add(new Vector3(b.x - n.x, b.y - n.y, z));
        uvs.Add(new Vector2(u0, v)); uvs.Add(new Vector2(u0, v + .5f));
        uvs.Add(new Vector2(u1, v + .5f)); uvs.Add(new Vector2(u1, v));
        colors.Add(start); colors.Add(start); colors.Add(end); colors.Add(end);
        indices.Add(k); indices.Add(k + 1); indices.Add(k + 2);
        indices.Add(k); indices.Add(k + 2); indices.Add(k + 3);
    }

    internal void Submit(Camera? camera)
    {
        if (positions.Count == 0) { Hide(); return; }
        if (camera && (camera!.cullingMask & (1 << root.layer)) == 0)
        {
            if ((camera.cullingMask & (1 << 17)) != 0) root.layer = 17;
            else if ((camera.cullingMask & (1 << 14)) != 0) root.layer = 14;
        }
        mesh.Clear();
        mesh.SetVertices(positions);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0, true);
        renderer.enabled = true;
    }

    internal void Hide()
    {
        if (renderer && renderer.enabled) renderer.enabled = false;
    }

    public void Dispose()
    {
        Hide();
        Object.Destroy(root); Object.Destroy(mesh); Object.Destroy(material); Object.Destroy(texture);
    }
}
