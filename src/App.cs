using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Windows.Input;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Threading.Tasks;
using Forms = System.Windows.Forms;

partial class Viewer : Window
{
    public const string ProductVersion = "3.2.0";
    bool transferring;
    static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
    static string store = Path.Combine(Root, "作品库.json");
    static bool interactive;
    JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16000000 };
    State s = new State();
    Brush bg, paper, ink, muted, accent, tint, line;
    Brush C(string hex) { return BrushOf(hex); }

    StackPanel side;
    WrapPanel cards;
    ScrollViewer scroll;
    TextBlock summary, pageText,browseHeading;
    TextBox query, lo, hi;
    ComboBox type, order, metric;
    CheckBox starred;
    List<Post> list = new List<Post>();
    int page, index, photo, restorePage;
    const int size = 20;
    string person = "";
    bool ready;
    Dictionary<Post, Book> origin = new Dictionary<Post, Book>();

    DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) },
                    saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
    MediaElement player;
    Slider seek;
    TextBlock clock;
    bool playing, drag;
    Grid stage;
    Image large;
    StackPanel strip;
    double zoom;
    Post active;
    TextBox tags, note;

    [STAThread]
    static void Main()
    {
        try
        {
            interactive = true;
            if (!AcquireLibrary())
            {
                MessageBox.Show("此作品库已在运行，请使用原窗口。", "拾光");
                return;
            }
            var app = new Application();
            app.Run(new Viewer());
        }
        catch (Exception ex)
        {
            Environment.ExitCode = 1;
            MessageBox.Show(ex.Message, "拾光");
        }
        finally { if (instance != null) instance.Dispose(); }
    }

    public Viewer()
    {
        Title = "拾光 "+ProductVersion+"  ·  达人作品库";
        Icon = BrandIcon;
        Width = 1420;
        Height = 920;
        MinWidth = 1000;
        MinHeight = 670;
        WindowState = WindowState.Maximized;
        FontFamily = new FontFamily("Microsoft YaHei UI");
        FontSize = 13.5;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        ReadLibrary();
        if (!interactive) foreach (var b in s.Books) LoadBook(b);

        tick.Tick += (o, e) =>
        {
            if (player != null && player.NaturalDuration.HasTimeSpan && !drag)
            {
                seek.Maximum = player.NaturalDuration.TimeSpan.TotalSeconds;
                seek.Value = player.Position.TotalSeconds;
                clock.Text = Time(player.Position) + " / " + Time(player.NaturalDuration.TimeSpan);
            }
        };
        saveTimer.Tick += (o, e) => { if (dirty) Save(); else saveTimer.Stop(); };
        Closing += (o, e) => {
            if(transferring) {scanToken.Cancel();e.Cancel=true;return;}
            if (dirty && !Save()) { e.Cancel = true; return; }
            scanToken.Cancel(); calcToken.Cancel(); warming.Cancel(); Stop();
        };
        PreviewKeyDown += Keys;
        SizeChanged+=(o,e)=>FitSplit();
        Home();
        if (interactive) ContentRendered += FirstRender;
        else StartWarm();
    }

    string Time(TimeSpan t) { return ((int)t.TotalMinutes) + ":" + t.Seconds.ToString("00"); }

    TextBlock T(string v, double n = 13.5, Brush color = null, bool bold = false)
    {
        return new TextBlock
        {
            Text = v,
            FontSize = n,
            Foreground = color ?? ink,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(4, 3, 4, 3)
        };
    }

    Button B(string v, Action fn, bool strong = false, bool selected = false)
    {
        var b = new Button
        {
            Content = v,
            Padding = new Thickness(12, 6.5, 12, 6.5),
            Margin = new Thickness(3),
            Cursor = Cursors.Hand,
            FontSize = 13,
            FontWeight = strong || selected ? FontWeights.SemiBold : FontWeights.Normal,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        StyleCleanButton(b, strong, selected);
        StyleAction(b, v);
        b.Click += (o, e) => fn();
        return b;
    }

    StackPanel Row(params UIElement[] items)
    {
        var r = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var a in items) r.Children.Add(a);
        return r;
    }

    Border Box(UIElement child, int pad = 12) { return CardSurface(child, pad, pad, 10, 5); }

    void DockIt(DockPanel d, UIElement a, Dock where = Dock.Top) { DockPanel.SetDock(a, where); d.Children.Add(a); }

    TextBox Input(string hint, double width = double.NaN)
    {
        return new TextBox
        {
            Tag = hint,
            ToolTip = hint,
            Width = width,
            Margin = new Thickness(3),
            FontSize = 13
        };
    }

    ComboBox Choice(params string[] opts)
    {
        var c = new ComboBox { ItemsSource = opts, SelectedIndex = 0, Margin = new Thickness(3), MinWidth = 104 };
        c.SelectionChanged += (o, e) => Apply();
        return c;
    }

    void Home()
    {
        if (browseDelay!=null) browseDelay.Stop();
        ResetReport();
        ready = false;
        active = null;
        ApplyThemePalette();

        var root = new DockPanel();
        Content = root;

        // Modern Sidebar
        side = new StackPanel { Margin = new Thickness(12, 18, 12, 14) };
        var sideScroll = new ScrollViewer
        {
            Content = side,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var sideShell = new Border
        {
            Width = 224,
            Background = paper,
            BorderBrush = line,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = sideScroll
        };
        DockIt(root, sideShell, Dock.Left);

        // Brand Header
        var brandRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 2, 6, 4) };
        var brandImage=BrandImage(36);brandImage.Margin=new Thickness(0,0,9,0);brandRow.Children.Add(brandImage);
        var brandTitles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        brandTitles.Children.Add(new TextBlock { Text = "拾光作品库", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = ink });
        brandTitles.Children.Add(new TextBlock { Text = "本地选品 · 爆款拆解", FontSize = 10.5, Foreground = muted });
        brandRow.Children.Add(brandTitles);
        side.Children.Add(brandRow);

        var importBtn = B("＋  导入新榜单", Import, true);
        importBtn.Margin = new Thickness(2, 12, 2, 12);
        importBtn.Padding = new Thickness(12, 8, 12, 8);
        side.Children.Add(importBtn);
        side.Children.Add(NavButton("≡", "榜单管理与重连", null, ManageBooks, false));
        side.Children.Add(NavButton("⇅", "导出 / 导入迁移包", null, TransferPanel, false));

        side.Children.Add(SectionCaption("工作区"));
        Navigation(root);
        side.Children.Add(NavButton("⇄", "榜单对比", null, CompareBooks, false));
        side.Children.Add(NavButton("✓", "选题与复盘", null, Workbench, false));

        side.Children.Add(SectionCaption("我的榜单"));
        bookBtns.Clear();
        int totalWorks = s.Books.Sum(bk => bk.Rows.Count);
        var allBtn = NavButton("◫", "全部作品", totalWorks.ToString(), () => SelectBook(-1), s.Current < 0);
        allBtn.Tag = s.Current < 0 ? "active" : "";
        side.Children.Add(allBtn);
        bookBtns.Add(allBtn);

        foreach (var book in s.Books)
        {
            int i = s.Books.IndexOf(book);
            string display = book.Name.Length > 10 ? book.Name.Substring(0, 9) + "…" : book.Name;
            var btn = NavButton("•", display, book.Rows.Count.ToString(), () => SelectBook(i), s.Current == i);
            btn.Tag = s.Current == i ? "active" : "";
            btn.ToolTip = book.Name + "\n" + book.Status + "\n表格：" + book.File + "\n素材：" + book.Dir;
            side.Children.Add(btn);
            bookBtns.Add(btn);
        }

        side.Children.Add(SectionCaption("缓存与工具"));
        AttachProgress();
        scanText = Wrap("", muted);
        side.Children.Add(scanText);
        stopScan = B("取消扫描", () => scanToken.Cancel());
        side.Children.Add(stopScan);
        RefreshScanStatus();
        side.Children.Add(NavButton("⟳", "重新扫描素材", null, () => ScanAll(false), false));
        side.Children.Add(NavButton(s.Dark ? "☀" : "◐", s.Dark ? "切换浅色模式" : "切换深色模式", null, () => ThemeChange(), false));
        side.Children.Add(NavButton("ⓘ", "关于拾光", null, About, false));

        // Main Browse Area
        var main = new DockPanel { IsEnabled=!scanning, Margin = new Thickness(20, 16, 18, 12) };
        browsePanel = main;
        root.Children.Add(main);

        summary = T("", 12.5, muted);
        var titleRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockIt(titleRow, summary, Dock.Right);
        titleRow.Children.Add(browseHeading = new TextBlock
        {
            Text = BrowseTitle(),
            FontSize = 21,
            FontWeight = FontWeights.Bold,
            Foreground = ink,
            VerticalAlignment = VerticalAlignment.Center
        });
        DockIt(main, titleRow);

        // Unified Filter Card for Browse
        query = Input("搜索文案、达人、话题、标签或笔记…", 260);
        type = Choice("全部类型", "图文", "视频", "缺少素材");
        order = Choice("榜单排名", "成交金额 ↓", "交易金额 ↓", "成交件数 ↓", "观看次数 ↓", "点赞数 ↓", "图片数量 ↓", "发布时间 ↓");
        starred = new CheckBox { Content = "仅看收藏", Margin = new Thickness(10, 0, 8, 0) };
        starred.Checked += (o, e) => Apply();
        starred.Unchecked += (o, e) => Apply();
        query.TextChanged += (o, e) => QueueBrowse();

        metric = Choice("成交金额", "交易金额", "成交件数", "观看次数", "点赞数", "图片数量");
        lo = Input("最低值如 2.5万", 108);
        hi = Input("最高值", 96);
        lo.TextChanged += (o, e) => QueueBrowse();
        hi.TextChanged += (o, e) => QueueBrowse();

        var filterStack = new StackPanel();
        filterStack.Children.Add(Flow(query, type, order, starred, B("重置筛选", () =>
        {
            if (drillPosts == null) { person = ""; Home(); }
            else { query.Clear(); lo.Clear(); hi.Clear(); type.SelectedIndex = order.SelectedIndex = 0; starred.IsChecked = false; }
        })));
        var rangeRow = Flow(T("按指标范围：", 12, muted), metric, lo, T("–", 12, muted), hi, T("区间有交集即显示", 11.5, muted));
        rangeRow.Margin = new Thickness(0, 4, 0, 0);
        filterStack.Children.Add(rangeRow);

        var filterSurface = CardSurface(filterStack, 12, 8, 10, 0);
        filterSurface.Margin = new Thickness(0, 0, 0, 10);
        DockIt(main, filterSurface);

        if (person != "")
        {
            var personBar = CardSurface(Row(T("达人专辑  /  " + person, 14, link, true), B("退出达人视图", () => Switch(-1), false, true)), 10, 6, 8, 0);
            personBar.Margin = new Thickness(0, 0, 0, 8);
            personBar.Background = tint;
            DockIt(main, personBar);
        }

        // Bottom Pagination
        pageText = T("", 12.5, muted);
        var nav = Row(B("‹ 上一页", () => Turn(-1)), pageText, B("下一页 ›", () => Turn(1)));
        nav.HorizontalAlignment = HorizontalAlignment.Center;
        nav.Margin = new Thickness(0, 8, 0, 0);
        DockIt(main, nav, Dock.Bottom);

        cards = new WrapPanel();
        scroll = new ScrollViewer { Content = cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        scroll.SizeChanged += (o, e) => Fit();
        main.Children.Add(scroll);
        ready = true;
        Apply();
    }

    TextBlock SectionCaption(string title)
    {
        return new TextBlock
        {
            Text = title,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = muted,
            Margin = new Thickness(10, 12, 6, 4)
        };
    }

    List<Button> bookBtns = new List<Button>();
    void SelectBook(int i)
    {
        if (section < 1 || section > 4 || drillPosts != null) { Switch(i); return; }
        s.Current = i;
        range = new HashSet<Book>(s.Books.Where((b, j) => i < 0 || i == j));
        pinned = null;
        HighlightBooks();
        BuildReport();
        Changed();
    }

    void HighlightBooks()
    {
        for (int idx = 0; idx < bookBtns.Count; idx++)
        {
            bool act = (idx == 0 && s.Current < 0) || (idx > 0 && s.Current == idx - 1);
            bookBtns[idx].Tag = act ? "active" : "";
            bookBtns[idx].Background = act ? tint : Brushes.Transparent;
            var dp = bookBtns[idx].Content as DockPanel;
            if (dp != null)
            {
                if (dp.Children.Count > 0 && dp.Children[0] is Border) ((Border)dp.Children[0]).Background = act ? accent : Brushes.Transparent;
                foreach (var tb in dp.Children.OfType<TextBlock>())
                {
                    if (tb.Width == 20) tb.Foreground = act ? link : muted;
                    else { tb.Foreground = act ? link : ink; tb.FontWeight = act ? FontWeights.SemiBold : FontWeights.Normal; }
                }
            }
        }
    }

    void Switch(int i) { person = ""; if(s.Current != i) { s.Current = i; Changed(); } Home(); }

    bool Video(Post p) { return !string.IsNullOrEmpty(p.Video); }
    bool Has(Post p) { return Video(p) || p.Images.Count > 0; }
    string Kind(Post p) { return Video(p) ? "▶ 视频" : Has(p) ? p.Images.Count + " 图" : "缺少素材"; }
    string Caption(Post p) { return new[] { p.Get("图文信息（原始文案）"), p.Get("纯文案"), p.Get("本地文案"), "暂无文案" }.First(v => !string.IsNullOrWhiteSpace(v)); }

    DispatcherTimer browseDelay;
    void QueueBrowse() {
        if(!interactive){Apply();return;}
        if(browseDelay==null){
            browseDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(160)};
            browseDelay.Tick+=(o,e)=>{browseDelay.Stop();Apply();};
        }
        browseDelay.Stop();browseDelay.Start();
    }
    void Apply()
    {
        if (!ready || active!=null) return;
        if(browseDelay!=null)browseDelay.Stop();
        var q = query.Text.Trim();
        var rows = drillPosts ?? s.Books.Where((b, i) => s.Current < 0 || s.Current == i).SelectMany(b => b.Rows).ToList();
        var a = rows.Where(p => (person == "" || Author(p) == person) && (starred.IsChecked != true || ViewMark(p).Star) && (q == "" || (SearchText(p) + " " + ViewMark(p).Tags + " " + ViewMark(p).Note).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0));
        int k = type.SelectedIndex;
        if (k > 0) a = a.Where(p => k == 1 ? Has(p) && !Video(p) : k == 2 ? Video(p) : !Has(p));
        double l = Num(lo.Text), h = Num(hi.Text);
        string key = (string)metric.SelectedItem;
        if(!MetricRange.ValidInput(lo.Text)||!MetricRange.ValidInput(hi.Text)||(h>=0&&l>h)){
            summary.Text="请检查数值、单位和上下限";list.Clear();page=0;Draw();return;
        }
        if (l >= 0 || h >= 0) a = a.Where(p => InRange(p,key,l,h));
        if (order.SelectedIndex > 0) a = a.OrderByDescending(p => Value(p, order.SelectedItem.ToString().Split(' ')[0]));
        list = a.ToList();
        page = Math.Min(restorePage,Math.Max(0,(list.Count-1)/size));restorePage=0;
        summary.Text = "共 " + list.Count + " / " + rows.Count + " 条  ·  已匹配 " + rows.Count(Has) + "  ·  缺失 " + rows.Count(p => !Has(p));
        Draw();
    }

    string Author(Post p) { return string.IsNullOrWhiteSpace(p.Get("作者账号")) ? p.Get("作者昵称") : p.Get("作者账号"); }

    void Fit()
    {
        double w = scroll.ActualWidth - 18;
        if (w > 0) cards.ItemWidth = s.Books.Count==0?w:Math.Floor(w / Math.Max(1, Math.Floor(w / 248)));
        if (w > 0)
        {
            double coverH = Math.Round((cards.ItemWidth - 26) * 1.38);
            foreach (var card in cards.Children.OfType<Border>())
            {
                var sp = card.Child as StackPanel;
                if (sp != null && sp.Children.Count > 0 && sp.Children[0] is Border)
                {
                    var g = ((Border)sp.Children[0]).Child as Grid;
                    if (g != null) g.Height = coverH;
                }
            }
        }
    }

    void Turn(int delta) { page = Math.Max(0, Math.Min(Math.Max(0, (list.Count - 1) / size), page + delta)); Draw(); }

    static BitmapSource ReadPic(string path, int width)
    {
        try
        {
            using (var stream = File.OpenRead(path))
            {
                var im = new BitmapImage();
                im.BeginInit();
                im.CacheOption = BitmapCacheOption.OnLoad;
                im.StreamSource = stream;
                if (width > 0) im.DecodePixelWidth = width;
                im.EndInit();
                im.Freeze();
                return im;
            }
        }
        catch { return null; }
    }

    void Draw()
    {
        cards.Children.Clear();
        scroll.ScrollToTop();
        pageText.Text = "第 " + (page + 1) + " / " + Math.Max(1, (list.Count + size - 1) / size) + " 页";
        if (list.Count == 0 && !scanning && s.Books.Count == 0) cards.Children.Add(WelcomeCard());
        else if (list.Count == 0)
            cards.Children.Add(EmptyStateCard(scanning ? "正在读取榜单和素材…" : s.Books.Count == 0 ?
                "还没有榜单，点击左侧「导入新榜单」开始。" : "当前筛选下没有匹配的作品。", null));

        foreach (var p in list.Skip(page * size).Take(size))
        {
            var item = p;
            var col = new StackPanel();

            // Cover container with floating dark glass pills (keeps portrait aspect ratio & zero cropping)
            var g = new Grid { Height = 320, Background = s.Dark ? BrushOf("0B0F14") : BrushOf("E9EEF4") };
            if (item.Images.Count > 0)
                g.Children.Add(Thumb(item.Images[0], 0));
            else
            {
                var t = T(Kind(item), 15, muted);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                g.Children.Add(t);
            }

            // Floating Top-Left Rank Pill
            var rankPill = new Border
            {
                Background = badgeBg,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 2.5, 7, 2.5),
                Margin = new Thickness(8),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock
                {
                    Text = "TOP " + item.Get("排名"),
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                    Foreground = Brushes.White
                }
            };
            g.Children.Add(rankPill);

            // Floating Bottom-Right Media Type Pill
            var kindPill = new Border
            {
                Background = badgeBg,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 2.5, 7, 2.5),
                Margin = new Thickness(8),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Child = new TextBlock
                {
                    Text = Kind(item),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White
                }
            };
            g.Children.Add(kindPill);

            var coverFrame = new Border
            {
                Child = g,
                CornerRadius = new CornerRadius(8),
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 0, 8)
            };
            col.Children.Add(coverFrame);

            // Title (2 lines clamp)
            var cap = new TextBlock
            {
                Text = Caption(item).Replace("\n", " ").Replace("\r", ""),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ink,
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 39,
                LineHeight = 19,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(2, 0, 2, 6)
            };
            col.Children.Add(cap);

            // Author + Favorite button
            var meta = new DockPanel { Margin = new Thickness(2, 0, 2, 6) };
            Button fav = null;
            fav = B(ViewMark(item).Star ? "★" : "☆", () =>
            {
                M(item).Star = !ViewMark(item).Star;
                fav.Content = ViewMark(item).Star ? "★" : "☆";
                fav.Foreground = ViewMark(item).Star ? amber : muted;
                Changed();
                if (starred.IsChecked == true) Apply();
            });
            fav.FontSize = 15;
            fav.Padding = new Thickness(6, 1, 6, 1);
            fav.Margin = new Thickness(4, 0, 0, 0);
            fav.Background = Brushes.Transparent;
            fav.BorderThickness = new Thickness(0);
            fav.Foreground = ViewMark(item).Star ? amber : muted;
            DockIt(meta, fav, Dock.Right);
            meta.Children.Add(new TextBlock
            {
                Text = "@" + item.Get("作者昵称"),
                FontSize = 12,
                Foreground = muted,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            col.Children.Add(meta);

            // GMV Highlight Strip
            var gmvRow = new DockPanel { Margin = new Thickness(2, 0, 2, 4) };
            var gmvVal = new TextBlock
            {
                Text = item.Get("成交金额"),
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                Foreground = link,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockIt(gmvRow, gmvVal, Dock.Right);
            gmvRow.Children.Add(Pill("成交", link, tint, 11, true));
            col.Children.Add(gmvRow);

            // Bottom subtle engagement stats
            col.Children.Add(new TextBlock
            {
                Text = "观看 " + item.Get("观看次数") + "  ·  赞 " + item.Get("点赞数"),
                FontSize = 11.5,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                Foreground = muted,
                Margin = new Thickness(2, 2, 2, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            var box = CardSurface(col, 10, 10, 10, 6);
            box.Cursor = Cursors.Hand;
            box.MouseEnter += (o, e) => box.BorderBrush = accent;
            box.MouseLeave += (o, e) => box.BorderBrush = cardBorder;
            box.MouseLeftButtonUp += (o, e) => Detail(list.IndexOf(item));
            Accessible(box,Caption(item),()=>Detail(list.IndexOf(item)));
            cards.Children.Add(box);
        }
        Fit();
        Prefetch();
    }

    UIElement library;
    ScrollViewer infoScroll;
    long wheelTime;
    Button playButton;
    Window full;

    void Stop()
    {
        tick.Stop();
        drag = false;
        if (player != null) { player.Stop(); player.Close(); player = null; }
        if (full != null) full.Close();
    }

    void Back()
    {
        Stop();
        int i = list.IndexOf(active);
        var y = scroll.VerticalOffset;
        active = null;
        Content = library;
        restorePage = Math.Max(0,i / size);
        Apply();
        scroll.ScrollToVerticalOffset(y);
    }

    void Detail(int i)
    {
        if (i < 0 || i >= list.Count) return;
        if (active == null) library = (UIElement)Content;
        Stop();
        index = i;
        active = list[i];
        photo = 0;
        var p = active;
        var m = ViewMark(p);

        var root = new DockPanel { Focusable = true, Margin = new Thickness(16, 12, 16, 12) };
        Content = root;

        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockIt(root, top);
        DockIt(top, Row(B("‹ 返回作品库", Back), B("↑ 上一条", () => Detail(index - 1)), T((i + 1) + " / " + list.Count, 13, muted), B("↓ 下一条", () => Detail(index + 1))), Dock.Left);

        Button fav = null;
        fav = B(m.Star ? "★ 已收藏" : "☆ 收藏", () =>
        {
            m = M(p); m.Star = !m.Star;
            fav.Content = m.Star ? "★ 已收藏" : "☆ 收藏";
            Changed();
        }, false, m.Star);
        DockIt(top, Row(fav, B("本地文件夹", () =>
        {
            var path = Video(p) ? p.Video : p.Images.FirstOrDefault();
            if (path != null && File.Exists(path)) Run("explorer.exe", "/select,\"" + path + "\"");
            else MessageBox.Show("未找到本地素材");
        }), B("打开抖音原作品 ↗", () => Open(p), true)), Dock.Right);
        top.Children.Add(T(origin[p].Name + "  ·  排名 #" + p.Get("排名"), 13.5, muted, true));

        var right = new StackPanel { Margin = new Thickness(10, 0, 6, 10) };
        infoScroll = new ScrollViewer
        {
            Content = right,
            Width = Math.Min(470, Math.Max(380, ActualWidth * .34)),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        DockIt(root, infoScroll, Dock.Right);

        // Author Card
        var who = new StackPanel();
        var author = B("@" + p.Get("作者昵称") + "   ·   查看全部作品 ›", () => { Stop(); person = Author(p); s.Current = -1; Changed(); Home(); }, false, true);
        author.HorizontalAlignment = HorizontalAlignment.Left;
        who.Children.Add(author);
        who.Children.Add(T("抖音号 " + p.Get("作者账号") + "   ·   发布 " + p.Get("发布时间"), 12.5, muted));
        who.Children.Add(T("作品 ID  " + p.Id, 11.5, muted));
        right.Children.Add(CardSurface(who, 14, 12, 10, 4));

        // Metrics Card
        var stats = new StackPanel();
        stats.Children.Add(new TextBlock { Text = "成交与流量数据", FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = ink, Margin = new Thickness(0, 0, 0, 8) });
        var numbers = new UniformGrid { Columns = 2 };
        foreach (var key in new[] { "成交金额", "交易金额", "成交件数", "观看次数", "点赞数", "排名趋势", "变化名次", "关联商品" })
        {
            var v = p.Get(key);
            if (v == "" && numbers.Children.Count >= 5) continue;
            var cell = new Border
            {
                Background = panelAlt,
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(3)
            };
            var item = new StackPanel();
            item.Children.Add(new TextBlock { Text = key, FontSize = 11.5, Foreground = muted });
            item.Children.Add(new TextBlock
            {
                Text = v == "" ? "—" : v,
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                Foreground = key.Contains("金额") ? link : ink,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            });
            cell.Child = item;
            numbers.Children.Add(cell);
        }
        stats.Children.Add(numbers);
        foreach (var k in new[] { "核对备注", "本地点赞", "本地评论" })
            if (p.Get(k) != "") stats.Children.Add(Wrap(k + "：" + p.Get(k), muted));
        right.Children.Add(CardSurface(stats, 14, 12, 10, 4));

        // Caption & Topics Card
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = "作品文案与话题", FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = ink, Margin = new Thickness(0, 0, 0, 6) });
        text.Children.Add(Wrap(Caption(p), ink));
        var topics = string.Join("  ", Topics(p));
        if (topics != "") text.Children.Add(Wrap(topics, link));
        var copies = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        foreach (var kv in new Dictionary<string, string> { { "纯文案", p.Get("纯文案") }, { "完整文案", Caption(p) }, { "话题", topics }, { "原表话题", String.Join(" ",p.Fields.Where(k=>k.Key.Contains("话题")&&k.Value!="").Select(k=>k.Value)) }, { "作品链接", p.Get("作品链接") }, { "达人账号", p.Get("作者账号") } })
        {
            var copyVal = kv.Value;
            var copyKey = kv.Key;
            if (copyVal != "")
            {
                var cb = B("复制" + copyKey, () =>
                {
                    try { Clipboard.SetText(copyVal); Title = "已复制" + copyKey + "  ·  拾光"; }
                    catch { MessageBox.Show("剪贴板忙，请重试。"); }
                }, false, true);
                cb.Padding = new Thickness(9, 4.5, 9, 4.5);
                cb.FontSize = 12;
                copies.Children.Add(cb);
            }
        }
        text.Children.Add(copies);
        right.Children.Add(CardSurface(text, 14, 12, 10, 4));

        // Memo Card
        var memo = new StackPanel();
        memo.Children.Add(new TextBlock { Text = "标签与拆解笔记（自动保存）", FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = ink, Margin = new Thickness(0, 0, 0, 6) });
        tags = Input("自定义标签，空格分隔");
        tags.Text = m.Tags;
        tags.TextChanged += (o, e) => { m = M(p); m.Tags = tags.Text; Changed(); };
        memo.Children.Add(tags);
        memo.Children.Add(Row(T("复盘进度", 12, muted), Pick(Stages, StageOf(p), v => {
            m = M(p); m.Stage = v; if(v != Stages[0]) m.Star = true;
            fav.Content = m.Star ? "★ 已收藏" : "☆ 收藏"; Changed();
        }, "选择复盘进度")));
        var quick = new WrapPanel { Margin = new Thickness(0, 3, 0, 4) };
        foreach (var tag in new[] { "封面参考", "文案参考", "高转化", "待测试", "选品参考" })
        {
            var tg = tag;
            var qb = B("+ " + tg, () => { tags.Text = MergeTags(tags.Text, tg); });
            qb.Padding = new Thickness(8, 3.5, 8, 3.5);
            qb.FontSize = 11.5;
            quick.Children.Add(qb);
        }
        memo.Children.Add(quick);
        note = Input("记录爆款卖点、封面构图、借鉴思路…");
        note.Text = m.Note;
        note.AcceptsReturn = true;
        note.TextWrapping = TextWrapping.Wrap;
        note.MinHeight = 96;
        note.VerticalContentAlignment = VerticalAlignment.Top;
        note.TextChanged += (o, e) => { m = M(p); m.Note = note.Text; Changed(); };
        memo.Children.Add(note);
        right.Children.Add(CardSurface(memo, 14, 12, 10, 4));

        // Left Media Stage
        var left = new DockPanel();
        root.Children.Add(left);
        stage = new Grid { Background = BrushOf("0B0F14"), ClipToBounds = true };
        stage.PreviewMouseWheel += (o, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && large != null) Scale(e.Delta > 0 ? 1.2 : .83);
            else if (DateTime.UtcNow.Ticks - wheelTime > TimeSpan.TicksPerMillisecond * 300)
            {
                wheelTime = DateTime.UtcNow.Ticks;
                Detail(index + (e.Delta > 0 ? -1 : 1));
            }
            e.Handled = true;
        };
        strip = Row();
        strip.HorizontalAlignment = HorizontalAlignment.Center;
        var stripBar = CardSurface(new ScrollViewer { Content = strip, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled }, 8, 6, 8, 0);
        stripBar.Margin = new Thickness(0, 8, 0, 0);
        DockIt(left, stripBar, Dock.Bottom);

        var stageFrame = new Border { Child = stage, CornerRadius = new CornerRadius(10), ClipToBounds = true };
        left.Children.Add(stageFrame);
        large = null;

        if (Video(p)) ShowMovie(p);
        else if (p.Images.Count > 0) Photo(0);
        else
        {
            var msg = T(p.Cover!=""?"仅有封面，缺少正片。可打开抖音原作品。":"本地未找到素材，可点击右上角打开抖音原作品。", 15, Brushes.White);
            msg.HorizontalAlignment = HorizontalAlignment.Center;
            stage.Children.Add(msg);
        }
        Keyboard.Focus(root);
    }

    TextBlock Wrap(string v, Brush brush) { var t = T(v, 13.5, brush); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 22; return t; }
    void Run(string file, string arg) { try { Process.Start(file, arg); } catch (Exception e) { MessageBox.Show(e.Message); } }

    void Open(Post p)
    {
        Uri uri;
        if (Uri.TryCreate(p.Get("作品链接"), UriKind.Absolute, out uri) && (uri.Scheme == "https" || uri.Scheme == "http") && (uri.Host == "douyin.com" || uri.Host.EndsWith(".douyin.com")))
            Run(uri.AbsoluteUri, "");
        else if (Regex.IsMatch(p.Id ?? "", @"^\d{15,22}$"))
            Run("https://www.douyin.com/" + (Video(p) ? "video/" : "note/") + p.Id, "");
        else MessageBox.Show("缺少有效的作品链接。");
    }

    ScrollViewer canvas;
    void Scale(double factor)
    {
        if (large == null) return;
        if(interactive&&factor>1 && zoom<=1.2 && large.Tag==null){
            large.Tag="original"; LoadPhoto(large,active.Images[photo],0,stage);
        }
        zoom = factor == 0 ? 1 : Math.Max(.4, Math.Min(6, zoom * factor));
        large.Width = Math.Max(1, stage.ActualWidth * zoom - 2);
        large.Height = Math.Max(1, stage.ActualHeight * zoom - 2);
    }

    async void LoadPhoto(Image target,string path,int width,Grid host){
        var source=await Task.Run(()=>ReadPic(path,width));
        if(target!=large || host!=stage || (width>0&&target.Tag!=null)) return;
        if(source!=null) target.Source=source;
        else if(target.Source==null) host.Children.Add(T("图片无法读取，请检查源文件",15,Brushes.White));
    }
    void Photo(int j)
    {
        if (active == null || Video(active) || j < 0 || j >= active.Images.Count) return;
        photo = j;
        stage.Children.Clear();
        strip.Children.Clear();
        var imagePath=active.Images[j];
        large = new Image { Source = interactive?null:ReadPic(imagePath,0), Stretch = Stretch.Uniform };
        if(interactive) LoadPhoto(large,imagePath,Math.Max(1024,(int)ActualWidth),stage);
        canvas = new ScrollViewer { Content = large, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
        stage.Children.Add(canvas);
        zoom = 1;
        canvas.SizeChanged += (o, e) => { if (o == canvas) Scale(1); };
        if (!interactive && large.Source == null) stage.Children.Add(T("图片无法读取，请检查源文件", 15, Brushes.White));
        strip.Children.Add(B("‹", () => Photo(photo - 1)));
        strip.Children.Add(T((photo + 1) + " / " + active.Images.Count, 12.5, muted));
        strip.Children.Add(B("›", () => Photo(photo + 1)));
        strip.Children.Add(B("−", () => Scale(.8)));
        strip.Children.Add(B("适应", () => Scale(0)));
        strip.Children.Add(B("＋", () => Scale(1.25)));
        strip.Children.Add(B("全屏", Fullscreen));
        for (int i = 0; i < active.Images.Count; i++)
        {
            int k = i;
            var im = Thumb(active.Images[i], 48);
            im.Width = 40;
            var f = new Border
            {
                Child = im,
                BorderBrush = k == j ? accent : subtleLine,
                BorderThickness = new Thickness(k == j ? 2.5 : 1),
                CornerRadius = new CornerRadius(5),
                ClipToBounds = true,
                Margin = new Thickness(3, 0, 3, 0),
                Cursor = Cursors.Hand
            };
            f.MouseLeftButtonDown += (o, e) => Photo(k);
            strip.Children.Add(f);
        }
    }

    void Fullscreen()
    {
        if (full != null) { full.Close(); return; }
        var host = (Border)stage.Parent;
        host.Child = null;
        full = new Window { Owner = this, WindowStyle = WindowStyle.None, WindowState = WindowState.Maximized, Background = Brushes.Black, Content = stage };
        full.PreviewKeyDown += Keys;
        full.MouseDoubleClick += (o, e) => { if (full != null) full.Close(); };
        full.Closed += (o, e) => { full.Content = null; host.Child = stage; full = null; };
        full.Show();
    }

    void ShowMovie(Post p)
    {
        player = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, Stretch = Stretch.Uniform };
        stage.Children.Add(player);
        playButton = B("暂停", Toggle, true);
        strip.Children.Add(playButton);
        seek = new Slider { Minimum = 0, Maximum = 1, Width = 200, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true, Margin = new Thickness(8, 0, 8, 0) };
        seek.PreviewMouseLeftButtonDown += (o, e) => drag = true;
        seek.AddHandler(Mouse.PreviewMouseUpEvent, new MouseButtonEventHandler((o, e) => { if (player != null) player.Position = TimeSpan.FromSeconds(seek.Value); drag = false; }), true);
        strip.Children.Add(seek);
        clock = T("00:00", 12, muted);
        strip.Children.Add(clock);
        strip.Children.Add(B("全屏", Fullscreen));
        strip.Children.Add(B("系统播放", () => { if (playing) Toggle(); Run(p.Video, ""); }));
        player.MediaEnded += (o, e) => { if (o != player) return; player.Position = TimeSpan.Zero; player.Pause(); playing = false; playButton.Content = "播放"; };
        player.MediaFailed += (o, e) => { if (o == player) stage.Children.Add(T("无法解码，请点击下方「系统播放」", 15, Brushes.White)); };
        player.MouseLeftButtonDown += (o, e) => Toggle();
        player.Source = new Uri(p.Video);
        player.Play();
        playing = true;
        tick.Start();
    }

    void Toggle()
    {
        if (player == null) return;
        if (playing) player.Pause(); else player.Play();
        playing = !playing;
        playButton.Content = playing ? "暂停" : "播放";
    }

    void Keys(object o, KeyEventArgs e)
    {
        if (active == null || Keyboard.FocusedElement is TextBox) return;
        switch (e.Key)
        {
            case Key.Escape: if (full != null) full.Close(); else Back(); break;
            case Key.Up: Detail(index - 1); break;
            case Key.Down: Detail(index + 1); break;
            case Key.Left: Photo(photo - 1); break;
            case Key.Right: Photo(photo + 1); break;
            case Key.Space: Toggle(); break;
            case Key.F11: Fullscreen(); break;
            default: return;
        }
        e.Handled = true;
    }

}
