using System;
using System.IO;
using BepInEx;
using UnityEngine;

namespace ConchTrajectory.Lab;

public sealed partial class Lab
{
    // Test the production renderer itself with a copy of the game camera's projection,
    // layer mask and depth range. Compare in memory. No game pixels are written to disk.
    private void CheckProjection(Overlay overlay, Camera source)
    {
        var temp = new GameObject("CT projection test");
        var camera = temp.AddComponent<Camera>();
        camera.CopyFrom(source);
        camera.enabled = false;
        temp.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        const int w = 960, h = 540;
        var target = RenderTexture.GetTemporary(w,h,24);
        var tex = new Texture2D(w,h,TextureFormat.RGB24,false);
        var previous = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            Color32[] Render(bool visible)
            {
                overlay.Renderer.enabled = visible;
                camera.Render();
                RenderTexture.active = target;
                tex.ReadPixels(new Rect(0,0,w,h),0,0);
                return tex.GetPixels32();
            }
            var r = overlay.Renderer;
            int Measure(string mode)
            {
                var off = Render(false);
                var on = Render(true);
                int count = 0, changed = 0, lit = 0;
                for (int i = 0; i < on.Length; ++i)
                {
                    if (Math.Abs(on[i].g - off[i].g) > 30 && Math.Abs(on[i].b - off[i].b) > 20) ++count;
                    if (on[i].g != off[i].g) changed++;
                    if (on[i].g > 80) lit++;
                }
                Write($"PROJECTION {mode} pixels={count} changed={changed} lit={lit} visible={r.isVisible} viewport={camera.WorldToViewportPoint(r.bounds.center)} bounds={r.bounds} size={camera.pixelWidth}x{camera.pixelHeight}");
                return count;
            }
            int visible = Measure("main");
            Write($"PROJECTION layer={r.sortingLayerName} priority={r.sortingOrder}");
            Check(visible > 200 && r.isVisible, "Production renderer hidden by the game camera or a foreground mask");
        }
        finally
        {
            overlay.Renderer.enabled = true;
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Destroy(tex);
            Destroy(temp);
        }
    }

    // Render the live overlay mesh on a solid field. No game art or save data is captured.
    private int Capture(Overlay overlay, Vector2 center, string filename = "preview.png")
    {
        var offset = new Vector3(-2000, -3000, 0);
        var container = new GameObject("CT render test");
        var render = new GameObject("CT renderer") { layer = 31 };
        render.transform.SetParent(container.transform, false);
        render.transform.position = offset;
        render.AddComponent<MeshFilter>().sharedMesh = overlay.Mesh;
        render.AddComponent<MeshRenderer>().sharedMaterial = overlay.Material;
        var cam = container.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.orthographicSize = 4.5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.032f, .065f, .096f);
        cam.cullingMask = 1 << 31;
        cam.transform.position = (Vector3)center + offset - new Vector3(0, 0, 10);
        render.transform.position = offset;
        const int w = 1280, h = 720;
        var previous = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(w, h, 24);
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            var pixels = tex.GetPixels32();
            int highlights = 0;
            foreach (var color in pixels) if (color.g > 110) highlights++;
            Write($"PIXELS highlighted={highlights}");
            File.WriteAllBytes(Path.Combine(Paths.BepInExRootPath, filename), tex.EncodeToPNG());
            if (highlights < 100) throw new Exception("Overlay produced no visible pixels");
            return highlights;
        }
        finally
        {
            cam.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(tex);
            container.SetActive(false);
            Destroy(container);
        }
    }
}
