using System;
using System.IO;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;

namespace Rock.Drawing
{
    // Interim format restriction, not a replacement for patched decoders.
    internal static class RestrictedImageDecoder
    {
        internal const int MaxEncodedBytes = 16 * 1024 * 1024;
        internal const int MaxDimension = 8192;
        internal const long MaxPixels = 16000000;

        internal static Image<TPixel> Load<TPixel>(Stream stream)
            where TPixel : unmanaged, IPixel<TPixel>
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            var configuration = new SixLabors.ImageSharp.Configuration(
                new JpegConfigurationModule(),
                new PngConfigurationModule(),
                new GifConfigurationModule());
            // Skip optional metadata during both identification and decoding.
            configuration.ImageFormatsManager.SetDecoder(JpegFormat.Instance, new JpegDecoder { IgnoreMetadata = true });
            configuration.ImageFormatsManager.SetDecoder(PngFormat.Instance, new PngDecoder { IgnoreMetadata = true });
            configuration.ImageFormatsManager.SetDecoder(GifFormat.Instance, new GifDecoder { IgnoreMetadata = true });
            using (var buffer = new MemoryStream())
            {
                var chunk = new byte[81920];
                int count;
                while ((count = stream.Read(chunk, 0, chunk.Length)) != 0)
                {
                    if (buffer.Length + count > MaxEncodedBytes)
                        throw new InvalidDataException("Image exceeds encoded size limit.");
                    buffer.Write(chunk, 0, count);
                }
                buffer.Position = 0;
                var info = Image.Identify(configuration, buffer);
                if (info == null || info.Width <= 0 || info.Height <= 0 ||
                    info.Width > MaxDimension || info.Height > MaxDimension ||
                    (long)info.Width * info.Height > MaxPixels)
                    throw new InvalidDataException("Image exceeds dimension or pixel limit.");
                buffer.Position = 0;
                return Image.Load<TPixel>(configuration, buffer);
            }
        }
    }
}
