#if PREVIEW
using System.IO;
using RebirthClient.Common.Loading;
using UnityEngine;
using UnityEngine.Video;

namespace UltrawideLoading;

/// <summary>Test builds only (-p:Preview=true): config/ultrawide-preview.txt holds the number of the
/// picture to show, -1 for none, 100 for the update check, 200 for the game's own look until the next start.</summary>
internal static class Preview
{
    private static readonly string File = Path.Combine(BepInEx.Paths.ConfigPath, "ultrawide-preview.txt");
    private static string _last = "";
    private static float _next;

    /// <summary>How the game set up a video of the intro.</summary>
    public static void Describe(VideoPlayer v) =>
        Plugin.Logger.LogInfo($"[preview] intro video {v.name}: {v.renderMode}, {v.aspectRatio}, alpha {v.targetCameraAlpha}, camera {v.targetCamera?.name ?? "none"}, target {v.targetTexture?.name ?? "none"}, prepared {v.isPrepared}, on {v.isActiveAndEnabled}");

    public static void Tick(LoadingScreen screen)
    {
        if (screen == null || Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.1f;
        if (!System.IO.File.Exists(File)) return;
        var text = System.IO.File.ReadAllText(File).Trim();
        if (text == _last || !int.TryParse(text, out int n)) return;
        _last = text;
        if (n == 200) { Screens.Off(); return; }
        if (n < 0) { screen.gameObject.SetActive(false); Plugin.Logger.LogInfo("[preview] off"); return; }
        if (n == 100)
        {
            // The update check only shows on some starts: put it on as the game would.
            foreach (var check in Object.FindObjectsByType<RebirthClient.Menu.GameUpdate.GameUpdateScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Plugin.Logger.LogInfo($"[preview] update check, was {(check.gameObject.activeInHierarchy ? "on" : "off")}");
                check.gameObject.SetActive(true);
            }
            return;
        }
        var sprite = LoadingScreen.BackgroundSprite.FindByIndex((VenueIndex)(byte)n, screen._backgroundSprites, screen._defaultLoadingSprite);
        screen._backgroundImage.sprite = sprite;
        screen.gameObject.SetActive(true);
        Plugin.Logger.LogInfo($"[preview] {(VenueIndex)(byte)n}: {sprite?.name}");
    }
}
#endif
