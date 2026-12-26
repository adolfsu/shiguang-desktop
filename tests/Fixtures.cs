using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Viewer
{
    // 所有文件由测试生成。图片用于检查解码与翻页，视频占位文件仅用于分类。
    static byte[] TestPicture()
    {
        const int w=96, h=128;
        byte[] pixels=new byte[w*h*3];
        for(int y=0; y<h; y++)
        for(int x=0; x<w; x++)
        {
            int i=3*(y*w+x);
            pixels[i]=(byte)(90+x);
            pixels[i+1]=(byte)(110+y);
            pixels[i+2]=(byte)(20+x);
        }
        var image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr24,null,pixels,w*3);
        var enc=new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(image));
        using(var stream=new MemoryStream()) { enc.Save(stream); return stream.ToArray(); }
    }

    static void CreateFixtures(string path)
    {
        var library=new State{Current=-1};
        var json=new JavaScriptSerializer();
        var image=TestPicture();
        var rng=new Random(310);
        string[] amounts={"¥500-¥1,000","¥1,000-¥2,500","¥2,500-¥5,000","¥5,000-¥7,500",
            "¥7,500-¥1万","¥1万-¥2.5万","¥2.5万-¥5万","¥5万以上"};
        string[] views={"0-500","500-1,000","1,000-2,500","2,500-5,000","5,000-1万","1万-2.5万","2.5万-5万","5万以上"};
        string[] tags={"生活灵感","日常记录","好物分享","小空间","收纳","周末计划","书桌","清洁技巧","极简生活","整理日记","花园","实用技巧"};
        var headers=new[]{"排名","作品链接","作者昵称","作者账号","发布时间","成交金额","交易金额",
            "成交件数","观看次数","点赞数","纯文案","图文信息（原始文案）","话题1","话题2","话题3"};
        for(int series=0;series<2;series++)
        {
            var name=series==0?"家居示例":"园艺示例";
            var dir=Directory.CreateDirectory(Path.Combine(Root,name)).FullName;
            var file=Path.Combine(Root,name+".xlsx");
            library.Books.Add(new Book{Name=name,File=file,Dir=dir,Category=name});
            var rows=new List<string[]>();
            for(int n=1;n<=200;n++)
            {
                int i=series*200+n;
                string id=(9000000000000000000L+i).ToString(CultureInfo.InvariantCulture);
                var author=(1+(i%60)).ToString("00");
                bool video=i<=183;
                var date=new DateTime(2025,1,1).AddDays((i*23)%123).AddHours((rng.Next(20)+rng.Next(12)+5)%24);
                var a=i%25==0?"":tags[rng.Next(tags.Length)];
                var b=i%25==0?"":tags[(i+2)%tags.Length];
                var c=i%25==0?"":tags[(i+6)%tags.Length];
                string caption="示例作品 "+i;
                rows.Add(new[]{n.ToString(), id, "示例作者 "+author,"demo"+author,date.ToString("yyyy-MM-dd HH:mm",StatCulture),
                    amounts[rng.Next(amounts.Length)], amounts[rng.Next(amounts.Length)],
                    (1+i%50).ToString(),views[rng.Next(views.Length)],(i%9*10).ToString(),
                    caption,caption,a,b,c});
                string prefix=Path.Combine(dir,id);
                File.WriteAllText(prefix+".json",json.Serialize(new{id=id,title=caption}));
                if(video)
                {
                    File.WriteAllText(prefix+".mp4","classification fixture");
                    File.WriteAllBytes(prefix+".cover.png",image);
                }
                else
                {
                    File.WriteAllBytes(prefix+"_1.png",image);
                    if(i%3==0)File.WriteAllBytes(prefix+"_2.png",image);
                }
            }
            Workbook.Write(file,headers,rows,new List<Post>(),p=>name);
        }
        File.WriteAllText(path,json.Serialize(library));
    }
}
