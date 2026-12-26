using System.IO;
using System.Buffers.Binary;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Media = System.Windows.Media;

namespace WhiteDragon.Packs;

/// <summary>Bounds raster dimensions and animation length before handing input to platform image codecs.</summary>
internal sealed class DecodedImage : IDisposable
{
    private enum Kind
    {
        Png, Jpeg, Gif, WebP
    }
    private readonly record struct Header(Kind Kind, int Width, int Height, int Frames = 1, double Fps = 10);

    private readonly MemoryStream _stream;
    private readonly Bitmap _image;
    public int Width
    {
        get;
    }
    public int Height
    {
        get;
    }
    public int Count
    {
        get;
    }
    public double Fps
    {
        get;
    }
    public bool IsAtlas
    {
        get;
    }

    private DecodedImage(byte[] data, Header header)
    {
        Width = header.Width;
        Height = header.Height;
        Count = header.Frames;
        Fps = header.Fps;
        IsAtlas = header.Kind is Kind.Png or Kind.WebP && Width == 1536 && Height is 1872 or 2288;
        _stream = new MemoryStream(data, writable: false);
        try
        {
            _image = header.Kind == Kind.WebP ? DecodeWebP(_stream, header) : new Bitmap(_stream, false);
            if (_image.Width != Width || _image.Height != Height ||
                (header.Kind == Kind.Gif && _image.GetFrameCount(FrameDimension.Time) != Count))
                throw new InvalidDataException("图片头部与实际尺寸或帧数不一致。");
        }
        catch
        {
            _image?.Dispose();
            _stream.Dispose();
            throw;
        }
    }

    internal static DecodedImage Open(byte[] bytes, bool pngOnly)
    {
        Header h = Inspect(bytes, pngOnly);
        if (h.Width is < 1 or > 8192 || h.Height is < 1 or > 8192 ||
            (long)h.Width * h.Height > 16 * 1024 * 1024)
            throw new InvalidDataException("图片尺寸无效，单边不能超过 8192 像素，面积不能超过 16777216 像素。");
        if ((long)h.Width * h.Height * h.Frames > PetPack.MaxPixels)
            throw new InvalidDataException("GIF 解码后像素过多，请减小尺寸或帧数。");
        try
        {
            return new DecodedImage(bytes, h);
        }
        catch (Exception ex) when (ex is not InvalidDataException && IsCodecError(ex))
        {
            throw new InvalidDataException(h.Kind == Kind.WebP
                ? "无法读取 WebP，请确认 Windows 支持 WebP，或先转为 PNG。"
                : "图片损坏或 Windows 无法解码这张图片。", ex);
        }
    }

    private static bool IsCodecError(Exception ex) =>
        ex is ArgumentException or ExternalException or OutOfMemoryException or NotSupportedException
            or InvalidOperationException or IOException or FormatException;

    public Bitmap Copy(int frame, Rectangle rect)
    {
        var result = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppPArgb);
        try
        {
            if (Count > 1)
                _image.SelectActiveFrame(FrameDimension.Time, frame);
            using var g = Graphics.FromImage(result);
            g.CompositingMode = CompositingMode.SourceCopy;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(_image, new Rectangle(Point.Empty, rect.Size), rect, GraphicsUnit.Pixel);
            return result;
        }
        catch (Exception ex)
        {
            result.Dispose();
            if (IsCodecError(ex))
                throw new InvalidDataException("无法解码动画帧，图片数据可能不完整。", ex);
            throw;
        }
    }

    private static Bitmap DecodeWebP(Stream stream, Header h)
    {
        // Use the installed Windows Imaging Component codec without invoking any external converter.
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
        var source = decoder.Frames[0];
        if (decoder.Frames.Count != 1 || source.PixelWidth != h.Width || source.PixelHeight != h.Height)
            throw new InvalidDataException("仅支持有效的静态 WebP 图片。");
        var converted = new FormatConvertedBitmap(source, Media.PixelFormats.Pbgra32, null, 0);
        var target = new Bitmap(h.Width, h.Height, PixelFormat.Format32bppPArgb);
        try
        {
            var bits = target.LockBits(new Rectangle(0, 0, h.Width, h.Height),
                ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                converted.CopyPixels(System.Windows.Int32Rect.Empty, bits.Scan0, bits.Stride * h.Height, bits.Stride);
            }
            finally { target.UnlockBits(bits); }
            return target;
        }
        catch
        {
            target.Dispose();
            throw;
        }
    }

    private static InvalidDataException Damaged() => new("图片头部或帧数据不完整。");

    private static Header Inspect(ReadOnlySpan<byte> data, bool pngOnly)
    {
        if (data.Length >= 33 && data.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
            BinaryPrimitives.ReadInt32BigEndian(data[8..]) == 13 && data[12..16].SequenceEqual("IHDR"u8))
            return new Header(Kind.Png, BinaryPrimitives.ReadInt32BigEndian(data[16..]),
                BinaryPrimitives.ReadInt32BigEndian(data[20..]));
        if (pngOnly)
            throw new InvalidDataException("宠物包内的每帧必须是真实的 PNG 图片。");
        if (data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8))
            return InspectGif(data);
        if (data.Length >= 4 && data[0] == 255 && data[1] == 216)
            return InspectJpeg(data);
        if (data.Length >= 20 && data.StartsWith("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8))
            return InspectWebP(data);
        throw new InvalidDataException("图片格式不支持，请选择 PNG、JPEG、GIF 或静态 WebP。");
    }

    private static Header InspectJpeg(ReadOnlySpan<byte> data)
    {
        int i = 2;
        while (i + 3 < data.Length)
        {
            if (data[i] != 0xff)
                break;
            while (i < data.Length && data[i] == 0xff)
                i++;
            if (i + 3 > data.Length)
                break;
            byte marker = data[i++];
            if (marker is 0xda or 0xd9)
                break; // SOS or EOI
            if (marker is 0x01 or >= 0xd0 and <= 0xd7)
                continue;
            int length = BinaryPrimitives.ReadUInt16BigEndian(data[i..]);
            if (length < 2 || i + length > data.Length)
                break;
            if (marker is >= 0xc0 and <= 0xcf and not 0xc4 and not 0xc8 and not 0xcc)
            {
                if (length < 8)
                    break;
                return new Header(Kind.Jpeg, BinaryPrimitives.ReadUInt16BigEndian(data[(i + 5)..]),
                    BinaryPrimitives.ReadUInt16BigEndian(data[(i + 3)..]));
            }
            i += length;
        }
        throw Damaged();
    }

    private static int U16(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(data[offset..]);

    private static Header InspectGif(ReadOnlySpan<byte> data)
    {
        if (data.Length < 13)
            throw Damaged();
        int width = U16(data, 6), height = U16(data, 8);
        static int Palette(int flags) => (flags & 128) == 0 ? 0 : 6 << (flags & 7);
        int i = 13 + Palette(data[10]), count = 0, delay = 10;
        double duration = 0;
        while (i < data.Length)
        {
            byte block = data[i++];
            if (block == 0x3b && count > 0)
                return new Header(Kind.Gif, width, height, count, Math.Clamp(100.0 * count / duration, .1, 60));
            if (block == 0x21 && i < data.Length)
            {
                if (data[i++] == 0xf9)
                {
                    if (i + 6 > data.Length || data[i] != 4)
                        throw Damaged();
                    delay = U16(data, i + 2);
                }
            }
            else if (block == 0x2c && i + 9 <= data.Length)
            {
                int w = U16(data, i + 4), h = U16(data, i + 6);
                if (w == 0 || h == 0 || U16(data, i) + w > width || U16(data, i + 2) + h > height)
                    throw Damaged();
                if (++count > PetPack.MaxFrames)
                    throw new InvalidDataException($"动画不能超过 {PetPack.MaxFrames} 帧。");
                duration += delay == 0 ? 10 : delay;
                delay = 10;
                i += 10 + Palette(data[i + 8]); // Descriptor, local table, LZW minimum code size.
            }
            else
                throw Damaged();
            while (i < data.Length && data[i] != 0)
                i += data[i] + 1;
            i++; // Sub-block terminator.
        }
        throw Damaged();
    }

    private static Header InspectWebP(ReadOnlySpan<byte> data)
    {
        static int U24(ReadOnlySpan<byte> value) => value[0] | value[1] << 8 | value[2] << 16;
        if (BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) != data.Length - 8)
            throw Damaged();
        Header? canvas = null;
        for (int offset = 12; offset + 8 <= data.Length;)
        {
            var id = data.Slice(offset, 4);
            int size = BinaryPrimitives.ReadInt32LittleEndian(data[(offset + 4)..]);
            if (size < 0 || size > data.Length - offset - 8)
                throw Damaged();
            var body = data.Slice(offset + 8, size);
            offset += 8 + size + (size & 1);
            if (id.SequenceEqual("VP8X"u8) && size == 10)
            {
                if ((body[0] & 2) != 0)
                    throw new InvalidDataException("动态 WebP 请先转为 GIF 或逐帧 PNG。");
                canvas = new Header(Kind.WebP, U24(body[4..]) + 1, U24(body[7..]) + 1);
                continue;
            }
            Header actual;
            if (id.SequenceEqual("VP8 "u8) && size >= 10)
                actual = new Header(Kind.WebP, U16(body, 6) & 16383, U16(body, 8) & 16383);
            else if (id.SequenceEqual("VP8L"u8) && size >= 5 && body[0] == 47)
            {
                uint value = BinaryPrimitives.ReadUInt32LittleEndian(body[1..]);
                actual = new Header(Kind.WebP, (int)(value & 16383) + 1, (int)((value >> 14) & 16383) + 1);
            }
            else
                continue;
            if (canvas is not null && canvas != actual)
                throw Damaged();
            return actual;
        }
        throw Damaged();
    }

    public void Dispose()
    {
        _image.Dispose();
        _stream.Dispose();
    }
}
