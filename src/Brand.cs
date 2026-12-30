using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Viewer {
    static readonly BitmapSource BrandIcon=ReadBrandIcon();
    static BitmapSource ReadBrandIcon() {
        using(var stream=typeof(Viewer).Assembly.GetManifestResourceStream("Shiguang.Brand.Icon")) {
            if(stream==null)throw new InvalidDataException("程序缺少品牌图标，请重新构建。");
            var image=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            image.Freeze();return image;
        }
    }
    Image BrandImage(double size) {
        return new Image{Source=BrandIcon,Width=size,Height=size,Stretch=Stretch.Uniform,
            SnapsToDevicePixels=true,ToolTip="拾光"};
    }
    Border WelcomeCard() {
        var body=new StackPanel{Width=430,Margin=new Thickness(28),HorizontalAlignment=HorizontalAlignment.Center};
        var image=BrandImage(86);image.Margin=new Thickness(0,0,0,12);body.Children.Add(image);
        var title=T("欢迎使用拾光",23,ink,true);title.HorizontalAlignment=HorizontalAlignment.Center;body.Children.Add(title);
        var subtitle=Wrap("把榜单与作品连起来，让灵感有迹可循。",muted);
        subtitle.TextAlignment=TextAlignment.Center;subtitle.Margin=new Thickness(0,8,0,20);body.Children.Add(subtitle);
        body.Children.Add(B("＋ 导入第一份榜单",Import,true));
        body.Children.Add(B("从迁移包恢复作品库",()=>TransferWorkspace(true)));
        var hint=Wrap("第一次使用可导入 Excel 榜单；换设备时，选择原电脑导出的 .sgpack 迁移包。",muted);
        hint.TextAlignment=TextAlignment.Center;hint.Margin=new Thickness(0,14,0,0);body.Children.Add(hint);
        var card=Box(body,12);card.MaxWidth=560;card.HorizontalAlignment=HorizontalAlignment.Center;return card;
    }
    void About() {
        var body=new StackPanel{Width=510,Margin=new Thickness(24)};
        var win=Popup("关于拾光",body);
        var image=BrandImage(82);image.Margin=new Thickness(0,0,0,10);body.Children.Add(image);
        var title=T("拾光 · 达人作品库",22,ink,true);title.HorizontalAlignment=HorizontalAlignment.Center;body.Children.Add(title);
        var version=T("版本 "+ProductVersion,13,muted);version.HorizontalAlignment=HorizontalAlignment.Center;body.Children.Add(version);
        var intro=Wrap("把榜单与作品连起来，让灵感有迹可循。\n管理作品、拆解内容、整理选题，并用迁移包在设备间延续工作。",muted);
        intro.TextAlignment=TextAlignment.Center;intro.Margin=new Thickness(0,10,0,16);body.Children.Add(intro);
        body.Children.Add(T("我的数据保存在哪里？",14,ink,true));
        var location=new TextBox{Text=Root,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,6,4,6)};body.Children.Add(location);
        body.Children.Add(Wrap("作品库.json 保存榜单关联及个人记录；迁移数据保存导入的榜单和素材。备份或移动时请一并保留。",muted));
        body.Children.Add(Flow(B("打开数据目录",()=>Run(Root,"")),
            B("GitHub 项目",()=>Run("https://github.com/adolfsu/shiguang-desktop","")),
            B("CNB 项目",()=>Run("https://cnb.cool/adolfsu/shiguang-desktop",""))));
        body.Children.Add(B("关闭",()=>win.Close()));win.ShowDialog();
    }
}
