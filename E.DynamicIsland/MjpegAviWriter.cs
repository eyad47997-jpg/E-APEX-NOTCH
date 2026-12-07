using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace E.DynamicIsland;

// Minimal MJPEG AVI writer. The file contains video only; capture is explicit and local.
public sealed class MjpegAviWriter : IDisposable
{
    private readonly FileStream _stream;
    private readonly BinaryWriter _writer;
    private readonly List<(uint Offset, uint Size)> _index = [];
    private readonly ImageCodecInfo _jpeg;
    private readonly EncoderParameters _jpegOptions;
    private readonly long _riffSize, _avihFrames, _strhFrames, _moviSize, _moviBase;
    private bool _finished;
    public long Length => _stream.Length;

    public MjpegAviWriter(string path, int width, int height, int fps = 8)
    {
        if (width < 2 || height < 2 || fps is < 1 or > 30) throw new ArgumentOutOfRangeException(nameof(width));
        _jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg");
        _jpegOptions = new EncoderParameters(1);
        _jpegOptions.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 72L);
        _stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        _writer = new BinaryWriter(_stream, Encoding.ASCII, leaveOpen: true);
        FourCC("RIFF"); _riffSize = Mark(); FourCC("AVI ");
        FourCC("LIST"); var hdrlSize = Mark(); FourCC("hdrl");
        FourCC("avih"); _writer.Write(56u);
        _writer.Write((uint)(1_000_000 / fps));
        _writer.Write((uint)(width * height * 3L * fps));
        _writer.Write(0u); _writer.Write(0x10u);
        _avihFrames = _stream.Position; _writer.Write(0u);
        _writer.Write(0u); _writer.Write(1u); _writer.Write((uint)(width * height * 3L));
        _writer.Write((uint)width); _writer.Write((uint)height);
        for (var i = 0; i < 4; i++) _writer.Write(0u);
        FourCC("LIST"); var strlSize = Mark(); FourCC("strl");
        FourCC("strh"); _writer.Write(56u); FourCC("vids"); FourCC("MJPG");
        _writer.Write(0u); _writer.Write((ushort)0); _writer.Write((ushort)0);
        _writer.Write(0u); _writer.Write(1u); _writer.Write((uint)fps); _writer.Write(0u);
        _strhFrames = _stream.Position; _writer.Write(0u);
        _writer.Write((uint)(width * height * 3L)); _writer.Write(uint.MaxValue); _writer.Write(0u);
        _writer.Write((short)0); _writer.Write((short)0); _writer.Write((short)width); _writer.Write((short)height);
        FourCC("strf"); _writer.Write(40u); _writer.Write(40u);
        _writer.Write(width); _writer.Write(height); _writer.Write((ushort)1); _writer.Write((ushort)24);
        FourCC("MJPG"); _writer.Write((uint)(width * height * 3L));
        _writer.Write(0); _writer.Write(0); _writer.Write(0u); _writer.Write(0u);
        PatchSize(strlSize); PatchSize(hdrlSize);
        FourCC("LIST"); _moviSize = Mark(); FourCC("movi"); _moviBase = _stream.Position - 4;
    }

    public void WriteFrame(Bitmap frame)
    {
        if (_finished) throw new ObjectDisposedException(nameof(MjpegAviWriter));
        using var data = new MemoryStream();
        frame.Save(data, _jpeg, _jpegOptions);
        var bytes = data.ToArray();
        var start = _stream.Position;
        FourCC("00dc"); _writer.Write((uint)bytes.Length); _writer.Write(bytes);
        if ((bytes.Length & 1) != 0) _writer.Write((byte)0);
        _index.Add(((uint)(start - _moviBase), (uint)bytes.Length));
    }

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        PatchSize(_moviSize);
        FourCC("idx1"); _writer.Write((uint)(_index.Count * 16));
        foreach (var entry in _index) { FourCC("00dc"); _writer.Write(0x10u); _writer.Write(entry.Offset); _writer.Write(entry.Size); }
        Patch((uint)(_stream.Length - 8), _riffSize);
        Patch((uint)_index.Count, _avihFrames); Patch((uint)_index.Count, _strhFrames);
        _writer.Flush(); _stream.Flush(true);
    }
    private void FourCC(string value) => _writer.Write(Encoding.ASCII.GetBytes(value));
    private long Mark() { var position = _stream.Position; _writer.Write(0u); return position; }
    private void PatchSize(long position) => Patch((uint)(_stream.Position - position - 4), position);
    private void Patch(uint value, long position) { var end = _stream.Position; _stream.Position = position; _writer.Write(value); _stream.Position = end; }
    public void Dispose() { Finish(); _jpegOptions.Dispose(); _writer.Dispose(); _stream.Dispose(); }
}
