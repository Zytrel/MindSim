namespace MindSim;

/// <summary>
/// A small reader of FLAC files (the Windows sound library that comes along reads MP3, WAV and OGG, but not FLAC).
/// Follows the format description, RFC 9639. The sound comes out as interleaved 16 bit stereo.
/// </summary>
static class Flac
{
    sealed class Bits(byte[] data, int at)
    {
        ulong held;
        int count;
        public int At = at;

        void Fill()
        {
            while (count <= 56 && At < data.Length) { held |= (ulong)data[At++] << (56 - count); count += 8; }
        }

        public uint Read(int bits)
        {
            if (bits == 0) return 0;
            if (count < bits) { Fill(); if (count < bits) throw new InvalidDataException("FLAC ends too early"); }
            uint v = (uint)(held >> (64 - bits));
            held <<= bits; count -= bits;
            return v;
        }

        public long Signed(int bits)
        {
            if (bits == 0) return 0;
            if (bits > 32) { long high = Signed(bits - 32); return (high << 32) | Read(32); }
            long v = Read(bits);
            return v >= 1L << (bits - 1) ? v - (1L << bits) : v;
        }

        /// <summary>Zeros up to the next one.</summary>
        public int Unary()
        {
            int zeros = 0;
            while (true)
            {
                if (count == 0) { Fill(); if (count == 0) throw new InvalidDataException("FLAC ends too early"); }
                int lead = System.Numerics.BitOperations.LeadingZeroCount(held);
                if (lead < count) { held <<= lead; held <<= 1; count -= lead + 1; return zeros + lead; }
                zeros += count; held = 0; count = 0;
            }
        }

        public void Align() { held <<= count % 8; count -= count % 8; }
        /// <summary>The byte the next bit comes from (only when aligned).</summary>
        public int Place => At - count / 8;
        public bool Ends => count == 0 && At >= data.Length;
    }

    /// <returns>The samples and their rate. A file that breaks off is read as far as it goes.</returns>
    public static (short[] Stereo, int Rate) Read(byte[] data)
    {
        int at = 0;
        // Some files carry an ID3 tag in front.
        if (data.Length > 10 && data[0] == 'I' && data[1] == 'D' && data[2] == '3')
            at = 10 + ((data[6] & 127) << 21 | (data[7] & 127) << 14 | (data[8] & 127) << 7 | (data[9] & 127));
        if (data.Length < at + 42 || data[at] != 'f' || data[at + 1] != 'L' || data[at + 2] != 'a' || data[at + 3] != 'C')
            throw new InvalidDataException("not a FLAC file");
        at += 4;
        int rate = 0, channels = 0, depth = 0;
        long total = 0;
        while (true)
        {
            if (at + 4 > data.Length) throw new InvalidDataException("FLAC ends too early");
            int type = data[at] & 127, length = data[at + 1] << 16 | data[at + 2] << 8 | data[at + 3];
            bool last = data[at] >= 128;
            at += 4;
            if (type == 0 && at + 18 <= data.Length)
            {
                var info = new Bits(data, at + 10);
                rate = (int)info.Read(20); channels = (int)info.Read(3) + 1; depth = (int)info.Read(5) + 1;
                total = (long)info.Read(4) << 32 | info.Read(32);
            }
            at += length;
            if (last) break;
        }
        if (rate <= 0 || depth < 4) throw new InvalidDataException("FLAC without a description");
        const long Most = 400_000_000;   // about 75 minutes of CD sound
        if (total > Most) throw new InvalidDataException("FLAC too long");
        var output = new short[total > 0 ? total * 2 : 1 << 22];
        long written = 0;
        var bits = new Bits(data, at);
        var block = new long[8][];
        try
        {
            while (!bits.Ends && written < Most)
            {
                // The head of a frame begins with fourteen ones and a zero.
                if (bits.Read(14) != 0x3FFE) break;
                bits.Read(2);
                int sizeCode = (int)bits.Read(4), rateCode = (int)bits.Read(4), layout = (int)bits.Read(4), depthCode = (int)bits.Read(3);
                bits.Read(1);
                int lead = System.Numerics.BitOperations.LeadingZeroCount(~(bits.Read(8) << 24));   // the frame's number
                for (int k = 1; k < lead; k++) bits.Read(8);
                int size = sizeCode switch
                {
                    1 => 192, >= 2 and <= 5 => 576 << (sizeCode - 2), 6 => (int)bits.Read(8) + 1, 7 => (int)bits.Read(16) + 1,
                    >= 8 => 256 << (sizeCode - 8), _ => throw new InvalidDataException("FLAC block size"),
                };
                if (rateCode == 12) bits.Read(8); else if (rateCode is 13 or 14) bits.Read(16);
                bits.Read(8);   // check sum of the head
                int sampleBits = depthCode switch { 1 => 8, 2 => 12, 4 => 16, 5 => 20, 6 => 24, 7 => 32, _ => depth };
                int inFrame = layout < 8 ? layout + 1 : 2;
                for (int c = 0; c < inFrame; c++)
                {
                    if (block[c] == null || block[c].Length < size) block[c] = new long[size];
                    // The difference between the two sides needs one bit more.
                    bool difference = layout == 8 && c == 1 || layout == 9 && c == 0 || layout == 10 && c == 1;
                    Subframe(bits, block[c], size, sampleBits + (difference ? 1 : 0));
                }
                bits.Align();
                bits.Read(16);   // check sum of the frame
                if (layout == 8) for (int i = 0; i < size; i++) block[1][i] = block[0][i] - block[1][i];
                else if (layout == 9) for (int i = 0; i < size; i++) block[0][i] += block[1][i];
                else if (layout == 10)
                    for (int i = 0; i < size; i++)
                    {
                        long side = block[1][i], mid = (block[0][i] << 1) | (side & 1);
                        block[0][i] = (mid + side) >> 1; block[1][i] = (mid - side) >> 1;
                    }
                if ((written + size) * 2 > output.Length) Array.Resize(ref output, (int)Math.Max(output.Length * 2L, (written + size) * 2));
                int down = sampleBits - 16;
                long[] l = block[0], r = block[inFrame > 1 ? 1 : 0];
                for (int i = 0; i < size; i++)
                {
                    long a = down >= 0 ? l[i] >> down : l[i] << -down, b = down >= 0 ? r[i] >> down : r[i] << -down;
                    output[written * 2] = (short)Math.Clamp(a, short.MinValue, short.MaxValue);
                    output[written * 2 + 1] = (short)Math.Clamp(b, short.MinValue, short.MaxValue);
                    written++;
                }
            }
        }
        catch (InvalidDataException) when (written > rate) { }
        catch (IndexOutOfRangeException) when (written > rate) { }
        if (written == 0) throw new InvalidDataException("FLAC without sound");
        if (written * 2 != output.Length) Array.Resize(ref output, (int)(written * 2));
        return (output, rate);
    }

    static readonly int[][] Fixed = { new int[0], new[] { 1 }, new[] { 2, -1 }, new[] { 3, -3, 1 }, new[] { 4, -6, 4, -1 } };

    static void Subframe(Bits bits, long[] x, int size, int depth)
    {
        bits.Read(1);
        int type = (int)bits.Read(6), wasted = 0;
        if (bits.Read(1) != 0) wasted = bits.Unary() + 1;
        depth -= wasted;
        if (type == 0) Array.Fill(x, bits.Signed(depth), 0, size);
        else if (type == 1) for (int i = 0; i < size; i++) x[i] = bits.Signed(depth);
        else if (type is >= 8 and <= 12)
        {
            int order = type - 8;
            for (int i = 0; i < order; i++) x[i] = bits.Signed(depth);
            Residual(bits, x, size, order);
            var c = Fixed[order];
            for (int i = order; i < size; i++)
                for (int j = 0; j < order; j++) x[i] += c[j] * x[i - 1 - j];
        }
        else if (type >= 32)
        {
            int order = type - 31;
            for (int i = 0; i < order; i++) x[i] = bits.Signed(depth);
            int precision = (int)bits.Read(4) + 1, shift = (int)bits.Signed(5);
            Span<long> c = stackalloc long[32];
            for (int j = 0; j < order; j++) c[j] = bits.Signed(precision);
            Residual(bits, x, size, order);
            for (int i = order; i < size; i++)
            {
                long sum = 0;
                for (int j = 0; j < order; j++) sum += c[j] * x[i - 1 - j];
                x[i] += sum >> Math.Max(0, shift);
            }
        }
        else throw new InvalidDataException("FLAC subframe");
        if (wasted > 0) for (int i = 0; i < size; i++) x[i] <<= wasted;
    }

    static void Residual(Bits bits, long[] x, int size, int order)
    {
        int method = (int)bits.Read(2);
        if (method > 1) throw new InvalidDataException("FLAC residual");
        int wide = method == 0 ? 4 : 5, escape = (1 << wide) - 1, parts = 1 << (int)bits.Read(4), i = order;
        for (int p = 0; p < parts; p++)
        {
            int count = (size >> (int)Math.Log2(parts)) - (p == 0 ? order : 0);
            int k = (int)bits.Read(wide);
            if (k == escape)
            {
                int raw = (int)bits.Read(5);
                for (int n = 0; n < count; n++) x[i++] = bits.Signed(raw);
            }
            else
                for (int n = 0; n < count; n++)
                {
                    ulong v = (ulong)bits.Unary() << k | bits.Read(k);
                    x[i++] = (long)(v >> 1) ^ -(long)(v & 1);
                }
        }
    }
}
