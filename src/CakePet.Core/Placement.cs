namespace CakePet.Core;

public readonly record struct DropPreview(Edge Side,Point Anchor,bool Snap,long Age);

public sealed partial class PetEngine
{
    private Edge previewEdge,blockedEdge;
    private double closestDistance,pullback;
    private bool snapArmed;
    private long snapElapsed,previewAge;
    public DropPreview? Placement {get;private set;}
    public long PlacementRest {get;private set;}
    public void CancelPlacement()=>ResetPlacement();
    private void ResetPlacement()
    {
        Placement=null;snapArmed=false;previewEdge=blockedEdge=Edge.None;
        snapElapsed=previewAge=PlacementRest=0;
    }
    // Preview only changes rendering. Capture, physics, and authored drag events remain intact.
    public double PlacementScale {get;set;}=1;
    public void UpdatePlacement(Point cursor,double speed,long elapsed)
    {
        if(Body.State!=PhysicalState.Dragging||Space==null){Placement=null;return;}
        var near=Space.Nearest(cursor,wrap:HorizontalWrap);
        // Latch the chosen side at corners. Only perpendicular travel can detach it.
        double band=Math.Max(80*PlacementScale,DisplaySize);
        double entry=Math.Min(Body.SnapDistance,Math.Max(28*PlacementScale,DisplaySize*.35));
        double max=Math.Max(entry,Math.Max(28*PlacementScale,DisplaySize*.55));
        if(snapArmed&&Space.Nearest(cursor,previewEdge,wrap:HorizontalWrap) is BoundaryContact held&&
            held.Distance-closestDistance<band)near=held;
        if(near is not BoundaryContact c||c.Distance>max+band*1.6){
            Placement=null;snapArmed=false;previewEdge=blockedEdge=Edge.None;snapElapsed=previewAge=0;return;
        }
        var segment=Space.Edges[c.Segment];var side=segment.Side;
        if(side!=previewEdge){
            previewEdge=side;snapArmed=false;Placement=null;closestDistance=c.Distance;snapElapsed=previewAge=0;
            if(side!=blockedEdge)blockedEdge=Edge.None;
            pullback=c.Distance;
        }
        bool wasSnap=Placement?.Snap==true;
        closestDistance=Math.Min(closestDistance,c.Distance);
        if(snapArmed&&c.Distance-closestDistance>=band){snapArmed=false;blockedEdge=side;pullback=c.Distance;snapElapsed=0;}
        if(blockedEdge==side){
            pullback=Math.Max(pullback,c.Distance);
            if(pullback-c.Distance>=band*.65){blockedEdge=Edge.None;closestDistance=c.Distance;snapElapsed=0;}
        }
        bool eligible=Body.SnapEnabled&&Body.SnapEdges.HasFlag(side)&&blockedEdge==Edge.None&&
                      c.Distance<=entry&&speed<=Body.SnapSpeed;
        if(eligible)snapElapsed+=elapsed;else snapElapsed=0;
        bool snap=snapArmed||eligible&&snapElapsed>=350;
        bool gentle=speed<=GentleSpeed;
        bool canLand=side==Body.GravitySurface||ClimbEnabled&&Body.MotionEnabled||!Body.GravityEnabled&&side==Edge.Bottom;
        if(!snap&&(!gentle||!canLand||c.Distance>(blockedEdge==side?max+band:max))){
            Placement=null;previewAge=0;return;
        }
        if(snap&&!snapArmed){snapArmed=true;closestDistance=c.Distance;}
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
        bool soft=velocity.Length<=GentleSpeed;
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
