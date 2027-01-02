using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CakePet.Core;
using CakePet.Windows.CursorRig;

namespace CakePet.Windows;

internal sealed partial class PackageEditorPage
{
    // Exclude transparent padding. Allow a playing preview to grow its frame, never pump it.
    private static Int32Rect InkBounds(byte[] pixels,int side)
    {
        int x0=side,y0=side,x1=-1,y1=-1;
        for(int y=0;y<side;y++)for(int x=0;x<side;x++){
            if(pixels[(y*side+x)*4+3]<9)continue;
            x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);
        }
        if(x1<0)return new(0,0,side,side);
        int pad=Math.Max(2,Math.Max(x1-x0,y1-y0)/20);
        x0=Math.Max(0,x0-pad);y0=Math.Max(0,y0-pad);
        return new(x0,y0,Math.Min(side,x1+pad+1)-x0,Math.Min(side,y1+pad+1)-y0);
    }
    private static BitmapSource Tight(BitmapSource source)
    {
        int size=source.PixelWidth;
        var pixels=new byte[size*size*4];source.CopyPixels(pixels,size*4,0);
        var crop=new CroppedBitmap(source,InkBounds(pixels,size));crop.Freeze();return crop;
    }
    private static void ChoiceMark(Button tile,bool multiple=false)
    {
        if(tile.Content is not StackPanel stack||stack.Children[0] is not Image image)return;
        stack.Children.RemoveAt(0);
        var badge=new Border{Width=14,Height=14,CornerRadius=new CornerRadius(multiple?3:7),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
            Background=Ui.Brush("Surface"),BorderThickness=new Thickness(1.3),IsHitTestVisible=false};
        var check=Ui.Text(multiple?"✓":"●",multiple?10:8);
        check.FontWeight=FontWeights.Bold;check.Foreground=Ui.Brush("Accent");
        check.VerticalAlignment=VerticalAlignment.Center;check.HorizontalAlignment=HorizontalAlignment.Center;
        badge.Child=check;
        stack.Children.Insert(0,new Grid{Children={image,badge}});
        void Paint(bool selected){
            badge.BorderBrush=Ui.Brush(selected?"Accent":"Muted");
            check.Visibility=selected?Visibility.Visible:Visibility.Hidden;
        }
        tile.Tag=(Action<bool>)Paint;Paint(tile.BorderBrush==Ui.Brush("Accent"));
    }
    private sealed partial class CatPlayer
    {
        private CatPose? displayedPose;
        private readonly DispatcherTimer dwell=new(){Interval=TimeSpan.FromMilliseconds(650)};
        private Button? hovered;
        private Popup? large;
        private Action? paintLarge;
        private void HideLarge()
        {
            dwell.Stop();hovered=null;paintLarge=null;
            if(large!=null){large.IsOpen=false;large.PlacementTarget=null;large=null;}
        }
        public void Preview(Button button,string name,Action<JsonObject> candidate,Func<CatPose,CatPose>? modify=null)
        {
            ToolTipService.SetIsEnabled(button,false);
            System.Windows.Automation.AutomationProperties.SetName(button,name);
            void Leave(){if(hovered==button)HideLarge();dwell.Tick-=Open;}
            button.MouseLeave+=(_,_)=>Leave();button.Unloaded+=(_,_)=>Leave();
            button.IsVisibleChanged+=(_,_)=>{if(!button.IsVisible)Leave();};
            button.PreviewMouseDown+=(_,_)=>Leave();
            button.MouseEnter+=(_,_)=>{
                HideLarge();hovered=button;
                dwell.Tick-=Open;dwell.Tick+=Open;dwell.Start();
            };
            void Open(object? sender,EventArgs args)
            {
                dwell.Tick-=Open;
                if(hovered!=button)return;
                dwell.Stop();
                if(!button.IsVisible||!button.IsMouseOver||displayedPose==null){HideLarge();return;}
                var picture=new Image{Width=218,Height=210,Stretch=Stretch.Uniform};
                var title=Ui.Text(name,14);title.TextAlignment=TextAlignment.Center;title.MaxWidth=216;
                var subtitle=Ui.Text("",11,true);subtitle.TextAlignment=TextAlignment.Center;
                var panel=new StackPanel{Children={picture,title,subtitle}};
                var popup=new Popup{AllowsTransparency=true,PlacementTarget=button,Placement=PlacementMode.Left,
                    HorizontalOffset=-7,IsHitTestVisible=false,StaysOpen=true,Child=new Border{IsHitTestVisible=false,
                    BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),Background=Ui.Brush("Surface"),
                    Padding=new Thickness(10),CornerRadius=new CornerRadius(15),Child=panel}};
                large=popup;
                var owner=Window.GetWindow(button);
                void Close(object? s,EventArgs e)=>Leave();
                if(owner!=null)owner.Deactivated+=Close;
                popup.Closed+=(_,_)=>{if(owner!=null)owner.Deactivated-=Close;};
                const int side=344;
                Int32Rect? view=null;
                long last=-100;string clip="";JsonElement cached=default,trial=default;
                var bitmap=new WriteableBitmap(side,side,96,96,PixelFormats.Pbgra32,null);
                void Paint(){
                    if(displayedPose==null||!button.IsVisible||!button.IsMouseOver){HideLarge();return;}
                    long now=Environment.TickCount64;
                    if(!Paused&&clip==Id&&now-last<36)return;
                    last=now;
                    try{
                        var look=LookAt(Index);
                        if(!look.Equals(cached)){
                            var data=JsonNode.Parse(look.GetRawText())!.AsObject();
                            candidate(data);trial=AppearanceLayers.Freeze(data);cached=look;
                        }
                        var pose=modify?.Invoke(displayedPose)??displayedPose;
                        var pixels=CatSurface.Draw(pose,trial,side,Mirror?-1:1,false,Pack,useTrack:false);
                        bitmap.WritePixels(new Int32Rect(0,0,side,side),pixels,side*4,0);
                        var rect=InkBounds(pixels,side);
                        if(!Paused&&clip==Id&&view is {} old){
                            int x=Math.Min(old.X,rect.X),y=Math.Min(old.Y,rect.Y);
                            rect=new(x,y,Math.Max(old.X+old.Width,rect.X+rect.Width)-x,Math.Max(old.Y+old.Height,rect.Y+rect.Height)-y);
                        }
                        if(view!=rect)picture.Source=new CroppedBitmap(bitmap,rect);
                        view=rect;clip=Id;subtitle.Text=Paused?$"{Id} · 第 {Index+1} 帧":Id;
                    }catch(Exception error){System.Diagnostics.Trace.TraceError(error.ToString());HideLarge();}
                }
                paintLarge=Paint;Paint();
                if(large==popup)popup.IsOpen=true;
                else if(owner!=null)owner.Deactivated-=Close;
            }
        }
    }
}
