namespace CakePet.Core;

public readonly record struct DropPreview(Edge Side,Point Anchor,bool Snap,long Age);

public sealed partial class PetEngine
{
    private Edge previewEdge,blockedEdge;
    private double closestDistance,pullback,entryDepth;
    private bool snapArmed,placeGently;
    private long snapElapsed,previewAge;
    private Point lastPointer;
    public DropPreview? Placement {get;private set;}
    public long PlacementRest {get;private set;}
    public void CancelPlacement()=>ResetPlacement();
    private void ResetPlacement()
    {
        Placement=null;snapArmed=placeGently=false;previewEdge=blockedEdge=Edge.None;
        snapElapsed=previewAge=PlacementRest=0;
    }
    public double PlacementScale {get;set;}=1;
    private double PullDistance=>Math.Clamp(DisplaySize*.12,8*PlacementScale,24*PlacementScale);
    private static double Outward(Point v,Edge side)=>side switch{
        Edge.Bottom=>v.Y,Edge.Top=>-v.Y,Edge.Right=>v.X,Edge.Left=>-v.X,_=>0};

    // A physical stop can consume every pixel of a drag. Require deliberate outward
    // motion at an exposed screen edge, including when no WM_MOUSEMOVE was sent.
    public Edge PressureEdge(Point cursor,Point relative,DesktopSpace screens,double minimum=8)
    {
        if(!Body.SnapEnabled||Space==null)return Edge.None;
        var edge=Math.Abs(relative.X)>Math.Abs(relative.Y)
            ?relative.X>0?Edge.Right:Edge.Left :relative.Y>0?Edge.Bottom:Edge.Top;
        if(!Body.SnapEdges.HasFlag(edge)||Outward(relative,edge)<minimum||
           screens.Nearest(cursor,edge) is not BoundaryContact stop||stop.Distance>1.5||
           Space.Nearest(cursor,edge,wrap:HorizontalWrap) is not BoundaryContact wall)return Edge.None;
        if(Body.SnapDistance<0&&Outward(wall.Position-cursor,edge)>Body.SnapDistance)return Edge.None;
        // The taskbar may separate the activity line from the monitor limit.
        return wall.Distance<=Body.SnapDistance||Outward(cursor-wall.Position,edge)>0&&
            (Space.Clamp(cursor)-wall.Position).Length<1 ? edge : Edge.None;
    }

    public void UpdatePlacement(Point cursor,double speed,long elapsed)=>
        UpdatePlacementCore(cursor,new Point(speed,speed),speed,elapsed,Edge.None);
    public void UpdatePlacement(Point cursor,Point velocity,long elapsed,Edge pressure=Edge.None)=>
        UpdatePlacementCore(cursor,velocity,velocity.Length,elapsed,pressure);
    private void UpdatePlacementCore(Point cursor,Point velocity,double totalSpeed,long elapsed,Edge pressure)
    {
        if(Body.State!=PhysicalState.Dragging||Space==null){Placement=null;return;}
        var delta=cursor-lastPointer;
        lastPointer=cursor;
        double band=PullDistance;
        // Keep the normal approach band compact. Explicit extra distance extends
        // that band. Negative values require crossing an inset activity boundary.
        double entry=Math.Min(Body.SnapDistance,Math.Max(28*PlacementScale,DisplaySize*.35)+Math.Max(0,Body.SnapDistance-100));
        double max=Math.Max(entry,Math.Max(28*PlacementScale,DisplaySize*.55));
        // Either the cursor or the grabbed support point may reach the wall first.
        // Compare actual union segments so connected display seams remain passable.
        BoundaryContact? near=null;
        double best=double.PositiveInfinity;
        for(int i=0;i<Space.Edges.Count;i++){
            if(!Space.IsWalkable(i,HorizontalWrap))continue;
            var wall=Space.Edges[i];var edge=wall.Side;
            var q=wall.Closest(cursor);double d=(cursor-q).Length;
            double foot=(AnchorWorld-wall.Closest(AnchorWorld)).Length;
            if(entry<0&&Outward(q-cursor,edge)<0&&(Space.Clamp(cursor)-q).Length<1)
                d=Outward(q-cursor,edge);
            else if(d<=max+DisplaySize)d=Math.Min(d,foot);
            bool pinned=edge==previewEdge&&(snapArmed||blockedEdge==edge);
            if(d>max+(pinned?DisplaySize:0)&&edge!=pressure)continue;
            double rank=d;
            if(Body.SnapEnabled&&Body.SnapEdges.HasFlag(edge)&&d<=entry)rank-=band*.5;
            if(Outward(delta,edge)>Math.Max(1,delta.Length*.7))rank-=band*.6;
            if(edge==previewEdge)rank-=band*.25;
            if(pinned)rank-=max+DisplaySize+band;
            if(edge==pressure&&!snapArmed)rank-=2*(max+DisplaySize+band);
            if(rank<best){near=new(i,q,d);best=rank;}
        }
        if(near is not BoundaryContact c){ResetPlacement();return;}
        var segment=Space.Edges[c.Segment];var side=segment.Side;
        // Signed pointer depth stays responsive even when the character is clamped
        // or the pointer is on the taskbar outside the active rectangle.
        double depth=Outward(c.Position-cursor,side);
        double speed=Math.Abs(Outward(velocity,side));
        bool enabled=Body.SnapEnabled&&Body.SnapEdges.HasFlag(side);
        if(side!=previewEdge){
            previewEdge=side;snapArmed=placeGently=false;Placement=null;
            closestDistance=entryDepth=depth;snapElapsed=previewAge=0;
            blockedEdge=Edge.None;
        }
        bool wasSnap=Placement?.Snap==true;
        closestDistance=Math.Min(closestDistance,depth);
        if(snapArmed&&(!enabled||depth-closestDistance>=band)){
            snapArmed=false;blockedEdge=side;pullback=depth;snapElapsed=0;
        }
        bool pushing=pressure==side;
        bool shortReturn=false;
        if(blockedEdge==side){
            pullback=Math.Max(pullback,depth);
            if(pushing||pullback-depth>=band*.55){
                shortReturn=pullback-closestDistance<=band*2.5&&depth>=closestDistance-band;
                blockedEdge=Edge.None;closestDistance=entryDepth=depth;snapElapsed=0;
                pushing=true;
            }else if(c.Distance>max+band&&depth-closestDistance>DisplaySize+band){
                blockedEdge=Edge.None;entryDepth=depth;
            }
        }
        bool eligible=enabled&&blockedEdge==Edge.None&&(c.Distance<=entry||pressure==side)&&
                      (speed<=Body.SnapSpeed||shortReturn&&Body.SnapSpeed>0);
        if(eligible){
            snapElapsed+=elapsed;
            entryDepth=Math.Max(entryDepth,depth);
            // Only a second push close to the wall accelerates a regular drag.
            pushing|=entryDepth-depth>=band*.65&&depth<=band&&Outward(delta,side)>0;
        }else{snapElapsed=0;entryDepth=depth;}
        bool snap=snapArmed||eligible&&(pushing||snapElapsed>=300);
        if(snap&&!snapArmed){snapArmed=true;closestDistance=depth;}
        placeGently=blockedEdge==side&&depth-closestDistance<=band*2.5;
        bool gentle=placeGently||totalSpeed<=GentleSpeed;
        bool canLand=side==Body.GravitySurface||ClimbEnabled&&Body.MotionEnabled||!Body.GravityEnabled&&side==Edge.Bottom;
        if(!snap&&(!gentle||!canLand||c.Distance>(blockedEdge==side?max+DisplaySize:max))){
            Placement=null;previewAge=0;return;
        }
        previewAge=Placement!=null&&snap==wasSnap?previewAge+elapsed:0;
        Placement=new(side,segment.Closest(AnchorWorld),snap,previewAge);
    }
    private double GentleSpeed=>Math.Clamp(DisplaySize*1.7,160,480);
    public PetRenderGeometry PreviewGeometry(DropPreview preview,Frame frame)
    {
        var size=RenderSize;var g=geometryProvider?.Invoke(frame)??default;
        var scale=(double)size/Role.Package.AnchorRes;
        var raw=geometryProvider==null?new Point(size/2d,size):new Point(g.AnchorX*scale,g.AnchorY*scale);
        var offset=AnchorGeometry.Transform(raw,size,preview.Side,Facing);
        return new(frame,size,Facing,preview.Side,g,offset,preview.Anchor-offset);
    }
    private void ReleasePointer(Point velocity)
    {
        var world=AnchorWorld;
        var preview=Placement;
        bool soft=placeGently||velocity.Length<=GentleSpeed;
        dragPointer=null;ResetPlacement();
        if(preview is DropPreview place&&(place.Snap||soft)&&Space!.Nearest(place.Anchor,place.Side,wrap:HorizontalWrap) is BoundaryContact contact){
            Body.Reset(Body.Position);
            Role.SetEnvironment(place.Snap,PhysicalState.Free);
            if(place.Snap||ClimbEnabled&&Body.MotionEnabled)AttachSpace(contact,place.Snap);
            else PlaceAnchor(contact.Position);
            if(!place.Snap)PlacementRest=7000;
        }else{
            if(soft){Body.Reset(Body.Position);PlacementRest=7000;}else Body.Release(velocity);
            PlaceAnchor(Space!.Clamp(world));Role.SetEnvironment(false,Body.State);
        }
    }
}
