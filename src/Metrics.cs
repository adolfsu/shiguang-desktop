using System;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Linq;

public sealed class MetricRange {
    public decimal? Low, High;
    public bool OpenLow, OpenHigh;
    public double Number(bool high) {
        if(!Low.HasValue) return -1;
        if(high&&!High.HasValue) return Double.PositiveInfinity;
        return (double)(high?High.Value:Low.Value);
    }
    public bool Intersects(double min,double max) {
        return Low.HasValue && (min<0 || (OpenHigh?Number(true)>min:Number(true)>=min))
            && (max<0 || (OpenLow?Number(false)<max:Number(false)<=max));
    }
    static readonly Regex Numbers=new Regex(@"([0-9]+(?:\.[0-9]+)?)\s*([万亿千]?)");
    static decimal Scale(string unit){return unit=="亿"?100000000:unit=="万"?10000:unit=="千"?1000:1;}
    public static MetricRange Parse(string raw) {
        var empty=new MetricRange();
        if(String.IsNullOrWhiteSpace(raw)||raw.Length>120)return empty;
        var s=raw.Trim().Replace(",","").Replace("，","");
        if(s.StartsWith("-")||s.StartsWith("−"))return empty;
        var matches=Numbers.Matches(s);
        if(matches.Count==0||matches.Count>2)return empty;
        var m=matches[0];var n=matches[matches.Count-1];
        decimal a,b;
        if(!Decimal.TryParse(m.Groups[1].Value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out a)
            ||!Decimal.TryParse(n.Groups[1].Value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out b)
            || a>1000000000000000m || b>1000000000000000m)return empty;
        var unit=m.Groups[2].Value;
        if(unit==""&&n.Groups[2].Value!=""&&a<b)unit=n.Groups[2].Value;
        a*=Scale(unit);b*=Scale(n.Groups[2].Value);
        if(Regex.IsMatch(s,"以下|不足|小于|低于|<|≤|不超过"))
            return new MetricRange{Low=0,High=b,OpenHigh=Regex.IsMatch(s,"不足|小于|低于|<(?![=])")};
        if(Regex.IsMatch(s,@"以上|超过|大于|高于|>|≥|起|\+$"))
            return new MetricRange{Low=a,OpenLow=Regex.IsMatch(s,"超过|大于|高于|>(?![=])")};
        return a>b?empty:new MetricRange{Low=a,High=b};
    }
    public static bool ValidInput(string raw) {
        if(String.IsNullOrWhiteSpace(raw))return true;
        return raw.Length<=32 && Regex.IsMatch(raw.Trim(),@"^(?:\d{1,15}|\d{1,3}(?:[,，]\d{3}){1,4})(?:\.\d{1,8})?[万亿千]?$")
            && Parse(raw).Low.HasValue;
    }
}
partial class Viewer {
    static double Num(string v,bool upper=false) {return MetricRange.Parse(v).Number(upper);}
    static decimal? StatBound(string v,bool high) {var m=MetricRange.Parse(v);return high?m.High:m.Low;}
    static MetricRange MetricOf(Post p,string key) {return p.Metrics.GetOrAdd(key,k=>MetricRange.Parse(p.Get(k)));}
    static string SearchText(Post p) {return p.Search==""?String.Join(" ",p.Fields.Values)+" "+p.Id:p.Search;}
    double Value(Post p,string key,bool up=false) {
        if(key=="图片数量")return !Has(p)?-1:Video(p)?0:p.Images.Count;
        if(key=="发布时间") {
            string label; int hour;
            var date=StatDay(p,out label,out hour);
            var match=StatTime.Match(p.Get(key));
            var minute=match.Success?Int32.Parse(match.Groups[2].Value):0;
            return date.HasValue?date.Value.Ticks/TimeSpan.TicksPerMinute+Math.Max(hour,0)*60+minute:
                label==NoStat?-1:Num(label.Substring(0,5).Replace("-",""))*1440+Math.Max(hour,0)*60+minute;
        }
        return MetricOf(p,key).Number(up);
    }
    bool InRange(Post p,string key,double min,double max) {
        if(key!="图片数量"&&key!="话题数量"&&key!="发布小时") return MetricOf(p,key).Intersects(min,max);
        var number=Measure(p,key,false);
        return number>=0 && number>=min && (max<0||number<=max);
    }
    static string Percent(int n,int total) {return total==0?"—":(100.0*n/total).ToString("0.0",StatCulture)+"%";}
}
