using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

partial class Viewer
{
    bool overview;
    ScrollViewer chartScroll;
    static readonly string[] chartKeys = { "发布时间段", "发布日期", "成交金额", "观看次数", "点赞数", "作品类型", "达人排行", "话题排行", "交易金额", "成交件数", "图片数量" };

    void ShowOverview(Dictionary<string, Result> reports)
    {
        if (chartScroll != null) report.Children.Remove(chartScroll);
        if (!overview || scopeRows == null || scopeRows.Count == 0)
        {
            tableFrame.Visibility = tablePanel.Visibility = Visibility.Visible;
            return;
        }
        tablePanel.Visibility = Visibility.Collapsed;

        var root = new StackPanel { Margin = new Thickness(0, 2, 4, 16) };

        // Row 1: Two visual trend cards (发布时间段 + 发布日期)
        var row1 = new UniformGrid { Columns = 2 };
        row1.Children.Add(OverviewCard("发布时间段分布", "24 小时上榜分布 · 高峰时段琥珀高亮", "发布时间段", () => BuildColumnChart(reports["发布时间段"], 195, false)));
        row1.Children.Add(OverviewCard("发布日期走势", "共 " + reports["发布日期"].Rows.Count + " 个发布日期 · 点击柱体看作品", "发布日期", () => BuildColumnChart(reports["发布日期"], 195, false)));
        root.Children.Add(row1);

        // Row 2: 作品类型构成 + 图片数量结构
        var row2 = new UniformGrid { Columns = 2 };
        row2.Children.Add(OverviewCard("作品形式构成", "单图 / 多图 / 视频比例一览", "作品类型", () => BuildSegmentedBar(reports["作品类型"], null)));
        row2.Children.Add(OverviewCard("图片数量分布", "按实际图文张数统计（不含视频封面）", "图片数量", () => BuildColumnChart(reports["图片数量"], 165, true)));
        root.Children.Add(row2);

        // Row 3: 成交金额分布 + 观看次数分布
        var row3 = new UniformGrid { Columns = 2 };
        row3.Children.Add(OverviewCard("成交金额分布", "按抖店后台原始区间统计", "成交金额", () => BuildBarListChart(reports["成交金额"], 0, false, false, false)));
        row3.Children.Add(OverviewCard("观看次数分布", "按抖店后台原始观看区间统计", "观看次数", () => BuildBarListChart(reports["观看次数"], 0, false, false, false)));
        root.Children.Add(row3);

        // Row 4: 达人上榜 TOP 8 + 热门话题 TOP 16 标签墙
        var row4 = new UniformGrid { Columns = 2 };
        row4.Children.Add(OverviewCard("达人上榜 TOP 8", "按同账号上榜次数排行", "达人排行", () => BuildAuthorTopCompact(reports["达人排行"])));
        row4.Children.Add(OverviewCard("高频话题 TOP 16", "按话题出现次数加权展示 · 点击查看作品", "话题排行", () => BuildTopicMiniCloud(reports["话题排行"])));
        root.Children.Add(row4);

        // Row 5: 点赞数分布 + 成交件数分布
        var row5 = new UniformGrid { Columns = 2 };
        row5.Children.Add(OverviewCard("点赞数量分布", "原始点赞区间作品分布", "点赞数", () => BuildBarListChart(reports["点赞数"], 0, false, false, false)));
        row5.Children.Add(OverviewCard("成交件数分布", "原始成交件数区间作品分布", "成交件数", () => BuildBarListChart(reports["成交件数"], 0, false, false, false)));
        root.Children.Add(row5);

        chartScroll = new ScrollViewer
        {
            Content = root,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        report.Children.Add(chartScroll);
        output.Content = "导出总览";
    }

    Border OverviewCard(string title, string subtitle, string targetKey, Func<UIElement> buildBody)
    {
        var card = new DockPanel();
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };

        var moreBtn = B("查看明细 ›", () =>
        {
            if (targetKey == "达人排行") { Navigate(2); return; }
            if (targetKey == "话题排行") { Navigate(3); return; }
            section = 1;
            overview = false;
            viewMode = 1;
            dim = targetKey;
            axis = "";
            tableWord = "";
            BuildReport();
        }, false, true);
        moreBtn.Padding = new Thickness(10, 4.5, 10, 4.5);
        moreBtn.FontSize = 12;
        DockPanel.SetDock(moreBtn, Dock.Right);
        head.Children.Add(moreBtn);

        var titles = new StackPanel();
        titles.Children.Add(new TextBlock { Text = title, FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = ink });
        if (!string.IsNullOrEmpty(subtitle))
            titles.Children.Add(new TextBlock { Text = subtitle, FontSize = 11.5, Foreground = muted, Margin = new Thickness(0, 2, 0, 0) });
        head.Children.Add(titles);

        DockPanel.SetDock(head, Dock.Top);
        card.Children.Add(head);
        card.Children.Add(buildBody());
        return CardSurface(card, 16, 14, 10, 5);
    }

    UIElement BuildAuthorTopCompact(Result data)
    {
        var shown = data.Rows.Take(8).ToList();
        int peak = Math.Max(1, shown.Select(r => r.Posts.Count).DefaultIfEmpty(1).Max());
        var stack = new StackPanel();

        for (int i = 0; i < shown.Count; i++)
        {
            var rec = shown[i];
            int rank = i + 1;
            bool medal = rank <= 3;
            double ratio = (double)rec.Posts.Count / peak;

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(98) });

            var rBadge = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = medal ? amberTint : panelAlt,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = rank.ToString(),
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                    Foreground = medal ? amber : muted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            Grid.SetColumn(rBadge, 0); row.Children.Add(rBadge);

            var name = new TextBlock
            {
                Text = rec.Cells[0],
                FontSize = 12.5,
                FontWeight = medal ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = ink,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(name, 1); row.Children.Add(name);

            var barGrid = new Grid { Height = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.02, ratio), GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, 1.0 - ratio), GridUnitType.Star) });
            var tr = new Border { Background = panelAlt, CornerRadius = new CornerRadius(4) }; Grid.SetColumnSpan(tr, 2); barGrid.Children.Add(tr);
            var fl = new Border { Background = medal ? accent : (s.Dark ? BrushOf("1D7A72") : BrushOf("5EEAD4")), CornerRadius = new CornerRadius(4) }; Grid.SetColumn(fl, 0); barGrid.Children.Add(fl);
            Grid.SetColumn(barGrid, 2); row.Children.Add(barGrid);

            var cnt = new TextBlock
            {
                Text = rec.Posts.Count + " 条",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                Foreground = ink,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(cnt, 3); row.Children.Add(cnt);

            string peakGmv = rec.Cells.Length > 4 ? rec.Cells[4] : "—";
            var gmv = Pill(peakGmv, link, tint, 10.5, false);
            gmv.HorizontalAlignment = HorizontalAlignment.Right;
            gmv.Margin = new Thickness(6, 0, 0, 0);
            Grid.SetColumn(gmv, 4); row.Children.Add(gmv);

            stack.Children.Add(InteractiveRow(row, () => Drill(rec.Posts, rec.Cells[0]), rec.Cells[0] + "\n上榜 " + rec.Posts.Count + " 次 · 最高成交 " + peakGmv + "\n点击查看该达人作品"));
        }
        return stack;
    }

    UIElement BuildTopicMiniCloud(Result data)
    {
        var shown = data.Rows.Take(16).ToList();
        int peak = Math.Max(1, shown.Select(r => r.Posts.Count).DefaultIfEmpty(1).Max());
        var wrap = new WrapPanel { Margin = new Thickness(0, 2, 0, 2) };

        foreach (var rec in shown)
        {
            var item = rec;
            double norm = (double)item.Posts.Count / peak;
            bool hot = norm >= 0.5;
            var inner = new StackPanel { Orientation = Orientation.Horizontal };
            inner.Children.Add(new TextBlock
            {
                Text = item.Cells[0],
                FontSize = 12 + norm * 3,
                FontWeight = hot ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = hot ? link : ink,
                VerticalAlignment = VerticalAlignment.Center
            });
            inner.Children.Add(new TextBlock
            {
                Text = " " + item.Posts.Count,
                FontSize = 11,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                Foreground = muted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 0, 0)
            });

            var pill = new Border
            {
                Child = inner,
                Background = hot ? tint : panelAlt,
                BorderBrush = hot ? (s.Dark ? BrushOf("1D5C57") : BrushOf("99F6E4")) : subtleLine,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 7, 7),
                Cursor = Cursors.Hand,
                ToolTip = item.Cells[0] + "\n出现 " + item.Posts.Count + " 次 · " + item.Cells[3] + " 位达人使用\n点击查看对应作品"
            };
            pill.MouseEnter += (o, e) => pill.BorderBrush = accent;
            pill.MouseLeave += (o, e) => pill.BorderBrush = hot ? (s.Dark ? BrushOf("1D5C57") : BrushOf("99F6E4")) : subtleLine;
            pill.MouseLeftButtonUp += (o, e) => { Drill(item.Posts, item.Cells[0]); e.Handled = true; };
            wrap.Children.Add(pill);
        }
        return wrap;
    }

    Result OverviewExport(Dictionary<string, Result> reports)
    {
        var result = new Result { Headers = new[] { "统计维度", "分组", "作品数量", "占比" } };
        foreach (var key in chartKeys)
            foreach (var row in reports[key].Rows)
                result.Rows.Add(new Record { Cells = new[] { key, row.Cells[0], row.Posts.Count.ToString(), row.Cells[2] }, Posts = row.Posts });
        return result;
    }
}
