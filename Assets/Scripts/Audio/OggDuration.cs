using System;
using System.IO;

namespace InfinityCreating.Audio
{
    /// <summary>
    /// Reads an Ogg Vorbis file's length without decoding it.
    ///
    /// <para>Song select needs the same value the original gets from <c>audio_sound_length()</c>, but
    /// loading the clip there would decode megabytes per song. The identification header carries the
    /// sample rate and the last Ogg page carries the granule position, so two small reads are enough.
    /// Anything unexpected (not an Ogg file, truncated page, absurd length) returns 0 and the caller
    /// falls back to the chart's last note.</para>
    /// </summary>
    public static class OggDuration
    {
        const int HeadBytes = 1 << 13;
        const int TailBytes = 1 << 16;
        const double MaxPlausibleSeconds = 86400.0;

        public static double ReadSeconds(string path)
        {
            if (string.IsNullOrEmpty(path)) return 0.0;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                           FileShare.ReadWrite | FileShare.Delete, 1 << 12, FileOptions.RandomAccess))
                {
                    long size = stream.Length;
                    if (size < 64) return 0.0;

                    int headLength = (int)Math.Min(HeadBytes, size);
                    var head = new byte[headLength];
                    ReadFully(stream, head, 0, headLength, 0);

                    int id = IndexOf(head, headLength, VorbisId);
                    if (id < 0 || id + 16 > headLength) return 0.0;
                    uint sampleRate = ReadUInt32(head, id + 12);
                    if (sampleRate == 0) return 0.0;

                    int tailLength = (int)Math.Min(TailBytes, size);
                    var tail = new byte[tailLength];
                    ReadFully(stream, tail, 0, tailLength, size - tailLength);

                    int page = LastIndexOf(tail, tailLength, OggCapture);
                    if (page < 0 || page + 14 > tailLength) return 0.0;
                    long granule = ReadInt64(tail, page + 6);
                    if (granule <= 0) return 0.0;

                    double seconds = granule / (double)sampleRate;
                    if (!double.IsFinite(seconds) || seconds <= 0.0 || seconds > MaxPlausibleSeconds) return 0.0;
                    return seconds;
                }
            }
            catch (IOException)
            {
                return 0.0;
            }
            catch (UnauthorizedAccessException)
            {
                return 0.0;
            }
        }

        static readonly byte[] VorbisId = { 0x01, (byte)'v', (byte)'o', (byte)'r', (byte)'b', (byte)'i', (byte)'s' };
        static readonly byte[] OggCapture = { (byte)'O', (byte)'g', (byte)'g', (byte)'S' };

        static void ReadFully(Stream stream, byte[] buffer, int offset, int count, long position)
        {
            stream.Position = position;
            int done = 0;
            while (done < count)
            {
                int read = stream.Read(buffer, offset + done, count - done);
                if (read <= 0) break;
                done += read;
            }
        }

        static int IndexOf(byte[] buffer, int length, byte[] needle)
        {
            for (int i = 0; i + needle.Length <= length; i++)
            {
                int j = 0;
                while (j < needle.Length && buffer[i + j] == needle[j]) j++;
                if (j == needle.Length) return i;
            }
            return -1;
        }

        static int LastIndexOf(byte[] buffer, int length, byte[] needle)
        {
            for (int i = length - needle.Length; i >= 0; i--)
            {
                int j = 0;
                while (j < needle.Length && buffer[i + j] == needle[j]) j++;
                if (j == needle.Length) return i;
            }
            return -1;
        }

        static uint ReadUInt32(byte[] buffer, int at)
        {
            return (uint)(buffer[at] | (buffer[at + 1] << 8) | (buffer[at + 2] << 16) | (buffer[at + 3] << 24));
        }

        static long ReadInt64(byte[] buffer, int at)
        {
            long low = ReadUInt32(buffer, at);
            long high = ReadUInt32(buffer, at + 4);
            return low | (high << 32);
        }
    }
}
