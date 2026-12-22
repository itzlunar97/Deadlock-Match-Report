using System;
using System.IO;

namespace DeadlockReport
{
    /// <summary>Picks the right decompressor for a Valve ".meta.bz2" file (newer ones are really zstd).</summary>
    static class Decompress
    {
        /// <summary>Far more than any match needs: the largest seen was half a megabyte. A few kilobytes could otherwise unpack into gigabytes.</summary>
        public const int MaxOutput = 16 * 1024 * 1024;

        public static byte[] Auto(byte[] d)
        {
            if (d.Length > 4 && d[0] == 0x28 && d[1] == 0xB5 && d[2] == 0x2F && d[3] == 0xFD) return new Zstd(d).Run();
            if (d.Length > 4 && d[0] == 'B' && d[1] == 'Z' && d[2] == 'h') return new Bzip2(d).Run();
            throw new InvalidDataException("Unknown compression");
        }
    }

    /// <summary>Growable output with back-reference copies.</summary>
    class OutBuf
    {
        public byte[] B = new byte[1 << 18];
        public int N;
        public void Need(int extra)
        {
            if (extra < 0 || (long)N + extra > Decompress.MaxOutput) throw new InvalidDataException("Output too large");
            if (N + extra > B.Length) Array.Resize(ref B, Math.Max(B.Length * 2, N + extra));
        }
        public void Add(byte b) { Need(1); B[N++] = b; }
        public void Add(byte[] s, int off, int len) { Need(len); Buffer.BlockCopy(s, off, B, N, len); N += len; }
        public void Copy(int dist, int len)
        {
            if (dist <= 0 || dist > N) throw new InvalidDataException("Bad offset");
            Need(len);
            for (int i = 0; i < len; i++) { B[N] = B[N - dist]; N++; }
        }
        public byte[] ToArray() { var r = new byte[N]; Buffer.BlockCopy(B, 0, r, 0, N); return r; }
    }

    /// <summary>Zstandard decoder (RFC 8878), no dictionaries.</summary>
    class Zstd
    {
        readonly byte[] s; int p;
        readonly OutBuf o = new OutBuf();
        Huff huff; Fse llT, ofT, mlT;
        int rep0 = 1, rep1 = 4, rep2 = 8;

        public Zstd(byte[] src) { s = src; }

        static Exception Bad(string m) { return new InvalidDataException("zstd: " + m); }
        static int HighBit(int v) { int r = -1; while (v > 0) { v >>= 1; r++; } return r; }
        long LE(int n) { long v = 0; for (int i = 0; i < n; i++) v |= (long)s[p++] << (8 * i); return v; }

        public byte[] Run()
        {
            p = 4;
            int fhd = s[p++];
            bool single = (fhd & 32) != 0;
            if (!single) p++;                                   // window size is irrelevant, everything stays in memory
            int dict = fhd & 3;
            if (dict != 0 && LE(dict == 3 ? 4 : dict) != 0) throw Bad("dictionary needed");
            long size = -1;
            int f = fhd >> 6;
            if (f == 0) { if (single) size = LE(1); }
            else if (f == 1) size = LE(2) + 256;
            else size = LE(f == 2 ? 4 : 8);

            bool last;
            do
            {
                int h = (int)LE(3);
                last = (h & 1) != 0;
                int type = (h >> 1) & 3, n = h >> 3;
                if (type == 0) { o.Add(s, p, n); p += n; }
                else if (type == 1) { o.Need(n); byte b = s[p++]; for (int i = 0; i < n; i++) o.B[o.N++] = b; }
                else if (type == 2) { int end = p + n; if (end > s.Length) throw Bad("truncated"); Block(end); p = end; }
                else throw Bad("block type");
            } while (!last);
            if (size >= 0 && size != o.N) throw Bad("size mismatch");
            return o.ToArray();
        }

        void Block(int end)
        {
            byte[] lit = Literals();
            int b0 = s[p++], nseq;
            if (b0 < 128) nseq = b0;
            else if (b0 < 255) nseq = ((b0 - 128) << 8) + s[p++];
            else { nseq = s[p] + (s[p + 1] << 8) + 0x7F00; p += 2; }
            int lp = 0;
            if (nseq > 0)
            {
                int modes = s[p++];
                llT = Table(modes >> 6, llT, LLD, 6, 9);
                ofT = Table((modes >> 4) & 3, ofT, OFD, 5, 8);
                mlT = Table((modes >> 2) & 3, mlT, MLD, 6, 9);
                var br = new Back(s, p, end);
                int ls = br.Read(llT.Acc), os = br.Read(ofT.Acc), ms = br.Read(mlT.Acc);
                for (int i = 0; i < nseq; i++)
                {
                    int oc = ofT.Sym[os], lc = llT.Sym[ls], mc = mlT.Sym[ms];
                    if (oc > 30 || lc > 35 || mc > 52) throw Bad("code");
                    int ofv = (1 << oc) + br.Read(oc);
                    int ml = MLB[mc] + br.Read(MLX[mc]);
                    int ll = LLB[lc] + br.Read(LLX[lc]);
                    int off;
                    if (ofv > 3) { off = ofv - 3; rep2 = rep1; rep1 = rep0; rep0 = off; }
                    else
                    {
                        int ix = ofv + (ll == 0 ? 1 : 0);
                        if (ix == 1) off = rep0;
                        else if (ix == 2) { off = rep1; rep1 = rep0; rep0 = off; }
                        else { off = ix == 3 ? rep2 : rep0 - 1; rep2 = rep1; rep1 = rep0; rep0 = off; }
                    }
                    if (lp + ll > lit.Length) throw Bad("literals");
                    o.Add(lit, lp, ll); lp += ll;
                    o.Copy(off, ml);
                    if (i < nseq - 1)
                    {
                        ls = llT.Base[ls] + br.Read(llT.Bits[ls]);
                        ms = mlT.Base[ms] + br.Read(mlT.Bits[ms]);
                        os = ofT.Base[os] + br.Read(ofT.Bits[os]);
                    }
                }
                if (br.Pos != 0) throw Bad("sequence bits left over");
            }
            o.Add(lit, lp, lit.Length - lp);
        }

        byte[] Literals()
        {
            int b0 = s[p], type = b0 & 3, sf = (b0 >> 2) & 3;
            if (type < 2)
            {
                int n;
                if ((sf & 1) == 0) { n = b0 >> 3; p++; }
                else if (sf == 1) n = (int)LE(2) >> 4;
                else n = (int)LE(3) >> 4;
                var r = new byte[n];
                if (type == 0) { Buffer.BlockCopy(s, p, r, 0, n); p += n; }
                else { byte v = s[p++]; for (int i = 0; i < n; i++) r[i] = v; }
                return r;
            }
            int hs = sf < 2 ? 3 : sf + 2, bits = sf < 2 ? 10 : sf == 2 ? 14 : 18;
            long h = LE(hs);
            int regen = (int)(h >> 4) & ((1 << bits) - 1), comp = (int)(h >> (4 + bits)) & ((1 << bits) - 1);
            int end = p + comp;
            if (type == 2) huff = ReadHuff();
            if (huff == null) throw Bad("no huffman table");
            var res = new byte[regen];
            if (sf == 0) huff.Decode(new Back(s, p, end), res, 0, regen);
            else
            {
                int a = (int)LE(2), b = (int)LE(2), c = (int)LE(2), q = (regen + 3) / 4;
                huff.Decode(new Back(s, p, p + a), res, 0, q);
                huff.Decode(new Back(s, p + a, p + a + b), res, q, q);
                huff.Decode(new Back(s, p + a + b, p + a + b + c), res, 2 * q, q);
                huff.Decode(new Back(s, p + a + b + c, end), res, 3 * q, regen - 3 * q);
            }
            p = end;
            return res;
        }

        Huff ReadHuff()
        {
            int hb = s[p++];
            var w = new int[257]; int n = 0;
            if (hb >= 128)
            {
                n = hb - 127;
                for (int i = 0; i < n; i++) w[i] = (i & 1) == 0 ? s[p + i / 2] >> 4 : s[p + i / 2] & 15;
                p += (n + 1) / 2;
            }
            else
            {
                int end = p + hb;
                Fse t = ReadFse(6);
                var br = new Back(s, p, end);
                int a = br.Read(t.Acc), b = br.Read(t.Acc);
                while (n < 254)
                {
                    w[n++] = t.Sym[a]; a = t.Base[a] + br.Read(t.Bits[a]);
                    if (br.Pos < 0) { w[n++] = t.Sym[b]; break; }
                    w[n++] = t.Sym[b]; b = t.Base[b] + br.Read(t.Bits[b]);
                    if (br.Pos < 0) { w[n++] = t.Sym[a]; break; }
                }
                p = end;
            }
            int sum = 0;
            for (int i = 0; i < n; i++) if (w[i] > 0) sum += 1 << (w[i] - 1);
            if (sum == 0) throw Bad("weights");
            int max = HighBit(sum) + 1, left = (1 << max) - sum;
            if (max > 12 || (left & (left - 1)) != 0) throw Bad("weights");
            w[n++] = HighBit(left) + 1;
            return new Huff(w, n, max);
        }

        Fse Table(int mode, Fse prev, int[] def, int defAcc, int maxAcc)
        {
            if (mode == 0) return new Fse(def, def.Length, defAcc);
            if (mode == 1) return new Fse(s[p++]);
            if (mode == 2) return ReadFse(maxAcc);
            if (prev == null) throw Bad("no table to repeat");
            return prev;
        }

        int bitPos;
        int Fwd(int n)
        {
            int v = 0;
            for (int i = 0; i < n; i++, bitPos++) v |= ((s[bitPos >> 3] >> (bitPos & 7)) & 1) << i;
            return v;
        }

        Fse ReadFse(int maxAcc)
        {
            bitPos = p * 8;
            int acc = Fwd(4) + 5;
            if (acc > maxAcc) throw Bad("accuracy");
            var norm = new int[256]; int n = 0, rem = 1 << acc;
            while (rem > 0 && n < 256)
            {
                int bits = HighBit(rem + 1) + 1, val = Fwd(bits);
                int lower = (1 << (bits - 1)) - 1, thr = (1 << bits) - 1 - (rem + 1);
                if ((val & lower) < thr) { bitPos--; val &= lower; }
                else if (val > lower) val -= thr;
                int pr = val - 1;
                rem -= Math.Abs(pr);
                norm[n++] = pr;
                if (pr == 0)
                {
                    int r;
                    do { r = Fwd(2); n += r; } while (r == 3 && n < 250);
                }
            }
            if (rem != 0) throw Bad("distribution");
            p = (bitPos + 7) / 8;
            return new Fse(norm, n, acc);
        }

        /// <summary>Bit reader that runs from the end of a range back to its start.</summary>
        class Back
        {
            readonly byte[] s; readonly int start;
            public int Pos;
            public Back(byte[] src, int from, int to)
            {
                if (to > src.Length || to <= from || src[to - 1] == 0) throw Bad("bitstream");
                s = src; start = from;
                Pos = (to - from) * 8 - (8 - HighBit(src[to - 1]));
            }
            public int Read(int n)
            {
                Pos -= n;
                int v = 0;
                int i = Pos < 0 ? -Pos : 0;                     // bits before the start read as zero
                while (i < n)
                {
                    int at = Pos + i, sh = at & 7, take = Math.Min(8 - sh, n - i);
                    v |= ((s[start + (at >> 3)] >> sh) & ((1 << take) - 1)) << i;
                    i += take;
                }
                return v;
            }
        }

        class Fse
        {
            public readonly int Acc;
            public readonly byte[] Sym, Bits;
            public readonly int[] Base;
            public Fse(byte rle) { Sym = new[] { rle }; Bits = new byte[1]; Base = new int[1]; }
            public Fse(int[] norm, int n, int acc)
            {
                Acc = acc;
                int size = 1 << acc, high = size, mask = size - 1;
                Sym = new byte[size]; Bits = new byte[size]; Base = new int[size];
                var next = new int[256];
                for (int i = 0; i < n; i++) if (norm[i] == -1) { Sym[--high] = (byte)i; next[i] = 1; }
                int step = (size >> 1) + (size >> 3) + 3, pos = 0;
                for (int i = 0; i < n; i++)
                {
                    if (norm[i] <= 0) continue;
                    next[i] = norm[i];
                    for (int k = 0; k < norm[i]; k++)
                    {
                        Sym[pos] = (byte)i;
                        do pos = (pos + step) & mask; while (pos >= high);
                    }
                }
                for (int i = 0; i < size; i++)
                {
                    int d = next[Sym[i]]++;
                    Bits[i] = (byte)(acc - HighBit(d));
                    Base[i] = (d << Bits[i]) - size;
                }
            }
        }

        class Huff
        {
            readonly int max; readonly byte[] sym, bits;
            public Huff(int[] w, int n, int maxBits)
            {
                max = maxBits;
                sym = new byte[1 << max]; bits = new byte[1 << max];
                int at = 0;
                for (int wt = 1; wt <= max; wt++)
                    for (int i = 0; i < n; i++)
                        if (w[i] == wt)
                            for (int k = 0; k < 1 << (wt - 1); k++) { sym[at] = (byte)i; bits[at++] = (byte)(max + 1 - wt); }
                if (at != sym.Length) throw Bad("huffman table");
            }
            public void Decode(Back br, byte[] dst, int off, int count)
            {
                int st = br.Read(max), mask = (1 << max) - 1;
                for (int i = 0; i < count; i++)
                {
                    dst[off + i] = sym[st];
                    int b = bits[st];
                    st = ((st << b) & mask) | br.Read(b);
                }
                if (br.Pos != -max) throw Bad("huffman stream");
            }
        }

        static readonly int[] LLD = { 4, 3, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 1, 1, 1, 2, 2, 2, 2, 2, 2, 2, 2, 2, 3, 2, 1, 1, 1, 1, 1, -1, -1, -1, -1 };
        static readonly int[] OFD = { 1, 1, 1, 1, 1, 1, 2, 2, 2, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, -1, -1, -1, -1, -1 };
        static readonly int[] MLD = { 1, 4, 3, 2, 2, 2, 2, 2, 2, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, -1, -1, -1, -1, -1, -1, -1 };
        static readonly int[] LLB = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 18, 20, 22, 24, 28, 32, 40, 48, 64, 128, 256, 512, 1024, 2048, 4096, 8192, 16384, 32768, 65536 };
        static readonly int[] LLX = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 3, 3, 4, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };
        static readonly int[] MLB = { 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 37, 39, 41, 43, 47, 51, 59, 67, 83, 99, 131, 259, 515, 1027, 2051, 4099, 8195, 16387, 32771, 65539 };
        static readonly int[] MLX = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 3, 3, 4, 4, 5, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };
    }

    /// <summary>bzip2 decoder for older match files.</summary>
    class Bzip2
    {
        readonly byte[] s; long bp;
        public Bzip2(byte[] src) { s = src; }
        static Exception Bad() { return new InvalidDataException("bzip2: corrupt data"); }

        int Bits(int n)
        {
            int v = 0;
            while (n-- > 0)
            {
                int i = (int)(bp >> 3);
                if (i >= s.Length) throw Bad();
                v = (v << 1) | ((s[i] >> (7 - (int)(bp & 7))) & 1);
                bp++;
            }
            return v;
        }

        public byte[] Run()
        {
            var o = new OutBuf();
            bp = 24;
            int max = (Bits(8) - '0') * 100000;
            if (max < 100000 || max > 900000) throw Bad();
            var tt = new int[max];
            while (true)
            {
                int a = Bits(24), b = Bits(24);
                Bits(32);
                if (a == 0x177245 && b == 0x385090) return o.ToArray();
                if (a != 0x314159 || b != 0x265359) throw Bad();
                Block(o, tt, max);
            }
        }

        void Block(OutBuf o, int[] tt, int max)
        {
            if (Bits(1) != 0) throw Bad();                      // "randomised" blocks are obsolete
            int orig = Bits(24);
            var seq = new byte[256]; int ns = 0, used = Bits(16);
            for (int i = 0; i < 16; i++)
            {
                if ((used & (0x8000 >> i)) == 0) continue;
                int m = Bits(16);
                for (int j = 0; j < 16; j++) if ((m & (0x8000 >> j)) != 0) seq[ns++] = (byte)(i * 16 + j);
            }
            int alpha = ns + 2, groups = Bits(3), nsel = Bits(15);
            if (ns == 0 || groups < 2 || groups > 6 || nsel < 1) throw Bad();
            var sel = new byte[nsel];
            var mtf = new byte[] { 0, 1, 2, 3, 4, 5 };
            for (int i = 0; i < nsel; i++)
            {
                int j = 0;
                while (Bits(1) == 1) if (++j >= groups) throw Bad();
                byte t = mtf[j];
                for (; j > 0; j--) mtf[j] = mtf[j - 1];
                mtf[0] = sel[i] = t;
            }
            // canonical codes: 'limit' is the first code past each length, 'bas' maps a code to its index in 'perm'
            var limit = new int[groups][]; var bas = new int[groups][]; var perm = new int[groups][];
            for (int g = 0; g < groups; g++)
            {
                var len = new int[alpha]; int cur = Bits(5);
                for (int i = 0; i < alpha; i++)
                {
                    while (true)
                    {
                        if (cur < 1 || cur > 20) throw Bad();
                        if (Bits(1) == 0) break;
                        cur += Bits(1) == 0 ? 1 : -1;
                    }
                    len[i] = cur;
                }
                limit[g] = new int[22]; bas[g] = new int[22]; perm[g] = new int[alpha];
                int k = 0, code = 0;
                for (int l = 1; l <= 20; l++)
                {
                    bas[g][l] = k - code;
                    for (int i = 0; i < alpha; i++) if (len[i] == l) { perm[g][k++] = i; code++; }
                    limit[g][l] = code;
                    code <<= 1;
                }
            }
            var counts = new int[256]; int n = 0, run = 0, inc = 1, gi = 0, left = 0, gr = 0;
            while (true)
            {
                if (left == 0) { if (gi >= nsel) throw Bad(); gr = sel[gi++]; left = 50; }
                left--;
                int l = 1, c = Bits(1);
                while (c >= limit[gr][l]) { if (++l > 20) throw Bad(); c = (c << 1) | Bits(1); }
                int at = bas[gr][l] + c;
                if (at < 0 || at >= alpha) throw Bad();
                int sy = perm[gr][at];
                if (sy <= 1) { run += inc << sy; inc <<= 1; if (run > max) throw Bad(); continue; }
                if (run > 0)
                {
                    if (n + run > max) throw Bad();
                    counts[seq[0]] += run;
                    while (run-- > 0) tt[n++] = seq[0];
                    run = 0; inc = 1;
                }
                if (sy == alpha - 1) break;
                int ix = sy - 1; byte v = seq[ix];
                for (; ix > 0; ix--) seq[ix] = seq[ix - 1];
                seq[0] = v;
                if (n >= max) throw Bad();
                counts[v]++; tt[n++] = v;
            }
            if (orig >= n) throw Bad();
            int sum = 0;
            for (int i = 0; i < 256; i++) { int t = counts[i]; counts[i] = sum; sum += t; }
            for (int i = 0; i < n; i++) tt[counts[tt[i] & 255]++] |= i << 8;
            int ptr = tt[orig] >> 8, same = 0, prev = -1;
            for (int i = 0; i < n; i++)
            {
                int e = tt[ptr]; ptr = e >> 8; byte c = (byte)e;
                if (same == 4) { for (int k = 0; k < c; k++) o.Add((byte)prev); same = 0; prev = -1; continue; }
                same = c == prev ? same + 1 : 1; prev = c;
                o.Add(c);
            }
        }
    }
}
