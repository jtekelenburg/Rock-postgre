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
        internal static Image<TPixel> Load<TPixel>(Stream stream)
            where TPixel : unmanaged, IPixel<TPixel>
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            var configuration = new SixLabors.ImageSharp.Configuration(
                new JpegConfigurationModule(),
                new PngConfigurationModule(),
                new GifConfigurationModule());
            return Image.Load<TPixel>(configuration, stream);
        }
    }
}
