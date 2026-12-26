using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

partial class Viewer
{
    int viewMode; // 0 = visual, 1 = split (chart + table), 2 = table
    int galleryPage;
    HashSet<string> pickedTopics = new HashSet<string>(StringComparer.Ordinal);

    Brush[] SemanticPalette()
    {
        if (s.Dark)
            return new[] { BrushOf("14B8A6"), BrushOf("38BDF8"), BrushOf("FBBF24"), BrushOf("A78BFA"), BrushOf("FB7185"), BrushOf("94A3B8") };
        return new[] { BrushOf("0D9488"), BrushOf("0284C7"), BrushOf("D97706"), BrushOf("7C3AED"), BrushOf("E11D48"), BrushOf("64748B") };
    }

    Border EmptyStateCard(string message, Action resetAction)
    {
        var box = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(24)
        };
        box.Children.Add(new TextBlock
        {
            Text = "暂无匹配数据",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = ink,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 6)
        });
        box.Children.Add(new TextBlock
        {
            Text = message,
            FontSize = 13,
            Foreground = muted,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 12)
        });
        if (resetAction != null)
        {
            var btn = B("清空当前筛选", resetAction, false, true);
            btn.HorizontalAlignment = HorizontalAlignment.Center;
            box.Children.Add(btn);
        }
        return CardSurface(box, 20, 20, 10, 4);
    }

    // Smooth horizontal bar list (zero native ProgressBar, clean rounded vector track + fill)
    UIElement BuildBarListChart(Result data, int maxRows, bool showAuthors, bool showPeak, bool sortByCount)
    {
        var listRows = sortByCount
            ? data.Rows.OrderByDescending(r => r.Posts.Count).ToList()
            : data.Rows.ToList();
        var shown = maxRows > 0 ? listRows.Take(maxRows).ToList() : listRows;
        int peak = Math.Max(1, shown.Select(r => r.Posts.Count).DefaultIfEmpty(1).Max());
        int total = Math.Max(1, scopeRows == null ? 1 : scopeRows.Count);
        var stack = new StackPanel();

        for (int idx = 0; idx < shown.Count; idx++)
        {
            var rec = shown[idx];
            int count = rec.Posts.Count;
            double ratio = (double)count / peak;
            double share = 100.0 * count / total;
            bool isTop = count == peak && count > 0;

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(138) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            if (showAuthors) row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            if (showPeak) row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });

            var nameBlock = new TextBlock
            {
                Text = rec.Cells[0],
                FontSize = 12.5,
                Foreground = isTop ? link : ink,
                FontWeight = isTop ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 10, 0),
                ToolTip = rec.Cells[0]
            };
            Grid.SetColumn(nameBlock, 0);
            row.Children.Add(nameBlock);

            // Proportional track + rounded fill
            var barGrid = new Grid { Height = 10, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.01, ratio), GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, 1.0 - ratio), GridUnitType.Star) });
            var track = new Border { Background = panelAlt, CornerRadius = new CornerRadius(5) };
            Grid.SetColumnSpan(track, 2);
            barGrid.Children.Add(track);
            if (count > 0)
            {
                var fill = new Border
                {
                    Background = isTop ? accent : (s.Dark ? BrushOf("1D7A72") : BrushOf("2DD4BF")),
                    CornerRadius = new CornerRadius(5)
                };
                Grid.SetColumn(fill, 0);
                barGrid.Children.Add(fill);
            }
            Grid.SetColumn(barGrid, 1);
            row.Children.Add(barGrid);

            var numPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            numPanel.Children.Add(new TextBlock
            {
                Text = count.ToString("N0"),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                Foreground = ink,
                Margin = new Thickness(0, 0, 5, 0)
            });
            numPanel.Children.Add(new TextBlock
            {
                Text = share.ToString("0.0") + "%",
                FontSize = 11.5,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                Foreground = muted,
                Width = 42,
                TextAlignment = TextAlignment.Right
            });
            Grid.SetColumn(numPanel, 2);
            row.Children.Add(numPanel);

            int colCursor = 3;
            if (showAuthors)
            {
                string authorCount = rec.Cells.Length > 3 ? rec.Cells[3] + " 达人" : "";
                var ap = Pill(authorCount, muted, panelAlt, 11, false);
                ap.HorizontalAlignment = HorizontalAlignment.Right;
                ap.Margin = new Thickness(6, 0, 0, 0);
                Grid.SetColumn(ap, colCursor++);
                row.Children.Add(ap);
            }
            if (showPeak)
            {
                string peakGmv = rec.Cells.Length > 4 ? rec.Cells[4] : "—";
                var gp = Pill(peakGmv, link, tint, 11, false);
                gp.HorizontalAlignment = HorizontalAlignment.Right;
                gp.Margin = new Thickness(6, 0, 0, 0);
                Grid.SetColumn(gp, colCursor);
                row.Children.Add(gp);
            }

            string tip = rec.Cells[0] + "\n作品数：" + count + " 条（占比 " + share.ToString("0.0") + "%）" +
                         (rec.Cells.Length > 4 ? "\n最高成交：" + rec.Cells[4] : "") + "\n点击查看对应作品";
            stack.Children.Add(InteractiveRow(row, () => Drill(rec.Posts, rec.Cells[0]), tip));
        }

        if (maxRows > 0 && listRows.Count > maxRows)
        {
            stack.Children.Add(new TextBlock
            {
                Text = "显示前 " + maxRows + " 项，共 " + listRows.Count + " 项 · 切换「详细表格」查看全部",
                FontSize = 11.5,
                Foreground = muted,
                Margin = new Thickness(8, 6, 8, 2)
            });
        }
        return stack;
    }

    // Crisp vertical column chart for dates, weeks, months, hours, weekdays, counts
    UIElement BuildColumnChart(Result data, double chartHeight, bool showAllLabels)
    {
        var items = data.Rows;
        if (items.Count == 0) return EmptyStateCard("当前筛选下没有可展示的数据。", ClearScope);

        int peak = Math.Max(1, items.Select(r => r.Posts.Count).DefaultIfEmpty(1).Max());
        int total = Math.Max(1, scopeRows == null ? 1 : scopeRows.Count);
        bool dense = items.Count > 28;
        double barAreaH = Math.Max(110, chartHeight - 44);

        var outer = new Grid();
        outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
        outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Y-axis ticks (max, mid, 0)
        var yAxis = new Grid { Height = barAreaH, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 14, 6, 0) };
        yAxis.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        yAxis.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Func<string, VerticalAlignment, TextBlock> yLbl = (txt, va) => new TextBlock
        {
            Text = txt,
            FontSize = 10.5,
            FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
            Foreground = muted,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = va
        };
        var yTop = yLbl(peak.ToString(), VerticalAlignment.Top); Grid.SetRow(yTop, 0); yAxis.Children.Add(yTop);
        var yMid = yLbl((peak / 2).ToString(), VerticalAlignment.Bottom); Grid.SetRow(yMid, 0); yAxis.Children.Add(yMid);
        var yBot = yLbl("0", VerticalAlignment.Bottom); Grid.SetRow(yBot, 1); yAxis.Children.Add(yBot);
        Grid.SetColumn(yAxis, 0);
        outer.Children.Add(yAxis);

        // Plot container with guide lines + separate clean X-axis tick row (never clips labels!)
        var plotDock = new DockPanel();
        Grid.SetColumn(plotDock, 1);
        outer.Children.Add(plotDock);

        Func<string, string> shortName = raw =>
        {
            if (raw.Length > 6 && raw.Contains("–")) return raw.Substring(0, 2) + ":00";
            if (raw.Length >= 10 && raw[4] == '-') return raw.Substring(5, 5);
            return raw.Length > 7 ? raw.Substring(0, 6) : raw;
        };

        // Clean X-axis labels row
        if (items.Count <= 12)
        {
            var xRow = new UniformGrid { Rows = 1, Margin = new Thickness(0, 6, 0, 0) };
            foreach (var rec in items)
            {
                bool isPk = rec.Posts.Count == peak && rec.Posts.Count > 0;
                xRow.Children.Add(new TextBlock
                {
                    Text = shortName(rec.Cells[0]),
                    FontSize = 11,
                    Foreground = isPk ? link : muted,
                    FontWeight = isPk ? FontWeights.SemiBold : FontWeights.Normal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }
            DockPanel.SetDock(xRow, Dock.Bottom);
            plotDock.Children.Add(xRow);
        }
        else
        {
            var xRow = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            int ticks = Math.Min(5, items.Count);
            for (int t = 0; t < ticks; t++)
            {
                xRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                int idx = ticks == 1 ? 0 : (int)Math.Round(t * (items.Count - 1.0) / (ticks - 1));
                var align = t == 0 ? HorizontalAlignment.Left : t == ticks - 1 ? HorizontalAlignment.Right : HorizontalAlignment.Center;
                var tb = new TextBlock
                {
                    Text = shortName(items[idx].Cells[0]),
                    FontSize = 10.5,
                    FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                    Foreground = muted,
                    HorizontalAlignment = align
                };
                Grid.SetColumn(tb, t);
                xRow.Children.Add(tb);
            }
            DockPanel.SetDock(xRow, Dock.Bottom);
            plotDock.Children.Add(xRow);
        }

        var plotArea = new Grid { Height = barAreaH + 14 };
        plotDock.Children.Add(plotArea);

        var guides = new Grid { Height = barAreaH, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
        guides.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        guides.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        for (int g = 0; g < 2; g++)
        {
            var gl = new Border { BorderBrush = subtleLine, BorderThickness = new Thickness(0, 1, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            Grid.SetRow(gl, g);
            guides.Children.Add(gl);
        }
        var baseLine = new Border { BorderBrush = line, BorderThickness = new Thickness(0, 0, 0, 1), VerticalAlignment = VerticalAlignment.Bottom };
        Grid.SetRow(baseLine, 1);
        guides.Children.Add(baseLine);
        plotArea.Children.Add(guides);

        var barsHost = new UniformGrid { Rows = 1, VerticalAlignment = VerticalAlignment.Bottom, Height = barAreaH + 14 };

        for (int i = 0; i < items.Count; i++)
        {
            var rec = items[i];
            int count = rec.Posts.Count;
            bool isPeak = count == peak && count > 0;
            double h = count == 0 ? 2 : Math.Max(4, (barAreaH - 4) * count / peak);
            double share = 100.0 * count / total;

            var barSlot = new Grid
            {
                Height = barAreaH + 14,
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = Brushes.Transparent,
                Cursor = count > 0 ? Cursors.Hand : Cursors.Arrow,
                ToolTip = rec.Cells[0] + "\n作品数：" + count + " 条（占比 " + share.ToString("0.0") + "%）" +
                          (rec.Cells.Length > 4 ? "\n最高成交：" + rec.Cells[4] : "") +
                          (count > 0 ? "\n点击查看对应作品" : "")
            };
            var barFill = new Border
            {
                Height = h,
                VerticalAlignment = VerticalAlignment.Bottom,
                CornerRadius = new CornerRadius(dense ? 1.5 : 4, dense ? 1.5 : 4, 0, 0),
                Background = count == 0 ? subtleLine : (isPeak ? amber : accent),
                MaxWidth = 34,
                Margin = new Thickness(dense ? 0.5 : 3, 0, dense ? 0.5 : 3, 0)
            };
            barSlot.Children.Add(barFill);

            if (count > 0 && (!dense && items.Count <= 24))
            {
                var valTxt = new TextBlock
                {
                    Text = count.ToString(),
                    FontSize = 10,
                    FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                    FontWeight = isPeak ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = isPeak ? amber : muted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, h + 2)
                };
                barSlot.Children.Add(valTxt);
            }

            if (count > 0)
            {
                Brush normalBrush = isPeak ? amber : accent;
                barSlot.MouseEnter += (o, e) => barFill.Background = isPeak ? amber : accentHover;
                barSlot.MouseLeave += (o, e) => barFill.Background = normalBrush;
                Accessible(barSlot,rec.Cells[0],()=>Drill(rec.Posts,rec.Cells[0]));
                barSlot.MouseLeftButtonUp += (o, e) => { Drill(rec.Posts, rec.Cells[0]); e.Handled = true; };
            }
            barsHost.Children.Add(barSlot);
        }

        plotArea.Children.Add(barsHost);
        return outer;
    }

    // Stacked segmented composition bar + interactive clickable pills
    UIElement BuildSegmentedBar(Result data, string subtitle)
    {
        var palette = SemanticPalette();
        int total = Math.Max(1, data.Rows.Sum(r => r.Posts.Count));
        var wrap = new StackPanel();
        if (!string.IsNullOrEmpty(subtitle))
            wrap.Children.Add(new TextBlock { Text = subtitle, FontSize = 12, Foreground = muted, Margin = new Thickness(0, 0, 0, 8) });

        var segGrid = new Grid { Height = 18, Margin = new Thickness(0, 0, 0, 12) };
        var legend = new WrapPanel();

        var nonZero = data.Rows.Where(r => r.Posts.Count > 0).ToList();
        for (int i = 0; i < nonZero.Count; i++)
        {
            var rec = nonZero[i];
            var color = palette[i % palette.Length];
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(rec.Posts.Count, GridUnitType.Star) });
            var seg = new Border
            {
                Background = color,
                CornerRadius = new CornerRadius(i == 0 ? 6 : 0, i == nonZero.Count - 1 ? 6 : 0, i == nonZero.Count - 1 ? 6 : 0, i == 0 ? 6 : 0),
                Margin = new Thickness(i == 0 ? 0 : 1, 0, 0, 0),
                Cursor = Cursors.Hand,
                ToolTip = rec.Cells[0] + "：" + rec.Posts.Count + " 条（" + (100.0 * rec.Posts.Count / total).ToString("0.0") + "%）\n点击查看作品"
            };
            seg.MouseLeftButtonUp += (o, e) => { Drill(rec.Posts, rec.Cells[0]); e.Handled = true; };
            Grid.SetColumn(seg, i);
            segGrid.Children.Add(seg);

            var pillRow = new StackPanel { Orientation = Orientation.Horizontal };
            pillRow.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = color, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            pillRow.Children.Add(new TextBlock { Text = rec.Cells[0], FontSize = 12.5, Foreground = ink, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            pillRow.Children.Add(new TextBlock { Text = rec.Posts.Count + " 条 · " + (100.0 * rec.Posts.Count / total).ToString("0.0") + "%", FontSize = 12, FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"), Foreground = muted, VerticalAlignment = VerticalAlignment.Center });

            var pillCard = new Border
            {
                Child = pillRow,
                Background = panelAlt,
                BorderBrush = subtleLine,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 8, 8),
                Cursor = Cursors.Hand,
                ToolTip = "点击查看「" + rec.Cells[0] + "」对应的全部作品"
            };
            pillCard.MouseEnter += (o, e) => { pillCard.BorderBrush = accent; pillCard.Background = tint; };
            pillCard.MouseLeave += (o, e) => { pillCard.BorderBrush = subtleLine; pillCard.Background = panelAlt; };
            pillCard.MouseLeftButtonUp += (o, e) => { Drill(rec.Posts, rec.Cells[0]); e.Handled = true; };
            legend.Children.Add(pillCard);
        }

        if (nonZero.Count > 0) wrap.Children.Add(segGrid);
        wrap.Children.Add(legend);
        return wrap;
    }

    // Visual Heatmap Matrix for 交叉分析 & 时间热力图
    UIElement BuildHeatmapVisual(Result data, string rowTitle, string colTitle)
    {
        if (data.Rows.Count == 0 || data.Headers.Length < 2)
            return EmptyStateCard("当前维度暂无交叉统计数据。", ClearScope);

        int maxVal = Math.Max(1, data.Rows.SelectMany(r => r.Drill.Values).Select(v => v.Count).DefaultIfEmpty(1).Max());
        int total = Math.Max(1, scopeRows == null ? 1 : scopeRows.Count);
        int cols = data.Headers.Length - 1;

        var container = new DockPanel();

        // Legend header
        var topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var legend = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        legend.Children.Add(new TextBlock { Text = "密度色阶：少", FontSize = 11.5, Foreground = muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        double[] steps = { 0.0, 0.18, 0.42, 0.72, 1.0 };
        foreach (double st in steps)
        {
            legend.Children.Add(new Border
            {
                Width = 18,
                Height = 12,
                CornerRadius = new CornerRadius(3),
                Margin = new Thickness(1.5, 0, 1.5, 0),
                Background = HeatBrush(st),
                BorderBrush = subtleLine,
                BorderThickness = new Thickness(st == 0 ? 1 : 0)
            });
        }
        legend.Children.Add(new TextBlock { Text = "多（最高 " + maxVal + " 条） · 点击任意色块查看作品", FontSize = 11.5, Foreground = muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
        DockPanel.SetDock(legend, Dock.Right);
        topBar.Children.Add(legend);
        topBar.Children.Add(new TextBlock
        {
            Text = rowTitle + "  ×  " + colTitle,
            FontSize = 14.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = ink,
            VerticalAlignment = VerticalAlignment.Center
        });
        DockPanel.SetDock(topBar, Dock.Top);
        container.Children.Add(topBar);

        var gridPanel = new Grid();
        gridPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(136) });
        for (int c = 0; c < cols; c++)
            gridPanel.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = cols > 10 ? 74 : 84, Width = new GridLength(1, GridUnitType.Star) });
        gridPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });

        // Header row
        gridPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
        var corner = new TextBlock
        {
            Text = rowTitle + " \\ " + colTitle,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = muted,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(6, 0, 6, 0),
            ToolTip = rowTitle + " × " + colTitle
        };
        Grid.SetRow(corner, 0); Grid.SetColumn(corner, 0); gridPanel.Children.Add(corner);

        for (int c = 0; c < cols; c++)
        {
            var ch = new TextBlock
            {
                Text = data.Headers[c + 1],
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ink,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(3, 0, 3, 0),
                ToolTip = data.Headers[c + 1]
            };
            Grid.SetRow(ch, 0); Grid.SetColumn(ch, c + 1); gridPanel.Children.Add(ch);
        }
        var sumHdr = new TextBlock { Text = "行合计", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetRow(sumHdr, 0); Grid.SetColumn(sumHdr, cols + 1); gridPanel.Children.Add(sumHdr);

        // Data rows
        for (int r = 0; r < data.Rows.Count; r++)
        {
            var rec = data.Rows[r];
            gridPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });

            var rowHdr = new Border
            {
                Background = Brushes.Transparent,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 0, 8, 0),
                Margin = new Thickness(0, 1.5, 4, 1.5),
                Cursor = rec.Posts.Count > 0 ? Cursors.Hand : Cursors.Arrow,
                ToolTip = rec.Cells[0] + "（共 " + rec.Posts.Count + " 条）\n点击查看整行作品",
                Child = new TextBlock
                {
                    Text = rec.Cells[0],
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = rec.Posts.Count > 0 ? ink : muted,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            };
            if (rec.Posts.Count > 0)
            {
                rowHdr.MouseEnter += (o, e) => rowHdr.Background = hoverBg;
                rowHdr.MouseLeave += (o, e) => rowHdr.Background = Brushes.Transparent;
                rowHdr.MouseLeftButtonUp += (o, e) => { Drill(rec.Posts, rec.Cells[0]); e.Handled = true; };
            }
            Grid.SetRow(rowHdr, r + 1); Grid.SetColumn(rowHdr, 0); gridPanel.Children.Add(rowHdr);

            for (int c = 0; c < cols; c++)
            {
                int colIdx = c + 1;
                List<Post> cellPosts;
                int val = rec.Drill.TryGetValue(colIdx, out cellPosts) ? cellPosts.Count : 0;
                double norm = val == 0 ? 0 : Math.Sqrt((double)val / maxVal);
                Brush cellBg = HeatBrush(norm);
                Brush cellFg = val == 0 ? muted : (norm >= 0.48 ? Brushes.White : ink);

                var tile = new Border
                {
                    Background = cellBg,
                    BorderBrush = val == 0 ? subtleLine : Brushes.Transparent,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Margin = new Thickness(2),
                    Cursor = val > 0 ? Cursors.Hand : Cursors.Arrow,
                    ToolTip = val > 0
                        ? rec.Cells[0] + "  ×  " + data.Headers[colIdx] + "\n作品数：" + val + " 条（占 " + Percent(val,total) + "）\n点击查看对应作品"
                        : rec.Cells[0] + "  ×  " + data.Headers[colIdx] + "：0 条",
                    Child = new TextBlock
                    {
                        Text = val == 0 ? "·" : val.ToString(),
                        FontSize = val == 0 ? 14 : 12.5,
                        FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                        FontWeight = norm >= 0.48 ? FontWeights.SemiBold : FontWeights.Normal,
                        Foreground = cellFg,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Opacity = val == 0 ? 0.45 : 1.0
                    }
                };
                if (val > 0)
                {
                    Accessible(tile,tile.ToolTip.ToString(),()=>OpenCell(rec,colIdx));
                    tile.MouseEnter += (o, e) => tile.BorderBrush = amber;
                    tile.MouseLeave += (o, e) => tile.BorderBrush = Brushes.Transparent;
                    tile.MouseLeftButtonUp += (o, e) => { OpenCell(rec, colIdx); e.Handled = true; };
                }
                Grid.SetRow(tile, r + 1); Grid.SetColumn(tile, c + 1); gridPanel.Children.Add(tile);
            }

            var rowTotal = new TextBlock
            {
                Text = rec.Posts.Count.ToString(),
                FontSize = 12,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                FontWeight = FontWeights.SemiBold,
                Foreground = rec.Posts.Count > 0 ? link : muted,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(rowTotal, r + 1); Grid.SetColumn(rowTotal, cols + 1); gridPanel.Children.Add(rowTotal);
        }

        // Column totals footer row
        gridPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(32) });
        var footLbl = new TextBlock { Text = "列合计", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        Grid.SetRow(footLbl, data.Rows.Count + 1); Grid.SetColumn(footLbl, 0); gridPanel.Children.Add(footLbl);
        for (int c = 0; c < cols; c++)
        {
            int colIdx = c + 1;
            int colSum = data.Rows.Sum(r => r.Drill.ContainsKey(colIdx) ? r.Drill[colIdx].Count : 0);
            var ct = new TextBlock { Text = colSum.ToString(), FontSize = 11.5, FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"), FontWeight = FontWeights.SemiBold, Foreground = muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(ct, data.Rows.Count + 1); Grid.SetColumn(ct, c + 1); gridPanel.Children.Add(ct);
        }
        var grand = new TextBlock { Text = total.ToString(), FontSize = 12, FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"), FontWeight = FontWeights.Bold, Foreground = link, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetRow(grand, data.Rows.Count + 1); Grid.SetColumn(grand, cols + 1); gridPanel.Children.Add(grand);

        var scrollBox = new ScrollViewer
        {
            Content = gridPanel,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        container.Children.Add(scrollBox);
        return CardSurface(container, 14, 12, 10, 2);
    }

    Brush HeatBrush(double norm)
    {
        if (norm <= 0) return panelAlt;
        if (s.Dark)
        {
            if (norm < 0.25) return BrushOf("133836");
            if (norm < 0.48) return BrushOf("115E59");
            if (norm < 0.72) return BrushOf("0F766E");
            if (norm < 0.90) return BrushOf("0D9488");
            return BrushOf("14B8A6");
        }
        if (norm < 0.25) return BrushOf("CCFBF1");
        if (norm < 0.48) return BrushOf("99F6E4");
        if (norm < 0.72) return BrushOf("2DD4BF");
        if (norm < 0.90) return BrushOf("0D9488");
        return BrushOf("0F766E");
    }

    // Visual Author Leaderboard Gallery with real cover thumbnails!
    UIElement BuildAuthorGallery(Result data, Result freqData)
    {
        if (data.Rows.Count == 0) return EmptyStateCard("当前筛选下没有符合条件的达人。", ClearScope);

        var pageStack = new StackPanel { Margin = new Thickness(0, 0, 4, 12) };

        // Top card: repeat frequency visual bar
        if (freqData != null && freqData.Rows.Count > 0)
        {
            var freqInner = new StackPanel();
            freqInner.Children.Add(new TextBlock { Text = "达人上榜频次分布", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = ink, Margin = new Thickness(0, 0, 0, 8) });
            freqInner.Children.Add(BuildSegmentedBar(freqData, "按同一达人在当前范围内的上榜次数统计 · 点击任意分组直接查看作品"));
            pageStack.Children.Add(CardSurface(freqInner, 14, 12, 10, 4));
        }

        const int pageSize = 20;
        int totalPages = Math.Max(1, (data.Rows.Count + pageSize - 1) / pageSize);
        galleryPage = Math.Max(0, Math.Min(totalPages - 1, galleryPage));
        int maxCount = Math.Max(1, data.Rows.Select(r => r.Posts.Count).DefaultIfEmpty(1).Max());

        var slice = data.Rows.Skip(galleryPage * pageSize).Take(pageSize).ToList();
        for (int i = 0; i < slice.Count; i++)
        {
            int rank = galleryPage * pageSize + i + 1;
            var rec = slice[i];
            string nick = rec.Cells[0];
            int count = rec.Posts.Count;
            string bestRank = rec.Cells.Length > 3 ? rec.Cells[3] : "—";
            string peakGmv = rec.Cells.Length > 4 ? rec.Cells[4] : "—";
            string imgCnt = rec.Cells.Length > 6 ? rec.Cells[6] : "0";
            string vidCnt = rec.Cells.Length > 7 ? rec.Cells[7] : "0";
            string avgImg = rec.Cells.Length > 8 ? rec.Cells[8] : "—";
            string firstDay = rec.Cells.Length > 9 ? rec.Cells[9] : "—";
            string lastDay = rec.Cells.Length > 10 ? rec.Cells[10] : "—";
            string acct = rec.Cells.Length > 11 ? rec.Cells[11] : "";

            var cardGrid = new Grid();
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(225) });
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(168) });

            // 1. Rank badge
            bool isMedal = rank <= 3;
            var medal = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(17),
                Background = isMedal ? amberTint : panelAlt,
                BorderBrush = isMedal ? amber : subtleLine,
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "#" + rank,
                    FontSize = 12.5,
                    FontWeight = FontWeights.Bold,
                    FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                    Foreground = isMedal ? amber : muted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            Grid.SetColumn(medal, 0);
            cardGrid.Children.Add(medal);

            // 2. Author Identity
            var idPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 12, 0) };
            idPanel.Children.Add(new TextBlock
            {
                Text = nick,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ink,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = nick
            });
            idPanel.Children.Add(new TextBlock
            {
                Text = (string.IsNullOrEmpty(acct) ? "无账号信息" : "抖音号 " + acct),
                FontSize = 11.5,
                Foreground = muted,
                Margin = new Thickness(0, 3, 0, 2),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            idPanel.Children.Add(new TextBlock
            {
                Text = firstDay == "—" ? "发布日期未知" : (firstDay == lastDay ? firstDay : firstDay + " ~ " + lastDay),
                FontSize = 11,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                Foreground = muted
            });
            Grid.SetColumn(idPanel, 1);
            cardGrid.Children.Add(idPanel);

            // 3. Key Metrics & Visual Bar
            var metricPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 14, 0) };
            var topLine = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            topLine.Children.Add(Pill("上榜 " + count + " 次", link, tint, 12, true));
            topLine.Children.Add(Pill("最佳 #" + bestRank, amber, amberTint, 11.5, true));
            topLine.Children.Add(Pill("最高 " + peakGmv, ink, panelAlt, 11.5, true));
            metricPanel.Children.Add(topLine);

            // Proportional count bar
            double ratio = (double)count / maxCount;
            var barGrid = new Grid { Height = 7, Margin = new Thickness(0, 0, 0, 6) };
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.02, ratio), GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, 1.0 - ratio), GridUnitType.Star) });
            var track = new Border { Background = panelAlt, CornerRadius = new CornerRadius(3.5) };
            Grid.SetColumnSpan(track, 2); barGrid.Children.Add(track);
            var fill = new Border { Background = accent, CornerRadius = new CornerRadius(3.5) };
            Grid.SetColumn(fill, 0); barGrid.Children.Add(fill);
            metricPanel.Children.Add(barGrid);

            metricPanel.Children.Add(new TextBlock
            {
                Text = "图文 " + imgCnt + "  ·  视频 " + vidCnt + (avgImg != "—" ? "  ·  平均 " + avgImg + " 图" : ""),
                FontSize = 11.5,
                Foreground = muted
            });
            Grid.SetColumn(metricPanel, 2);
            cardGrid.Children.Add(metricPanel);

            // 4. Miniature Cover Preview Strip (up to 4 real covers from our fast cache!)
            var thumbs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 12, 0) };
            var samplePosts = rec.Posts.Where(p => p.Images.Count > 0).Take(4).ToList();
            foreach (var post in samplePosts)
            {
                var pItem = post;
                var img = Thumb(pItem.Images[0], 62);
                img.Width = 46;
                img.Stretch = Stretch.UniformToFill;
                var frame = new Border
                {
                    Width = 46,
                    Height = 62,
                    CornerRadius = new CornerRadius(6),
                    ClipToBounds = true,
                    Background = bg,
                    BorderBrush = subtleLine,
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(3, 0, 3, 0),
                    Cursor = Cursors.Hand,
                    ToolTip = "排名 #" + pItem.Get("排名") + " · 成交 " + pItem.Get("成交金额") + "\n点击查看该达人作品",
                    Child = img
                };
                frame.MouseEnter += (o, e) => frame.BorderBrush = accent;
                frame.MouseLeave += (o, e) => frame.BorderBrush = subtleLine;
                frame.MouseLeftButtonUp += (o, e) => { Drill(rec.Posts, nick); e.Handled = true; };
                thumbs.Children.Add(frame);
            }
            if (samplePosts.Count == 0)
                thumbs.Children.Add(new TextBlock { Text = "无本地预览图", FontSize = 11.5, Foreground = muted });
            Grid.SetColumn(thumbs, 3);
            cardGrid.Children.Add(thumbs);

            // 5. Actions
            var actPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var btnWorks = B("查看作品", () => Drill(rec.Posts, nick), false, true);
            btnWorks.Padding = new Thickness(10, 6, 10, 6);
            var btnFocus = B("专注分析", () => FocusRows(rec.Posts, "达人：" + nick));
            btnFocus.Padding = new Thickness(10, 6, 10, 6);
            actPanel.Children.Add(btnWorks);
            actPanel.Children.Add(btnFocus);
            Grid.SetColumn(actPanel, 4);
            cardGrid.Children.Add(actPanel);

            var card = CardSurface(cardGrid, 14, 10, 10, 4);
            card.MouseEnter += (o, e) => card.BorderBrush = accent;
            card.MouseLeave += (o, e) => card.BorderBrush = cardBorder;
            pageStack.Children.Add(card);
        }

        if (totalPages > 1)
        {
            var pager = Row(
                B("‹ 上一页", () => { galleryPage = Math.Max(0, galleryPage - 1); RenderCurrentView(); }),
                T("第 " + (galleryPage + 1) + " / " + totalPages + " 页 · 共 " + data.Rows.Count + " 位达人", 12.5, muted),
                B("下一页 ›", () => { galleryPage = Math.Min(totalPages - 1, galleryPage + 1); RenderCurrentView(); })
            );
            pager.HorizontalAlignment = HorizontalAlignment.Center;
            pager.Margin = new Thickness(0, 8, 0, 4);
            pageStack.Children.Add(pager);
        }

        return new ScrollViewer { Content = pageStack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    // Visual Topic Cloud + Comparison / Pair Pills
    UIElement BuildTopicVisual(Result data)
    {
        if (data.Rows.Count == 0) return EmptyStateCard("当前筛选下没有匹配的话题。", ClearScope);

        if (dim == "话题数量")
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock { Text = "单条作品携带话题数量分布", FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = ink, Margin = new Thickness(0, 0, 0, 10) });
            stack.Children.Add(BuildColumnChart(data, 260, true));
            return CardSurface(stack, 16, 14, 10, 4);
        }

        var rootStack = new StackPanel { Margin = new Thickness(0, 0, 4, 12) };

        if (dim == "话题排行")
        {
            // Card 1: Weighted Tag Cloud with quick pick & copy
            var cloudWrap = new DockPanel();
            var cloudHdr = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var copyBar = new StackPanel { Orientation = Orientation.Horizontal };
            if (pickedTopics.Count > 0)
            {
                copyBar.Children.Add(B("复制已选话题 (" + pickedTopics.Count + ")", () =>
                {
                    try { Clipboard.SetText(string.Join(" ", pickedTopics)); stateLabel.Text = "已复制 " + pickedTopics.Count + " 个话题"; }
                    catch (Exception ex) { MessageBox.Show(ex.Message); }
                }, true));
                copyBar.Children.Add(B("清除已选", () => { pickedTopics.Clear(); RenderCurrentView(); }));
            }
            DockPanel.SetDock(copyBar, Dock.Right);
            cloudHdr.Children.Add(copyBar);
            var hLeft = new StackPanel();
            hLeft.Children.Add(new TextBlock { Text = "热门话题权重云（TOP 40）", FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = ink });
            hLeft.Children.Add(new TextBlock { Text = "字号与深浅代表出现频率 · 单击选中待复制，双击直接查看对应作品", FontSize = 11.5, Foreground = muted, Margin = new Thickness(0, 2, 0, 0) });
            cloudHdr.Children.Add(hLeft);
            DockPanel.SetDock(cloudHdr, Dock.Top);
            cloudWrap.Children.Add(cloudHdr);

            var cloud = new WrapPanel();
            var top40 = data.Rows.Take(40).ToList();
            int peak = Math.Max(1, top40.Select(r => r.Posts.Count).DefaultIfEmpty(1).Max());
            int minC = top40.Select(r => r.Posts.Count).DefaultIfEmpty(1).Min();

            foreach (var rec in top40)
            {
                var item = rec;
                string tag = item.Cells[0];
                double norm = peak == minC ? 1.0 : (double)(item.Posts.Count - minC) / (peak - minC);
                double fSize = 12 + norm * 6.5;
                bool picked = pickedTopics.Contains(tag);

                var tagRow = new StackPanel { Orientation = Orientation.Horizontal };
                tagRow.Children.Add(new TextBlock
                {
                    Text = tag,
                    FontSize = fSize,
                    FontWeight = norm >= 0.45 || picked ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = picked ? Brushes.White : (norm >= 0.4 ? link : ink),
                    VerticalAlignment = VerticalAlignment.Center
                });
                tagRow.Children.Add(new TextBlock
                {
                    Text = " " + item.Posts.Count,
                    FontSize = Math.Max(11, fSize - 2),
                    FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                    Foreground = picked ? Brushes.White : muted,
                    Opacity = picked ? 0.9 : 0.85,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(3, 0, 0, 0)
                });

                var pill = new Border
                {
                    Child = tagRow,
                    Background = picked ? accent : (norm >= 0.55 ? tint : panelAlt),
                    BorderBrush = picked ? accent : (norm >= 0.55 ? (s.Dark ? BrushOf("1D5C57") : BrushOf("99F6E4")) : subtleLine),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(16),
                    Padding = new Thickness(11, 5, 11, 5),
                    Margin = new Thickness(0, 0, 7, 7),
                    Cursor = Cursors.Hand,
                    ToolTip = tag + "\n出现次数：" + item.Posts.Count + " 次（覆盖率 " + item.Cells[2] + "）\n使用达人：" + item.Cells[3] + " 位 · 最高成交 " + item.Cells[4] + "\n单击选中复制 · 双击查看作品"
                };
                Accessible(pill,tag,()=>Drill(item.Posts,tag));
                pill.MouseLeftButtonDown += (o, e) =>
                {
                    if (e.ClickCount >= 2) { Drill(item.Posts, tag); e.Handled = true; return; }
                    if (pickedTopics.Contains(tag)) pickedTopics.Remove(tag); else pickedTopics.Add(tag);
                    RenderCurrentView();
                    e.Handled = true;
                };
                cloud.Children.Add(pill);
            }
            cloudWrap.Children.Add(cloud);
            rootStack.Children.Add(CardSurface(cloudWrap, 16, 14, 10, 4));

            // Card 2: Top 20 Dual-metric comparison (frequency + creator breadth)
            var barCard = new StackPanel();
            barCard.Children.Add(new TextBlock { Text = "高频话题深度对比（出现次数 · 使用达人数 · 最高成交）", FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = ink, Margin = new Thickness(0, 0, 0, 4) });
            barCard.Children.Add(new TextBlock { Text = "同时对比出现次数与独立达人数，快速区分大众爆款话题与单达人自用话题", FontSize = 11.5, Foreground = muted, Margin = new Thickness(0, 0, 0, 10) });
            barCard.Children.Add(BuildBarListChart(data, 20, true, true, false));
            rootStack.Children.Add(CardSurface(barCard, 16, 14, 10, 4));
        }
        else
        {
            // 双话题 / 三话题 connected pill cards
            const int pageSize = 25;
            int totalPages = Math.Max(1, (data.Rows.Count + pageSize - 1) / pageSize);
            galleryPage = Math.Max(0, Math.Min(totalPages - 1, galleryPage));
            int peak = Math.Max(1, data.Rows.Select(r => r.Posts.Count).DefaultIfEmpty(1).Max());

            var comboCard = new StackPanel();
            comboCard.Children.Add(new TextBlock { Text = dim + "共现组合排行（共 " + data.Rows.Count + " 组）", FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = ink, Margin = new Thickness(0, 0, 0, 10) });

            foreach (var rec in data.Rows.Skip(galleryPage * pageSize).Take(pageSize))
            {
                var item = rec;
                var rowGrid = new Grid();
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(108) });

                var pills = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
                var parts = item.Cells[0].Split(new[] { " + " }, StringSplitOptions.RemoveEmptyEntries);
                for (int p = 0; p < parts.Length; p++)
                {
                    if (p > 0) pills.Children.Add(new TextBlock { Text = "+", FontSize = 12, Foreground = muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0) });
                    pills.Children.Add(Pill(parts[p], link, tint, 12, true));
                }
                Grid.SetColumn(pills, 0); rowGrid.Children.Add(pills);

                double ratio = (double)item.Posts.Count / peak;
                var barGrid = new Grid { Height = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 12, 0) };
                barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.02, ratio), GridUnitType.Star) });
                barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, 1.0 - ratio), GridUnitType.Star) });
                var tr = new Border { Background = panelAlt, CornerRadius = new CornerRadius(4) }; Grid.SetColumnSpan(tr, 2); barGrid.Children.Add(tr);
                var fl = new Border { Background = accent, CornerRadius = new CornerRadius(4) }; Grid.SetColumn(fl, 0); barGrid.Children.Add(fl);
                Grid.SetColumn(barGrid, 1); rowGrid.Children.Add(barGrid);

                var stats = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                stats.Children.Add(new TextBlock { Text = item.Posts.Count + " 次", FontSize = 12.5, FontWeight = FontWeights.SemiBold, FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"), Foreground = ink, Margin = new Thickness(0, 0, 8, 0) });
                stats.Children.Add(Pill(item.Cells[3] + " 达人", muted, panelAlt, 11, false));
                Grid.SetColumn(stats, 2); rowGrid.Children.Add(stats);

                var gmvPill = Pill(item.Cells[4], link, tint, 11, false);
                gmvPill.HorizontalAlignment = HorizontalAlignment.Right;
                Grid.SetColumn(gmvPill, 3); rowGrid.Children.Add(gmvPill);

                comboCard.Children.Add(InteractiveRow(rowGrid, () => Drill(item.Posts, item.Cells[0]), item.Cells[0] + "\n共同出现 " + item.Posts.Count + " 次 · 点击查看作品"));
            }

            if (totalPages > 1)
            {
                var pager = Row(
                    B("‹ 上一页", () => { galleryPage = Math.Max(0, galleryPage - 1); RenderCurrentView(); }),
                    T("第 " + (galleryPage + 1) + " / " + totalPages + " 页", 12.5, muted),
                    B("下一页 ›", () => { galleryPage = Math.Min(totalPages - 1, galleryPage + 1); RenderCurrentView(); })
                );
                pager.HorizontalAlignment = HorizontalAlignment.Center;
                pager.Margin = new Thickness(0, 10, 0, 0);
                comboCard.Children.Add(pager);
            }
            rootStack.Children.Add(CardSurface(comboCard, 16, 14, 10, 4));
        }

        return new ScrollViewer { Content = rootStack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    // Build visual chart for any single dimension in 数据分析
    UIElement BuildDimensionVisual(Result data, string dimension, double chartHeight)
    {
        if (data.Rows.Count == 0) return EmptyStateCard("当前筛选条件下没有数据。", ClearScope);

        if (dimension == "时间热力图")
            return BuildHeatmapVisual(data, "发布时间段", "星期");

        if (dimension == "作品类型" || dimension == "上榜频次")
        {
            var inner = new StackPanel();
            inner.Children.Add(new TextBlock { Text = dimension + "构成占比", FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = ink, Margin = new Thickness(0, 0, 0, 10) });
            inner.Children.Add(BuildSegmentedBar(data, "点击任意色块或标签直接查看对应作品"));
            return CardSurface(inner, 16, 14, 10, 2);
        }

        bool vertical = dimension == "发布日期" || dimension == "发布周" || dimension == "发布月" || dimension == "发布时间段" || dimension == "星期" || dimension == "话题数量" || dimension == "图片数量";
        var cardStack = new DockPanel();
        var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        hdr.Children.Add(new TextBlock
        {
            Text = dimension + "分布图",
            FontSize = 14.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = ink,
            VerticalAlignment = VerticalAlignment.Center
        });
        var hint = new TextBlock
        {
            Text = "点击任意柱体或条形查看对应作品",
            FontSize = 11.5,
            Foreground = muted,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(hint, Dock.Right);
        hdr.Children.Insert(0, hint);
        DockPanel.SetDock(hdr, Dock.Top);
        cardStack.Children.Add(hdr);

        if (vertical)
        {
            cardStack.Children.Add(BuildColumnChart(data, chartHeight, data.Rows.Count <= 12));
        }
        else
        {
            var barList = BuildBarListChart(data, 0, true, true, false);
            cardStack.Children.Add(new ScrollViewer
            {
                Content = barList,
                MaxHeight = chartHeight,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            });
        }
        return CardSurface(cardStack, 16, 12, 10, 2);
    }
}
