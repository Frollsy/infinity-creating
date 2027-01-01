using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Clip = InfinityCreating.GimmickDocument.Clip;

namespace InfinityCreating
{
    [Serializable]
    public sealed class GimmickPreset
    {
        public string name;
        public string[] rows;

        public static GimmickPreset Capture(string name, IEnumerable<Clip> selection)
        {
            var clips = selection.OrderBy(c=>c.Start).ToArray();
            if (clips.Length == 0) throw new InvalidOperationException("请先选择片段");
            double start = clips.Min(c=>c.Beat);
            var preset = new GimmickPreset { name = (name ?? "").Trim(),
                rows = clips.Select(c=>string.Join(",",Retime(c,c.Beat-start,1))).ToArray() };
            preset.Read();
            return preset;
        }

        public Clip[] Read()
        {
            if (string.IsNullOrWhiteSpace(name) || rows == null || rows.Length == 0)
                throw new FormatException("预设需要名称和至少一个片段");
            return rows.Select(row=>GimmickDocument.Parse((row ?? "").Split(',')) ??
                throw new FormatException("预设包含无效片段")).ToArray();
        }

        // Preserve the number of repetitions even for implicit steps and fractional ranges.
        public static string[] Retime(Clip c, double start, double scale)
        {
            if (!double.IsFinite(scale) || scale<=0) throw new FormatException("时间倍率必须大于 0");
            var fields = c.At(start);
            if (scale != 1)
            {
                fields[1] = ChartDocument.Number(c.Duration*scale);
                if (c.Fields[0].Contains(":"))
                {
                    double end = start+(c.End-c.Beat)*scale;
                    fields[0] = "(" + ChartDocument.Number(start)+":"+ChartDocument.Number(end)+":"+
                        ChartDocument.Number(c.Step*scale)+")";
                }
            }
            if (GimmickDocument.Parse(fields)?.Count != c.Count)
                throw new FormatException("超出拍数精度或循环次数发生变化");
            return fields;
        }

        public string[][] Insert(double beat, double scale) =>
            Read().Select(c=>Retime(c,beat+c.Beat*scale,scale)).ToArray();

        public static string[] Parameters(Clip source, Clip target)
        {
            if (!source.Name.Equals(target.Name,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("套用模板需要选择同名 GMK");
            var f = (string[])target.Fields.Clone();
            Array.Copy(source.Fields,1,f,1,4);
            return f;
        }

        public static string[] Compute(Clip c, int field, int op, double value, double anchor)
        {
            if (op==3 && value==0) throw new FormatException("不能除以 0");
            if (field is not (0 or 1 or 3 or 4 or 5) || op<0 || op>3 || !double.IsFinite(value))
                throw new FormatException("无效的运算参数");
            double Calc(double n)
            {
                double result = op switch { 0=>n+value, 1=>n-value, 2=>n*value,
                    _=>n/value };
                if (!double.IsFinite(result)) throw new FormatException("运算结果超出范围");
                return result;
            }
            if (field==0)
            {
                if (op<2) return Retime(c,Calc(c.Beat),1);
                double scale = Calc(1);
                return Retime(c,anchor+(c.Beat-anchor)*scale,scale);
            }
            var f = (string[])c.Fields.Clone();
            for (int i=1;i<=4;i++)
            {
                if (i==2 || (field!=i && !(field==5 && i>=3))) continue;
                if (f[i]=="_") continue;
                if (!ChartDocument.TryNumber(f[i],out double n)) throw new FormatException("数值无效");
                if (i>=3 && n==VsmTimeline.OriginalFrom) continue;
                double result = Calc(n);
                if (i==1 && result<0) throw new FormatException("时长不能为负数");
                if (i>=3 && result==VsmTimeline.OriginalFrom) throw new FormatException("结果与 VSM 继承值冲突");
                f[i] = ChartDocument.Number(result);
            }
            return f;
        }
    }

    [Serializable]
    public sealed class GimmickPresets
    {
        public List<GimmickPreset> items = new();
        public static GimmickPresets Load(string path)
        {
            if (!File.Exists(path)) return new GimmickPresets();
            var data = JsonUtility.FromJson<GimmickPresets>(File.ReadAllText(path));
            if (data?.items == null || data.items.Any(p=>p==null)) throw new FormatException("预设文件格式无效");
            foreach (var p in data.items) p.Read();
            return data;
        }

        // Publish the new list only after the replacement succeeds.
        public void Store(string path, GimmickPreset add, GimmickPreset remove = null)
        {
            var next = new GimmickPresets { items = new List<GimmickPreset>(items) };
            if (remove != null) next.items.Remove(remove);
            if (add != null)
            {
                add.Read();
                if (next.items.Any(p=>p.name.Equals(add.name,StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("预设重名，请换一个名称");
                next.items.Insert(0,add);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(temp,JsonUtility.ToJson(next,true));
                if (File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
                items = next.items;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
