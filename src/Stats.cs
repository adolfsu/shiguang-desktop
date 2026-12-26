using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

partial class Viewer
{
    const string NoStat = "未知";
    static readonly CultureInfo StatCulture = CultureInfo.InvariantCulture;
    static readonly Regex StatTag = new Regex(@"[#＃][ \t]*([\p{L}\p{M}\p{N}_]+)");
    static readonly Regex HiddenChars = new Regex(@"\p{Cf}");
    static readonly Regex StatDate = new Regex(@"^(?:(\d{4})[-/.年])?(\d{1,2})[-/.月](\d{1,2})日?(?!\d)");
    static readonly Regex StatTime = new Regex(@"(?:^|[ T日])(\d{1,2})[:：]([0-5]\d)(?!\d)");
    static readonly Regex StatNumber = new Regex(@"(\d+(?:\.\d+)?)\s*([万亿千]?)");
    static readonly string[] WeekNames = { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };

    string[] Topics(Post p)
    {
        if(p.ParsedTopics!=null) return p.ParsedTopics;
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in p.Fields.Where(k => k.Key == "其他话题" || Regex.IsMatch(k.Key, @"^话题\d*$")))
        {
            var text = HiddenChars.Replace(field.Value ?? "", "");
            foreach (var part in Regex.Split(text, @"[\s#＃、,，;；|/]+"))
            {
                var name = part.Trim('。','！','!','?','？','：',':','“','”');
                if (name.Length > 0 && name != "-" && name != "—" && seen.Add(name)) result.Add("#" + name);
            }
        }
        var raw = p.Get("图文信息（原始文案）");
        if (String.IsNullOrWhiteSpace(raw)) raw = p.Get("本地文案");
        foreach (Match m in StatTag.Matches(HiddenChars.Replace(raw + "\n" + p.Get("纯文案"), "")))
            if (seen.Add(m.Groups[1].Value)) result.Add("#" + m.Groups[1].Value);
        return p.ParsedTopics=result.ToArray();
    }

    // 月日和后台记录相符才允许用北京时间补年。无年份时只展示月日，不推断周次或星期。
    static DateTime? StatDay(Post p, out string shortDate, out int hour)
    {
        shortDate = NoStat;
        var text = p.Get("发布时间").Trim();
        var t = StatTime.Match(text);
        hour = t.Success ? Int32.Parse(t.Groups[1].Value) : -1;
        if (hour >= 24) hour = -1;
        long seconds;
        DateTime? local = null;
        if (Int64.TryParse(p.Get("本地时间戳"), out seconds) && seconds > 0 && seconds < 253402272000L)
            local = new DateTime(1970,1,1,8,0,0).AddSeconds(seconds);
        var m = StatDate.Match(text);
        if (m.Success)
        {
            int year = m.Groups[1].Success ? Int32.Parse(m.Groups[1].Value) : 0;
            int month = Int32.Parse(m.Groups[2].Value), day = Int32.Parse(m.Groups[3].Value);
            if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year == 0 ? 2000 : year, month)) return null;
            shortDate = month.ToString("00") + "-" + day.ToString("00") + "（年份未知）";
            if (local.HasValue && local.Value.Month == month && local.Value.Day == day && (year == 0 || year == local.Value.Year))
            {
                year = local.Value.Year;
                if (hour < 0) hour = local.Value.Hour;
            }
            if (year > 0) return new DateTime(year, month, day);
        }
        else if (local.HasValue && (text.Length == 0 || t.Success || text == "-" || text == "—"))
        {
            if (hour < 0) hour = local.Value.Hour;
            return local.Value.Date;
        }
        return null;
    }

    static string StatSlot(int hour, int hours, int cut)
    {
        if (hour < 0) return NoStat;
        hours = Math.Max(1, Math.Min(hours,24));
        cut = (cut % 24 + 24) % 24;
        int from = ((hour - cut + 24) % 24) / hours * hours;
        int end = (cut + Math.Min(from + hours, 24)) % 24;
        if(hours==24)return cut.ToString("00")+":00 起全天";
        return ((cut + from) % 24).ToString("00") + ":00–" + (end == 0 ? 24 : end).ToString("00") + ":00";
    }

    string Bucket(Post p, string dim, int hours, int cut)
    {
        switch (dim)
        {
            case "发布日期": case "发布月": case "发布周": case "星期": case "发布时间段":
                int hour; string partial;
                var dt = StatDay(p, out partial, out hour);
                if (dim == "发布时间段") return StatSlot(hour,hours,cut);
                if (!dt.HasValue) return dim == "发布日期" ? partial : dim == "发布月" && partial != NoStat ? partial.Substring(0,2) + "月（年份未知）" : NoStat;
                var d = dt.Value;
                int weekday = ((int)d.DayOfWeek + 6) % 7;
                if (dim == "星期") return WeekNames[weekday];
                if (dim == "发布周") return d.AddDays(-weekday).ToString("yyyy-MM-dd",StatCulture) + " 起";
                return d.ToString(dim == "发布月" ? "yyyy-MM" : "yyyy-MM-dd",StatCulture);
            case "作品类型": return Video(p) ? "视频" : p.Images.Count > 1 ? "多图" : p.Images.Count==1 ? "单图" : "缺少素材";
            case "图片数量": return Video(p) ? "视频" : p.Images.Count == 0 ? NoStat : p.Images.Count >= 6 ? "6张及以上" : p.Images.Count + "张";
            case "文案长度":
                string text = new[]{p.Get("纯文案"),p.Get("图文信息（原始文案）"),p.Get("本地文案")}.FirstOrDefault(x=>!String.IsNullOrWhiteSpace(x)) ?? "";
                int n = new StringInfo(Regex.Replace(StatTag.Replace(HiddenChars.Replace(text,""),""), @"\s+", "")).LengthInTextElements;
                return n == 0 ? "无文案" : n <= 10 ? "1-10字" : n <= 20 ? "11-20字" : n <= 50 ? "21-50字" : n <= 100 ? "51-100字" : n <= 200 ? "101-200字" : "201字及以上";
            case "话题数量": int count = Topics(p).Length; return count >= 6 ? "6个及以上" : count + "个";
            case "达人排行": return String.IsNullOrWhiteSpace(Author(p)) ? NoStat : Author(p);
            case "话题排行": return String.Join(" ",Topics(p));
            default: var v = p.Get(dim).Trim(); return StatBound(v,false).HasValue ? v : NoStat;
        }
    }

    static bool StatTopicDim(string dim) { return dim == "话题排行" || dim == "双话题" || dim == "三话题"; }
    IEnumerable<string> StatKeys(Post p, string dim, int hours, int cut, Dictionary<string,int> frequencies)
    {
        if (dim == "上榜频次")
        {
            int n;
            if (!frequencies.TryGetValue(Author(p), out n)) yield return NoStat;
            else yield return n == 1 ? "1次" : n == 2 ? "2次" : n <= 5 ? "3-5次" : n <= 10 ? "6-10次" : "11次及以上";
            yield break;
        }
        if (!StatTopicDim(dim)) { yield return Bucket(p,dim,hours,cut); yield break; }
        var tags = (string[])Topics(p).Clone();
        Array.Sort(tags, StringComparer.Ordinal);
        for (int i=0; i<tags.Length; ++i)
        {
            if (dim == "话题排行") { yield return tags[i]; continue; }
            for (int j=i+1; j<tags.Length; ++j)
            {
                string pair = tags[i] + " + " + tags[j];
                if (dim == "双话题") yield return pair;
                else for (int k=j+1; k<tags.Length; ++k) yield return pair + " + " + tags[k];
            }
        }
    }

    static decimal StatOrder(string key, string dim, int cut)
    {
        if (key == NoStat) return Decimal.MaxValue;
        if (dim == "星期") return Array.IndexOf(WeekNames,key);
        if (dim == "发布时间段") return (Int32.Parse(key.Substring(0,2)) + 24 - cut%24) % 24;
        if (dim == "发布日期" || dim == "发布周" || dim == "发布月") return key.Contains("年份未知") ? 1 : 0;
        if (key == "无文案") return 0;
        return StatBound(key,false) ?? Decimal.MaxValue - 1;
    }

    static IEnumerable<string> StatLabels(Dictionary<string,List<Post>> groups, string dim, int hours, int cut)
    {
        if (groups.Count > 0 && (dim == "星期" || dim == "发布时间段"))
        {
            var all = dim == "星期" ? WeekNames : Enumerable.Range(0,24).Select(h=>StatSlot(h,hours,cut));
            foreach (var key in all) if (!groups.ContainsKey(key)) groups.Add(key,new List<Post>());
        }
        if (dim == "达人排行" || StatTopicDim(dim)) return groups.Keys.OrderByDescending(k=>groups[k].Count).ThenBy(k=>k,StringComparer.Ordinal);
        return groups.Keys.OrderBy(k=>StatOrder(k,dim,cut)).ThenBy(k=>k,StringComparer.Ordinal);
    }

    static string StatPeak(List<Post> posts)
    {
        return posts.Select(p=>p.Get("成交金额")).Where(s=>StatBound(s,false).HasValue)
            .OrderByDescending(s=>StatBound(s,false)).ThenByDescending(s=>StatBound(s,true)).FirstOrDefault() ?? "—";
    }

    string[] StatAuthorRow(List<Post> posts, string share, string peak)
    {
        var first = posts[0];
        var dates = new List<DateTime>();
        foreach (var p in posts) { string label; int hour; var d = StatDay(p,out label,out hour); if (d.HasValue) dates.Add(d.Value); }
        var pics = posts.Where(p=>!Video(p) && p.Images.Count>0).ToList();
        var values = posts.Select(p=>StatBound(p.Get("成交金额"),false)).Where(v=>v.HasValue).ToList();
        var rank = posts.Select(p=>StatBound(p.Get("排名"),false)).Where(v=>v>0).Min();
        return new[]{first.Get("作者昵称") == "" ? Bucket(first,"达人排行",1,0) : first.Get("作者昵称"),posts.Count.ToString(),share,
            rank.HasValue ? rank.Value.ToString(StatCulture) : "—",peak,values.Count == 0 ? "—" : values.Sum().Value.ToString("0.##",StatCulture),
            pics.Count.ToString(),posts.Count(Video).ToString(),pics.Count == 0 ? "—" : pics.Average(p=>p.Images.Count).ToString("0.0",StatCulture),
            dates.Count==0 ? "—" : dates.Min().ToString("yyyy-MM-dd",StatCulture),dates.Count==0 ? "—" : dates.Max().ToString("yyyy-MM-dd",StatCulture),
            first.Get("作者账号"),values.Count + "/" + posts.Count,dates.Count + "/" + posts.Count};
    }

    Result Compute(List<Post> rows, string dim, string axis, int hours, int cut,System.Threading.CancellationToken token=default(System.Threading.CancellationToken))
    {
        bool matrix = !String.IsNullOrEmpty(axis);
        if(dim=="三话题"&&rows.Sum(p=>{long n=Topics(p).Length;return n*(n-1)*(n-2)/6;})>500000)
            throw new InvalidOperationException("组合超过 50 万，请先缩小榜单或筛选范围。");
        var freq = rows.Select(Author).Where(a=>!String.IsNullOrWhiteSpace(a)).GroupBy(a=>a).ToDictionary(g=>g.Key,g=>g.Count());
        Func<string,Dictionary<string,List<Post>>> group = d => rows.SelectMany(p=>{token.ThrowIfCancellationRequested();return StatKeys(p,d,hours,cut,freq);}, (p,key)=>new {p,key})
            .GroupBy(x=>x.key).ToDictionary(g=>g.Key,g=>g.Select(x=>x.p).ToList());
        var groups = group(dim);
        var result = new Result();
        string[] columns = null;
        if (matrix)
        {
            columns = StatLabels(group(axis),axis,hours,cut).ToArray();
            if((long)columns.Length*groups.Count>2000000 || columns.Length>2000)
                throw new InvalidOperationException("交叉分组过多，请缩小范围或将日期切换为周、月。");
            result.Headers = new[]{dim + " / " + axis}.Concat(columns).ToArray();
        }
        else if (dim == "达人排行") result.Headers = new[]{"达人昵称","上榜次数","作品占比","最佳排名","最高成交金额","成交金额下限合计（元）","图文","视频","平均图数（图文）","最早发布日期","最晚发布日期","作者账号","金额有效数","日期有效数"};
        else if (StatTopicDim(dim)) result.Headers = new[]{dim,"出现次数","作品覆盖率","使用达人数","最高成交金额"};
        else result.Headers = new[]{dim,dim == "上榜频次" ? "贡献作品数" : "作品数量","作品占比","达人数","最高成交金额"};
        foreach (var key in StatLabels(groups,dim,hours,cut))
        {
            var posts = groups[key];
            token.ThrowIfCancellationRequested();
            var row = new Record { Posts=posts };
            if (matrix)
            {
                row.Cells = new string[columns.Length + 1];
                row.Cells[0] = key;
                var lookup = posts.SelectMany(p=>StatKeys(p,axis,hours,cut,freq),(p,label)=>new {p,label}).ToLookup(x=>x.label,x=>x.p);
                for (int i=0; i<columns.Length; i++)
                {
                    if(!lookup.Contains(columns[i])) {row.Cells[i+1]="0";continue;}
                    var cell = lookup[columns[i]].ToList();
                    row.Drill[i+1] = cell;
                    row.Cells[i+1] = cell.Count.ToString();
                }
            }
            else
            {
                var share = Percent(posts.Count,rows.Count);
                string peak = StatPeak(posts);
                row.Cells = dim == "达人排行" ? StatAuthorRow(posts,share,peak) : new[]{key,posts.Count.ToString(),share,
                    posts.Select(Author).Where(a=>!String.IsNullOrWhiteSpace(a)).Distinct().Count().ToString(),peak};
            }
            result.Rows.Add(row);
        }
        return result;
    }
}
