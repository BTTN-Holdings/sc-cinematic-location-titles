using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Cinematic;

// Shared by the live window, the preview and the off-screen render checks.
internal sealed class TitleArt : FrameworkElement
{
    // Assign color from the location's original style, before the global
    // animation switch. A static title and user text retain the system palette.
    static readonly Brush Ink=Paint(252,250,247);
    static readonly Brush Nyx=Paint(109,220,255);
    static readonly Brush Pyro=Paint(255,183,72);
    static readonly Brush Stanton=Paint(111,240,181);
    Brush accent=Stanton;
    static readonly Brush Gold=Paint(255,211,91);
    static readonly Brush Orange=Paint(255,133,26);
    static readonly Brush Shadow = Paint(3,5,10,155);
    static readonly Brush Stripe = Paint(232,131,16,58);
    static readonly Pen Halo=new(Stanton,13) { LineJoin=PenLineJoin.Round };
    static readonly Pen Glow=new(Stanton,5) { LineJoin=PenLineJoin.Round };
    static readonly Pen Edge = new(Paint(5,8,16,184),3.2) { LineJoin=PenLineJoin.Round };
    static readonly Pen Outline = new(Shadow,4.5) { LineJoin=PenLineJoin.Round };
    static readonly LinearGradientBrush Shine = new(
        new GradientStopCollection { new(Colors.Transparent,0), new(Color.FromArgb(255,112,220,255),0.40),
            new(Colors.White,0.68),new(Colors.Transparent,1) }, new Point(0,0),new Point(1,0))
            { MappingMode = BrushMappingMode.Absolute };
    readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromMilliseconds(16) };
    readonly Stopwatch timer = new();
    readonly List<Geometry> letters = [];
    GeometryGroup title = new(), context = new();
    Motion style;
    double time, width;
    bool hold;
    public event Action? Finished;
    internal static SolidColorBrush Paint(byte r,byte g,byte b,byte a=255)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a,r,g,b));
        brush.Freeze();
        return brush;
    }

    public TitleArt()
    {
        ClipToBounds = true;
        tick.Tick += (_,_) => {
            time = timer.Elapsed.TotalSeconds;
            if (time >= Duration)
            {
                Stop();
                if (hold) time = 2.5;
                Finished?.Invoke();
            }
            InvalidateVisual();
        };
    }
    double Duration => style == Motion.Static ? 4 : 6.2;
    internal void Stop() { tick.Stop(); timer.Stop(); }
    internal void Play(Place place,string font,bool effects,bool keep = false, double? still = null)
    {
        Stop();
        hold = keep;
        accent = place.Style switch { Motion.Glitch=>Pyro, Motion.Eclipse=>Nyx, _=>Stanton };
        style = effects ? place.Style : Motion.Static;
        letters.Clear();
        bool longTitle = place.Name.Length >= 18;
        title = Line(place.Name.ToUpper(CultureInfo.CurrentCulture), font, 100, longTitle ? 18 : 30, letters);
        context = Line(place.Subtitle, font, longTitle ? 39 : 29, 10, null);
        width = Math.Max(1,Math.Max(title.Bounds.Width,context.Bounds.Width));
        time = still ?? 0;
        InvalidateVisual();
        if (still is null) { timer.Restart(); tick.Start(); }
    }
    static GeometryGroup Line(string text, string face, double size, double gap, List<Geometry>? parts)
    {
        var group = new GeometryGroup {FillRule = FillRule.Nonzero};
        var family = new FontFamily(face);
        var type = new Typeface(family,FontStyles.Normal, parts != null ? FontWeights.Normal : FontWeights.Medium,
            FontStretches.Normal);
        double x = 0;
        // Keep complex scripts together for contextual shaping and bidi layout.
        bool shape = text.Any(c => c >= 0x0590);
        var units = StringInfo.GetTextElementEnumerator(text);
        while (units.MoveNext())
        {
            var piece = shape ? text : units.GetTextElement();
            var formatted = new FormattedText(piece, CultureInfo.CurrentCulture,
                CultureInfo.CurrentCulture.TextInfo.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
                type,size,Brushes.White,1);
            var geometry = formatted.BuildGeometry(new Point(x,0));
            if (!geometry.Bounds.IsEmpty) { group.Children.Add(geometry); parts?.Add(geometry); }
            x += formatted.WidthIncludingTrailingWhitespace + gap;
            if (shape) break;
        }
        group.Freeze();
        return group;
    }
    static double Ease(double u) { u = Math.Clamp(u,0,1); return u*u*(3-2*u); }
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        if (letters.Count == 0 || ActualHeight <= 0 || ActualWidth <= 0) return;
        double scale = Math.Min(ActualHeight/430, ActualWidth*.87 / width);
        var b = title.Bounds;
        bool sub = !context.Bounds.IsEmpty;
        double fade = (hold || style == Motion.Static) ? 1 : Ease((Duration-time)/1.25);
        dc.PushTransform(new TranslateTransform(ActualWidth/2,ActualHeight/2 - (sub ? 28*scale : 0)));
        dc.PushTransform(new ScaleTransform(scale,scale));
        dc.PushOpacity(fade);
        dc.PushTransform(new TranslateTransform(-b.X-b.Width/2,-b.Y-b.Height/2));
        if (style == Motion.Fade)
        {
            for (int i=0; i<letters.Count; i++)
            {
                double a = Ease((time - 1.05*i/letters.Count)/.86);
                dc.PushOpacity(a);
                dc.PushTransform(new TranslateTransform(0,(1-a)*6));
                if (a<1)
                {
                    dc.PushOpacity(.36*(1-a));
                    dc.DrawGeometry(null,Halo,letters[i]);
                    dc.Pop();
                }
                Draw(dc,letters[i],Ink);
                if (a<1)
                {
                    dc.PushOpacity(1-a*a);
                    dc.DrawGeometry(null,Glow,letters[i]);
                    dc.Pop();
                }
                dc.Pop(); dc.Pop();
            }
        }
        else if (style == Motion.Glitch)
        {
            double power = 1-Ease((time-.2)/.85);
            if (power > 0)
            {
                var rng = new Random((int)(time*19));
                dc.PushOpacity(.42+.58*Ease(time/.52));
                for(double y=b.Top-5; y<b.Bottom+5;)
                {
                    double h = rng.Next(4,23);
                    dc.PushClip(new RectangleGeometry(new Rect(b.X-60,y,b.Width+120,h)));
                    dc.PushTransform(new TranslateTransform(power*rng.Next(-33,34),0));
                    dc.PushTransform(new TranslateTransform(-power*8,0));
                    dc.DrawGeometry(Gold,null,title); dc.Pop();
                    dc.PushTransform(new TranslateTransform(power*8,0));
                    dc.DrawGeometry(Orange,null,title); dc.Pop();
                    Draw(dc,title,Ink);
                    dc.Pop(); dc.Pop(); y+=h;
                }
                dc.Pop();
            }
            else Draw(dc,title,Ink);
            dc.PushClip(title);
            for (double y=b.Top;y<b.Bottom;y+=7)
                dc.DrawRectangle(Stripe,null,new Rect(b.Left,y,b.Width,1.65));
            dc.Pop();
        }
        else if (style == Motion.Eclipse && time < 2.2)
        {
            double s = Ease(time/2.2);
            double end = b.Left-120 + (b.Width+240)*s;
            dc.PushOpacity(.26*Ease(time/.55)); Draw(dc,title,accent); dc.Pop();
            dc.PushOpacityMask(new LinearGradientBrush(Colors.White,Colors.Transparent,
                new Point(end-85,0),new Point(end+27,0)){MappingMode=BrushMappingMode.Absolute});
            Draw(dc,title,Ink); dc.Pop();
            var shine = Shine.Clone();
            shine.StartPoint = new Point(end-115,0); shine.EndPoint = new Point(end+29,0);
            dc.DrawGeometry(shine,null,title);
        }
        else Draw(dc,title,Ink);
        dc.Pop();
        if (sub)
        {
            var c = context.Bounds;
            dc.PushOpacity(style == Motion.Static ? 1 : Ease((time-.52)/1.02));
            dc.PushTransform(new TranslateTransform(-c.X-c.Width/2,b.Height/2+37-c.Y));
            Draw(dc,context,accent);
            dc.Pop(); dc.Pop();
        }
        dc.Pop(); dc.Pop(); dc.Pop();
    }
    static void Draw(DrawingContext dc, Geometry g, Brush ink)
    {
        dc.PushTransform(new TranslateTransform(0,2.7));
        dc.DrawGeometry(Shadow,Outline,g); dc.Pop();
        dc.DrawGeometry(null,Edge,g);
        dc.DrawGeometry(ink,null,g);
    }
}
