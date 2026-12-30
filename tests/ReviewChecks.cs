// 测试程序使用独立的入口和工作目录。正式构建不包含此文件。
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml.Linq;

static class ReviewRunner
{
    [STAThread]
    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            var folder = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            if (!Regex.IsMatch(folder.Name, @"^ShiguangTests-[0-9a-f]{32}$") || args.Length != 1)
                throw new InvalidOperationException("请使用 build.ps1 -Test。");
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            int code = Viewer.RunChecks(args[0]);
            app.Shutdown();
            return code;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 2; }
    }
}

partial class Viewer
{
    public static int RunChecks(string mode)
    {
        var manifest=Path.Combine(Root,"review.json");
        if(mode=="fixtures") { CreateFixtures(manifest); return 0; }
        if(!File.Exists(manifest)) throw new InvalidDataException("缺少测试数据。");
        if(mode=="review") return RunReview();
        store=Path.Combine(Root,mode+"-state.json");
        File.Copy(manifest,store);
        if(mode=="smoke") { LiveSmoke(); return 0; }
        var window=new Viewer { ShowActivated=false, ShowInTaskbar=false, Opacity=0,
            Left=-16000, Top=-16000, WindowState=WindowState.Normal };
        switch(mode) {
            case "transfer": window.TransferChecks(); break;
            case "brand": window.BrandChecks(); break;
            case "browse": window.Test(); break;
            case "analysis": window.ValidateReports(); break;
            case "warm": window.Benchmark(); break;
            default: throw new ArgumentException("未知测试项。");
        }
        return 0;
    }

    static int reviewTotal, reviewFailures;
    static void Expect(bool ok, string title, string detail)
    {
        reviewTotal++;
        if (!ok) reviewFailures++;
        Console.WriteLine("{0} {1}  {2}", ok ? "[通过]" : "[待修]", title, detail);
    }

    static Viewer TestWindow()
    {
        var w = new Viewer { ShowActivated = false, ShowInTaskbar = false, Opacity = 0,
            WindowState = WindowState.Normal, Width = 1280, Height = 720, Left = -15000, Top = -15000 };
        w.warming.Cancel();
        return w;
    }

    static void CheckStartup(string file, string content, string backup, string title)
    {
        store = Path.Combine(Root, file);
        File.WriteAllText(store, content);
        if (backup != null) File.WriteAllText(store + ".bak", backup);
        try
        {
            var test = TestWindow();
            bool healthy = test.s.Books.Count == 0 && test.s.Current == -1;
            if (backup != null) healthy &= test.s.Marks.ContainsKey("backup-marker");
            Expect(healthy, title, "当前榜单索引 " + test.s.Current);
        }
        catch (Exception ex) { Expect(false, title, ex.GetType().Name); }
    }

    public static int RunReview()
    {
        CheckStartup("empty.json", "{\"Books\":[]}", null, "空库能启动并显示导入入口");
        CheckStartup("invalid.json", "{\"Books\":[],\"Current\":7}", null, "越界索引回到全部作品");
        CheckStartup("broken.json", "{\"Books\":[",
            "{\"Books\":[],\"Current\":-1,\"Marks\":{\"backup-marker\":{\"Star\":true}}}",
            "主库损坏可回读有效备份");

        // 两个独立的窗口状态，只写临时文件，模拟旧窗口较晚关闭。
        store = Path.Combine(Root, "notes.json");
        File.WriteAllText(store, "{\"Books\":[],\"Current\":-1,\"Marks\":{\"sample\":{\"Note\":\"旧值\"}}}");
        var first = TestWindow();
        var second = TestWindow();
        first.s.Marks["sample"].Note = "新值";
        first.Save();
        second.Save();
        var saved = first.json.Deserialize<State>(File.ReadAllText(store));
        Expect(saved.Marks["sample"].Note == "新值", "旧窗口保存不覆盖新笔记", "重读结果为" + saved.Marks["sample"].Note);

        store = Path.Combine(Root, "review.json");
        var w = TestWindow();
        w.CheckLibrary();
        w.Show();
        w.UpdateLayout();
        w.CheckReportViews();
        w.saveTimer.Stop();
        w.Hide();
        Console.WriteLine("复核结束，共 {0} 项，通过 {1} 项，待修 {2} 项。", reviewTotal,
            reviewTotal - reviewFailures, reviewFailures);
        return reviewFailures == 0 ? 0 : 1;
    }

    void CheckLibrary()
    {
        var rows = s.Books.SelectMany(b => b.Rows).ToList();
        if (rows.Count == 0) throw new InvalidDataException("样本没有可读的作品。");
        Console.WriteLine("原始记录 {0}，匹配 {1}，视频 {2}，图文 {3}。", rows.Count, rows.Count(Has),
            rows.Count(Video), rows.Count(p => Has(p) && !Video(p)));
        Expect(s.Marks.Count == 0, "只浏览不创建空收藏", "初次绘制生成 " + s.Marks.Count + " 条标记");
        int passed = 0;
        foreach (string d in dims)
        foreach (string x in dims)
        {
            var mat = Compute(rows, d, x, 1, 0);
            var all = mat.Rows.SelectMany(r => r.Drill.Values).SelectMany(c => c).ToList();
            if (all.Count == rows.Count && new HashSet<Post>(all).SetEquals(rows) &&
                mat.Rows.All(r => r.Drill.Values.Sum(c => c.Count) == r.Posts.Count)) passed++;
        }
        Expect(passed == dims.Length * dims.Length, "矩阵无漏计、无重计且行合计正确",
            passed + "/" + dims.Length * dims.Length);
        var sample = new Post();
        sample.Fields["话题1"] = "收纳";
        sample.Fields["其他话题"] = "#收纳 #厨房";
        sample.Fields["图文信息（原始文案）"] = "#收纳 #厨房 #好物";
        var fixture = new List<Post> { sample };
        Expect(Topics(sample).Length == 3 && Compute(fixture, "双话题", "", 1, 0).Rows.Count == 3
            && Compute(fixture, "三话题", "", 1, 0).Rows.Count == 1, "重复话题去重及组合数", "3 个话题、3 对、1 组三话题");
        int timeOK = 0;
        for (int start = 0; start < 24; ++start)
        for (int step = 1; step <= 24; ++step)
        {
            var slots = Enumerable.Range(0, 24).GroupBy(h => StatSlot(h, step, start)).ToList();
            if (slots.Count == (24 + step - 1) / step && slots.All(g => g.Count() <= step)) ++timeOK;
        }
        Expect(timeOK == 576, "时段数量与每段长度上限", timeOK + "/576");
        rules["排名"] = Tuple.Create(-1.0, 20.0, "~20");
        unique = false;
        var selected = FilterScope();
        var expected = rows.Where(p => { int rank; return int.TryParse(p.Get("排名"), out rank) && rank >= 1 && rank <= 20; });
        Expect(selected.SequenceEqual(expected), "各榜前 20 名筛选", "原始记录口径 " + selected.Count + " 条");
        rules.Clear();
        unique = true;
        int expectedUnique = rows.Where(p => p.Id != "").Select(p => p.Id).Distinct().Count() + rows.Count(p => p.Id == "");
        Expect(FilterScope().Count == expectedUnique, "作品 ID 去重后行数与独立计数相符", "共 " + expectedUnique + " 条");
        var b0 = s.Books[0];
        try
        {
            var data = Importer.Read(Path.Combine(Root, "missing-directory"), b0.File, b0.Sheet,
                CancellationToken.None, false).Rows;
            Expect(data.Count == b0.Rows.Count && !data.Any(Has), "素材根目录失效仍保留榜单",
                "读取 " + data.Count + " 条");
        }
        catch (Exception ex) { Expect(false, "素材根目录失效仍保留榜单", ex.GetType().Name); }

        var a = new Post();
        var b2 = new Post();
        origin[a] = origin[b2] = b0;
        Expect(!Object.ReferenceEquals(M(a), M(b2)), "同榜无 ID 且无排名的两条作品可独立记笔记", "");
        origin.Remove(a);
        origin.Remove(b2);
        string[] samples = { "500以下", "2千", "2，500", "¥2,500-¥5,000" };
        var mismatch = samples.Where(x => Num(x) != (double)StatBound(x, false) ||
            Num(x, true) != (double)StatBound(x, true)).ToArray();
        Expect(mismatch.Length == 0, "筛选与统计使用相同区间", string.Join("、", mismatch));
        try { Num(new string('9', 400)); Expect(true, "超长数字输入不抛异常", ""); }
        catch (Exception ex) { Expect(false, "超长数字输入不抛异常", ex.GetType().Name); }
    }

    void AwaitReport()
    {
        var frame = new DispatcherFrame();
        calculation.ContinueWith(t => Dispatcher.BeginInvoke(new Action(() => frame.Continue = false)));
        Dispatcher.PushFrame(frame);
        Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
        UpdateLayout();
        if (last == null || stateLabel.Text == "统计失败")
            throw new InvalidOperationException("报表未就绪，" + stateLabel.Text);
    }

    static IEnumerable<Border> RenderedBorders(DependencyObject root)
    {
        var border = root as Border;
        if (border != null) yield return border;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); ++i)
            foreach (var child in RenderedBorders(VisualTreeHelper.GetChild(root, i))) yield return child;
    }

    void CheckReportViews()
    {
        Navigate(4);
        AwaitReport();
        int nonempty = last.Rows.Sum(r => r.Drill.Values.Count(v => v.Count > 0));
        int seen = 0, wrong = 0;
        foreach (var border in RenderedBorders(report))
        {
            var text = border.ToolTip as string;
            if (text == null) continue;
            var m = Regex.Match(text, @"作品数：(\d+) 条（占 ([^%]+)%");
            if (!m.Success) continue;
            seen++;
            double pct = 100.0 * int.Parse(m.Groups[1].Value) / scopeRows.Count;
            if (pct.ToString("0.0", StatCulture) != m.Groups[2].Value) wrong++;
        }
        Expect(seen == nonempty && seen > 0 && wrong == 0, "交叉图提示与计数相符",
            "非空 " + nonempty + " 格，解析提示 " + seen + " 格，错误 " + wrong + " 格");
        CheckExport();
        var selector = subBar.Children.OfType<ComboBox>().Single(c => (string)c.ToolTip == "选择横轴维度");
        selector.SelectedItem = "发布时间段";
        AwaitReport();
        Expect(subBar.Children.OfType<ComboBox>().Any(c => (string)c.ToolTip == "时段跨度"),
            "列轴改成发布时间段即显示时段设置", "");

        Navigate(1);
        AwaitReport();
        keyword = Guid.NewGuid().ToString("N");
        RefreshReport();
        AwaitReport();
        Expect(scopeRows.Count == 0 && tableHost.IsVisible, "分布总览无匹配时显示空状态",
            "空状态可见 " + tableHost.IsVisible);
        keyword = "";
        overview = false;
        viewMode = 1;
        BuildReport();
        AwaitReport();
        Expect(grid.ActualHeight >= grid.ColumnHeaderHeight + grid.RowHeight,
            "1280×720 分屏容纳表头和一行数据", "表格高度 " + grid.ActualHeight +
            "，至少需要 " + (grid.ColumnHeaderHeight + grid.RowHeight));

        Navigate(3);
        AwaitReport();
        int count = visibleRows.Count;
        Console.WriteLine("话题 {0} 种，命中 {1}/{2} 条作品。", count,
            visibleRows.SelectMany(r => r.Posts).Distinct().Count(), scopeRows.Count);
        if (count > 1)
        {
            viewMode = 2;
            RenderCurrentView();
            tableWord = last.Rows.OrderByDescending(r => r.Cells[0].Length).First().Cells[0];
            FilterTable();
            viewMode = 0;
            RenderCurrentView();
            Expect(visibleRows.Count == count, "切回云图后导出范围与图表数据源一致",
                "图表数据源 " + count + " 行，导出 " + visibleRows.Count + " 行");
        }
    }

    void CheckExport()
    {
        var file = Path.Combine(Root, "matrix.xlsx");
        Workbook.Write(file, last.Headers, last.Rows.Select(r => r.Cells).ToList(), scopeRows, p => origin[p].Name);
        bool rejected = false;
        try { Workbook.Write(file, last.Headers, new List<string[]>(), new List<Post>(), p => ""); }
        catch (IOException) { rejected = true; }
        Expect(rejected, "再次导出到同一路径时拒绝覆盖", "");
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        using (var zip = ZipFile.OpenRead(file))
        {
            Func<int, List<XElement[]>> read = i => {
                using (var stream = zip.GetEntry("xl/worksheets/sheet" + i + ".xml").Open())
                    return XDocument.Load(stream).Descendants(ns + "row").Skip(1)
                        .Select(row => row.Elements(ns + "c").ToArray()).ToList();
            };
            var counts = read(1).SelectMany(line => line.Skip(1)).ToList();
            int texts = counts.Count(c => c.Element(ns + "v") == null);
            Expect(counts.Count > 0 && texts == 0, "交叉表计数是数值单元格",
                texts + "/" + counts.Count + " 格未存为数值");
            var details = read(2);
            Expect(details.Select(line => line[1].Value).SequenceEqual(scopeRows.Select(p => p.Id)) &&
                details.All(line => (string)line[1].Attribute("t") == "inlineStr"),
                "导出明细 ID 全部按文本保留且顺序一致", details.Count + " 行");
            int bad = details.Count(line => line[2].Value == "视频" && line[3].Value != "0" && line[3].Value != "");
            Expect(bad == 0, "明细图片数排除视频封面", bad + " 条视频图片数异常");
        }
    }
}
