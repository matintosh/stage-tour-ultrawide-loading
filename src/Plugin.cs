using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using RebirthClient.Common.Loading;
using RebirthClient.Menu.GameUpdate;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UltrawideLoading;

/// <summary>
/// The game's loading pictures are 16:9 and get blown up until they cover the screen, so a 21:9 or 32:9 screen only
/// shows a band out of the middle. This shows them whole, at the screen's height, and fills what's left beside them.
/// The logo videos of the intro get the same treatment (Intro.cs).
/// At 16:9 and narrower nothing changes.
/// </summary>
[BepInPlugin(Guid, Name, Version)]
public class Plugin : BasePlugin
{
    public const string Guid = "com.stagetourmod.ultrawideloading";
    public const string Name = "UltrawideLoading";
    public const string Version = "1.1.0";

    internal static ManualLogSource Logger;

    public override void Load()
    {
        Logger = Log;
        try { new Harmony(Guid).PatchAll(typeof(UpdateScreenHook)); }
        catch (Exception e) { Log.LogWarning($"The update check screen stays as it is: {e.Message}"); }
        AddComponent<Driver>();
        // Right before the screen is drawn: a load often freezes the game on the loading screen's very first frame.
        try { Canvas.add_preWillRenderCanvases(new Action(Screens.Refresh)); }
        catch (Exception e) { Log.LogInfo($"No hook before drawing, once a frame will do: {e.Message}"); }
        Log.LogInfo($"{Name} {Version} loaded");
    }
}

/// <summary>The "checking for updates" screen when the game starts: the same picture, in the menu's own scene.</summary>
[HarmonyPatch]
internal static class UpdateScreenHook
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameUpdateScreen), nameof(GameUpdateScreen.Start))]
    private static void Postfix(GameUpdateScreen __instance)
    {
        try { Screens.Add(__instance.transform, "update check"); }
        catch (Exception e) { Plugin.Logger.LogWarning($"Update check screen: {e.Message}"); }
    }
}

public class Driver : MonoBehaviour
{
    public Driver(IntPtr ptr) : base(ptr) { }

    private LoadingScreen _loading;
    private float _next;

    private void Update()
    {
        if (_loading == null && Time.unscaledTime >= _next)
        {
            _next = Time.unscaledTime + 0.25f;
            Intro.Find();
            foreach (var screen in Object.FindObjectsByType<LoadingScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                _loading = screen;
                Screens.Add(screen.transform, "loading");
                Screens.Expect(screen);
                break;
            }
        }
        Screens.Prepare();
        Intro.Refresh();
#if PREVIEW
        Preview.Tick(_loading);
#endif
    }

    private void LateUpdate() => Screens.Refresh();
}

/// <summary>Every screen with a loading picture, and the sides painted for each picture so far.</summary>
internal static class Screens
{
    private const int Rows = 216;

    private static readonly List<WideScreen> All = new();
    private static readonly Queue<Sprite> Coming = new();
    private static readonly Dictionary<int, Texture2D> Painted = new();
    private static readonly Dictionary<int, Task<Paint>> Painting = new();
    private static float _aspect;
    private static bool _failed;

    private sealed class Paint { public byte[] Pixels; public int Width; }

    public static void Add(Transform root, string what)
    {
        All.RemoveAll(s => s.Gone || s.Is(root));
        var screen = WideScreen.On(root);
        if (screen == null) { Plugin.Logger.LogWarning($"The {what} screen isn't built as expected; leaving it alone"); return; }
        All.Add(screen);
        Plugin.Logger.LogInfo($"Found the {what} screen, {screen.Aspect:0.00}:1");
        Refresh();
    }

    /// <summary>Gets the venues' pictures ready ahead of the first load, so none is painted while one is on.</summary>
    public static void Expect(LoadingScreen screen)
    {
        try
        {
            Coming.Enqueue(screen._defaultLoadingSprite);
            foreach (VenueIndex venue in Enum.GetValues(typeof(VenueIndex)))
                Coming.Enqueue(LoadingScreen.BackgroundSprite.FindByIndex(venue, screen._backgroundSprites, screen._defaultLoadingSprite));
        }
        catch (Exception e) { Plugin.Logger.LogInfo($"Pictures will be painted as they show: {e.Message}"); }
    }

    /// <summary>One small step a frame: shrink a picture here, paint its sides on another thread.</summary>
    public static void Prepare()
    {
        if (_failed || Coming.Count == 0 || _aspect <= WideScreen.Widest || Painting.Count > 0) return;
        var sprite = Coming.Dequeue();
        if (sprite == null || Painted.ContainsKey(sprite.GetInstanceID())) return;
        try { Start(sprite); }
        catch (Exception e) { Fail(e); }
    }

    public static void Refresh()
    {
        if (_failed) return;
        try
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i].Gone) All.RemoveAt(i);
            foreach (var screen in All) screen.Refresh();
            Collect();
        }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>The sides for a picture on a screen this wide; waits for them if they're still being painted.</summary>
    public static Texture2D For(Sprite sprite, float aspect)
    {
        Fit(aspect);
        int id = sprite.GetInstanceID();
        if (Painted.TryGetValue(id, out var ready)) return ready;
        if (!Painting.TryGetValue(id, out var task)) task = Start(sprite);
        return Finish(id, task);
    }

    /// <summary>Another window size needs other sides.</summary>
    public static void Fit(float aspect)
    {
        if (Mathf.Abs(aspect - _aspect) < 0.005f) return;
        foreach (var task in Painting.Values) task.Wait();
        Painting.Clear();
        foreach (var old in Painted.Values) if (old != null) Object.Destroy(old);
        Painted.Clear();
        _aspect = aspect;
    }

    private static Task<Paint> Start(Sprite sprite)
    {
        var small = Shrink(sprite, out int w, out int h);
        float picture = sprite.rect.width / sprite.rect.height, screen = _aspect;
        var task = Task.Run(() =>
        {
            var pixels = Sides.Paint(small, w, h, picture, screen, Rows, out int width);
            return new Paint { Pixels = pixels, Width = width };
        });
        Painting[sprite.GetInstanceID()] = task;
        return task;
    }

    private static void Collect()
    {
        if (Painting.Count == 0) return;
        foreach (var id in new List<int>(Painting.Keys))
            if (Painting[id].IsCompleted) Finish(id, Painting[id]);
    }

    private static Texture2D Finish(int id, Task<Paint> task)
    {
        var paint = task.GetAwaiter().GetResult();
        Painting.Remove(id);
        var tex = new Texture2D(paint.Width, Rows, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var pin = GCHandle.Alloc(paint.Pixels, GCHandleType.Pinned);
        try { tex.LoadRawTextureData(pin.AddrOfPinnedObject(), paint.Pixels.Length); }
        finally { pin.Free(); }
        tex.Apply(false, false);
        tex.name = "UltrawideLoading Sides";
        tex.hideFlags = HideFlags.HideAndDontSave; // the game drops unused assets between scenes
        return Painted[id] = tex;
    }

    // The game's pictures can't be read directly, so the graphics card makes a small copy that can.
    private static byte[] Shrink(Sprite sprite, out int w, out int h)
    {
        w = 128;
        h = 72;
        var source = sprite.texture;
        var part = sprite.rect;
        var scale = new Vector2(part.width / source.width, part.height / source.height);
        var offset = new Vector2(part.x / source.width, part.y / source.height);
        var before = RenderTexture.active;
        RenderTexture from = null;
        Texture2D copy = null;
        try
        {
            // Halving step by step averages every pixel; one jump would skip most of them.
            for (int step = 8; step >= 1; step /= 2)
            {
                var to = RenderTexture.GetTemporary(w * step, h * step, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                to.filterMode = FilterMode.Bilinear;
                if (from == null) Graphics.Blit(source, to, scale, offset);
                else { Graphics.Blit(from, to); RenderTexture.ReleaseTemporary(from); }
                from = to;
            }
            RenderTexture.active = from;
            copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            byte[] pixels = copy.GetRawTextureData();
            return pixels;
        }
        finally
        {
            RenderTexture.active = before;
            if (from != null) RenderTexture.ReleaseTemporary(from);
            if (copy != null) Object.Destroy(copy);
        }
    }

#if PREVIEW
    public static void Off()
    {
        _failed = true;
        foreach (var screen in All) screen.Restore();
        Plugin.Logger.LogInfo("[preview] the game's own look");
    }
#endif

    private static void Fail(Exception e)
    {
        _failed = true;
        Plugin.Logger.LogError($"Loading screens go back to the game's own look: {e}");
        foreach (var screen in All) try { screen.Restore(); } catch { }
    }
}

/// <summary>One of the game's screens with a loading picture: the picture, the sides over it, the text and icon.</summary>
internal sealed class WideScreen
{
    private const float PictureAspect = 16f / 9f;
    /// <summary>Screens up to this wide keep the game's own look: the crop is a sliver.</summary>
    public const float Widest = PictureAspect * 1.02f;

    /// <summary>Room the text and icon take beside the picture, corner margin included.</summary>
    private const float BesideWidth = 420f;

    private RectTransform _root;
    private Image _picture;
    private AspectRatioFitter _fitter;
    private RawImage _sides;
    private readonly List<(RectTransform rect, Vector2 min, Vector2 max)> _beside = new();
    private Vector2 _size;
    private int _shown;
    private bool _wide;

    public bool Gone => _root == null || _picture == null || _fitter == null;
    public bool Is(Transform root) => _root != null && _root.GetInstanceID() == root.GetInstanceID();
    public float Aspect => _root.rect.height > 0f ? _root.rect.width / _root.rect.height : 0f;

    public static WideScreen On(Transform root)
    {
        var background = root.Find("Background");
        var screen = new WideScreen
        {
            _root = root.TryCast<RectTransform>(),
            _picture = background == null ? null : background.GetComponent<Image>(),
            _fitter = background == null ? null : background.GetComponent<AspectRatioFitter>(),
        };
        if (screen.Gone) return null;
        // "Loading..." and its icon belong near the picture, not in the far corners of the screen.
        foreach (var name in new[] { "Status Text", "Online Music Not Rated Text", "Loading Icon" })
        {
            var rect = root.Find(name)?.TryCast<RectTransform>();
            if (rect != null) screen._beside.Add((rect, rect.offsetMin, rect.offsetMax));
        }
        return screen;
    }

    public void Refresh()
    {
        var size = _root.rect.size;
        if (size.x < 1f || size.y < 1f) return;
        float aspect = size.x / size.y;
        if (size != _size)
        {
            _size = size;
            _shown = 0;
            _wide = aspect > Widest;
            if (_wide) { Screens.Fit(aspect); Frame((size.x - size.y * PictureAspect) / 2f); }
            else Restore();
        }
        if (!_wide || !_root.gameObject.activeInHierarchy) return;

        var sprite = _picture.sprite;
        int id = sprite == null ? 0 : sprite.GetInstanceID();
        if (id == _shown && _sides != null) return;
        _shown = id;
        if (_sides == null) _sides = MakeSides();
        _sides.gameObject.SetActive(sprite != null);
        if (sprite != null) _sides.texture = Screens.For(sprite, aspect);
    }

    private void Frame(float side)
    {
        _fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        // Just outside the picture, on the soft part, where they read best and leave the poster alone.
        side = Mathf.Max(0f, side - BesideWidth);
        foreach (var (rect, min, max) in _beside)
        {
            // Stretched across the screen: in from both ends. Hung on a corner: the whole thing moves in.
            bool across = rect.anchorMin.x != rect.anchorMax.x;
            bool right = rect.anchorMin.x > 0.5f;
            rect.offsetMin = new Vector2(min.x + (across || !right ? side : -side), min.y);
            rect.offsetMax = new Vector2(max.x + (across || right ? -side : side), max.y);
        }
    }

    public void Restore()
    {
        _wide = false;
        _fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        foreach (var (rect, min, max) in _beside)
        {
            rect.offsetMin = min;
            rect.offsetMax = max;
        }
        if (_sides != null) _sides.gameObject.SetActive(false);
    }

    private RawImage MakeSides()
    {
        var go = new GameObject("UltrawideLoading Sides") { layer = _picture.gameObject.layer };
        var rect = go.AddComponent<RectTransform>();
        rect.SetParent(_root, false);
        rect.SetSiblingIndex(_picture.transform.GetSiblingIndex() + 1);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        var image = go.AddComponent<RawImage>();
        image.raycastTarget = false;
        return image;
    }
}
