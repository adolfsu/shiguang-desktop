using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.ComponentModel;
using System.Globalization;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

partial class Viewer
{
    DataGrid grid;
    WrapPanel batch;
    Button chosen, copyWords, selectedExport, focusSelection;
    List<Record> visibleRows;

    void BatchTools()
    {
        selectionText = T("已选 0 行", 12.5, muted);
        chosen = B("查看所选作品", () => Drill(SelectedPosts(), "所选分组"), true);
        selectedExport = B("导出所选", () => WriteReport(Selected()));
        focusSelection = B("仅分析所选", () => FocusRows(SelectedPosts(), "所选分组"), false, true);
        copyWords = B("复制所选话题", CopyTopics, false, true);

        var btnAll = B("全选", () => grid.SelectAll());
        var btnInv = B("反选", () =>
        {
            var left = visibleRows.Except(Selected()).ToList();
            grid.UnselectAll();
            foreach (var row in left) grid.SelectedItems.Add(row);
        });
        btnAll.Padding = btnInv.Padding = new Thickness(9, 4.5, 9, 4.5);
        btnAll.FontSize = btnInv.FontSize = 12;
        chosen.Padding = selectedExport.Padding = focusSelection.Padding = copyWords.Padding = new Thickness(10, 5, 10, 5);
        chosen.FontSize = selectedExport.FontSize = focusSelection.FontSize = copyWords.FontSize = 12;

        batch = Flow(btnAll, btnInv, selectionText, chosen, focusSelection, selectedExport, copyWords);
        var batchBar = new Border
        {
            Child = batch,
            Background = panelAlt,
            BorderBrush = subtleLine,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(10, 6, 10, 6)
        };
        DockIt(tablePanel, batchBar, Dock.Bottom);
    }

    List<Record> Selected() { return grid == null ? new List<Record>() : grid.SelectedItems.Cast<Record>().ToList(); }
    List<Post> SelectedPosts() { return Selected().SelectMany(r => r.Posts).Distinct().ToList(); }

    void OnSelection()
    {
        int count = grid == null ? 0 : grid.SelectedItems.Count;
        selectionText.Text = count > 0 ? "已选 " + count + " 行" : "勾选或按 Ctrl/Shift 多选行以批量操作";
        selectionText.Foreground = count > 0 ? link : muted;
        chosen.Visibility = focusSelection.Visibility = selectedExport.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        copyWords.Visibility = count > 0 && section == 3 && dim != "话题数量" ? Visibility.Visible : Visibility.Collapsed;
    }

    void CopyTopics()
    {
        try
        {
            var terms = Selected().SelectMany(r => r.Cells[0].Split(new[] { " + ", "、", " ＋ " }, StringSplitOptions.RemoveEmptyEntries))
                .Select(x => "#" + x.Trim().TrimStart('#')).Distinct().ToArray();
            Clipboard.SetText(string.Join(" ", terms));
            selectionText.Text = "已复制 " + terms.Length + " 个话题";
        }
        catch (Exception e) { MessageBox.Show(e.Message); }
    }

    static Trigger When(DependencyProperty key, object value, DependencyProperty prop, object val)
    {
        var t = new Trigger { Property = key, Value = value };
        t.Setters.Add(new Setter(prop, val));
        return t;
    }

    class Heat : IValueConverter
    {
        public double max;
        public bool dark;
        public object Convert(object value, Type type, object param, CultureInfo culture)
        {
            double n;
            if (!double.TryParse(value as string, out n) || n <= 0) return Brushes.Transparent;
            var brush = new SolidColorBrush(Color.FromArgb((byte)(22 + Math.Min(1, Math.Sqrt(n / max)) * (dark ? 96 : 70)), 13, 148, 136));
            brush.Freeze();
            return brush;
        }
        public object ConvertBack(object value, Type type, object param, CultureInfo culture) { return Binding.DoNothing; }
    }

    class WidthRatio : IValueConverter
    {
        public double max;
        public double maxWidth;
        public object Convert(object value, Type type, object param, CultureInfo culture)
        {
            double n;
            if (!double.TryParse(value as string, out n) || n <= 0 || max <= 0) return 0.0;
            return Math.Max(4.0, Math.Min(maxWidth, maxWidth * n / max));
        }
        public object ConvertBack(object value, Type type, object param, CultureInfo culture) { return Binding.DoNothing; }
    }

    bool Matrix() { return section == 4 || dim == "时间热力图"; }

    void MakeTable()
    {
        bool cross = Matrix();
        grid = new DataGrid
        {
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            IsReadOnly = true,
            EnableRowVirtualization = true,
            EnableColumnVirtualization = true,
            CanUserReorderColumns = false,
            SelectionMode = DataGridSelectionMode.Extended,
            SelectionUnit = DataGridSelectionUnit.FullRow,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            RowHeight = compact ? 32 : 42,
            ColumnHeaderHeight = 40,
            BorderThickness = new Thickness(0),
            Background = paper,
            RowBackground = paper,
            Foreground = ink,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            HorizontalGridLinesBrush = subtleLine,
            FontSize = 13,
            MinColumnWidth = 68
        };
        VirtualizingPanel.SetVirtualizationMode(grid, VirtualizationMode.Recycling);
        ScrollViewer.SetCanContentScroll(grid, true);

        var rs = new Style(typeof(DataGridRow));
        rs.Setters.Add(new Setter(Control.ForegroundProperty, ink));
        rs.Setters.Add(new Setter(Control.BackgroundProperty, paper));
        rs.Triggers.Add(When(IsMouseOverProperty, true, Control.BackgroundProperty, hoverBg));
        rs.Triggers.Add(When(DataGridRow.IsSelectedProperty, true, Control.BackgroundProperty, tint));
        rs.Triggers.Add(When(DataGridRow.IsSelectedProperty, true, Control.FontWeightProperty, FontWeights.SemiBold));
        grid.RowStyle = rs;

        var cs = new Style(typeof(DataGridCell));
        cs.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        cs.Setters.Add(new Setter(Control.ForegroundProperty, ink));
        cs.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent));
        cs.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        cs.Triggers.Add(When(IsKeyboardFocusWithinProperty, true, Control.BorderBrushProperty, accent));
        grid.CellStyle = cs;

        var peak = last.Rows.SelectMany(r => r.Drill.Values).Select(v => v.Count).DefaultIfEmpty(1).Max();
        var heat = new Heat { max = Math.Max(1, peak), dark = s.Dark };
        int rowMaxCount = Math.Max(1, last.Rows.Select(r => r.Posts.Count).DefaultIfEmpty(1).Max());

        for (int i = 0; i < last.Headers.Length; i++)
        {
            string header = last.Headers[i], path = "Cells[" + i + "]";
            bool numeric = i > 0 && !Regex.IsMatch(header, "昵称|账号|日期|首次|最近|最早|最晚|时间|话题名");

            if (!cross && i == 1)
            {
                // Visual inline bar + right-aligned tabular number for count column!
                var cellGrid = new FrameworkElementFactory(typeof(Grid));
                cellGrid.SetValue(FrameworkElement.MarginProperty, new Thickness(10, 0, 10, 0));

                var barTrack = new FrameworkElementFactory(typeof(Border));
                barTrack.SetValue(Border.HeightProperty, 6.0);
                barTrack.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
                barTrack.SetValue(Border.BackgroundProperty, panelAlt);
                barTrack.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
                barTrack.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                barTrack.SetValue(FrameworkElement.WidthProperty, 62.0);
                cellGrid.AppendChild(barTrack);

                var barFill = new FrameworkElementFactory(typeof(Border));
                barFill.SetValue(Border.HeightProperty, 6.0);
                barFill.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
                barFill.SetValue(Border.BackgroundProperty, accent);
                barFill.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
                barFill.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                barFill.SetBinding(FrameworkElement.WidthProperty, new Binding(path) { Converter = new WidthRatio { max = rowMaxCount, maxWidth = 62.0 } });
                cellGrid.AppendChild(barFill);

                var numText = new FrameworkElementFactory(typeof(TextBlock));
                numText.SetBinding(TextBlock.TextProperty, new Binding(path));
                numText.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Consolas, Microsoft YaHei UI"));
                numText.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
                numText.SetValue(TextBlock.ForegroundProperty, ink);
                numText.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
                numText.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                cellGrid.AppendChild(numText);

                grid.Columns.Add(new DataGridTemplateColumn
                {
                    Header = header,
                    SortMemberPath = i.ToString(),
                    CanUserSort = true,
                    CellTemplate = new DataTemplate { VisualTree = cellGrid },
                    Width = new DataGridLength(136),
                    MinWidth = 118
                });
                continue;
            }

            var st = new Style(typeof(TextBlock));
            st.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            st.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center));
            st.Setters.Add(new Setter(TextBlock.PaddingProperty, new Thickness(12, 4, 12, 4)));
            st.Setters.Add(new Setter(TextBlock.ToolTipProperty, new Binding(path)));
            st.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, numeric ? TextAlignment.Right : TextAlignment.Left));
            if (numeric) st.Setters.Add(new Setter(TextBlock.FontFamilyProperty, new FontFamily("Consolas, Microsoft YaHei UI")));
            if (i == 0)
            {
                st.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.SemiBold));
                st.Setters.Add(new Setter(TextBlock.ForegroundProperty, link));
            }
            if (cross && i > 0)
            {
                st.Setters.Add(new Setter(TextBlock.BackgroundProperty, new Binding(path) { Converter = heat }));
                st.Setters.Add(new Setter(TextBlock.CursorProperty, Cursors.Hand));
            }

            double width = i == 0 ? (section == 3 ? 245 : 185) : Math.Max(104, Math.Min(235, header.Length * 15 + 42));
            if (!cross && Regex.IsMatch(header, "账号|日期|金额|成交|最早|最近|最晚|时间")) width = Math.Max(width, 155);

            var col = new DataGridTextColumn
            {
                Header = header,
                Binding = new Binding(path) { Mode = BindingMode.OneWay },
                SortMemberPath = i.ToString(),
                CanUserSort = true,
                ElementStyle = st,
                Width = new DataGridLength(width),
                MinWidth = i == 0 ? 140 : 80
            };
            grid.Columns.Add(col);

            if (i == 0)
            {
                var action = new FrameworkElementFactory(typeof(Button));
                action.SetValue(Button.ContentProperty, "查看作品");
                action.SetValue(Button.ToolTipProperty, "查看本行对应的作品");
                action.SetValue(Button.ForegroundProperty, link);
                action.SetValue(Button.BackgroundProperty, tint);
                action.SetValue(Button.PaddingProperty, new Thickness(10, 3.5, 10, 3.5));
                action.SetValue(Button.MarginProperty, new Thickness(6, 0, 6, 0));
                action.SetValue(Button.FontSizeProperty, 12.0);
                action.SetValue(Button.BorderThicknessProperty, new Thickness(0));
                action.SetValue(Button.CursorProperty, Cursors.Hand);
                var tpl = new FrameworkElementFactory(typeof(Border));
                tpl.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
                tpl.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
                var cp = new FrameworkElementFactory(typeof(ContentPresenter));
                cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                cp.SetBinding(FrameworkElement.MarginProperty, new Binding("Padding") { RelativeSource = RelativeSource.TemplatedParent });
                tpl.AppendChild(cp);
                action.SetValue(Control.TemplateProperty, new ControlTemplate(typeof(Button)) { VisualTree = tpl });
                action.AddHandler(Button.ClickEvent, new RoutedEventHandler((o, e) =>
                {
                    var rec = (Record)((Button)o).DataContext;
                    Drill(rec.Posts, rec.Cells[0]);
                }));
                grid.Columns.Add(new DataGridTemplateColumn
                {
                    Header = "操作",
                    CellTemplate = new DataTemplate { VisualTree = action },
                    Width = 96,
                    CanUserSort = false
                });
            }
        }

        if (!cross && grid.Columns.Count > 2) grid.Columns[0].Width = new DataGridLength(1, DataGridLengthUnitType.Star);
        grid.Columns[0].MinWidth = section == 3 ? 225 : 175;
        grid.FrozenColumnCount = Math.Min(2, grid.Columns.Count);
        grid.SelectionChanged += (o, e) => { if (o == grid) OnSelection(); };
        grid.Sorting += SortTable;
        grid.PreviewMouseLeftButtonUp += (o, e) =>
        {
            if (!cross) return;
            var c = ParentOf<DataGridCell>(e.OriginalSource as DependencyObject);
            if (c != null && c.Column.DisplayIndex >= 2)
            {
                OpenCell(c.DataContext as Record, c.Column.DisplayIndex - 1);
                e.Handled = true;
            }
        };
        grid.PreviewKeyDown += (o, e) =>
        {
            if (e.Key == Key.Enter && grid.CurrentCell.Column != null)
            {
                OpenCell(grid.CurrentCell.Item as Record, Math.Max(0, grid.CurrentCell.Column.DisplayIndex - 1));
                e.Handled = true;
            }
        };
        grid.MouseDoubleClick += (o, e) =>
        {
            if (cross) return;
            var row = ParentOf<DataGridRow>(e.OriginalSource as DependencyObject);
            if (row != null) OpenCell(row.Item as Record, 0);
        };
        OnSelection();
        FilterTable();
    }

    static U ParentOf<U>(DependencyObject x) where U : DependencyObject
    {
        while (x != null && !(x is U)) x = x is Visual ? VisualTreeHelper.GetParent(x) : LogicalTreeHelper.GetParent(x);
        return x as U;
    }

    void OpenCell(Record rec, int col)
    {
        if (rec == null) return;
        if (col > 0 && Matrix())
        {
            List<Post> group;
            if (rec.Drill.TryGetValue(col, out group) && group.Count > 0) Drill(group, rec.Cells[0] + " × " + last.Headers[col]);
            return;
        }
        Drill(rec.Posts, rec.Cells[0]);
    }

    void FilterTable()
    {
        if (grid == null || last == null) return;
        visibleRows = last.Rows.Where(r => string.IsNullOrWhiteSpace(tableWord) || r.Cells.Any(v => v != null && v.IndexOf(tableWord.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
        grid.ItemsSource = visibleRows;
        foreach (var col in grid.Columns) col.SortDirection = null;

        stateLabel.Text = dim + "  ·  " + visibleRows.Count + " / " + last.Rows.Count + " 行   (" + (Matrix() ? "点击任意数字查看作品" : "点击表头排序 · 双击行看作品") + ")";
        stateLabel.ToolTip = stateLabel.Text;
        output.IsEnabled = visibleRows.Count > 0;
        output.Content=(String.IsNullOrWhiteSpace(tableWord)?"导出 Excel":"导出表内")+" · "+visibleRows.Count+" 行";
        output.ToolTip="关联 "+LinkedPosts(visibleRows).Count+" 条作品（明细按记录去重）";
        batch.Visibility = visibleRows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        if (visibleRows.Count == 0)
            tableHost.Content = EmptyStateCard(scopeRows.Count == 0 ? "没有符合当前筛选条件的作品。" : "未找到匹配的统计行，请更换过滤关键词。", ClearScope);
        else
            tableHost.Content = grid;
        OnSelection();
    }

    void SortTable(object sender, DataGridSortingEventArgs e)
    {
        e.Handled = true;
        int i;
        if (!int.TryParse(e.Column.SortMemberPath, out i)) return;
        bool asc = e.Column.SortDirection != ListSortDirection.Ascending;
        foreach (var col in grid.Columns) col.SortDirection = null;
        bool numeric = i != 0
            ? !Regex.IsMatch(last.Headers[i], "昵称|账号|最早|最晚|首次|日期|最近|时间")
            : !Regex.IsMatch(dim, "话题排行|双话题|三话题|达人排行|日期|发布周|发布月|星期|作品类型");
        Func<Record, string> key = r => r.Cells[i] ?? "";
        var sorted = numeric
            ? (asc ? visibleRows.OrderBy(r => Num(key(r))) : visibleRows.OrderByDescending(r => Num(key(r))))
            : (asc ? visibleRows.OrderBy(key) : visibleRows.OrderByDescending(key));
        var held = Selected();
        visibleRows = sorted.ToList();
        grid.ItemsSource = visibleRows;
        foreach (var r in held) grid.SelectedItems.Add(r);
        e.Column.SortDirection = asc ? ListSortDirection.Ascending : ListSortDirection.Descending;
    }

    static List<Post> LinkedPosts(IEnumerable<Record> rows) {
        return rows.SelectMany(r=>r.Posts).Distinct().ToList();
    }
    List<string[]> ReportNotes(bool selection) {
        return new List<string[]> {
            new[]{"统计维度",overview?"分布总览":dim+(axis==""?"":" × "+axis)},
            new[]{"来源榜单",String.Join("、",s.Books.Where(range.Contains).Select(b=>b.Name+" "+Period(b)))},
            new[]{"记录口径",unique?"作品 ID 去重，取首条，无 ID 分开":"按上榜记录"},
            new[]{"筛选",kind+" "+String.Join(" ",rules.Select(r=>r.Key+r.Value.Item3))+(keyword==""?"":" · 已使用搜索词（内容不导出）")+(pinned==null?"":" · 聚焦子集")},
            new[]{"导出范围",selection?"所选统计行":String.IsNullOrWhiteSpace(tableWord)?"全部统计行":"表内筛选结果"},
            new[]{"统计分母",scopeRows.Count+" 条，话题覆盖率分母含无话题作品"},
            new[]{"金额有效数",scopeRows.Count(p=>MetricOf(p,"成交金额").Low.HasValue).ToString()},
            new[]{"时间分段",overview?"0 点起，每小时":cut+" 点起，每 "+hours+" 小时"}
        };
    }
    async void WriteReport(List<Record> selection)
    {
        var rows = selection ?? visibleRows;
        if (rows == null || rows.Count == 0) return;
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Excel 工作簿|*.xlsx",
            Title = "保存至新文件（不覆盖已有文件）",
            FileName = (overview ? "分布总览" : dim) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".xlsx"
        };
        if (dialog.ShowDialog(this) != true) return;
        var file = dialog.FileName;
        if (System.IO.File.Exists(file)) { MessageBox.Show("请使用新文件名，不覆盖已有文件。"); return; }

        var fields = last.Headers;
        var values = rows.Select(r => r.Cells).ToList();
        var posts = LinkedPosts(rows);
        var notes=ReportNotes(selection!=null);
        var books = posts.ToDictionary(p => p, p => origin[p].Name);
        var btn = output;
        var selectedBtn = selectedExport;
        btn.IsEnabled = selectedBtn.IsEnabled = false;
        btn.Content = "导出中…";
        try
        {
            await Task.Run(() => Workbook.Write(file, fields, values, posts, p => books[p],notes));
            MessageBox.Show("已导出 " + rows.Count + " 行统计、" + posts.Count + " 条作品。\n" + file, "导出完成");
        }
        catch (Exception e) { MessageBox.Show(e.Message, "导出失败"); }
        finally
        {
            btn.IsEnabled = selectedBtn.IsEnabled = true;
            if(btn==output && visibleRows!=null) {
                btn.Content=overview?"导出总览":(String.IsNullOrWhiteSpace(tableWord)?"导出 Excel":"导出表内")+" · "+visibleRows.Count+" 行";
                btn.IsEnabled=visibleRows.Count>0 && tableHost.IsEnabled;
            }
        }
    }
}
