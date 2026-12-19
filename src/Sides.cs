using System;

namespace UltrawideLoading;

/// <summary>
/// Paints what stands beside a 16:9 picture on a wider screen: the picture carried on past its own edges
/// (mirrored, so nothing jumps where they meet), out of focus and dimmer the further out it goes. The result lies over
/// the picture: clear in the middle, coming in softly along the picture's sides, solid beyond them.
/// No Unity types in here, so it can be checked without the game.
/// </summary>
internal static class Sides
{
    /// <summary>How far into the picture the sides reach, as a share of the picture's width.</summary>
    public const float Feather = 0.11f;
    /// <summary>Softness right beside the picture and at the screen's edge, as a share of the picture's height.</summary>
    private const float NearBlur = 0.075f, FarBlur = 0.15f;
    /// <summary>Brightness at the far edge of a 32:9 screen (1 = as the picture).</summary>
    private const float FarLight = 0.28f;

    private static readonly float[] ToLinear = MakeLinear();

    /// <param name="rgba">The picture, small (about 128x72), 4 bytes per pixel, rows in any order.</param>
    /// <param name="pictureAspect">Width over height the picture is shown at.</param>
    /// <param name="screenAspect">Width over height of the screen.</param>
    /// <param name="height">Rows wanted; the width follows from the screen.</param>
    public static byte[] Paint(byte[] rgba, int w, int h, float pictureAspect, float screenAspect, int height, out int width)
    {
        width = Math.Max(2, (int)Math.Round(height * screenAspect));
        var linear = new float[w * h * 3];
        for (int i = 0; i < w * h; i++)
        {
            float a = rgba[i * 4 + 3] / 255f;
            for (int c = 0; c < 3; c++) linear[i * 3 + c] = ToLinear[rgba[i * 4 + c]] * a;
        }
        var near = Blur(linear, w, h, NearBlur * h);
        var far = Blur(linear, w, h, FarBlur * h);

        float span = screenAspect / pictureAspect; // the screen's width in picture widths
        var result = new byte[width * height * 4];
        var random = new Random(7);
        for (int x = 0; x < width; x++)
        {
            float u = ((x + 0.5f) / width - 0.5f) * span + 0.5f;      // 0..1 is the picture itself
            float outside = u < 0f ? -u : u > 1f ? u - 1f : 0f;       // picture widths past its edge
            float inside = u < 0f || u > 1f ? 0f : Math.Min(u, 1f - u);
            float alpha = outside > 0f ? 1f : 1f - Smooth(inside / Feather);
            float soft = Smooth(outside / 0.22f);
            float light = 1f + (FarLight - 1f) * Smooth((outside + Feather * 0.5f) / (0.5f + Feather * 0.5f));
            byte a = (byte)Math.Round(alpha * 255f);
            float px = Mirror(u) * w - 0.5f;
            for (int y = 0; y < height; y++)
            {
                int o = (y * width + x) * 4;
                float py = (y + 0.5f) / height * h - 0.5f;
                // Half a step of noise either way keeps these long, dark gradients from showing bands.
                float noise = (float)random.NextDouble() - 0.5f;
                for (int c = 0; c < 3; c++)
                {
                    float v = Sample(near, w, h, px, py, c);
                    if (soft > 0f) v += (Sample(far, w, h, px, py, c) - v) * soft;
                    result[o + c] = ToByte(v * light, noise);
                }
                result[o + 3] = a;
            }
        }
        return result;
    }

    private static float Smooth(float t)
    {
        t = t < 0f ? 0f : t > 1f ? 1f : t;
        return t * t * (3f - 2f * t);
    }

    private static float Mirror(float u)
    {
        u = Math.Abs(u) % 2f;
        return u > 1f ? 2f - u : u;
    }

    private static int MirrorIndex(int i, int n)
    {
        int period = 2 * n;
        i = ((i % period) + period) % period;
        return i < n ? i : period - 1 - i;
    }

    private static float Sample(float[] img, int w, int h, float x, float y, int c)
    {
        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
        float fx = x - x0, fy = y - y0;
        // Eased steps between pixels: plain bilinear shows the small picture's grid on a large screen.
        fx = fx * fx * (3f - 2f * fx) * 0.5f + fx * 0.5f;
        fy = fy * fy * (3f - 2f * fy) * 0.5f + fy * 0.5f;
        int xa = MirrorIndex(x0, w), xb = MirrorIndex(x0 + 1, w), ya = MirrorIndex(y0, h) * w, yb = MirrorIndex(y0 + 1, h) * w;
        float top = img[(ya + xa) * 3 + c] * (1f - fx) + img[(ya + xb) * 3 + c] * fx;
        float bottom = img[(yb + xa) * 3 + c] * (1f - fx) + img[(yb + xb) * 3 + c] * fx;
        return top * (1f - fy) + bottom * fy;
    }

    /// <summary>A Gaussian blur, with the picture mirrored at all four edges.</summary>
    private static float[] Blur(float[] src, int w, int h, float sigma)
    {
        int r = Math.Max(1, (int)Math.Ceiling(sigma * 2.6f));
        var k = new float[r + 1];
        float sum = 0f;
        for (int i = 0; i <= r; i++)
        {
            k[i] = (float)Math.Exp(-i * i / (2f * sigma * sigma));
            sum += i == 0 ? k[i] : 2f * k[i];
        }
        for (int i = 0; i <= r; i++) k[i] /= sum;
        return Pass(Pass(src, w, h, k, r, true), w, h, k, r, false);
    }

    private static float[] Pass(float[] src, int w, int h, float[] k, int r, bool across)
    {
        var dst = new float[src.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                for (int i = -r; i <= r; i++)
                {
                    int from = across ? y * w + MirrorIndex(x + i, w) : MirrorIndex(y + i, h) * w + x;
                    float weight = k[Math.Abs(i)];
                    int to = (y * w + x) * 3;
                    dst[to] += src[from * 3] * weight;
                    dst[to + 1] += src[from * 3 + 1] * weight;
                    dst[to + 2] += src[from * 3 + 2] * weight;
                }
        return dst;
    }

    private static float[] MakeLinear()
    {
        var t = new float[256];
        for (int i = 0; i < 256; i++)
        {
            double v = i / 255.0;
            t[i] = (float)(v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4));
        }
        return t;
    }

    private static byte ToByte(float linear, float noise)
    {
        double v = linear <= 0.0031308 ? linear * 12.92 : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
        double b = Math.Round(v * 255.0 + noise);
        return (byte)(b < 0 ? 0 : b > 255 ? 255 : b);
    }
}
