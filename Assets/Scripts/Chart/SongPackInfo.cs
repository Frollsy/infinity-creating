using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;

namespace InfinityCreating
{
    public sealed class SongPackInfo
    {
        public const string FileName = "songpack_info.json";
        const int White = 0xffffff;

        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public int Color1 { get; }
        public int Color2 { get; }

        SongPackInfo(string id, Metadata data)
        {
            Id = id;
            Name = string.IsNullOrWhiteSpace(data.Name) ? id : data.Name.Trim();
            Description = data.Description ?? string.Empty;
            Color1 = data.Color1 is >= 0 and <= White ? data.Color1.Value : White;
            Color2 = data.Color2 is >= 0 and <= White ? data.Color2.Value : Color1;
        }

        internal static SongPackInfo Read(string directory, string id)
        {
            string path = Path.Combine(directory, FileName);
            if (!File.Exists(path)) return null;

            try
            {
                using var stream = File.OpenRead(path);
                var reader = new DataContractJsonSerializer(typeof(Metadata));
                return reader.ReadObject(stream) is Metadata data ? new SongPackInfo(id, data) : null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is SerializationException || error is XmlException || error is FormatException)
            {
                // A bad manifest leaves its charts available in the full library.
                return null;
            }
        }

        [DataContract]
        sealed class Metadata
        {
            [DataMember(Name = "name")] public string Name;
            [DataMember(Name = "description")] public string Description;
            [DataMember(Name = "color1")] public int? Color1;
            [DataMember(Name = "color2")] public int? Color2;
        }
    }
}
