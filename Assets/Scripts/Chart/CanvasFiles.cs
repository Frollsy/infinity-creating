using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace InfinityCreating
{
    // Immutable revisions share the original file contents, even across a save followed by undo.
    public sealed class CanvasFiles
    {
        sealed class FileState
        {
            public string Initial, Saved;
        }

        readonly Dictionary<string,FileState> files;
        Dictionary<string,string> values;
        readonly string directory, difficulty, storage, draft;
        readonly string vsp, global;
        string globalSource;
        bool inherited;
        public int Bytes => values.Sum(pair=>pair.Value?.Length ?? 0);
        public bool Dirty => files.Any(f=>Value(f.Key)!=f.Value.Saved);
        string Value(string name) => values.TryGetValue(name,out var s)?s:files[name].Initial;
        static string Read(string path) => File.Exists(path)?File.ReadAllText(path,new UTF8Encoding(false,true)):null;
        string Disk(string name) => Read(Path.Combine(directory,name));
        static string Stamp(string s) => s==null?"-":ChartDocument.Hash(s);
        internal CanvasFiles(string chartPath,string storage)
        {
            directory=Path.GetDirectoryName(chartPath);
            difficulty=Path.GetFileNameWithoutExtension(chartPath);
            this.storage=storage;
            draft=Path.Combine(storage,"drafts",ChartDocument.Hash(chartPath.ToUpperInvariant())+".canvas");
            vsp=difficulty+".vsp";
            global="GLOBAL.vsp";
            files=new Dictionary<string,FileState>(StringComparer.OrdinalIgnoreCase);
            values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        }

        string Track(string name)
        {
            if (!files.ContainsKey(name))
            {
                string text=Disk(name);
                files[name]=new FileState { Initial=text,Saved=text };
            }
            return Value(name);
        }

        CanvasFiles With(string name,string value)
        {
            Track(name);
            var next=(CanvasFiles)MemberwiseClone();
            next.values=new Dictionary<string,string>(values,StringComparer.OrdinalIgnoreCase) { [name]=value };
            if (name==vsp) next.images=null;
            else next.texts=null;
            return next;
        }

        VspCatalog images;
        TextCatalog texts;
        string ImageSource()
        {
            string local=Track(vsp);
            if (local!=null) return local;
            if (!inherited) { globalSource=Disk(global); inherited=true; }
            return globalSource??"";
        }
        public VspCatalog Images => images??=VspCatalog.Parse(ImageSource(),Path.Combine(directory,vsp),directory);
        public TextCatalog Texts
        {
            get
            {
                if (texts!=null) return texts;
                var names=new HashSet<string>(files.Keys,StringComparer.OrdinalIgnoreCase);
                foreach (var path in Directory.GetFiles(directory,"*.txt"))
                {
                    string name=Path.GetFileName(path);
                    if (IsText(name)) names.Add(name);
                }
                var result=new TextCatalog();
                string legacy=difficulty+"_text.txt";
                foreach (var name in names.Where(IsText).OrderBy(n=>n,StringComparer.OrdinalIgnoreCase))
                {
                    string body=Track(name);
                    if (body==null) continue;
                    bool old=name.Equals(legacy,StringComparison.OrdinalIgnoreCase);
                    string id=old?"legacy":Path.GetFileNameWithoutExtension(name).Substring(difficulty.Length+6);
                    if (id.Length==0) continue;
                    if (old) { result.Tracks.Clear(); result.Legacy=true; }
                    var track=TextCatalog.ParseText(body,id,old,result.Tracks.Count,result.Warnings,Path.Combine(directory,name));
                    if (track!=null && track.Cues.Count>0) result.Tracks.Add(track);
                    if (old) break;
                }
                result.LoadedFiles=result.Tracks.Count;
                result.DirectoryPath=directory;
                return texts=result;
            }
        }

        bool IsText(string name) => name.Equals(difficulty+"_text.txt",StringComparison.OrdinalIgnoreCase) ||
            (name.StartsWith(difficulty+"_text_",StringComparison.OrdinalIgnoreCase) &&
                name.EndsWith(".txt",StringComparison.OrdinalIgnoreCase));

        static void CheckName(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length>100 || id.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                id.Contains(',') || id.Contains("//") || id.Any(char.IsControl) || id!=id.Trim())
                throw new FormatException("请填写有效的对象 ID 或图层名");
        }

        public CanvasFiles AddImage(string id,string relative,string layer)
        {
            CheckName(id);
            CheckName(layer);
            if (Images.Images.Any(i=>i.Id.Equals(id,StringComparison.OrdinalIgnoreCase))) throw new FormatException("图片 ID 重复");
            relative=relative.Trim().Replace('\\','/');
            if (Path.IsPathRooted(relative) || relative.Split('/').Contains("..") || relative.IndexOfAny(new[]{',','\n','\r',':'})>=0)
                throw new FormatException("请使用曲目目录内的图片相对路径");
            string body=ImageSource();
            string nl=body.Contains("\r\n")?"\r\n":"\n";
            string section="";
            bool exists=false;
            foreach (var line in body.Split('\n'))
            {
                string row=line.Trim();
                if (row.StartsWith("#")) section=row;
                else if (section.Equals("#Layer",StringComparison.OrdinalIgnoreCase) &&
                    row.Split(',')[0].Trim().Equals(layer,StringComparison.OrdinalIgnoreCase)) exists=true;
            }
            if (body.Length>0 && !body.EndsWith("\n")) body+=nl;
            if (!exists) body+="#Layer"+nl+layer+",400"+nl;
            body+="#Image"+nl+layer+":"+nl+"static,"+id+","+relative+",0"+nl;
            var next=With(vsp,body);
            if (!next.Images.Images.Any(i=>i.Id==id)) throw new FormatException("无法创建图片");
            return next;
        }

        public CanvasFiles RemoveImage(string id)
        {
            var image=Images.Images.First(i=>i.Id==id);
            string body=ImageSource();
            var match=Regex.Matches(body,@"(?im)^[ \t]*(?:static|animated)[ \t]*,[ \t]*"+Regex.Escape(image.Id)+@"[ \t]*,[^\r\n]*(?:\r?\n|$)");
            if (match.Count!=1) throw new FormatException("无法唯一定位图片声明");
            var next=With(vsp,body.Remove(match[0].Index,match[0].Length));
            if (next.Images.Images.Count!=Images.Images.Count-1) throw new FormatException("图片声明不匹配");
            return next;
        }

        public CanvasFiles AddText(string id,string content,double beat)
        {
            CheckName(id);
            if (Texts.Legacy) throw new FormatException("传统字幕优先加载，无法同时使用具名字幕");
            if (string.IsNullOrWhiteSpace(content) || content.IndexOfAny(new[]{'\n','\r'})>=0) throw new FormatException("请填写单行字幕");
            string name=difficulty+"_text_"+id+".txt";
            if (Track(name)!=null) throw new FormatException("字幕 ID 已存在");
            string body=(beat>0?"0,\n":"")+ChartDocument.Number(beat)+","+content+"\n";
            return With(name,body);
        }

        public CanvasFiles RemoveText(string id)
        {
            var track=Texts.Tracks.First(t=>(t.Legacy?"":t.Id)==id);
            return With(Path.GetFileName(track.SourcePath),null);
        }

        public string RecoveryWarning { get; private set; }

        internal CanvasFiles Restore()
        {
            try { return ReadDraft(); }
            catch (Exception ex) when (ex is IOException || ex is FormatException || ex is InvalidDataException)
            {
                string conflict=draft+"."+Guid.NewGuid().ToString("N")+".conflict";
                File.Move(draft,conflict);
                RecoveryWarning="画布草稿未加载，已保留在 "+conflict+" · "+ex.Message;
                return this;
            }
        }

        CanvasFiles ReadDraft()
        {
            if (!File.Exists(draft)) return this;
            var next=this;
            foreach (var line in File.ReadAllLines(draft))
            {
                var parts=line.Split('|');
                if (parts.Length!=4) throw new InvalidDataException("画布草稿损坏");
                string name=parts[0];
                if (name!=Path.GetFileName(name) || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                    (name!=vsp && !IsText(name))) throw new InvalidDataException("无效画布草稿路径");
                if (name==vsp) next.ImageSource();
                if (Stamp(next.Track(name))!=parts[1] || name==vsp && parts[2]!=Stamp(next.globalSource))
                    throw new IOException("画布源文件已变化");
                next=next.With(name,parts[3]=="-"?null:Encoding.UTF8.GetString(Convert.FromBase64String(parts[3])));
            }
            return next;
        }

        internal void WriteDraft()
        {
            if (!Dirty) { if (File.Exists(draft)) File.Delete(draft); return; }
            var data=new StringBuilder();
            foreach (var pair in files)
            {
                var value=Value(pair.Key);
                if (value==pair.Value.Saved) continue;
                data.AppendLine(pair.Key+"|"+Stamp(pair.Value.Saved)+"|"+Stamp(pair.Key==vsp && pair.Value.Saved==null?globalSource:null)+"|"+
                    (value==null?"-":Convert.ToBase64String(Encoding.UTF8.GetBytes(value))));
            }
            ChartDocument.WriteAtomic(draft,data.ToString());
        }

        internal void ValidateDisk()
        {
            foreach (var pair in files)
            {
                if (Value(pair.Key)==pair.Value.Saved) continue;
                if (Disk(pair.Key)!=pair.Value.Saved || (pair.Key==vsp && pair.Value.Saved==null && Disk(global)!=globalSource))
                    throw new IOException(pair.Key+" 或共享源已变化，未覆盖。");
            }
        }

        internal void Save()
        {
            ValidateDisk();
            string backup=Path.Combine(storage,"backups",ChartDocument.Hash(Path.Combine(directory,vsp)),Guid.NewGuid().ToString("N"));
            foreach (var pair in files)
            {
                string value=Value(pair.Key);
                if (value==pair.Value.Saved) continue;
                string path=Path.Combine(directory,pair.Key);
                if (pair.Value.Saved!=null) ChartDocument.WriteAtomic(Path.Combine(backup,pair.Key),pair.Value.Saved);
                if (value==null) File.Delete(path);
                else ChartDocument.WriteAtomic(path,value);
                pair.Value.Saved=value;
                WriteDraft();
            }
        }
    }
}
