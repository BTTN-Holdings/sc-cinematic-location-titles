using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Cinematic;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Logging;
using Sc.Game.Telemetry.V1;

internal static class Checks
{
    static void Require(bool test,string name)
    {
        if (!test) throw new InvalidOperationException("Failed: "+name);
        Console.WriteLine("PASS  "+name);
    }

    static TelemetryStreamResponse Frame(ulong number, params (string,string)[] names)
    {
        var location=new ActorLocation();
        foreach(var (key,label) in names) location.Hierarchy.Add(new LocationName{ Id=key, DisplayName=label });
        return new() { Header=new FrameHeader{ Sequence=number },
            Actor=new ActorFrame { State=new ActorState{ Location=location } } };
    }
    static readonly (string,string) SystemNyx=("system_nyx","Nyx"), Parent=("body_1","Delamar"),
        City=("port_5","Levski");
    static readonly (string,string) Pyro=("system_pyro","Pyro"), Bloom=("pyro_3","Bloom"),
        Orbit=("port_3","Orbituary"), Pyam=("asteroid_4","PYAM-SUPVISR-3-4");

    static void SystemGaps()
    {
        var root=("system_pyro","Pyro System");
        var tracker=new ArrivalTracker();
        Place? Read(ulong n,params (string,string)[] path) =>
            tracker.Read(Frame(n,path),TimeSpan.FromMilliseconds(n*50));
        Require(Read(1,root)==null,"connecting in Pyro System stays quiet");
        Require(Read(2,SystemNyx)==null && Read(3,("sys_Stanton","Stanton System"))==null &&
            Read(4,("unknown","Système inconnu"))==null,"unnamed travel across any system stays quiet");
        Require(Read(5,root,("blank","  "))==null && Read(6,root,("",""),("unknown",""))==null,
            "empty descendants never promote a system");
        Require(Read(7,root,("alias","Pyro"))==null && Read(8,Pyro,("alias","PYRO SYSTEM"))==null &&
            Read(9,root,("SYSTEM_PYRO","Пайро"))==null,"duplicate system labels and record IDs are context only");
        Require(Read(10,root,Bloom,Orbit)==Place.Orbituary,"first station after system-only start");
        Require(Read(11,root)==null && Read(12,root,("unknown",""))==null &&
            Read(160,root,Bloom,Orbit)==null,"system-only gap preserves last ID beyond six-second guard");
        Require(Read(161,root)==null && Read(162,root,Pyam)==Place.Supervisor,
            "system-only gap does not defer a new station");
        var travel=Frame(163,root,("Pyro_1","Pyro I"));
        travel.Vehicle=new VehicleFrame{State=new VehicleState{QuantumTravel=new VehicleQuantumTravel{
            State=QuantumTravelState.Traveling }}};
        Require(tracker.Read(travel,TimeSpan.FromSeconds(8.15))==new Place("Pyro I","Pyro System",Motion.Glitch),
            "named planet triggers during quantum with system context and style");
        Require(Read(164,root,Bloom,("moon","Pyro III-a"))==new Place("Pyro III-a","Bloom  ·  Pyro System",Motion.Glitch),
            "named moon retains parent and system");
        Require(Read(165,SystemNyx)==null && Read(166,SystemNyx,Parent,City)==Place.Samples[0],
            "Nyx root stays quiet before immediate Levski arrival");
    }

    static void PyroTriggers()
    {
        Place? First((string,string) node) => new ArrivalTracker().Read(Frame(1,Pyro,node),TimeSpan.Zero);
        Require(First(Orbit)==Place.Orbituary && First(("station","Orbiturary"))==Place.Orbituary,
            "both spellings resolve to Orbituary on connection");
        Require(First(("Starmap_Pyro_Orbiturary_Station",""))==Place.Orbituary &&
            First(("Pyro3_Orbituary","Localised"))==Place.Orbituary,"Orbituary record fallback");
        Require(First(Pyam) is {Name:"SUPERVISOR STATION 3-4",Subtitle:"PYROTECHNIC AMALGAMATED · PYRO",Style:Motion.Glitch},
            "PYAM exact title and all-caps subtitle");
        Require(First(("loc_PYAM_SUPVISR_03_04_station",""))==Place.Supervisor &&
            First(("asteroid","pyam–supvisr–3–4"))==Place.Supervisor &&
            First(("Pyro.PYAM_SUPERVISOR_3_4","Localised"))==Place.Supervisor,
            "PYAM record fallback and separator variants");
        Require(First(("port","PYAM-SUPVISR-3-40"))?.Name=="PYAM-SUPVISR-3-40" &&
            First(("port","PYAM-SUPVISR-3-5"))?.Name=="PYAM-SUPVISR-3-5" &&
            First(("unrelated","Ruin Station"))?.Name=="Ruin Station","no adjacent station override");
        var tracker=new ArrivalTracker();
        Place? Read(ulong n, params (string,string)[] path)=>tracker.Read(Frame(n,path),TimeSpan.FromMilliseconds(n*50));
        Require(Read(1,Pyro,Bloom,Orbit,("inside","Orbituary Clinic"))==Place.Orbituary &&
            Read(2,Pyro,Bloom,("port_3","Orbiturary"))==null && Read(3)==null &&
            Read(4,Pyro,Bloom,Orbit)==null,"nested station, spelling change and empty data do not replay");
        Require(Read(5,Pyro,Pyam)==Place.Supervisor && Read(6,Pyro,Pyam)==null &&
            Read(7,Pyro,("other_id","PYAM-SUPVISR-3-4"))==Place.Supervisor,
            "immediate next frame, stable ID filtering and distinct IDs");
    }

    static void Triggers()
    {
        var tracker=new ArrivalTracker();
        Place? Read(TelemetryStreamResponse f,double t=0)=>tracker.Read(f,TimeSpan.FromSeconds(t));
        Require(Read(new())==null && Read(Frame(1))==null,"empty and menu frames");
        Require(Read(Frame(2,SystemNyx,Parent,City))==Place.Samples[0],"first connected frame at Levski");
        Require(Read(Frame(2,("other","Different")))==null,"repeated sequence ignored");
        Require(Read(Frame(3))==null && Read(Frame(4,SystemNyx,Parent,("port_5","Левски")),11)==null,
            "missing data and localized name changes do not repeat");
        Require(Read(Frame(5,("sys_Pyro","Пайро"),("p","Станция")),12) is {Name:"Станция",Style:Motion.Glitch},
            "localized label and system ID");
        Require(Read(Frame(6,("sys_Stanton","Stanton"),("area","Orison")),12.01)?.Style==Motion.Fade,
            "new system triggers immediately");
        Require(Read(Frame(7,("sys_Pyro","Pyro"),("p","Station")),12.1)==null,"boundary replay ignored");
        Require(Read(Frame(8,SystemNyx,Parent),19)?.Name=="Delamar" &&
            Read(Frame(9,SystemNyx,Parent,City),19.05)?.Name=="Levski","Levski appears on next 20 Hz frame");
        Require(Read(Frame(10,SystemNyx,Parent,City,("blank"," ")),20)==null,"empty leaf ignored");
        Require(Read(Frame(11,SystemNyx,Parent,("id2","Levski")),20)?.Name=="Levski","distinct IDs with same label");
    }

    static async Task StreamCheck()
    {
        var builder=WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options=>options.Listen(IPAddress.Loopback,0,x=>x.Protocols=HttpProtocols.Http2));
        await using var app=builder.Build();
        string simulated=Guid.NewGuid().ToString("N");
        int calls=0;
        app.MapPost("/sc.game.telemetry.v1.GameTelemetryService/TelemetryStream", async ctx=>{
            calls++;
            await ctx.Request.Body.CopyToAsync(Stream.Null);
            ctx.Response.ContentType="application/grpc";
            ctx.Response.DeclareTrailer("grpc-status");
            await ctx.Response.StartAsync();
            if (ctx.Request.Headers.Authorization!="Bearer "+simulated)
            {
                ctx.Response.AppendTrailer("grpc-status","16");
                return;
            }
            foreach(var frame in new[]{Frame(1),Frame(2,SystemNyx,Parent),Frame(3,SystemNyx,Parent,City),
                Frame(4,SystemNyx,Parent,City),Frame(5,SystemNyx),Frame(6,SystemNyx,Parent,City),
                Frame(7,Pyro,Bloom,Orbit),Frame(8,Pyro,Bloom,Orbit),
                Frame(9,Pyro,("Starmap_Pyro_PYAM_SUPVISR_3_4","")),Frame(10,Pyro,Pyam with {Item1="Starmap_Pyro_PYAM_SUPVISR_3_4"})})
            {
                byte[] bytes=frame.ToByteArray(),prefix=new byte[5];
                BinaryPrimitives.WriteInt32BigEndian(prefix.AsSpan(1),bytes.Length);
                await ctx.Response.Body.WriteAsync(prefix);
                await ctx.Response.Body.WriteAsync(bytes);
                await ctx.Response.Body.FlushAsync();
                await Task.Delay(50);
            }
            ctx.Response.AppendTrailer("grpc-status","0");
        });
        await app.StartAsync();
        int port=new Uri(app.Urls.Single()).Port;
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var places=new List<Place>();
        int connections=0;
        await Telemetry.Listen(simulated,()=>connections++,target=>places.Add(target.Default),limit.Token,port);
        Require(connections==1 && places.Count==4 && places[0].Name=="Delamar" && places[1]==Place.Samples[0]
            && places[2]==Place.Orbituary && places[3]==Place.Supervisor,
            "real gRPC client on simulated loopback HTTP/2 stream");
        bool rejected=false;
        try { await Telemetry.Listen("invalid",()=>connections++,target=>places.Add(target.Default),limit.Token,port); }
        catch(RpcException ex) { rejected=ex.StatusCode==StatusCode.Unauthenticated; }
        Require(rejected && calls==2 && connections==1,"authentication rejection with no retry");
        await app.StopAsync();
    }

    static BitmapSource Render(FrameworkElement view,int w,int h,string name)
    {
        view.Measure(new Size(w,h));
        view.Arrange(new Rect(0,0,w,h));
        view.UpdateLayout();
        var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        bmp.Render(view);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using var file=File.Create(Path.Combine("previews",name+".png"));
        png.Save(file);
        return bmp;
    }
    static void EditorTests(TitleOverrides store,string path,ImageSource sky,MainWindow main)
    {
        static void Click(System.Windows.Controls.Button button)
        {
            if (!button.IsEnabled) throw new Exception("Disabled control: "+button.Name);
            button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        }
        static void Screenshot(TitleEditor editor,string name)
        {
            var content=(FrameworkElement)editor.Content;
            editor.Content=null;
            var box=new System.Windows.Controls.Border {Background=editor.Background,Resources=editor.Resources,Child=content};
            box.SetValue(System.Windows.Documents.TextElement.ForegroundProperty,editor.Foreground);
            box.SetValue(System.Windows.Documents.TextElement.FontSizeProperty,editor.FontSize);
            box.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,editor.FontFamily);
            Render(box,634,(int)editor.Height-44,name);
            Require(((System.Windows.Controls.ScrollViewer)content).ScrollableHeight<1,name+" controls fit");
        }
        var tracker=new ArrivalTracker();
        tracker.Read(Frame(1,Pyro,Pyam),TimeSpan.Zero);
        var detected=tracker.LastArrival!;
        var sample=Target.Samples[4];
        var edit=new TitleEditor(store,sample,detected,"Bahnschrift",true,sky);
        Require(edit.TitleBox.Text=="SUPERVISOR STATION 3-4" && edit.SubtitleBox.Text=="PYROTECHNIC AMALGAMATED · PYRO",
            "editor shows built-in Supervisor mapping");
        Screenshot(edit,"Edit-location-titles");
        edit.TitleBox.Text="Gate Three"; edit.SubtitleBox.Text="Bloom · Pyro";
        Click(edit.Replay); Click(edit.SaveButton);
        Require(edit.Result==sample && store.Apply(detected)==new Place("GATE THREE","BLOOM · PYRO",Motion.Glitch),
            "preview edit applies to live station without changing effect");
        Click(main.Supervisor);
        Require(main.SelectedSample.Name=="GATE THREE" && main.ShowGame.ToolTip.ToString()!.Contains("GATE THREE"),
            "saved preview feeds Test on game");
        var reopened=new TitleOverrides(path);
        Require(reopened.Apply(sample)==store.Apply(detected) && !File.ReadAllText(path).Contains("passphrase",StringComparison.OrdinalIgnoreCase),
            "title-only preferences persist across restart");
        var reset=new TitleEditor(reopened,detected,detected,"Bahnschrift",false,sky);
        Require(reset.Locations.SelectedIndex==0 && reset.TitleBox.Text=="GATE THREE","last detected selection loads saved title");
        Click(reset.Reset); Click(reset.SaveButton);
        Require(new TitleOverrides(path).Apply(sample)==Place.Supervisor && reopened.Apply(detected)==Place.Supervisor,
            "reset restores Supervisor for preview and live");
        var add=new TitleEditor(reopened,sample,detected,"Bahnschrift",true,sky);
        Click(add.NewLocation); add.SystemBox.Text="Pyro System"; add.Kind.SelectedIndex=1;
        add.ValueBox.Text="asteroid_4"; add.TitleBox.Text="The key station"; add.SubtitleBox.Text="";
        Screenshot(add,"Add-location");
        Click(add.SaveButton);
        Require(new TitleOverrides(path).Apply(detected) is {Name:"THE KEY STATION",Context:"",Style:Motion.Glitch},
            "manual ID and blank subtitle persist");
        Require(reopened.Apply(detected with {System="Nyx"})==Place.Supervisor &&
            reopened.Apply(detected with {Id="asteroid_40"})==Place.Supervisor,"exact ID and system scope");
        reopened.Save(sample.NameKey,"generic name","Pyro");
        Require(reopened.Apply(sample).Name=="GENERIC NAME" && reopened.Apply(detected).Name=="THE KEY STATION",
            "exact ID beats name-only fallback");
        Require(tracker.Read(Frame(2,Pyro),TimeSpan.FromSeconds(8))==null &&
            tracker.Read(Frame(3,Pyro,Pyam),TimeSpan.FromSeconds(9))==null &&
            tracker.Read(Frame(4,Pyro,Bloom),TimeSpan.FromSeconds(9.05))?.Name=="Bloom",
            "text edits cannot trigger system or repeat titles");
        var newName=new TitleEditor(reopened,sample,detected,"Bahnschrift",false,sky);
        Click(newName.NewLocation); newName.ValueBox.Text="Bloom"; newName.TitleBox.Text="New Bloom";
        Click(newName.SaveButton);
        Require(reopened.Apply(tracker.LastArrival!).Name=="NEW BLOOM" &&
            reopened.Apply(tracker.LastArrival! with {Name="Bloom East"}).Name=="Bloom" &&
            reopened.Apply(tracker.LastArrival! with {System="Nyx"}).Name=="Bloom","manual exact name in one system");
        edit.Close(); reset.Close(); add.Close(); newName.Close();
    }
    static void PaletteTests(ImageSource sky)
    {
        foreach (var (system,location,instant) in new[] {("Nyx",Target.Samples[0],1.16),
            ("Stanton",Target.Samples[1],.95),("Pyro",Target.Samples[4],.35)})
        {
            bool Accent(int r,int g,int b) => system switch {
                "Nyx"=>b>r+24 && g>r+12 && b>g+5,
                "Stanton"=>g>r+24 && g>b+10,
                _=>r>b+30 && g>b+8 && r>g+6 };
            foreach (var (effects,time,label) in new[]{(true,2.6,"settled"),(false,2.6,"static"),(true,instant,"motion")})
            {
                var plate=new TitleArt();
                plate.Play(location.Default,"Bahnschrift",effects,true,time);
                Render(new System.Windows.Controls.Border {Background=new ImageBrush(sky),Child=plate},1260,388,system+"-"+label);
                var custom=new TitleArt();
                custom.Play(location.Default with {Name="CUSTOM TITLE",Context="CUSTOM SUBTITLE"},"Bahnschrift",effects,false,time);
                var image=Render(custom,1536,302,system+"-custom-"+label);
                var bytes=new byte[1536*302*4];
                image.CopyPixels(bytes,1536*4,0);
                int white=0,color=0,sub=0;
                for(int i=0;i<bytes.Length;i+=4)
                {
                    int b=bytes[i],g=bytes[i+1],r=bytes[i+2];
                    if (i/(1536*4)<170)
                    {
                        if (r>232 && g>232 && b>232) white++;
                        if (Accent(r,g,b)) color++;
                    }
                    else if (Accent(r,g,b)) sub++;
                }
                if (label=="motion") Require(color>60,system+" incoming effect uses the system color");
                else Require(white>3000 && sub>180 && (!effects ? color==0 : color<white),
                    system+" "+label+" neutral title, colored subtitle on custom text");
            }
        }
    }
    static void Visuals()
    {
        Directory.CreateDirectory("previews");
        string file=Path.GetFullPath(Path.Combine("previews","rules-"+Guid.NewGuid()+".json"));
        var store=new TitleOverrides(file);
        var main=new MainWindow(store);
        var content=(FrameworkElement)main.Content;
        var surround=new System.Windows.Controls.Border { Background=main.Background };
        main.Content=null;
        surround.Child=content;
        surround.Resources=main.Resources;
        surround.SetValue(System.Windows.Documents.TextElement.ForegroundProperty,main.Foreground);
        surround.SetValue(System.Windows.Documents.TextElement.FontSizeProperty,main.FontSize);
        surround.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,main.FontFamily);
        Render(surround,646,645,"Settings-Pyro");
        Require(main.SelectedSample==Place.Orbituary,"Orbituary selected on launch");
        main.Supervisor.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        Require(main.SelectedSample==Place.Supervisor && main.SelectedSample.Subtitle=="PYROTECHNIC AMALGAMATED · PYRO" &&
            main.ShowGame.ToolTip.ToString()!.Contains("SUPERVISOR STATION 3-4"),
            "Supervisor preview and Test on game select same station");
        main.Orbituary.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        Require(main.SelectedSample==Place.Orbituary && main.ShowGame.ToolTip.ToString()!.Contains("Orbituary"),
            "Orbituary preview and Test on game select same station");
        Require(main.TypefacePicker.Items.Count>0 && main.Effects.IsChecked.HasValue,"installed fonts and effect switch");
        foreach(var sample in Place.Samples.Take(3).Append(Place.Samples[0] with {Style=Motion.Static}))
        {
            var art=new TitleArt();
            art.Play(sample,"Bahnschrift",true,true,sample.Style switch {
                Motion.Glitch=>.34,Motion.Eclipse=>1.16,Motion.Fade=>.95,_=>2.6 });
            var plate=new System.Windows.Controls.Border {Background=new ImageBrush(main.Scene.ImageSource),Child=art};
            Render(plate,840,258,sample.Style.ToString());
            var overlayArt=new TitleArt();
            overlayArt.Play(sample,"Bahnschrift",true,true,2.65);
            var bmp=Render(overlayArt,1536,302,sample.Style+"-overlay");
            var bytes=new byte[bmp.PixelWidth*bmp.PixelHeight*4];
            bmp.CopyPixels(bytes,bmp.PixelWidth*4,0);
            int filled=0;
            for(int i=3;i<bytes.Length;i+=4) if (bytes[i]!=0) filled++;
            Require(filled>2000 && filled<110000 && bytes[3]==0,sample.Style+" alpha and title coverage");
        }
        foreach (var sample in new[] {Place.Orbituary, Place.Supervisor})
        {
            string key=sample==Place.Orbituary ? "Orbituary" : "Supervisor-Station-3-4";
            var art=new TitleArt();
            art.Play(sample,"Bahnschrift",true,true,2.6);
            var plate=new System.Windows.Controls.Border {Background=new ImageBrush(main.Scene.ImageSource),Child=art};
            Render(plate,1260,388,key);
            if (sample==Place.Supervisor)
            {
                var arrival=new ArrivalTracker().Read(Frame(1,Pyro,Pyam),TimeSpan.Zero)!;
                foreach (bool effects in new[]{true,false})
                {
                    byte[] Pixels(Place place,bool preview)
                    {
                        var layer=new TitleArt();
                        layer.Play(place,"Bahnschrift",effects,preview,2.6);
                        var bg=new System.Windows.Controls.Border {Background=new ImageBrush(main.Scene.ImageSource),Child=layer};
                        var result=Render(bg,1260,388,key+(preview?"-preview":"-arrival")+(effects?"-on":"-off"));
                        var data=new byte[1260*388*4];
                        result.CopyPixels(data,1260*4,0);
                        return data;
                    }
                    Require(Pixels(sample,true).SequenceEqual(Pixels(arrival,false)),
                        $"Supervisor preview and telemetry pixels match with effects={effects}");
                }
            }
            foreach (var (w,h,face,on,t) in new[]{(592,182,"Bahnschrift",true,2.6),
                (1024,202,"Arial Black",false,2.6),(1536,302,"Segoe UI",true,.35),(1536,302,"Bahnschrift",true,2.6)})
            {
                var overlayArt=new TitleArt();
                overlayArt.Play(sample,face,on,true,t);
                var bitmap=Render(overlayArt,w,h,key+"-"+w+(t<1?"-glitch":""));
                var pixels=new byte[w*h*4];
                bitmap.CopyPixels(pixels,w*4,0);
                int count=0,left=w,right=0,top=h,bottom=0;
                for(int y=0;y<h;y++) for(int x=0;x<w;x++)
                {
                    if(pixels[(y*w+x)*4+3]<8) continue;
                    count++;
                    left=Math.Min(left,x); right=Math.Max(right,x);
                    top=Math.Min(top,y); bottom=Math.Max(bottom,y);
                }
                Require(count>450 && left>4 && right<w-5 && top>4 && bottom<h-5,
                    $"{key} fits {w}x{h} {face} effects={on} t={t}");
            }
        }
        PaletteTests(main.Scene.ImageSource);
        try { EditorTests(store,file,main.Scene.ImageSource,main); }
        finally { if (File.Exists(file)) File.Delete(file); }
        var overlay=new Overlay();
        nint foreground=Desktop.GetForegroundWindow();
        var handle=new WindowInteropHelper(overlay).EnsureHandle();
        Require((Desktop.GetStyle(handle,-20)&Overlay.ExFlags)==Overlay.ExFlags && !overlay.ShowActivated
            && !overlay.IsHitTestVisible && Desktop.GetForegroundWindow()==foreground,
            "layered click-through, no-activate window flags");
        var fake=new Window { Width=1200,Height=760,Left=-18000,Top=-18000,ShowActivated=false,
            WindowStyle=WindowStyle.None,ShowInTaskbar=false,Opacity=0 };
        fake.Show();
        nint target=new WindowInteropHelper(fake).Handle;
        overlay.Play(target,foreground,Place.Samples[0],"Bahnschrift",true);
        bool Aligned()
        {
            return Desktop.Area(target,out var expected) && GetWindowRect(handle,out var actual)
                && expected.Equals(actual) && overlay.IsVisible;
        }
        Require(Aligned() && foreground==Desktop.GetForegroundWindow(),"overlay matches off-screen test window without focus change");
        Desktop.SetWindowPos(target,0,-17000,-16000,900,510,0x14);
        var frame=new System.Windows.Threading.DispatcherFrame();
        var timer=new System.Windows.Threading.DispatcherTimer {Interval=TimeSpan.FromMilliseconds(220)};
        timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};
        timer.Start();
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        Require(Aligned(),"tracking after move and resize");
        overlay.Stop();
        fake.Close();
        overlay.Close();
        main.Close();
    }
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint hwnd,out Desktop.Box rect);

    [STAThread] static void Main()
    {
        Triggers();
        SystemGaps();
        PyroTriggers();
        StreamCheck().GetAwaiter().GetResult();
        Visuals();
    }
}
