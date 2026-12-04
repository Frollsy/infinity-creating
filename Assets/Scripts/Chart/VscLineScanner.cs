using System;
using System.IO;

namespace InfinityCreating
{
    /// <summary>
    /// Streaming line reader for the text sidecars a chart folder can carry.
    ///
    /// <para><c>File.ReadAllText</c> + <c>Split('\n')</c> is what a 140 MB <c>.vsc</c> punishes:
    /// the string alone is ~280 MB on the large object heap, the split produces one string per row
    /// (~10 M objects) and a per-line <c>Split(',')</c> on top of that. This reader keeps a fixed
    /// 64 KB byte window, decodes rows into one reusable char buffer and never grows with the file;
    /// a row longer than <see cref="MaxLineChars"/> (a <c>.vmv</c> <c>list=</c> row is ~500 KB) is
    /// skipped instead of materialised.</para>
    ///
    /// <para>The span handed out stays valid until the next <see cref="Next"/> call.</para>
    /// </summary>
    public sealed class VscLineScanner : IDisposable
    {
        /// <summary>Longest row that can be handed out; anything longer is treated as malformed.</summary>
        public const int MaxLineChars = 2048;

        const int WindowBytes = 1 << 16;

        readonly Stream stream;
        readonly byte[] window = new byte[WindowBytes];
        readonly char[] chars = new char[MaxLineChars];
        int start;
        int end;
        bool eof;
        bool sawBom;

        public VscLineScanner(string path)
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 1 << 14, FileOptions.SequentialScan);
        }

        /// <summary>
        /// Next row without its <c>\n</c> and with a trailing <c>\r</c> removed. False at end of file.
        /// </summary>
        public bool Next(out ReadOnlySpan<char> line)
        {
            line = default;
            while (true)
            {
                if (start >= end && !Fill()) return false;

                int newline = Array.IndexOf(window, (byte)'\n', start, end - start);
                if (newline < 0)
                {
                    // No terminator in what we hold. Either the row is longer than anything we are
                    // willing to hand out, or the window simply needs a refill.
                    if (end - start >= MaxLineChars)
                    {
                        if (!SkipToNewline()) return false;
                        continue;
                    }
                    if (!Fill())
                    {
                        if (start >= end) return false;
                        newline = end;      // last row of a file without a trailing newline
                    }
                    else
                    {
                        continue;
                    }
                }

                int lineStart = start;
                int lineEnd = newline;
                start = newline < end ? newline + 1 : end;

                if (lineEnd - lineStart > MaxLineChars) continue;   // oversized row: skip it
                return Decode(lineStart, lineEnd, out line);
            }
        }

        public void Dispose()
        {
            stream.Dispose();
        }

        bool Fill()
        {
            if (eof) return false;
            if (start > 0)
            {
                Buffer.BlockCopy(window, start, window, 0, end - start);
                end -= start;
                start = 0;
            }
            int read = stream.Read(window, end, window.Length - end);
            if (read <= 0)
            {
                eof = true;
                return false;
            }
            end += read;
            return true;
        }

        bool SkipToNewline()
        {
            while (true)
            {
                start = end;
                if (!Fill()) return false;
                int newline = Array.IndexOf(window, (byte)'\n', start, end - start);
                if (newline >= 0)
                {
                    start = newline + 1;
                    return true;
                }
            }
        }

        bool Decode(int lineStart, int lineEnd, out ReadOnlySpan<char> line)
        {
            int length = lineEnd - lineStart;
            if (!sawBom)
            {
                sawBom = true;
                if (length >= 3 && window[lineStart] == 0xEF && window[lineStart + 1] == 0xBB
                    && window[lineStart + 2] == 0xBF)
                {
                    lineStart += 3;
                    length -= 3;
                }
            }
            if (length > 0 && window[lineStart + length - 1] == (byte)'\r') length--;
            for (int i = 0; i < length; i++)
            {
                byte b = window[lineStart + i];
                chars[i] = b < 0x80 ? (char)b : '\uFFFD';
            }
            line = chars.AsSpan(0, length);
            return true;
        }
    }
}
