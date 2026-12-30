using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

partial class Viewer
{
    static void Check(bool ok, string why) { if (!ok) throw new Exception(why); }

    void FlushReport()
    {
        var frame = new DispatcherFrame();
        var pending = calculation;
        pending.ContinueWith(t => Dispatcher.BeginInvoke(new Action(() => frame.Continue = false)));
        Dispatcher.PushFrame(frame);
        Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
        UpdateLayout();
        Check(grid != null && grid.Items.Count > 0, stateLabel.Text + " " + (tableHost.Content as TextBlock == null ? "" : ((TextBlock)tableHost.Content).Text));
        Console.WriteLine(dim + " mode=" + viewMode + " rows=" + grid.Items.Count);
    }

    void Snapshot(string name)
    {
        var pic = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var background=new DrawingVisual();
        using(var drawing=background.RenderOpen()) drawing.DrawRectangle(Background,null,new Rect(0,0,ActualWidth,ActualHeight));
        pic.Render(background);
        pic.Render((Visual)Content);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(pic));
        using (var fs = File.Create(Path.Combine(Root, name + ".png"))) enc.Save(fs);
    }

    void ValidateReports()
    {
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        WindowState = WindowState.Normal;
        Width = 1360;
        Height = 860;
        Show();
        Switch(-1);
        UpdateLayout();
        Check(Resources.MergedDictionaries.Count == 1, "theme resources missing");

        var rows = FilterScope();
        Check(rows.Count == 400, "expected 400");
        foreach (var d in dims.Concat(new[] { "上榜频次", "达人排行" }))
        {
            var r = Compute(rows, d, "", 1, 0);
            Check(r.Rows.Sum(t => t.Posts.Count) == 400, d);
            Check(r.Rows.All(t => t.Cells.Length == r.Headers.Length), "headers");
        }

        var dup = new Post();
        dup.Fields["话题1"] = "收纳";
        dup.Fields["其他话题"] = "#收纳 #厨房";
        dup.Fields["图文信息（原始文案）"] = "#收纳 #厨房 #好物";
        Check(Topics(dup).Length == 3, "duplicate tags");
        Check(Compute(new List<Post> { dup }, "双话题", "", 1, 0).Rows.Count == 3, "pair");
        Check(Compute(new List<Post> { dup }, "三话题", "", 1, 0).Rows.Count == 1, "triple");

        var matrix = Compute(rows, "观看次数", "成交金额", 1, 0);
        Check(matrix.Rows.Sum(r => r.Drill.Values.Sum(x => x.Count)) == 400, "matrix");

        // 1. Overview Dashboard
        Navigate(1);
        FlushReport();
        Check(chartScroll != null && chartScroll.ActualWidth > 600 && chartScroll.ActualHeight > 250, "overview size");
        Snapshot("v2-overview");

        // 2. Single Dimension Split View (Chart + Table) & Sort & Drill
        overview = false;
        viewMode = 1;
        BuildReport();
        FlushReport();
        Check(visualHost.Visibility == Visibility.Visible && visualHost.ActualHeight > 80, "split visual host");
        Check(tableFrame.Visibility == Visibility.Visible && grid.ActualHeight > 100, "split table");
        Snapshot("v2-split");
        SortTable(grid, new DataGridSortingEventArgs(grid.Columns[2]));
        Check(visibleRows.First().Posts.Count <= visibleRows.Last().Posts.Count, "sort");
        var first = last.Rows.First(r => r.Posts.Count > 0);
        Drill(first.Posts, first.Cells[0]);
        Check(list.Count == first.Posts.Count, "drill");
        ReturnReport();
        Check(report.Parent == shell, "back");

        // 3. Author Visual Gallery + Table Switch
        Navigate(2);
        FlushReport();
        Check(viewMode == 0 && tableFrame.Visibility == Visibility.Collapsed, "author visual mode");
        Snapshot("v2-author-cards");
        viewMode = 2;
        RenderCurrentView();
        UpdateLayout();
        Check(tableFrame.Visibility == Visibility.Visible, "author table mode");
        grid.SelectAll();
        Check(SelectedPosts().Count == 400, "select all");
        grid.UnselectAll();

        // 4. Topic Cloud + Combos + Export
        Navigate(3);
        FlushReport();
        Snapshot("v2-topic-cloud");
        Console.WriteLine("top topic=" + string.Join(" ", last.Rows[0].Cells));
        var target = Path.Combine(Root, "export-" + Guid.NewGuid().ToString("N") + ".xlsx");
        var exported=LinkedPosts(visibleRows);
        Check(exported.Count==384,"topic association");
        Workbook.Write(target, last.Headers, visibleRows.Select(r => r.Cells).ToList(), exported, p => origin[p].Name, ReportNotes(false));
        Check(File.Exists(target), "xlsx");
        dim = "双话题";
        BuildReport();
        FlushReport();
        dim = "三话题";
        BuildReport();
        FlushReport();

        // 5. Cross Visual Heatmap + Cell Drill
        Navigate(4);
        FlushReport();
        Snapshot("v2-heatmap-light");
        var hit = last.Rows.First(t => t.Posts.Count > 0);
        int col = hit.Drill.First(x => x.Value.Count > 0).Key;
        OpenCell(hit, col);
        Check(list.Count == hit.Drill[col].Count, "matrix drill");
        ReturnReport();

        // 6. Dark mode + Time Heatmap + Narrow Window
        s.Dark = true;
        Home();
        Width = 1080;
        Height = 720;
        Navigate(1);
        overview = false;
        dim = "时间热力图";
        viewMode = 0;
        BuildReport();
        FlushReport();
        Snapshot("v2-heat-dark");

        // 7. Filters
        rules["排名"] = Tuple.Create(-1.0, 20.0, "~20");
        Check(FilterScope().Count == 40, "rank");
        kind = "图文";
        Check(FilterScope().All(p => !Video(p)), "type");

        Console.WriteLine("PASS");
        saveTimer.Stop();
        Hide();
    }
}
