using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Cinematic;

// Small, deterministic preview plate. No game imagery or screen capture.
internal static class Sky
{
    internal static BitmapSource Create()
    {
        const int w=1260,h=388;
        var random = new Random(2942);
        var noise = new double[256,256];
        for(int i=0;i<256;i++) for(int j=0;j<256;j++) noise[i,j]=random.NextDouble()-.5;
        double Field(double x,double y)
        {
            int i=(int)Math.Floor(x), j=(int)Math.Floor(y);
            double u=x-i, v=y-j;
            u=u*u*(3-2*u); v=v*v*(3-2*v);
            return (1-v)*((1-u)*noise[i&255,j&255]+u*noise[(i+1)&255,j&255])
                + v*((1-u)*noise[i&255,(j+1)&255]+u*noise[(i+1)&255,(j+1)&255]);
        }
        var pixels=new byte[w*h*4];
        static byte Cap(double c)=>(byte)Math.Clamp(c,0,255);
        for(int y=0;y<h;y++) for(int x=0;x<w;x++)
        {
            double xx=x/(double)w;
            double dust=0;
            for(double k=128;k>=2;k/=2) dust+=Field(x/k,y/k)*Math.Pow(k/128,.44);
            double r=Math.Sqrt((x+64.0)*(x+64)+(y-497.0)*(y-497))-467;
            double light=Math.Exp(-Math.Pow((y-132)/195.0,2));
            double cloud=Math.Exp(-Math.Pow((y-486+x*.34+dust*72)/150,2))*(.73+dust)*(.35+Math.Abs(xx-.46)*1.8);
            double star=random.NextDouble()>.9975 ? Math.Pow(random.NextDouble(),3)*185 : 0;
            double v=light*(26*Math.Exp(-Math.Abs(r)/125)+92*Math.Exp(-Math.Abs(r)/14)+124*Math.Exp(-Math.Abs(r)/2));
            double shine=Math.Exp(-Math.Sqrt(Math.Pow(x-241,2)+Math.Pow(y-143,2))/23)*140;
            double baseLight=10+random.NextDouble()*4+star;
            if(r<0)
            {
                baseLight=4+random.NextDouble()*2;
                v*=Math.Exp(r/7);
                cloud=(.75+dust)*Math.Exp(r/60)*.54;
            }
            double moon=Math.Sqrt(Math.Pow(x-1022,2)+Math.Pow(y-123,2))-38;
            if(moon<0)
            {
                baseLight=8+random.NextDouble()*2;
                cloud=Math.Max(0,(1035-x+115-y)/51.0)*Math.Exp(moon/10)*(.99+dust*.2);
                v=55*Math.Exp(moon/1.7)*Math.Max(0,(1035-x+115-y)/51.0);
            }
            int p=(y*w+x)*4;
            pixels[p]=Cap(baseLight+14+cloud*72+v*1.8+shine);
            pixels[p+1]=Cap(baseLight+3+cloud*31+v*.85+shine);
            pixels[p+2]=Cap(baseLight+4+cloud*43+v*1.19+shine);
            pixels[p+3]=255;
        }
        var result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);
        result.Freeze(); return result;
    }
}
