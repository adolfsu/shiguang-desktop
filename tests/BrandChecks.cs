using System;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows;
using System.Windows.Controls;

partial class Viewer {
    static bool HasRestoreAction(DependencyObject root) {
        var button=root as Button;
        if(button!=null&&Convert.ToString(button.Content)=="从迁移包恢复作品库")return true;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            if(HasRestoreAction(VisualTreeHelper.GetChild(root,i)))return true;
        return false;
    }
    void BrandChecks() {
        Check(Icon!=null&&BrandIcon.PixelWidth>=256,"embedded standalone branding");
        var rgba=new FormatConvertedBitmap(BrandIcon,PixelFormats.Bgra32,null,0);
        byte[] corner=new byte[4];rgba.CopyPixels(new Int32Rect(0,0,1,1),corner,4,0);
        Check(corner[3]==0,"brand icon transparent corners");
        s=new State{Current=-1};Home();
        Show();UpdateLayout();
        Check(HasRestoreAction(this),"welcome restore action");
        Check(cards.ItemWidth>=500,"welcome uses available width");
        Snapshot("brand-welcome");
        Console.WriteLine("branding: embedded icon and welcome screen passed");
        Hide();
    }
}
