using Microsoft.Extensions.Logging;
using TuxDDSLib.Dds;

namespace TuxDdsLib.Export;

/// <summary>
/// Generates proportionally scaled PNG thumbnails from DDS textures (e.g. for freedesktop.org thumbnailers).
/// </summary>
public static class ThumbnailGenerator
{
    public const int DefaultThumbnailSize = 256;

    /// <summary>
    /// Computes the target thumbnail dimensions that fit within <paramref name="maxSize"/> while preserving aspect ratio.
    /// Images already smaller than or equal to <paramref name="maxSize"/> are not upscaled.
    /// </summary>
    public static (int Width, int Height) CalculateThumbnailDimensions(int sourceWidth, int sourceHeight, int maxSize)
    {
        if (sourceWidth <= 0) throw new ArgumentOutOfRangeException(nameof(sourceWidth), "Width must be positive.");
        if (sourceHeight <= 0) throw new ArgumentOutOfRangeException(nameof(sourceHeight), "Height must be positive.");
        if (maxSize <= 0) throw new ArgumentOutOfRangeException(nameof(maxSize), "Max size must be positive.");

        if (sourceWidth <= maxSize && sourceHeight <= maxSize)
        {
            return (sourceWidth, sourceHeight);
        }

        if (sourceWidth >= sourceHeight)
        {
            var targetHeight = Math.Max(1,
                (int)Math.Round((double)sourceHeight * maxSize / sourceWidth, MidpointRounding.AwayFromZero));
            return (maxSize, targetHeight);
        }
        else
        {
            var targetWidth = Math.Max(1,
                (int)Math.Round((double)sourceWidth * maxSize / sourceHeight, MidpointRounding.AwayFromZero));
            return (targetWidth, maxSize);
        }
    }

    /// <summary>
    /// Resizes an RGBA8888 pixel buffer using alpha-weighted area averaging for clean downscaling without aliasing
    /// or dark fringes around transparent edges.
    /// </summary>
    public static byte[] ResizeRgba8(byte[] sourcePixels, int sourceWidth, int sourceHeight,
        int targetWidth, int targetHeight)
    {
        if (sourceWidth <= 0) throw new ArgumentOutOfRangeException(nameof(sourceWidth));
        if (sourceHeight <= 0) throw new ArgumentOutOfRangeException(nameof(sourceHeight));
        if (targetWidth <= 0) throw new ArgumentOutOfRangeException(nameof(targetWidth));
        if (targetHeight <= 0) throw new ArgumentOutOfRangeException(nameof(targetHeight));

        var expectedLength = checked(sourceWidth * sourceHeight * 4);
        if (sourcePixels.Length < expectedLength)
        {
            throw new ArgumentException("Source pixel buffer is smaller than the specified dimensions.",
                nameof(sourcePixels));
        }

        if (sourceWidth == targetWidth && sourceHeight == targetHeight)
        {
            return sourcePixels;
        }

        var result = new byte[checked(targetWidth * targetHeight * 4)];
        var scaleX = (double)sourceWidth / targetWidth;
        var scaleY = (double)sourceHeight / targetHeight;

        for (var dstY = 0; dstY < targetHeight; dstY++)
        {
            var srcY0 = dstY * scaleY;
            var srcY1 = (dstY + 1) * scaleY;
            var minY = Math.Clamp((int)Math.Floor(srcY0), 0, sourceHeight - 1);
            var maxY = Math.Clamp((int)Math.Ceiling(srcY1) - 1, minY, sourceHeight - 1);

            for (var dstX = 0; dstX < targetWidth; dstX++)
            {
                var srcX0 = dstX * scaleX;
                var srcX1 = (dstX + 1) * scaleX;
                var minX = Math.Clamp((int)Math.Floor(srcX0), 0, sourceWidth - 1);
                var maxX = Math.Clamp((int)Math.Ceiling(srcX1) - 1, minX, sourceWidth - 1);

                double sumR = 0;
                double sumG = 0;
                double sumB = 0;
                double sumA = 0;
                double totalWeight = 0;
                double totalAlphaWeight = 0;

                for (var sy = minY; sy <= maxY; sy++)
                {
                    var wy = Math.Min(srcY1, sy + 1.0) - Math.Max(srcY0, sy);
                    if (wy <= 0) continue;

                    var rowOffset = sy * sourceWidth * 4;
                    for (var sx = minX; sx <= maxX; sx++)
                    {
                        var wx = Math.Min(srcX1, sx + 1.0) - Math.Max(srcX0, sx);
                        if (wx <= 0) continue;

                        var weight = wx * wy;
                        var idx = rowOffset + sx * 4;

                        var a = sourcePixels[idx + 3] / 255.0;
                        var alphaWeight = weight * a;

                        sumR += sourcePixels[idx] * alphaWeight;
                        sumG += sourcePixels[idx + 1] * alphaWeight;
                        sumB += sourcePixels[idx + 2] * alphaWeight;
                        sumA += sourcePixels[idx + 3] * weight;
                        totalWeight += weight;
                        totalAlphaWeight += alphaWeight;
                    }
                }

                var dstIdx = (dstY * targetWidth + dstX) * 4;
                if (totalWeight > 0)
                {
                    result[dstIdx + 3] = ClampToByte(sumA / totalWeight);
                    if (totalAlphaWeight > 0)
                    {
                        result[dstIdx] = ClampToByte(sumR / totalAlphaWeight);
                        result[dstIdx + 1] = ClampToByte(sumG / totalAlphaWeight);
                        result[dstIdx + 2] = ClampToByte(sumB / totalAlphaWeight);
                    }
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Loads a DDS texture and writes a proportionally downscaled PNG thumbnail to <paramref name="outputPngPath"/>.
    /// Writes directly to <paramref name="outputPngPath"/> without modifying its extension (required by freedesktop thumbnailers).
    /// </summary>
    public static bool GenerateThumbnail(string inputDdsPath, string outputPngPath,
        int maxSize = DefaultThumbnailSize, ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(inputDdsPath) || string.IsNullOrWhiteSpace(outputPngPath) || maxSize <= 0)
        {
            logger?.LogError("Invalid thumbnail generation arguments.");
            return false;
        }

        var ddsTexture = DdsLoader.LoadDdsTexture(inputDdsPath, logger);
        if (ddsTexture == null)
        {
            return false;
        }

        var (thumbWidth, thumbHeight) = CalculateThumbnailDimensions(ddsTexture.Width, ddsTexture.Height, maxSize);
        var thumbPixels = ResizeRgba8(ddsTexture.PreviewImageData, ddsTexture.Width, ddsTexture.Height,
            thumbWidth, thumbHeight);

        try
        {
            var parentDir = Path.GetDirectoryName(Path.GetFullPath(outputPngPath));
            if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }
        }
        catch (Exception exception)
        {
            logger?.LogError("Failed to prepare thumbnail output directory: {ExceptionMessage}", exception.Message);
            return false;
        }

        return Exporter.ExportToPng(outputPngPath, thumbPixels, thumbWidth, thumbHeight, logger);
    }

    private static byte ClampToByte(double value)
    {
        return (byte)Math.Clamp((int)Math.Round(value, MidpointRounding.AwayFromZero), 0, 255);
    }
}
