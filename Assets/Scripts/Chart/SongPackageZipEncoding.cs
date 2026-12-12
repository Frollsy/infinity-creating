using System.Text;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System;
using System.Runtime.InteropServices;
#endif

namespace InfinityCreating
{
    // The ZIP reader handles entries marked UTF-8 itself. For unmarked names, keep valid
    // UTF-8 and fall back to GBK for older Windows chart packs.
    internal sealed class SongPackageZipEncoding : UTF8Encoding
    {
        internal static readonly Encoding Instance = new SongPackageZipEncoding();
        static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        public override string GetString(byte[] bytes, int index, int count)
        {
            try { return StrictUtf8.GetString(bytes, index, count); }
            catch (DecoderFallbackException)
            {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
                const uint gbk = 936;
                const uint rejectInvalidBytes = 8;
                if (index != 0)
                {
                    var slice = new byte[count];
                    Array.Copy(bytes, index, slice, 0, count);
                    bytes = slice;
                }
                int length = MultiByteToWideChar(gbk, rejectInvalidBytes, bytes, count, null, 0);
                if (length > 0)
                {
                    var text = new char[length];
                    if (MultiByteToWideChar(gbk, rejectInvalidBytes, bytes, count, text, text.Length) == length)
                        return new string(text);
                }
                return base.GetString(bytes, 0, count);
#else
                return base.GetString(bytes, index, count);
#endif
            }
        }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        static extern int MultiByteToWideChar(uint codePage, uint flags, byte[] input, int count,
            [Out] char[] output, int capacity);
#endif
    }
}
