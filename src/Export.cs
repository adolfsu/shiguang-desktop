using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

static class Workbook
{
    const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    static readonly Regex Escaped = new Regex("_(?=x[0-9A-Fa-f]{4}_)");
    static readonly Regex Number = new Regex(@"^(?:0|[1-9][0-9]{0,13})(?:\.[0-9]+)?\z");

    public static void Write(string path, string[] headers, List<string[]> rows, List<Post> posts, Func<Post,string> source, List<string[]> notes=null, Dictionary<Post,Mark> marks=null)
    {
        path = Path.GetFullPath(path);
        if (!string.Equals(Path.GetExtension(path), ".xlsx", StringComparison.OrdinalIgnoreCase))
            throw new IOException("请选择 .xlsx 格式。");
        if (File.Exists(path)) throw new IOException("该文件已存在，请换个文件名，以免覆盖原文件。");
        var extra = new[] { "来源榜单", "作品ID", "类型", "图片数","封面数" };
        if(marks!=null)extra=extra.Concat(new[]{"进度","标签","个人笔记"}).ToArray();
        var fields = new[] { "作者昵称", "作者账号", "排名" }.Concat(posts.SelectMany(p => p.Fields.Keys)).Distinct().ToArray();
        var labels = extra.Concat(fields.Select(k => extra.Contains(k) ? "原表·" + k : k)).ToArray();
        var details = posts.Select(p => new[] { source(p), p.Id,
            !string.IsNullOrEmpty(p.Video) ? "视频" : p.Images.Count > 0 ? "图文" : "缺少素材",
            p.Video!=""?"0":p.Images.Count==0?"":p.Images.Count.ToString(),p.Cover!=""?"1":"0" }
            .Concat(marks==null?new string[0]:new[]{marks[p].Stage,marks[p].Tags,marks[p].Note}).Concat(fields.Select(p.Get)).ToArray());

        // 同一目录写完再移动；目标即使在写入期间出现，也不会覆盖。
        string temp = Path.Combine(Path.GetDirectoryName(path), Path.GetRandomFileName());
        using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            try
            {
                using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
                {
                    Parts(zip);
                    Sheet(zip, 1, headers, rows, rows.Count);
                    Sheet(zip, 2, labels, details, posts.Count);
                    if(notes==null) notes=new List<string[]>();
                    notes.Add(new[]{"关联明细",posts.Count+" 条"});
                    notes.Add(new[]{"导出时间",DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")});
                    notes.Add(new[]{"图片口径","视频封面单列，缺失图片数留空。"});
                    notes.Add(new[]{"金额口径","保留原始区间，下限合计不代表实际收入。"});
                    Sheet(zip,3,new[]{"统计说明","内容"},notes,notes.Count);
                }
                File.Move(temp, path);
            }
            catch
            {
                file.Dispose();
                File.Delete(temp);
                throw;
            }
        }
    }

    static void XmlPart(ZipArchive zip, string path, string xml)
    {
        using (var stream = zip.CreateEntry(path).Open()) XDocument.Parse(xml).Save(stream);
    }

    static void Parts(ZipArchive zip)
    {
        XmlPart(zip, "[Content_Types].xml", @"<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'>
          <Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/>
          <Default Extension='xml' ContentType='application/xml'/>
          <Override PartName='/xl/workbook.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml'/>
          <Override PartName='/xl/styles.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml'/>
          <Override PartName='/xl/worksheets/sheet1.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml'/>
          <Override PartName='/xl/worksheets/sheet2.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml'/>
        <Override PartName='/xl/worksheets/sheet3.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml'/></Types>");
        const string start = "<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'>";
        XmlPart(zip, "_rels/.rels", start + "<Relationship Id='rId1' Type='" + Rel + "/officeDocument' Target='xl/workbook.xml'/></Relationships>");
        XmlPart(zip, "xl/_rels/workbook.xml.rels", start +
            "<Relationship Id='rId1' Type='" + Rel + "/worksheet' Target='worksheets/sheet1.xml'/>" +
            "<Relationship Id='rId2' Type='" + Rel + "/worksheet' Target='worksheets/sheet2.xml'/>" +
            "<Relationship Id='rId4' Type='" + Rel + "/worksheet' Target='worksheets/sheet3.xml'/>"+
            "<Relationship Id='rId3' Type='" + Rel + "/styles' Target='styles.xml'/></Relationships>");
        XmlPart(zip, "xl/workbook.xml", "<workbook xmlns='" + Main + "' xmlns:r='" + Rel + @"'><sheets>
          <sheet name='当前统计' sheetId='1' r:id='rId1'/><sheet name='作品明细' sheetId='2' r:id='rId2'/>
        <sheet name='统计说明' sheetId='3' r:id='rId4'/></sheets></workbook>");
        XmlPart(zip, "xl/styles.xml", "<styleSheet xmlns='" + Main + @"'>
          <fonts count='2'><font><sz val='11'/><name val='微软雅黑'/></font><font><b/><sz val='11'/><color rgb='FFFFFFFF'/><name val='微软雅黑'/></font></fonts>
          <fills count='3'><fill><patternFill patternType='none'/></fill><fill><patternFill patternType='gray125'/></fill>
          <fill><patternFill patternType='solid'><fgColor rgb='FF17695E'/><bgColor indexed='64'/></patternFill></fill></fills>
          <borders count='1'><border/></borders>
          <cellStyleXfs count='1'><xf numFmtId='0' fontId='0' fillId='0' borderId='0'/></cellStyleXfs>
          <cellXfs count='3'><xf numFmtId='0' fontId='0' fillId='0' borderId='0' xfId='0'/>
          <xf numFmtId='0' fontId='1' fillId='2' borderId='0' xfId='0' applyFont='1' applyFill='1' applyAlignment='1'><alignment vertical='center'/></xf><xf numFmtId='10' fontId='0' fillId='0' borderId='0' xfId='0' applyNumberFormat='1'/></cellXfs>
          <cellStyles count='1'><cellStyle name='Normal' xfId='0' builtinId='0'/></cellStyles>
        </styleSheet>");
    }

    static string Column(int n)
    {
        string name = "";
        while (n > 0) { n--; name = (char)('A' + n % 26) + name; n /= 26; }
        return name;
    }

    static void Sheet(ZipArchive zip, int index, string[] labels, IEnumerable<string[]> rows, int count)
    {
        if (labels.Length == 0 || labels.Length > 16384 || count >= 1048576)
            throw new InvalidDataException("工作表行列数不符合 Excel 限制，请缩小筛选范围。");
        var columns = Enumerable.Range(1, labels.Length).Select(Column).ToArray();
        bool cross=index==1 && labels[0].Contains(" / ");
        var numeric=labels.Select((k,i)=>index==1
            ? i>0 && (cross || Regex.IsMatch(k,@"^(入榜期数|连续期数|待拆解|待测试|已复盘|A 次数|B 次数|A 名次|B 名次|名次差 A−B|作品数量|出现次数|贡献作品数|上榜次数|使用达人数|达人数|最佳排名|成交金额下限合计（元）|图文|视频|平均图数（图文）|上期次数|本期次数|上期名次|本期名次|名次提升|涉及作品数)$"))
            : index==2 && Regex.IsMatch(k,@"^(图片数|封面数|排名|点赞数|观看次数|成交金额|交易金额|成交件数|本地点赞|本地评论)$")).ToArray();
        using (var stream = zip.CreateEntry("xl/worksheets/sheet" + index + ".xml").Open())
        using (var x = XmlWriter.Create(stream, new XmlWriterSettings { NewLineHandling = NewLineHandling.Entitize }))
        {
            x.WriteStartElement("worksheet", Main);
            x.WriteRaw("<sheetViews><sheetView workbookViewId='0'><pane ySplit='1' topLeftCell='A2' activePane='bottomLeft' state='frozen'/></sheetView></sheetViews>");
            x.WriteStartElement("cols");
            for (int i = 0; i < labels.Length; i++)
            {
                int width = Regex.IsMatch(labels[i], "文案|链接|标题|内容") ? 54 : Regex.IsMatch(labels[i], "账号|昵称|榜单|[Ii][Dd]|时间") ? 26 : 16;
                width = Math.Max(width, Math.Min(60, labels[i].Length * 2 + 5));
                x.WriteRaw(string.Format("<col min='{0}' max='{0}' width='{1}' customWidth='1'/>", i + 1, width));
            }
            x.WriteEndElement();
            x.WriteStartElement("sheetData");
            int row = 0;
            foreach (var values in new[] { labels }.Concat(rows))
            {
                if (values.Length != labels.Length) throw new InvalidDataException("统计数据与表头列数不同。");
                row++;
                x.WriteStartElement("row");
                x.WriteAttributeString("r", row.ToString());
                x.WriteAttributeString("ht", row == 1 ? "26" : "21");
                x.WriteAttributeString("customHeight", "1");
                for (int i = 0; i < values.Length; i++)
                {
                    string value = values[i] ?? "";
                    if (value.Length > 32767) throw new InvalidDataException("第 " + row + " 行的「" + labels[i] + "」超过 Excel 单元格长度限制。");
                    x.WriteStartElement("c");
                    x.WriteAttributeString("r", columns[i] + row);
                    if (row == 1) x.WriteAttributeString("s", "1");
                    decimal ratio;
                    if(row>1 && index==1 && !cross && (labels[i].Contains("占比")||labels[i].Contains("覆盖率")) &&
                       value.EndsWith("%") && decimal.TryParse(value.TrimEnd('%'),System.Globalization.NumberStyles.AllowDecimalPoint,
                       System.Globalization.CultureInfo.InvariantCulture,out ratio)) {
                        x.WriteAttributeString("s","2");
                        x.WriteElementString("v",(ratio/100m).ToString(System.Globalization.CultureInfo.InvariantCulture));
                    }
                    else if (row > 1 && numeric[i] && value.Length <= 15 && (Number.IsMatch(value) ||
                      ((labels[i]=="名次提升"||labels[i]=="名次差 A−B") && Regex.IsMatch(value,@"^-\d+$"))))
                        x.WriteElementString("v", value);
                    else
                    {
                        // 用户文本只写 inlineStr，保留账号前导零、长 ID 和以等号开头的文案。
                        x.WriteAttributeString("t", "inlineStr");
                        x.WriteStartElement("is");
                        x.WriteStartElement("t");
                        x.WriteAttributeString("xml", "space", null, "preserve");
                        x.WriteString(Escaped.Replace(value, "_x005F_"));
                        x.WriteEndElement();
                        x.WriteEndElement();
                    }
                    x.WriteEndElement();
                }
                x.WriteEndElement();
            }
            x.WriteEndElement();
            x.WriteRaw("<autoFilter ref='A1:" + columns.Last() + row + "'/>");
            x.WriteEndElement();
        }
    }
}
