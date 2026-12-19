using System;
using System.Collections.Generic;
using RebirthClient.Persistent;
using UnityEngine;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace UltrawideLoading;

/// <summary>
/// The company logos when the game starts are 16:9 videos, and the game zooms them in like the loading pictures.
/// This shows them whole. Their backgrounds aren't quite black, so each side carries on with the colours of the
/// video's own edge, live, and fades to black.
/// </summary>
internal static class Intro
{
    private static IntroContainer _container;
    private static VideoPlayer _video;
    private static EdgeGlow _left, _right;
    private static Canvas _canvas;
    private static bool _failed;
    private static readonly List<(VideoPlayer video, VideoAspectRatio own)> _fitted = new();

    public static void Find()
    {
        if (_failed || _container != null) return;
        foreach (var found in Object.FindObjectsByType<IntroContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            _container = found;
            Plugin.Logger.LogInfo($"Found the intro, {found._videoPlayer?.Length ?? 0} videos");
#if PREVIEW
            foreach (var video in found._videoPlayer) Preview.Describe(video);
#endif
            break;
        }
    }

    public static void Refresh()
    {
        if (_failed) return;
        if (_container == null)
        {
            if (_canvas != null) Clear();
            return;
        }
        try { Step(); }
        catch (Exception e)
        {
            _failed = true;
            Plugin.Logger.LogWarning($"The intro goes back to the game's own look: {e}");
            try { Fit(false); } catch { }
            Clear();
        }
    }

    private static void Step()
    {
        float width = Screen.width, height = Screen.height;
        bool wide = height > 0f && width / height > WideScreen.Widest;
        Fit(wide);
        _video = wide ? Playing() : null;
        var picture = _video == null ? null : _video.texture;
        if (picture == null)
        {
            if (_canvas != null) _canvas.enabled = false;
            return;
        }
        if (_canvas == null) Build();
        _canvas.enabled = true;
        float shown = height * picture.width / picture.height;
        _left.Show(picture, width, height, shown, _video.targetCameraAlpha);
        _right.Show(picture, width, height, shown, _video.targetCameraAlpha);
    }

    // Only the players the game draws straight to the camera, zoomed in; anything else isn't what this mod knows.
    private static void Fit(bool whole)
    {
        if (whole == _fitted.Count > 0) return;
        if (!whole)
        {
            foreach (var (video, own) in _fitted) if (video != null) video.aspectRatio = own;
            _fitted.Clear();
            return;
        }
        foreach (var video in _container._videoPlayer)
        {
            if (video == null || !OnCamera(video) || video.aspectRatio == VideoAspectRatio.FitInside) continue;
            _fitted.Add((video, video.aspectRatio));
            video.aspectRatio = VideoAspectRatio.FitInside;
        }
    }

    private static bool OnCamera(VideoPlayer video) =>
        video.renderMode == VideoRenderMode.CameraNearPlane || video.renderMode == VideoRenderMode.CameraFarPlane;

    private static VideoPlayer Playing()
    {
        int at = _container._activeVideoIndex;
        var all = _container._videoPlayer;
        if (all == null || at < 0 || at >= all.Length) return null;
        var video = all[at];
        return video != null && video.isActiveAndEnabled && video.isPrepared && video.frame >= 0 && OnCamera(video) && video.aspectRatio == VideoAspectRatio.FitInside ? video : null;
    }

    private static void Build()
    {
        var go = new GameObject("UltrawideLoading Intro");
        Object.DontDestroyOnLoad(go);
        _canvas = go.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = -1000; // the game's own texts stay on top
        _left = new EdgeGlow(go.transform, left: true);
        _right = new EdgeGlow(go.transform, left: false);
    }

    private static void Clear()
    {
        _left?.Dispose();
        _right?.Dispose();
        _left = _right = null;
        if (_canvas != null) Object.Destroy(_canvas.gameObject);
        _canvas = null;
    }
}

/// <summary>One side of the intro: the video's outermost columns, stretched to the edge of the screen and fading out.</summary>
internal sealed class EdgeGlow
{
    private const int Columns = 24;
    private const int Rows = 64;
    /// <summary>The second video is badly encoded along its edges (up to 32 of 3840 columns, worst while it fades): the glow
    /// covers that strip and takes its colours from just inside.</summary>
    private const float Border = 0.01f;
    private const float Sampled = 0.005f;

    private readonly bool _isLeft;
    private readonly CanvasRenderer _back, _glow;
    private readonly Mesh _mesh;
    private readonly RenderTexture _edge;
    private Vector3 _built;

    public EdgeGlow(Transform canvas, bool left)
    {
        _isLeft = left;
        // Black underneath: while a video fades, the strip the glow covers must not shine through it.
        _back = Layer(canvas, left ? "Left Back" : "Right Back");
        _glow = Layer(canvas, left ? "Left" : "Right");
        _mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
        _edge = new RenderTexture(1, Rows, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        {
            filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
        };
        _edge.Create();
    }

    public void Show(Texture picture, float width, float height, float shown, float alpha)
    {
        // The outer half percent of the picture, averaged down to one column.
        var strip = RenderTexture.GetTemporary(4, Rows * 8, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        strip.filterMode = FilterMode.Bilinear;
        var half = RenderTexture.GetTemporary(2, Rows * 2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        half.filterMode = FilterMode.Bilinear;
        var before = RenderTexture.active;
        Graphics.Blit(picture, strip, new Vector2(Sampled, 1f), new Vector2(_isLeft ? Border : 1f - Border - Sampled, 0f));
        Graphics.Blit(strip, half);
        Graphics.Blit(half, _edge);
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(strip);
        RenderTexture.ReleaseTemporary(half);

        var size = new Vector3(width, height, shown);
        if (size != _built)
        {
            _built = size;
            Shape(width / 2f, height / 2f, shown * (0.5f - Border));
            foreach (var layer in new[] { _back, _glow })
            {
                layer.materialCount = 1;
                layer.SetMaterial(Canvas.GetDefaultCanvasMaterial(), 0);
                layer.SetMesh(_mesh);
                layer.SetTexture(_edge);
            }
            _back.SetColor(Color.black);
        }
        _glow.SetAlpha(alpha);
    }

    private static CanvasRenderer Layer(Transform canvas, string name)
    {
        var go = new GameObject(name);
        var rect = go.AddComponent<RectTransform>();
        rect.SetParent(canvas, false);
        rect.anchoredPosition = Vector2.zero;
        return go.AddComponent<CanvasRenderer>();
    }

    private void Shape(float halfWidth, float halfHeight, float halfShown)
    {
        var points = new Vector3[(Columns + 1) * 2];
        var uv = new Vector2[points.Length];
        var colors = new Color[points.Length];
        var triangles = new int[Columns * 6];
        float sign = _isLeft ? -1f : 1f;
        for (int i = 0; i <= Columns; i++)
        {
            float t = i / (float)Columns, fade = 1f - t * t * (3f - 2f * t);
            float x = sign * Mathf.Lerp(halfShown, halfWidth, t);
            for (int top = 0; top < 2; top++)
            {
                points[i * 2 + top] = new Vector3(x, top == 0 ? -halfHeight : halfHeight, 0f);
                uv[i * 2 + top] = new Vector2(0.5f, top);
                colors[i * 2 + top] = new Color(fade, fade, fade, 1f);
            }
        }
        for (int i = 0, n = 0; i < Columns; i++)
        {
            int a = i * 2;
            foreach (int corner in new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }) triangles[n++] = corner;
        }
        _mesh.Clear();
        _mesh.vertices = points;
        _mesh.uv = uv;
        _mesh.colors = colors;
        _mesh.triangles = triangles;
    }

    public void Dispose()
    {
        if (_mesh != null) Object.Destroy(_mesh);
        if (_edge != null) { _edge.Release(); Object.Destroy(_edge); }
    }
}
