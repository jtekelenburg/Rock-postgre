using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Rock.Drawing;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Tiff;

namespace Rock.Tests.Drawing;

[TestClass]
public class RestrictedImageDecoderTests
{
    [TestMethod]
    public void AcceptsPngAndJpeg()
    {
        using var source = new Image<Rgba32>(16, 16);
        foreach (var encoder in new SixLabors.ImageSharp.Formats.IImageEncoder[] { new PngEncoder(), new JpegEncoder() })
        {
            using var stream = new MemoryStream();
            source.Save(stream, encoder);
            stream.Position = 0;
            using var decoded = RestrictedImageDecoder.Load<Rgba32>(stream);
            Assert.AreEqual(16, decoded.Width);
            Assert.AreEqual(16, decoded.Height);
        }
    }

    [TestMethod]
    public void RejectsTiff()
    {
        using var source = new Image<Rgba32>(16, 16);
        using var stream = new MemoryStream();
        source.Save(stream, new TiffEncoder());
        stream.Position = 0;
        Assert.ThrowsExactly<UnknownImageFormatException>(() => RestrictedImageDecoder.Load<Rgba32>(stream));
    }

    [TestMethod]
    public void RejectsOversizedEncodedInput()
    {
        using var stream = new MemoryStream(new byte[RestrictedImageDecoder.MaxEncodedBytes + 1]);
        Assert.ThrowsExactly<InvalidDataException>(() => RestrictedImageDecoder.Load<Rgba32>(stream));
    }

    [TestMethod]
    public void RejectsExcessiveWidth()
    {
        using var source = new Image<Rgba32>(RestrictedImageDecoder.MaxDimension + 1, 1);
        using var stream = new MemoryStream();
        source.Save(stream, new PngEncoder());
        stream.Position = 0;
        Assert.ThrowsExactly<InvalidDataException>(() => RestrictedImageDecoder.Load<Rgba32>(stream));
    }
}
