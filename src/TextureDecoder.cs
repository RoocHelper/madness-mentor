using System;
using System.IO;
using System.IO.Compression;
using TinyBCSharp;
using ValveResourceFormat.TextureDecoders;
using ValveResourceFormat;
using ValveResourceFormat.ResourceTypes;

namespace MadnessItemHelper
{
    /// <summary>
    /// Converts a Source 2 texture (.vtex_c) to PNG bytes using only managed code
    /// (no SkiaSharp / native libraries), for the formats used by Dota's panorama icons.
    /// </summary>
    public static class TextureDecoder
    {
        static readonly byte[] PngSig = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        public static byte[] ToPng(byte[] vtexC)
        {
            // Raw PNG stored inside the texture: copy it out as-is.
            var raw = FindEmbeddedPng(vtexC);

            using var res = new Resource();
            res.Read(new MemoryStream(vtexC));
            if (res.DataBlock is not Texture tex) throw new InvalidDataException("bukan texture");
            if (tex.IsRawPng && raw != null) return raw;
            if (tex.IsRawAnyImage) throw new NotSupportedException("format gambar mentah " + tex.Format);

            int w = tex.Width, h = tex.Height;
            var src = new byte[tex.CalculateBufferSizeForMipLevel(0)];
            tex.ReadTextureMipLevel(src, 0);
            byte[] rgba = new byte[w * h * 4];

            switch (tex.Format)
            {
                case VTexFormat.DXT1: Bc(BlockFormat.BC1, src, w, h, rgba); break;
                case VTexFormat.DXT5: Bc(BlockFormat.BC3, src, w, h, rgba); break;
                case VTexFormat.BC7: Bc(BlockFormat.BC7, src, w, h, rgba); break;
                case VTexFormat.ATI1N: Bc(BlockFormat.BC4U, src, w, h, rgba); break;
                case VTexFormat.ATI2N: Bc(BlockFormat.BC5U, src, w, h, rgba); break;
                case VTexFormat.RGBA8888:
                    Buffer.BlockCopy(src, 0, rgba, 0, Math.Min(src.Length, rgba.Length)); break;
                case VTexFormat.BGRA8888:
                    for (int i = 0; i + 3 < rgba.Length && i + 3 < src.Length; i += 4)
                    { rgba[i] = src[i + 2]; rgba[i + 1] = src[i + 1]; rgba[i + 2] = src[i]; rgba[i + 3] = src[i + 3]; }
                    break;
                case VTexFormat.I8:
                    for (int i = 0; i < w * h && i < src.Length; i++)
                    { rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = src[i]; rgba[i * 4 + 3] = 255; }
                    break;
                case VTexFormat.IA88:
                    for (int i = 0; i < w * h && i * 2 + 1 < src.Length; i++)
                    { rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = src[i * 2]; rgba[i * 4 + 3] = src[i * 2 + 1]; }
                    break;
                default:
                    throw new NotSupportedException("format " + tex.Format);
            }

            ApplyCodec(rgba, tex);

            int cw = tex.ActualWidth > 0 && tex.ActualWidth < w ? tex.ActualWidth : w;
            int ch = tex.ActualHeight > 0 && tex.ActualHeight < h ? tex.ActualHeight : h;
            return EncodePng(rgba, w, cw, ch);
        }

        static float SrgbToLinear(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
        static byte Ldr(float v) => (byte)(Math.Clamp(v, 0f, 1f) * 255 + 0.5f);

        /// <summary>Applies the same per-pixel conversions as the texture's codec flags (YCoCg, swapped RA, blue-to-alpha).</summary>
        static void ApplyCodec(byte[] px, Texture tex)
        {
            TextureCodec codec;
            try { codec = tex.RetrieveCodecFromResourceEditInfo(); } catch { return; }
            bool swapRA = codec.HasFlag(TextureCodec.Dxt5nm);
            bool ycocg = codec.HasFlag(TextureCodec.YCoCg);
            bool lin = ycocg && codec.HasFlag(TextureCodec.ColorSpaceSrgb);
            bool b2a = ((int)codec & (1 << 8)) != 0; // BlueToAlpha in newer versions
            if (!swapRA && !ycocg && !b2a) return;
            for (int i = 0; i + 3 < px.Length; i += 4)
            {
                if (swapRA) { (px[i], px[i + 3]) = (px[i + 3], px[i]); }
                if (ycocg)
                {
                    float r = px[i] / 255f, g = px[i + 1] / 255f, b = px[i + 2] / 255f, a = px[i + 3] / 255f;
                    if (lin) { r = SrgbToLinear(r); g = SrgbToLinear(g); b = SrgbToLinear(b); }
                    float scale = b * (255f / 8f) + 1f;
                    float co = (r - 128f / 255f) / scale, cg = (g - 128f / 255f) / scale, y = a;
                    px[i] = Ldr(y + co - cg); px[i + 1] = Ldr(y + cg); px[i + 2] = Ldr(y - co - cg); px[i + 3] = 255;
                }
                if (b2a) px[i + 3] = px[i + 2];
            }
        }

        static void Bc(BlockFormat fmt, byte[] src, int w, int h, byte[] rgba)
        {
            // BC formats work on 4x4 blocks; decode into a padded buffer then copy the visible area.
            int pw = (w + 3) & ~3, ph = (h + 3) & ~3;
            var dec = BlockDecoder.Create(fmt);
            var outp = dec.Decode(pw, ph, src);
            int bpp = outp.Length / (pw * ph);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int s = (y * pw + x) * bpp, d = (y * w + x) * 4;
                    rgba[d] = outp[s];
                    rgba[d + 1] = bpp > 1 ? outp[s + 1] : outp[s];
                    rgba[d + 2] = bpp > 2 ? outp[s + 2] : outp[s];
                    rgba[d + 3] = bpp > 3 ? outp[s + 3] : (byte)255;
                }
        }

        static byte[] FindEmbeddedPng(byte[] data)
        {
            for (int i = 0; i + 8 < data.Length; i++)
            {
                if (data[i] != 0x89 || data[i + 1] != 0x50) continue;
                bool m = true;
                for (int j = 0; j < 8; j++) if (data[i + j] != PngSig[j]) { m = false; break; }
                if (!m) continue;
                // walk chunks until IEND
                int p = i + 8;
                while (p + 12 <= data.Length)
                {
                    int len = (data[p] << 24) | (data[p + 1] << 16) | (data[p + 2] << 8) | data[p + 3];
                    if (len < 0 || p + 12 + len > data.Length) break;
                    bool iend = data[p + 4] == 'I' && data[p + 5] == 'E' && data[p + 6] == 'N' && data[p + 7] == 'D';
                    p += 12 + len;
                    if (iend) { var outp = new byte[p - i]; Buffer.BlockCopy(data, i, outp, 0, outp.Length); return outp; }
                }
            }
            return null;
        }

        // ---------- minimal PNG encoder (RGBA8, no filter) ----------
        static readonly uint[] CrcTable = MakeCrc();
        static uint[] MakeCrc()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }
        static uint Crc(byte[] buf, int off, int len)
        {
            uint c = 0xFFFFFFFFu;
            for (int i = off; i < off + len; i++) c = CrcTable[(c ^ buf[i]) & 0xFF] ^ (c >> 8);
            return c ^ 0xFFFFFFFFu;
        }
        static void Chunk(Stream s, string type, byte[] data)
        {
            var buf = new byte[8 + data.Length];
            buf[0] = (byte)(data.Length >> 24); buf[1] = (byte)(data.Length >> 16); buf[2] = (byte)(data.Length >> 8); buf[3] = (byte)data.Length;
            for (int i = 0; i < 4; i++) buf[4 + i] = (byte)type[i];
            Buffer.BlockCopy(data, 0, buf, 8, data.Length);
            s.Write(buf, 0, buf.Length);
            uint crc = Crc(buf, 4, 4 + data.Length);
            s.Write(new[] { (byte)(crc >> 24), (byte)(crc >> 16), (byte)(crc >> 8), (byte)crc }, 0, 4);
        }

        public static byte[] EncodePng(byte[] rgba, int stride, int w, int h)
        {
            using var ms = new MemoryStream();
            ms.Write(PngSig, 0, 8);
            var ihdr = new byte[13];
            ihdr[0] = (byte)(w >> 24); ihdr[1] = (byte)(w >> 16); ihdr[2] = (byte)(w >> 8); ihdr[3] = (byte)w;
            ihdr[4] = (byte)(h >> 24); ihdr[5] = (byte)(h >> 16); ihdr[6] = (byte)(h >> 8); ihdr[7] = (byte)h;
            ihdr[8] = 8; ihdr[9] = 6; // 8-bit RGBA
            Chunk(ms, "IHDR", ihdr);
            using (var raw = new MemoryStream())
            {
                using (var z = new ZLibStream(raw, CompressionLevel.Optimal, true))
                {
                    for (int y = 0; y < h; y++)
                    {
                        z.WriteByte(0);
                        z.Write(rgba, y * stride * 4, w * 4);
                    }
                }
                Chunk(ms, "IDAT", raw.ToArray());
            }
            Chunk(ms, "IEND", Array.Empty<byte>());
            return ms.ToArray();
        }
    }
}
