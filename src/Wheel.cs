using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;

partial class App {
    static BitmapSource disc;
    static int WheelColor(double x,double y){
        double s=Math.Min(1,Math.Sqrt(x*x+y*y)),h=(Math.Atan2(y,x)*3/Math.PI+6)%6;
        Func<double,int> channel=k=>(int)Math.Round(255*(1-s*Math.Max(0,Math.Min(1,Math.Min((k+h)%6,4-(k+h)%6)))));
        return channel(5)*65536+channel(3)*256+channel(1);
    }
    FrameworkElement Wheel(Action<int> set){
        const int n=144;
        if(disc==null){
            var pixels=new int[n*n];
            for(int i=0;i<n*n;i++){
                double x=(i%n-71.5)/71.5,y=(i/n-71.5)/71.5;
                if(x*x+y*y<=1)pixels[i]=unchecked((int)0xff000000)|WheelColor(x,y);
            }
            disc=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,pixels,n*4);disc.Freeze();
        }
        var image=new Image{Source=disc,Width=132,Height=132,Cursor=Cursors.Cross,Margin=new Thickness(0,6,12,6)};
        Action<Point> paint=p=>set(WheelColor(2*p.X/image.ActualWidth-1,2*p.Y/image.ActualHeight-1));
        image.MouseLeftButtonDown+=(o,e)=>{image.CaptureMouse();paint(e.GetPosition(image));};
        image.MouseMove+=(o,e)=>{if(image.IsMouseCaptured)paint(e.GetPosition(image));};
        image.MouseLeftButtonUp+=(o,e)=>{image.ReleaseMouseCapture();DispatcherRefresh();};
        return image;
    }
}


