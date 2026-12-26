using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Media.Animation;

class Result { public string[] Headers; public List<Record> Rows = new List<Record>(); }
class Record { public string[] Cells { get; set; } public List<Post> Posts; public Dictionary<int, List<Post>> Drill = new Dictionary<int, List<Post>>(); }

partial class Viewer
{
    static readonly string[] sections = { "作品浏览", "数据分析", "达人分析", "话题分析", "交叉分析", "我的收藏" };
    static readonly string[] sectionIcons = { "▦", "◫", "◈", "#", "⊞", "★" };
    static readonly string[] dims = { "成交金额", "交易金额", "成交件数", "观看次数", "点赞数", "发布日期", "发布周", "发布月", "发布时间段", "星期", "作品类型", "图片数量", "文案长度", "话题数量" };
    static readonly string[] filters = { "成交金额", "交易金额", "成交件数", "观看次数", "点赞数", "图片数量", "排名", "话题数量", "发布小时" };

    DockPanel shell, browsePanel, report, tablePanel;
    Border drillBanner, visualHost, tableFrame;
    List<Post> drillPosts, scopeRows;
    List<Button> navBtns = new List<Button>();
    HashSet<Book> range = new HashSet<Book>();
    Dictionary<string, Tuple<double, double, string>> rules = new Dictionary<string, Tuple<double, double, string>>();

    System.Threading.CancellationTokenSource calcToken=new System.Threading.CancellationTokenSource();
    int section, version, hours = 1, cut = 0;
    bool unique = true, compact;
    string dim = "成交金额", axis = "", keyword = "", kind = "全部类型", tableWord = "";

    TextBlock stateLabel, selectionText;
    WrapPanel chips, subBar;
    UniformGrid kpis;
    ContentControl tableHost;
    Result last, freqResult;
    Button output, viewAll;
    DispatcherTimer delay;
    Task calculation;
    List<Post> pinned;
    string pinnedName = "";

    Brush link { get { return s.Dark ? BrushOf("5EEAD4") : BrushOf("0F766E"); } }

    void StyleAction(Button b, string label)
    {
        AutomationProperties.SetName(b, label);
        if (b.ToolTip == null) b.ToolTip = label;
        Action<double> fade = v => b.BeginAnimation(OpacityProperty, new DoubleAnimation(v, TimeSpan.FromMilliseconds(160)));
        b.IsEnabledChanged += (o, e) => fade(b.IsEnabled ? 1 : .45);
        b.PreviewMouseLeftButtonDown += (o, e) => fade(.75);
        b.PreviewMouseLeftButtonUp += (o, e) => fade(1);
    }

    WrapPanel Flow(params UIElement[] controls)
    {
        var w = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var x in controls) w.Children.Add(x);
        return w;
    }

    void ResetReport()
    {
        calcToken.Cancel();
        version++;
        if (delay != null) delay.Stop();
        section = 0;
        drillPosts = null;
        drillBanner = null;
        report = null;
        navBtns.Clear();
        pinned = null;
        keyword = tableWord = "";
        kind = "全部类型";
        rules.Clear();
        pickedTopics.Clear();
        galleryPage = 0;
        range = new HashSet<Book>(s.Books.Where((b, i) => s.Current < 0 || i == s.Current));
    }

    void ThemeChange()
    {
        var n = section;
        var keep = range;
        var r = rules.ToArray();
        var key = keyword;
        var media = kind;
        var ds = dim;
        var ax = axis;
        var held = pinned;
        var ov = overview;
        var vm = viewMode;
        s.Dark = !s.Dark;
        Home();
        range = keep;
        foreach (var pair in r) rules.Add(pair.Key, pair.Value);
        keyword = key;
        kind = media;
        pinned = held;
        overview = ov;
        viewMode = vm;
        if (n > 0 && n < 5)
        {
            section = n;
            dim = ds;
            axis = ax;
            BuildReport();
        }
        else if (n == 5) Navigate(5);
        Save();
    }

    void Navigation(DockPanel root)
    {
        shell = root;
        for (int i = 0; i < sections.Length; i++)
        {
            int j = i;
            var b = NavButton(sectionIcons[i], sections[i], null, () => Navigate(j), i == section);
            b.Tag = i == section ? "active" : "";
            side.Children.Add(b);
            navBtns.Add(b);
        }
    }

    void HighlightNav()
    {
        for (int i = 0; i < navBtns.Count; i++)
        {
            bool activeNav = i == section;
            navBtns[i].Tag = activeNav ? "active" : "";
            navBtns[i].Background = activeNav ? tint : Brushes.Transparent;
            var dp = navBtns[i].Content as DockPanel;
            if (dp != null && dp.Children.Count >= 3)
            {
                var bar = dp.Children[0] as Border;
                var ic = dp.Children[1] as TextBlock;
                var lbl = dp.Children[2] as TextBlock;
                if (bar != null) bar.Background = activeNav ? accent : Brushes.Transparent;
                if (ic != null) ic.Foreground = activeNav ? link : muted;
                if (lbl != null)
                {
                    lbl.Foreground = activeNav ? link : ink;
                    lbl.FontWeight = activeNav ? FontWeights.SemiBold : FontWeights.Normal;
                }
            }
        }
    }

    void Navigate(int n)
    {
        if (n == 0) { Switch(s.Current); return; }
        if (n == 5)
        {
            Switch(-1);
            section = 5;
            HighlightNav();
            starred.IsChecked = true;
            return;
        }
        overview = n == 1;
        section = n;
        tableWord = "";
        galleryPage = 0;
        viewMode = n == 1 ? 1 : 0; // 数据分析明细默认图文对照，达人/话题/交叉默认直观可视化视图
        dim = n == 1 ? dims[0] : n == 2 ? "达人排行" : n == 3 ? "话题排行" : "观看次数";
        axis = n == 4 ? "成交金额" : "";
        BuildReport();
    }

    ComboBox Pick(IEnumerable<string> source, string chosen, Action<string> update, string name)
    {
        var c = new ComboBox
        {
            ItemsSource = source.ToArray(),
            SelectedItem = chosen,
            Margin = new Thickness(3),
            MinWidth = 92,
            MaxWidth = 225,
            ToolTip = name
        };
        AutomationProperties.SetName(c, name);
        c.SelectionChanged += (o, e) => { if (c.SelectedItem != null) update((string)c.SelectedItem); };
        return c;
    }

    void BuildReport()
    {
        chartScroll = null;
        version++;
        if (delay != null) delay.Stop();
        ready = false;
        drillPosts = null;
        HighlightNav();
        shell.Children.Remove(browsePanel);
        if (report != null) shell.Children.Remove(report);

        report = new DockPanel { Margin = new Thickness(20, 16, 20, 14) };
        shell.Children.Add(report);

        // 1. Page Header
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockIt(report, head);
        output = B("导出 Excel", () => WriteReport(null), true);
        viewAll = B("查看匹配作品", () => Drill(scopeRows, "当前筛选"), false, true);
        DockIt(head, Row(viewAll, output), Dock.Right);

        var headLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        headLeft.Children.Add(new TextBlock
        {
            Text = sections[section],
            FontSize = 21,
            FontWeight = FontWeights.Bold,
            Foreground = ink,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });
        string names = range.Count == s.Books.Count ? "全部榜单" : string.Join("、", s.Books.Where(range.Contains).Select(b => b.Name));
        var scopeBadge = B((names.Length > 18 ? names.Substring(0, 17) + "…" : names) + "  ▾", ChooseRange);
        scopeBadge.ToolTip = "当前分析榜单范围：" + names + "\n点击可多选或切换榜单";
        scopeBadge.Padding = new Thickness(10, 5, 10, 5);
        headLeft.Children.Add(scopeBadge);
        head.Children.Add(headLeft);

        // 2. Unified Filter Surface Card
        var search = Input("搜索作品、达人、标签或笔记", 200);
        AutomationProperties.SetName(search, "搜索作品、达人、话题");
        search.Text = keyword;
        search.TextChanged += (o, e) => { keyword = search.Text; QueueRefresh(); };

        var filterRow = Flow(
            Pick(new[] { "作品去重", "上榜记录" }, unique ? "作品去重" : "上榜记录", v => { unique = v == "作品去重"; QueueRefresh(); }, "跨榜去重口径：同作品 ID 仅计一次或保留全部上榜记录"),
            Pick(new[] { "全部类型", "图文", "单图", "多图", "视频", "缺少素材" }, kind, v => { kind = v; QueueRefresh(); }, "按作品形式筛选"),
            search,
            B("＋ 组合条件", Conditions, false, rules.Count > 0), B("筛选方案", Presets),
            B("重置", ClearScope)
        );
        chips = Flow();
        chips.Margin = new Thickness(0, 4, 0, 0);
        var filterStack = new StackPanel();
        filterStack.Children.Add(filterRow);
        filterStack.Children.Add(chips);
        var filterCard = CardSurface(filterStack, 12, 8, 10, 0);
        filterCard.Margin = new Thickness(0, 0, 0, 10);
        DockIt(report, filterCard);
        RenderChips();

        // 3. KPI Metric Cards Row (4 polished stat cards)
        kpis = new UniformGrid { Columns = 4, Margin = new Thickness(-5, 0, -5, 8) };
        DockIt(report, kpis);

        // 4. Dimension & View Switcher Bar
        var barDock = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        subBar = Flow();

        // Right-aligned View Mode Segmented Switcher (Visual / Split / Table) when not on Overview
        ViewSwitcher(barDock);
        barDock.Children.Add(subBar);
        DockIt(report, barDock);
        RenderOptions();

        // 5. Visual Area + Table Surface Area
        visualHost = new Border { Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed };
        DockIt(report, visualHost);

        tablePanel = new DockPanel { Background = paper };
        stateLabel = T("正在统计…", 12.5, muted);
        var tableInput = tableSearch = Input("在当前表内快速过滤", 150);
        tableInput.Text = tableWord;
        tableInput.TextChanged += (o, e) => { tableWord = tableInput.Text; FilterTable(); };

        var line1 = new DockPanel { Margin = new Thickness(12, 8, 12, 8) };
        DockIt(tablePanel, line1);
        Button btnComfort = null, btnCompact = null;
        Action syncDensity = () =>
        {
            if (grid != null) grid.RowHeight = compact ? 32 : 42;
            btnComfort.Background = !compact ? paper : Brushes.Transparent;
            btnComfort.Foreground = !compact ? link : muted;
            btnComfort.FontWeight = !compact ? FontWeights.SemiBold : FontWeights.Normal;
            btnComfort.BorderBrush = !compact ? cardBorder : Brushes.Transparent;
            btnComfort.BorderThickness = new Thickness(!compact ? 1 : 0);
            btnCompact.Background = compact ? paper : Brushes.Transparent;
            btnCompact.Foreground = compact ? link : muted;
            btnCompact.FontWeight = compact ? FontWeights.SemiBold : FontWeights.Normal;
            btnCompact.BorderBrush = compact ? cardBorder : Brushes.Transparent;
            btnCompact.BorderThickness = new Thickness(compact ? 1 : 0);
        };
        btnComfort = SegButton("舒适", !compact, () => { compact = false; syncDensity(); });
        btnCompact = SegButton("紧凑", compact, () => { compact = true; syncDensity(); });
        var densitySeg = SegmentedGroup(btnComfort, btnCompact);
        DockIt(line1, Row(tableInput, densitySeg), Dock.Right);
        line1.Children.Add(stateLabel);

        var sepTop = new Border { Height = 1, Background = subtleLine };
        DockIt(tablePanel, sepTop);

        BatchTools();
        tableHost = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        tablePanel.Children.Add(tableHost);

        tableFrame = new Border
        {
            Child = tablePanel,
            Background = paper,
            BorderBrush = cardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true
        };
        report.Children.Add(tableFrame);

        grid = null;
        last = null;
        freqResult = null;
        RefreshReport();
    }

    void BuildReportDensityRefresh()
    {
        if (grid != null) grid.RowHeight = compact ? 32 : 42;
    }

    void ClearScope()
    {
        rules.Clear();
        keyword = tableWord = "";
        kind = "全部类型";
        pinned = null;
        pickedTopics.Clear();
        galleryPage = 0;
        BuildReport();
    }

    void RenderChips()
    {
        chips.Children.Clear();
        if (pinned != null)
            chips.Children.Add(B("聚焦：" + pinnedName + "  ×", () => { pinned = null; RenderChips(); RefreshReport(); }, false, true));
        foreach (var pair in rules)
        {
            var key = pair.Key;
            var chip = B(key + " " + pair.Value.Item3 + "  ×", () => { rules.Remove(key); RenderChips(); RefreshReport(); }, false, true);
            chip.Padding = new Thickness(9, 4, 9, 4);
            chip.FontSize = 12;
            chips.Children.Add(chip);
        }
        chips.Visibility = chips.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    Window Popup(string title, UIElement body)
    {
        return new Window
        {
            Owner = this,
            Opacity=interactive?1:0,ShowInTaskbar=false,ShowActivated=interactive,
            Title = title,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            SizeToContent = SizeToContent.WidthAndHeight,
            MaxHeight = 620,
            MaxWidth = 760,
            Background = bg,
            Foreground = ink,
            FontFamily = FontFamily,
            FontSize = 14,
            Resources = Resources,
            Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
        };
    }

    void ChooseRange()
    {
        var body = new StackPanel { Margin = new Thickness(20), MinWidth = 340 };
        body.Children.Add(new TextBlock { Text = "选择参与统计的榜单", FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = ink, Margin = new Thickness(0, 0, 0, 10) });
        var controls = new Dictionary<Book, CheckBox>();
        foreach (var b in s.Books)
        {
            var c = new CheckBox { Content = b.Name + "（" + b.Rows.Count + " 条）", Margin = new Thickness(4, 7, 4, 7), IsChecked = range.Contains(b) };
            controls.Add(b, c);
            body.Children.Add(c);
        }
        var dialog = Popup("选择分析榜单", body);
        var footer = Row(
            B("全选", () => { foreach (var c in controls.Values) c.IsChecked = true; }),
            B("应用范围", () =>
            {
                var next = controls.Where(x => x.Value.IsChecked == true).Select(x => x.Key).ToList();
                if (next.Count == 0) { MessageBox.Show("请至少选择一个榜单"); return; }
                range = new HashSet<Book>(next);
                pinned = null;
                dialog.Close();
                BuildReport();
            }, true)
        );
        footer.Margin = new Thickness(0, 14, 0, 0);
        footer.HorizontalAlignment = HorizontalAlignment.Right;
        body.Children.Add(footer);
        dialog.ShowDialog();
    }

    void Conditions()
    {
        var body = new StackPanel { Margin = new Thickness(20) };
        body.Children.Add(new TextBlock { Text = "组合筛选条件", FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = ink });
        body.Children.Add(new TextBlock { Text = "同时满足已填条件；区间与范围有交集即保留（支持输入 2.5万，发布小时为 0–23）。", FontSize = 12, Foreground = muted, Margin = new Thickness(0, 4, 0, 12) });
        var boxes = new List<TextBox>();
        var pairs = new Dictionary<string, Tuple<TextBox, TextBox>>();
        foreach (var key in filters)
        {
            var a = Input("最低值", 132);
            var b = Input("最高值", 132);
            var label = new TextBlock { Text = key, Width = 88, VerticalAlignment = VerticalAlignment.Center, Foreground = ink, FontSize = 13 };
            if (rules.ContainsKey(key))
            {
                var parts = rules[key].Item3.Split('~');
                a.Text = parts[0];
                b.Text = parts[1];
            }
            body.Children.Add(Row(label, a, T("至", 12, muted), b));
            pairs[key] = Tuple.Create(a, b);
            boxes.Add(a);
            boxes.Add(b);
        }
        var dialog = Popup("组合筛选", body);
        var foot = Row(
            B("清空全部", () => { foreach (var b in boxes) b.Clear(); }),
            B("应用条件", () =>
            {
                var next = new Dictionary<string, Tuple<double, double, string>>();
                foreach (var pair in pairs)
                {
                    string a = pair.Value.Item1.Text.Trim(), b = pair.Value.Item2.Text.Trim();
                    if (a + b == "") continue;
                    double min = Num(a), max = Num(b);
                    if (new[] { a, b }.Any(v => v != "" && !RegexValid(v)) || (max >= 0 && min > max) || (pair.Key == "发布小时" && (min > 23 || max > 23 || min%1!=0 || max%1!=0)))
                    {
                        MessageBox.Show("请检查「" + pair.Key + "」的上下限。");
                        return;
                    }
                    next[pair.Key] = Tuple.Create(min, max, a + "~" + b);
                }
                rules = next;
                dialog.Close();
                RenderChips();
                RefreshReport();
            }, true)
        );
        foot.Margin = new Thickness(0, 14, 0, 0);
        foot.HorizontalAlignment = HorizontalAlignment.Right;
        body.Children.Add(foot);
        dialog.ShowDialog();
    }

    bool RegexValid(string val) { return MetricRange.ValidInput(val); }

    void RenderOptions()
    {
        subBar.Children.Clear();
        if (section == 1)
            subBar.Children.Add(B("分布总览", () => { overview = true; dim = "成交金额"; tableWord = ""; BuildReport(); }, false, overview));

        var choices = section == 1
            ? dims.Concat(new[] { "时间热力图" }).ToArray()
            : section == 2 ? new[] { "达人排行", "上榜频次" }
            : section == 3 ? new[] { "话题排行", "双话题", "三话题", "话题数量" }
            : dims;

        if (section == 4) subBar.Children.Add(T("行轴", 12.5, muted));
        subBar.Children.Add(Pick(overview ? new[] { "切换单维明细…" }.Concat(choices) : choices.AsEnumerable(), overview ? "切换单维明细…" : dim, v =>
        {
            if (v == "切换单维明细…") return;
            overview = false;
            dim = v;
            tableWord = "";
            galleryPage = 0;
            if (section == 1) viewMode = v == "时间热力图" ? 0 : 1;
            BuildReport();
        }, "选择统计维度"));

        if (section == 4)
        {
            subBar.Children.Add(T("列轴", 12.5, muted));
            subBar.Children.Add(Pick(dims, axis, v => { axis = v; BuildReport(); }, "选择横轴维度"));
        }

        if (dim == "时间热力图" || dim == "发布时间段" || axis == "发布时间段")
        {
            subBar.Children.Add(Pick(Enumerable.Range(1, 24).Select(i => i + " 小时"), hours + " 小时", v => { hours = int.Parse(v.Split(' ')[0]); RefreshReport(); }, "时段跨度"));
            subBar.Children.Add(Pick(Enumerable.Range(0, 24).Select(i => i + " 点起"), cut + " 点起", v => { cut = int.Parse(v.Split(' ')[0]); RefreshReport(); }, "起始时间"));
        }

        if (section == 1)
        {
            foreach (var key in new[] { "发布日期", "发布时间段", "时间热力图", "成交金额", "作品类型" })
            {
                var k = key;
                subBar.Children.Add(B(k, () => { overview = false; tableWord = ""; dim = k; viewMode = k == "时间热力图" ? 0 : 1; BuildReport(); }, false, !overview && dim == k));
            }
        }
        if (section == 2 || section == 3)
        {
            foreach (var key in choices)
            {
                var k = key;
                subBar.Children.Add(B(k, () => { overview = false; tableWord = ""; galleryPage = 0; dim = k; BuildReport(); }, false, !overview && dim == k));
            }
        }
        if (section == 4)
        {
            subBar.Children.Add(B("⇄ 交换行列", () => { string tmp = axis; axis = dim; dim = tmp; BuildReport(); }));
            var presets = new[] {
                Tuple.Create("观看 × 成交", "观看次数", "成交金额"),
                Tuple.Create("点赞 × 成交", "点赞数", "成交金额"),
                Tuple.Create("图数 × 成交", "图片数量", "成交金额"),
                Tuple.Create("时段 × 星期", "发布时间段", "星期")
            };
            foreach (var pr in presets)
            {
                var pItem = pr;
                bool activePr = dim == pItem.Item2 && axis == pItem.Item3;
                var pb = B(pItem.Item1, () => { dim = pItem.Item2; axis = pItem.Item3; BuildReport(); }, false, activePr);
                pb.Padding = new Thickness(9, 5, 9, 5);
                pb.FontSize = 12;
                subBar.Children.Add(pb);
            }
        }
    }

    void QueueRefresh()
    {
        if (delay != null) delay.Stop();
        version++;
        output.IsEnabled = viewAll.IsEnabled = false;
        tableHost.IsEnabled = false;
        calcToken.Cancel(); SetViewsEnabled(false);
        delay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        delay.Tick += (o, e) => { delay.Stop(); RefreshReport(); };
        delay.Start();
    }

    double Measure(Post p, string field, bool high)
    {
        if (field == "话题数量") return Topics(p).Length;
        if (field == "图片数量" && !Has(p)) return -1;
        if (field == "发布小时") { string label; int hour; StatDay(p, out label, out hour); return hour; }
        return Value(p, field, high);
    }

    List<Post> FilterScope(){return CaptureFilter(System.Threading.CancellationToken.None)();}
    Func<List<Post>> CaptureFilter(System.Threading.CancellationToken token)
    {
        var selected=s.Books.Where(range.Contains).Select(b=>b.Rows).ToArray();
        var pinned=this.pinned;
        var keyword=this.keyword;
        var unique=this.unique;
        var kind=this.kind;
        var rules=this.rules.ToArray();
        var annotations=keyword.Trim()==""?null:selected.SelectMany(g=>g).Where(p=>ViewMark(p).Used)
            .ToDictionary(p=>p,p=>ViewMark(p).Tags+" "+ViewMark(p).Note+" "+ViewMark(p).Stage);
        return delegate {
        IEnumerable<Post> rows = selected.SelectMany(group=>group).Where(p=>{token.ThrowIfCancellationRequested();return true;});
        if (pinned != null)
        {
            var keep = new HashSet<Post>(pinned);
            rows = rows.Where(keep.Contains);
        }
        if (unique)
        {
            var seen = new HashSet<string>();
            rows = rows.Where(p => string.IsNullOrEmpty(p.Id) || seen.Add(p.Id));
        }
        var key = keyword.Trim();
        if (key != "") rows = rows.Where(p => (SearchText(p)+" "+(annotations.ContainsKey(p)?annotations[p]:"")).IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0);
        if (kind != "全部类型")
            rows = rows.Where(p => kind == "视频" ? Video(p) : kind == "缺少素材" ? !Has(p) : !Video(p) && Has(p) && (kind == "图文" || (kind == "单图" ? p.Images.Count == 1 : p.Images.Count > 1)));
        foreach (var r in rules)
        {
            var rule = r.Value;
            string field = r.Key;
            rows = rows.Where(p => InRange(p,field,rule.Item1,rule.Item2));
        }
        return rows.ToList();
        };
    }

    void RefreshReport()
    {
        if (delay != null) delay.Stop();
        calcToken.Cancel();calcToken.Dispose();calcToken=new System.Threading.CancellationTokenSource();
        calculation = Calculate(++version);
    }

    async Task Calculate(int id)
    {
        output.IsEnabled = viewAll.IsEnabled = tableHost.IsEnabled = false;
        if (chartScroll != null) { chartScroll.IsEnabled = false; chartScroll.Opacity = .55; }
        SetViewsEnabled(false);
        stateLabel.Text = "正在统计…";
        batch.IsEnabled = false;
        try
        {
            var token=calcToken.Token;
            var filter=CaptureFilter(token);
            List<Post> rows=null;
            var d = dim == "时间热力图" ? "发布时间段" : dim;
            var x = dim == "时间热力图" ? "星期" : axis;
            int h = hours, c = cut;
            bool showCharts = overview;
            bool needFreq = section == 2 && dim == "达人排行";
            Dictionary<string, Result> charts = null;
            Result freqTmp = null;

            var result = await Task.Run(() =>
            {
                rows=filter();
                if (needFreq) freqTmp = Compute(rows, "上榜频次", "", 1, 0,token);
                if (!showCharts) return Compute(rows, d, x, h, c,token);
                charts = chartKeys.ToDictionary(k => k, k => Compute(rows, k, "", 1, 0,token));
                return OverviewExport(charts);
            });
            if (id != version || token.IsCancellationRequested) return;

            scopeRows = rows;
            last = result;
            freqResult = freqTmp;

            var authors = rows.Where(p => Author(p) != "").GroupBy(Author).ToArray();
            var repeatAuthors = authors.Where(g => g.Count() > 1).ToArray();
            var images = rows.Where(p => Has(p) && !Video(p)).ToList();
            int videoCount = rows.Count(Video);

            kpis.Children.Clear();
            Kpi(unique ? "入围作品总数" : "上榜记录总数", rows.Count.ToString("N0"), "图文 " + images.Count + " · 视频 " + videoCount, accent, () => Drill(rows, "全部匹配"));
            Kpi("上榜独立达人", authors.Length.ToString("N0"), "人均上榜 " + (authors.Length == 0 ? "0" : ((double)rows.Count / authors.Length).ToString("0.0")) + " 条", indigo, () => Navigate(2));
            Kpi("重复上榜达人", repeatAuthors.Length.ToString("N0"), "贡献 " + repeatAuthors.Sum(g => g.Count()) + " 条爆款", amber, () => Drill(repeatAuthors.SelectMany(g => g).ToList(), "重复上榜达人"));
            Kpi("图文作品占比", rows.Count == 0 ? "—" : (100.0 * images.Count / rows.Count).ToString("0.0") + "%", "单图 " + images.Count(p => p.Images.Count == 1) + " · 多图 " + images.Count(p => p.Images.Count > 1), link, () => Drill(images, "图文作品"));

            MakeTable();
            if (showCharts)
            {
                visualHost.Visibility = Visibility.Collapsed;
                tableFrame.Visibility = Visibility.Collapsed;
                ShowOverview(charts);
            }
            else
            {
                if (chartScroll != null) { report.Children.Remove(chartScroll); chartScroll = null; }
                RenderCurrentView();
            }

            SetViewsEnabled(true);
            viewAll.IsEnabled = rows.Count > 0;
            tableHost.IsEnabled = batch.IsEnabled = true;
        }
        catch(OperationCanceledException) { }
        catch (Exception ex)
        {
            if (id == version)
            {
                if (chartScroll != null) report.Children.Remove(chartScroll);
                foreach(var el in report.Children.OfType<Border>().Where(b=>b.Tag as string=="fullVisual").ToList())report.Children.Remove(el);
                last=null;grid=null;output.IsEnabled=false;kpis.Children.Clear();
                visualHost.Visibility = Visibility.Collapsed;
                tableFrame.Visibility = Visibility.Visible;
                tablePanel.Visibility = Visibility.Visible;
                stateLabel.Text = "统计失败";
                tableHost.Content = Wrap(ex.Message + "\n请清空筛选或切换维度重试。", ink);
            }
        }
    }

    TextBox tableSearch;
    void SetViewsEnabled(bool enabled) {
        batch.IsEnabled=visualHost.IsEnabled=kpis.IsEnabled=enabled;
        foreach(var view in report.Children.OfType<Border>().Where(b=>b.Tag as string=="fullVisual"))view.IsEnabled=enabled;
    }
    void ViewSwitcher(DockPanel barDock) {
        if(barDock.Children.Count>1 && barDock.Children[0] is Border)barDock.Children.RemoveAt(0);
        if (!overview)
        {
            if (section == 1 && dim != "时间热力图")
            {
                var sw = SegmentedGroup(
                    SegButton("图表 + 表格", viewMode == 1, () => { viewMode = 1; RenderCurrentView(); }),
                    SegButton("纯图表", viewMode == 0, () => { viewMode = 0; RenderCurrentView(); }),
                    SegButton("详细表格", viewMode == 2, () => { viewMode = 2; RenderCurrentView(); })
                );
                DockPanel.SetDock(sw, Dock.Right);
                barDock.Children.Insert(0,sw);
            }
            else if (section == 2 || section == 3 || section == 4 || dim == "时间热力图")
            {
                string visLabel = section == 2 ? "达人卡片" : section == 3 ? "话题云图" : "热力矩阵";
                var sw = SegmentedGroup(
                    SegButton(visLabel, viewMode != 2, () => { viewMode = 0; RenderCurrentView(); }),
                    SegButton("详细表格", viewMode == 2, () => { viewMode = 2; RenderCurrentView(); })
                );
                DockPanel.SetDock(sw, Dock.Right);
                barDock.Children.Insert(0,sw);
            }
        }
    }
    void FitSplit() {
        if(visualHost==null || report==null || overview || viewMode!=1 || section!=1 || dim=="时间热力图")return;
        bool fits=ActualHeight>=835 && ActualWidth>=1190 && rules.Count==0 && pinned==null;
        visualHost.Visibility=fits?Visibility.Visible:Visibility.Collapsed;
        if(!fits && stateLabel!=null)stateLabel.ToolTip="窗口空间不足时优先显示表格，可切换到纯图表。";
    }
    void RenderCurrentView()
    {
        if (overview || last == null) return;

        if(viewMode!=2 && (tableWord!="" || visibleRows.Count!=last.Rows.Count)){
            tableWord="";
            if(tableSearch!=null)tableSearch.Clear();
            FilterTable();
        }
        var barDock=subBar.Parent as DockPanel;
        if(barDock!=null) ViewSwitcher(barDock);

        // Remove any full-height visual view previously placed inside report
        for (int i = report.Children.Count - 1; i >= 0; i--)
        {
            var el = report.Children[i] as FrameworkElement;
            if (el != null && el.Tag as string == "fullVisual") report.Children.RemoveAt(i);
        }

        if (viewMode == 2)
        {
            // Pure detailed DataGrid table
            visualHost.Child = null;
            visualHost.Visibility = Visibility.Collapsed;
            tableFrame.Visibility = Visibility.Visible;
            tablePanel.Visibility = Visibility.Visible;
            return;
        }

        if (section == 1 && dim != "时间热力图" && viewMode == 1)
        {
            // Split mode: Visual Chart on top + Detailed DataGrid below
            visualHost.Child = BuildDimensionVisual(last, dim, 200);
            visualHost.Visibility = Visibility.Visible;
            FitSplit();
            tableFrame.Visibility = Visibility.Visible;
            tablePanel.Visibility = Visibility.Visible;
            return;
        }

        // Full Visual Mode (Author Gallery / Topic Cloud / Visual Heatmap / Pure Dimension Chart)
        visualHost.Child = null;
        visualHost.Visibility = Visibility.Collapsed;
        tableFrame.Visibility = Visibility.Collapsed;

        UIElement fullView;
        if (section == 2 && dim == "达人排行")
            fullView = BuildAuthorGallery(last, freqResult);
        else if (section == 3)
            fullView = BuildTopicVisual(last);
        else if (Matrix() && (long)last.Rows.Count*(last.Headers.Length-1)>2500) {
            viewMode=2;RenderCurrentView();stateLabel.Text="矩阵较大，已使用可滚动明细 · "+last.Rows.Count+" 行";return;
        }
        else if (section == 4 || dim == "时间热力图")
            fullView = BuildHeatmapVisual(last, dim == "时间热力图" ? "发布时间段" : dim, dim == "时间热力图" ? "星期" : axis);
        else
            fullView = new ScrollViewer { Content = BuildDimensionVisual(last, dim, 340), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        var wrapper = new Border { Child = fullView, Tag = "fullVisual" };
        report.Children.Add(wrapper);
    }

    void Kpi(string title, string value, string sub, Brush stripe, Action action)
    {
        var gridCard = new Grid();
        gridCard.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
        gridCard.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var accentBar = new Border
        {
            Background = stripe,
            CornerRadius = new CornerRadius(2),
            Margin = new Thickness(0, 2, 0, 2)
        };
        Grid.SetColumn(accentBar, 0);
        gridCard.Children.Add(accentBar);

        var body = new StackPanel { Margin = new Thickness(12, 0, 0, 0) };
        body.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            Foreground = muted,
            Margin = new Thickness(0, 0, 0, 4)
        });
        body.Children.Add(new TextBlock
        {
            Text = value,
            FontSize = 24,
            FontWeight = FontWeights.Bold,
            FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
            Foreground = ink
        });
        body.Children.Add(new TextBlock
        {
            Text = sub,
            FontSize = 11.5,
            Foreground = muted,
            Margin = new Thickness(0, 4, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        Grid.SetColumn(body, 1);
        gridCard.Children.Add(body);

        var card = CardSurface(gridCard, 12, 11, 10, 5);
        card.Cursor = Cursors.Hand;
        card.ToolTip = title + "：" + value + "\n" + sub + "\n点击查看对应作品";
        card.MouseEnter += (o, e) => { card.BorderBrush = stripe; card.Background = panelAlt; };
        card.MouseLeave += (o, e) => { card.BorderBrush = cardBorder; card.Background = paper; };
        card.MouseLeftButtonUp += (o, e) => { action(); e.Handled = true; };
        kpis.Children.Add(card);
    }

    void Drill(List<Post> rows, string label)
    {
        if (rows == null || rows.Count == 0) { MessageBox.Show("此分组暂无作品。"); return; }
        drillPosts = rows.Distinct().ToList();
        var sources=drillPosts.Select(p=>origin[p]).Distinct().ToList();
        browseHeading.Text=sources.Count==1?sources[0].Name:sources.Count+" 份榜单";
        shell.Children.Remove(report);
        shell.Children.Add(browsePanel);
        if (drillBanner != null) browsePanel.Children.Remove(drillBanner);

        var title = new TextBlock
        {
            Text = label + "   ·   共 " + drillPosts.Count + " 条作品",
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = link,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 420,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(10, 0, 10, 0),
            ToolTip = label
        };
        drillBanner = CardSurface(Row(B("‹ 返回分析", ReturnReport, true), title, B("仅分析这组", () => FocusRows(drillPosts, label), false, true)), 10, 6, 8, 0);
        drillBanner.Margin = new Thickness(0, 0, 0, 10);
        drillBanner.Background = tint;
        drillBanner.BorderBrush = s.Dark ? BrushOf("1D5C57") : BrushOf("99F6E4");
        DockPanel.SetDock(drillBanner, Dock.Top);
        browsePanel.Children.Insert(0, drillBanner);

        ready = false;
        query.Clear();
        lo.Clear();
        hi.Clear();
        type.SelectedIndex = order.SelectedIndex = 0;
        starred.IsChecked = false;
        person = "";
        ready = true;
        Apply();
    }

    void ReturnReport()
    {
        ready = false;
        drillPosts = null;
        shell.Children.Remove(browsePanel);
        browseHeading.Text=BrowseTitle();
        shell.Children.Add(report);
    }

    void FocusRows(List<Post> rows, string name)
    {
        pinned = rows.Distinct().ToList();
        pinnedName = name.Length > 28 ? name.Substring(0, 28) + "…" : name;
        tableWord = "";
        Navigate(1);
    }
}
