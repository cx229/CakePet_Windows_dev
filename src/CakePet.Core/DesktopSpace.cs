namespace CakePet.Core;

// A union of axis-aligned screen activity rectangles, expressed in physical desktop pixels.
// Boundary segments are directed clockwise around occupied space (interior on the right).
public readonly record struct DesktopBoundary(Point Start,Point End,Edge Side)
{
    public double Length=>(End-Start).Length;
    public Point Tangent=>(End-Start)*(1/Length);
    public Point At(double distance)=>Start+Tangent*Math.Clamp(distance,0,Length);
    public double Along(Point p)=>Math.Clamp((p.X-Start.X)*Tangent.X+(p.Y-Start.Y)*Tangent.Y,0,Length);
    public Point Closest(Point p)=>At(Along(p));
}
public readonly record struct BoundaryContact(int Segment,Point Position,double Distance);
public readonly record struct BoundaryTravel(Point Position,Edge Side,int Segment);
public readonly record struct SpaceMotion(Point Position,Edge Hit,bool Wrapped);
public sealed class DesktopSpace
{
    private const double Eps=1e-7;
    private readonly Bounds[] areas;
    private readonly DesktopBoundary[] edges;
    private readonly int[] next,previous,component;
    private readonly int[] wrapNext,wrapPrevious,wrapComponent;
    private readonly bool[] wrapOpen;
    public IReadOnlyList<Bounds> Areas=>areas;
    public IReadOnlyList<DesktopBoundary> Edges=>edges;
    public DesktopSpace(IEnumerable<Bounds> rectangles)
    {
        areas=rectangles.Where(a=>a.Right>a.Left&&a.Bottom>a.Top).Distinct().ToArray();
        if(areas.Length==0)throw new ArgumentException("Empty desktop space.");
        var xs=areas.SelectMany(a=>new[]{a.Left,a.Right}).Distinct().Order().ToArray();
        var ys=areas.SelectMany(a=>new[]{a.Top,a.Bottom}).Distinct().Order().ToArray();
        var occupied=new bool[xs.Length-1,ys.Length-1];
        for(int x=0;x<xs.Length-1;x++)for(int y=0;y<ys.Length-1;y++)occupied[x,y]=Contains(new Point((xs[x]+xs[x+1])/2,(ys[y]+ys[y+1])/2));
        bool Has(int x,int y)=>x>=0&&y>=0&&x<xs.Length-1&&y<ys.Length-1&&occupied[x,y];
        var segments=new List<DesktopBoundary>();
        for(int x=0;x<xs.Length-1;x++)for(int y=0;y<ys.Length-1;y++)if(Has(x,y))
        {
            double l=xs[x],r=xs[x+1],t=ys[y],b=ys[y+1];
            if(!Has(x,y-1))segments.Add(new(new(l,t),new(r,t),Edge.Top));
            if(!Has(x+1,y))segments.Add(new(new(r,t),new(r,b),Edge.Right));
            if(!Has(x,y+1))segments.Add(new(new(r,b),new(l,b),Edge.Bottom));
            if(!Has(x-1,y))segments.Add(new(new(l,b),new(l,t),Edge.Left));
        }
        edges=segments.ToArray();next=new int[edges.Length];previous=new int[edges.Length];component=new int[edges.Length];Array.Fill(next,-1);Array.Fill(previous,-1);Array.Fill(component,-1);
        var starts=Enumerable.Range(0,edges.Length).GroupBy(i=>edges[i].Start).ToDictionary(g=>g.Key,g=>g.ToArray());
        for(int i=0;i<edges.Length;i++)
        {
            if(!starts.TryGetValue(edges[i].End,out var candidates))continue;
            var tangent=edges[i].Tangent;
            // At a point-only screen contact choose the right turn, keeping the loops separate.
            next[i]=candidates.OrderByDescending(j=>TurnRank(tangent,edges[j].Tangent)).First();
            previous[next[i]]=i;
        }
        LabelComponents(next,component);
        // Each vertical grid segment has identical y subdivision on both outer sides.
        // Glue opposite open segments together, removing them from the walkable contour.
        wrapOpen=new bool[edges.Length];var pair=new int[edges.Length];Array.Fill(pair,-1);
        double left=areas.Min(a=>a.Left),right=areas.Max(a=>a.Right);
        var rightEdges=Enumerable.Range(0,edges.Length).Where(i=>edges[i].Side==Edge.Right&&edges[i].Start.X==right)
            .ToDictionary(i=>(edges[i].Start.Y,edges[i].End.Y));
        for(int i=0;i<edges.Length;i++)
        {
            var e=edges[i];
            if(e.Side==Edge.Left&&e.Start.X==left&&rightEdges.TryGetValue((e.End.Y,e.Start.Y),out int other))
            {wrapOpen[i]=wrapOpen[other]=true;pair[i]=other;pair[other]=i;}
        }
        wrapNext=new int[edges.Length];wrapPrevious=new int[edges.Length];wrapComponent=new int[edges.Length];
        Array.Fill(wrapNext,-1);Array.Fill(wrapPrevious,-1);Array.Fill(wrapComponent,-1);
        for(int i=0;i<edges.Length;i++)
        {
            if(wrapOpen[i])continue;
            int j=next[i];
            for(int guard=0;j>=0&&wrapOpen[j]&&guard<edges.Length;guard++)j=next[pair[j]];
            if(j>=0&&!wrapOpen[j]){wrapNext[i]=j;wrapPrevious[j]=i;}
        }
        LabelComponents(wrapNext,wrapComponent,wrapOpen);
    }
    private static void LabelComponents(int[] links,int[] labels,bool[]? excluded=null)
    {
        int c=0;
        for(int i=0;i<links.Length;i++)
        {
            if(labels[i]>=0||excluded?[i]==true)continue;
            int j=i;while(j>=0&&labels[j]<0){labels[j]=c;j=links[j];}c++;
        }
    }
    // Sweep the occupied union, not each monitor. On each strip merge intervals
    // before translating the exposed ends; this also handles partial screen seams.
    private static Bounds[] OffsetAxis(Bounds[] input,bool horizontal,double low,double high)
    {
        if(input.Length==0||low==0&&high==0)return input;
        var cuts=input.SelectMany(a=>horizontal?new[]{a.Top,a.Bottom}:new[]{a.Left,a.Right}).Distinct().Order().ToArray();
        var result=new List<Bounds>();
        for(int i=0;i+1<cuts.Length;i++)
        {
            double start=cuts[i],end=cuts[i+1],mid=(start+end)/2;
            var spans=input.Where(a=>horizontal?a.Top<mid&&a.Bottom>mid:a.Left<mid&&a.Right>mid)
                .Select(a=>horizontal?(L:a.Left,R:a.Right):(L:a.Top,R:a.Bottom)).OrderBy(a=>a.L).ToArray();
            if(spans.Length==0)continue;
            double l=spans[0].L,r=spans[0].R;
            void Emit(){double x=l+low,y=r-high;if(y>x)result.Add(horizontal?new Bounds(x,start,y,end):new Bounds(start,x,end,y));}
            foreach(var span in spans.Skip(1)){if(span.L<=r)r=Math.Max(r,span.R);else{Emit();l=span.L;r=span.R;}}
            Emit();
        }
        return result.ToArray();
    }
    public DesktopSpace WithOffsets(double left,double right,double top,double bottom)
    {
        if(left==0&&right==0&&top==0&&bottom==0)return this;
        // Expansion first, then contraction. Each sweep operates on the union
        // produced by the preceding sweep, including new concave/convex corners.
        Bounds[] Calculate(double scale)
        {
            var expanded=OffsetAxis(areas,true,Math.Min(0,left),Math.Min(0,right));
            expanded=OffsetAxis(expanded,false,Math.Min(0,top),Math.Min(0,bottom));
            var inset=OffsetAxis(expanded,true,Math.Max(0,left)*scale,Math.Max(0,right)*scale);
            return OffsetAxis(inset,false,Math.Max(0,top)*scale,Math.Max(0,bottom)*scale);
        }
        var adjusted=Calculate(1);
        if(adjusted.Length>0)return new DesktopSpace(adjusted);
        // Avoid an invalid empty activity region. Use the largest feasible
        // proportional inset; preview and runtime receive exactly this result.
        double lo=0,hi=1;var valid=Calculate(0);
        for(int i=0;i<32;i++){double mid=(lo+hi)/2;var candidate=Calculate(mid);if(candidate.Any(a=>a.Right-a.Left>=1&&a.Bottom-a.Top>=1)){lo=mid;valid=candidate;}else hi=mid;}
        return new DesktopSpace(valid){OffsetsConstrained=true};
    }
    public bool OffsetsConstrained {get;private init;}
    public bool IsWalkable(int segment,bool wrap=false)=>!wrap||!wrapOpen[segment];
    private static int TurnRank(Point a,Point b){double cross=a.X*b.Y-a.Y*b.X,dot=a.X*b.X+a.Y*b.Y;return cross>0?3:dot>0?2:cross<0?1:0;}
    public bool Contains(Point p)=>areas.Any(a=>p.X>=a.Left-Eps&&p.X<=a.Right+Eps&&p.Y>=a.Top-Eps&&p.Y<=a.Bottom+Eps);
    public Point Clamp(Point p)
    {
        if(Contains(p))return p;
        return areas.Select(a=>new Point(Math.Clamp(p.X,a.Left,a.Right),Math.Clamp(p.Y,a.Top,a.Bottom))).MinBy(q=>(q-p).Length);
    }
    public BoundaryContact? Nearest(Point p,Edge allowed=Edge.All,int? sameLoop=null,bool wrap=false)
    {
        BoundaryContact? best=null;for(int i=0;i<edges.Length;i++){if(!IsWalkable(i,wrap)||!allowed.HasFlag(edges[i].Side)||sameLoop is int loop&&!SameLoop(i,loop,wrap))continue;var q=edges[i].Closest(p);var d=(p-q).Length;if(best==null||d<best.Value.Distance)best=new(i,q,d);}return best;
    }
    public Edge Touching(Point p,bool wrap=false,double tolerance=.5)
    {
        Edge result=Edge.None;
        for(int i=0;i<edges.Length;i++)if(IsWalkable(i,wrap)&&(edges[i].Closest(p)-p).Length<=tolerance)result|=edges[i].Side;
        return result;
    }
    // A direction alone is not a wall identity on a stepped desktop.
    public Edge LaunchContacts(Point launch,Point now,bool wrap=false,double tolerance=.5)
    {
        var initial=edges.Where((e,i)=>IsWalkable(i,wrap)&&(e.Closest(launch)-launch).Length<=tolerance).ToArray();
        Edge result=Edge.None;
        foreach(var (e,i) in edges.Select((e,i)=>(e,i)))
        {
            if(!IsWalkable(i,wrap)||(e.Closest(now)-now).Length>tolerance)continue;
            bool vertical=e.Side is Edge.Left or Edge.Right;
            if(initial.Any(a=>a.Side==e.Side&&Math.Abs((vertical?a.Start.X:a.Start.Y)-(vertical?e.Start.X:e.Start.Y))<Eps))result|=e.Side;
        }
        return result;
    }
    // Split candidate intervals at rays through boundary vertices. Visibility is
    // constant inside each interval, so weighting by length is independent of grid subdivision.
    public (Edge Side,Point Target)? LeapTarget(Point start,Edge launch,Edge? requested,bool wrap,Random random)
    {
        var candidates=new List<(Edge Side,DesktopBoundary Segment,double From,double To)>();
        var vertices=edges.SelectMany(e=>new[]{e.Start,e.End}).Distinct().ToArray();
        foreach(var (e,i) in edges.Select((e,i)=>(e,i)))
        {
            if(!IsWalkable(i,wrap)||launch.HasFlag(e.Side)||(requested.HasValue&&requested.Value!=e.Side))continue;
            var cuts=new List<double>{0,e.Length};
            foreach(var v in vertices)
            {
                var ray=v-start;var tangent=e.Tangent;var offset=e.Start-start;
                double cross=ray.X*tangent.Y-ray.Y*tangent.X;
                if(Math.Abs(cross)<Eps)continue;
                double u=(offset.X*ray.Y-offset.Y*ray.X)/cross;
                if(u>Eps&&u<e.Length-Eps)cuts.Add(u);
            }
            var ordered=cuts.Distinct().Order().ToArray();
            for(int k=1;k<ordered.Length;k++)
            {
                double lo=ordered[k-1],hi=ordered[k];if(hi-lo<Eps)continue;
                var target=e.At((lo+hi)/2);var delta=target-start;
                if(delta.Length<2||(Move(start,delta,stopAtHit:true).Position-target).Length>1e-5)continue;
                // A visible destination must be approached from the occupied side.
                var normal=e.Side switch{Edge.Left=>new Point(-1,0),Edge.Right=>new Point(1,0),Edge.Top=>new Point(0,-1),_=>new Point(0,1)};
                if(delta.X*normal.X+delta.Y*normal.Y<=Eps)continue;
                candidates.Add((e.Side,e,lo,hi));
            }
        }
        var groups=candidates.GroupBy(c=>c.Side).ToArray();if(groups.Length==0)return null;
        var group=groups[random.Next(groups.Length)].ToArray();
        double pick=random.NextDouble()*group.Sum(c=>c.To-c.From);
        foreach(var c in group){double length=c.To-c.From;if(pick<length)return(c.Side,c.Segment.At(c.From+Math.Clamp(pick,Math.Min(Eps,length/4),length-Math.Min(Eps,length/4))));pick-=length;}
        var last=group[^1];return(last.Side,last.Segment.At((last.From+last.To)/2));
    }
    public (Edge Side,Point Target)? ForageLeapTarget(Point start,Edge launch,BoundaryContact destination,bool wrap)
    {
        var edge=edges[destination.Segment];var target=destination.Position;var delta=target-start;
        if(!IsWalkable(destination.Segment,wrap)||launch.HasFlag(edge.Side)||delta.Length<2||(Move(start,delta,stopAtHit:true).Position-target).Length>1e-5)return null;
        return(edge.Side,target);
    }
    public bool SameLoop(int a,int b,bool wrap=false){var labels=wrap?wrapComponent:component;return labels[a]>=0&&labels[a]==labels[b];}
    // At horizontal wrap openings there is no solid wall to spawn food on.
    public bool IsWrapOpening(DesktopBoundary edge,Point p,bool wrap)
    {
        if(!wrap||edge.Side is not (Edge.Left or Edge.Right))return false;
        double left=areas.Min(a=>a.Left),right=areas.Max(a=>a.Right);
        return Math.Abs(p.X-(edge.Side==Edge.Left?left:right))<Eps&&Contains(new Point(edge.Side==Edge.Left?right:left,p.Y));
    }
    // Food center lies just inside a real perimeter segment; its whole rectangle must fit the union.
    public bool ContainsRectangle(Bounds rectangle)
    {
        var xs=areas.SelectMany(a=>new[]{a.Left,a.Right}).Where(x=>x>rectangle.Left&&x<rectangle.Right).Append(rectangle.Left).Append(rectangle.Right).Distinct().Order().ToArray();
        var ys=areas.SelectMany(a=>new[]{a.Top,a.Bottom}).Where(y=>y>rectangle.Top&&y<rectangle.Bottom).Append(rectangle.Top).Append(rectangle.Bottom).Distinct().Order().ToArray();
        for(int x=0;x<xs.Length-1;x++)for(int y=0;y<ys.Length-1;y++)if(!Contains(new Point((xs[x]+xs[x+1])/2,(ys[y]+ys[y+1])/2)))return false;
        return true;
    }
    public Point? SpawnEdge(int segment,double width,double height,bool wrap,Random random)
    {
        var candidates=Enumerable.Range(0,edges.Length).Where(i=>SameLoop(segment,i,wrap)).OrderBy(_=>random.Next()).ToArray();
        foreach(int i in candidates)
        {
            var e=edges[i];double margin=e.Side is Edge.Left or Edge.Right?height/2:width/2;
            if(e.Length+Eps<2*margin)continue;
            // A few positions per segment allow partially open wrap edges and stepped corners.
            foreach(double fraction in new[]{random.NextDouble(),.5,0.0,1.0})
            {
                var boundary=e.At(margin+Math.Max(0,e.Length-2*margin)*fraction);
                if(IsWrapOpening(e,boundary,wrap))continue;
                var inward=e.Side switch{Edge.Left=>new Point(width/2,0),Edge.Right=>new Point(-width/2,0),Edge.Top=>new Point(0,height/2),_=>new Point(0,-height/2)};
                var p=boundary+inward;
                if(!ContainsRectangle(new Bounds(p.X-width/2,p.Y-height/2,p.X+width/2,p.Y+height/2)))continue;
                // Use the same nearest real boundary as forage; never choose a different loop.
                var nearest=Nearest(p,wrap:wrap);if(nearest is BoundaryContact c&&SameLoop(segment,c.Segment,wrap))return p;
            }
        }
        return null;
    }
    public BoundaryTravel Walk(int segment,Point position,double distance,bool wrap=false)
    {
        var forward=wrap?wrapNext:next;var backward=wrap?wrapPrevious:previous;
        if(!IsWalkable(segment,wrap))throw new ArgumentException("Cannot walk an open boundary.",nameof(segment));
        int i=segment;double along=edges[i].Along(position);int direction=distance>=0?1:-1;double left=Math.Abs(distance);
        // Modulo closed-loop length prevents excessive iteration on large frame displacements.
        double length=0;int j=i;int count=0;do{length+=edges[j].Length;j=forward[j];}while(j>=0&&j!=i&&++count<edges.Length);
        if(j==i&&length>0)left%=length;
        for(int guard=0;guard<=edges.Length&&left>Eps;guard++)
        {
            var edge=edges[i];double available=direction>0?edge.Length-along:along;
            if(left<available-Eps){along+=direction*left;left=0;break;}
            left=Math.Max(0,left-available);int n=direction>0?forward[i]:backward[i];if(n<0){along=direction>0?edge.Length:0;break;}i=n;along=direction>0?0:edges[i].Length;
        }
        return new(edges[i].At(along),edges[i].Side,i);
    }
    public (int Direction,double Distance)? Route(int segment,Point position,Point target,bool wrap=false)
    {
        var links=wrap?wrapNext:next;
        var destination=Nearest(target,wrap:wrap);if(destination==null||!SameLoop(segment,destination.Value.Segment,wrap))return null;
        double start=edges[segment].Along(position),end=edges[destination.Value.Segment].Along(destination.Value.Position);
        double forward=0,total=0;int i=segment;bool found=false;int guard=0;
        do{if(i==destination.Value.Segment&&!found){forward=total+end-start;found=true;}total+=edges[i].Length;i=links[i];}while(i>=0&&i!=segment&&++guard<edges.Length);
        if(!found||total<=Eps||i!=segment)return null;forward=(forward%total+total)%total;var backward=total-forward;return forward<=backward?(1,forward):(-1,backward);
    }
    // Swept point movement: find the first outward crossing, never tunnel across a missing screen.
    public SpaceMotion Move(Point from,Point delta,bool wrap=false,bool stopAtHit=false,Func<Point,Edge>? ignoreStopAt=null)
    {
        var p=Clamp(from);var remaining=delta;Edge hits=Edge.None;bool wrapped=false;
        double left=areas.Min(a=>a.Left),right=areas.Max(a=>a.Right);
        for(int iteration=0;iteration<12&&remaining.Length>Eps;iteration++)
        {
            double first=1+Eps;Edge hit=Edge.None;
            foreach(var e in edges)
            {
                bool vertical=e.Side is Edge.Left or Edge.Right;
                double d=vertical?remaining.X:remaining.Y;
                if(e.Side is Edge.Left or Edge.Top?d>=-Eps:d<=Eps)continue;
                double t=((vertical?e.Start.X:e.Start.Y)-(vertical?p.X:p.Y))/d;
                if(t<-Eps||t>1+Eps)continue;
                var q=p+remaining*Math.Clamp(t,0,1);
                double along=vertical?q.Y:q.X,a=vertical?e.Start.Y:e.Start.X,b=vertical?e.End.Y:e.End.X;
                if(along<Math.Min(a,b)-Eps||along>Math.Max(a,b)+Eps)continue;
                // An endpoint shared with an inward continuation is not a collision.
                if(Contains(q+remaining*(1e-5/Math.Max(remaining.Length,1e-5))))continue;
                if(t<first-Eps){first=Math.Max(0,t);hit=e.Side;}else if(Math.Abs(t-first)<=Eps)hit|=e.Side;
            }
            if(hit==Edge.None){p=Clamp(p+remaining);break;}
            p+=remaining*Math.Clamp(first,0,1);remaining*=Math.Max(0,1-first);
            if(wrap&&(hit==Edge.Left||hit==Edge.Right))
            {
                double target=hit==Edge.Left?right:left;
                if(Math.Abs(p.X-(hit==Edge.Left?left:right))<Eps&&Contains(new Point(target,p.Y))){p=new Point(target,p.Y);wrapped=true;continue;}
            }
            if(!stopAtHit&&(hit&(Edge.Left|Edge.Right))!=0&&(hit&(Edge.Top|Edge.Bottom))!=0)
            {
                var probe=1e-4/Math.Max(remaining.Length,1e-4);
                bool slideX=Math.Abs(remaining.X)>Eps&&Contains(p+new Point(remaining.X*probe,0));
                bool slideY=Math.Abs(remaining.Y)>Eps&&Contains(p+new Point(0,remaining.Y*probe));
                if(slideX&&(!slideY||Math.Abs(remaining.X)>=Math.Abs(remaining.Y)))hit&=~(Edge.Left|Edge.Right);
                else if(slideY)hit&=~(Edge.Top|Edge.Bottom);
            }
            if(stopAtHit){var actual=hit&~(ignoreStopAt?.Invoke(p)??Edge.None);if(actual!=Edge.None)return new(p,actual,wrapped);}
            else hits|=hit;
            if((hit&(Edge.Left|Edge.Right))!=0)remaining=remaining with{X=0};if((hit&(Edge.Top|Edge.Bottom))!=0)remaining=remaining with{Y=0};
        }
        return new(p,hits,wrapped);
    }
}
