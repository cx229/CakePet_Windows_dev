namespace CakePet.Core;

// A preview samples variable frame lengths once, so seeking and replay agree.
public sealed class PreviewTimeline
{
    private readonly long[] starts;
    public PreviewTimeline(IEnumerable<int> lengths)
    {
        var times=new List<long>{0};
        foreach(var ms in lengths)times.Add(times[^1]+Math.Max(1,ms));
        if(times.Count==1)throw new ArgumentException("动画缺少帧",nameof(lengths));
        starts=times.ToArray();
    }
    public int Count=>starts.Length-1;
    public long Total=>starts[^1];
    public long Position {get;private set;}
    public int Index {get;private set;}
    public long Age=>Position-starts[Index];
    public int Length(int index)=>(int)(starts[index+1]-starts[index]);
    public long At(int index,int percent=0)=>starts[index]+Math.Min(Length(index)-1L,(Length(index)*(long)percent+99)/100);
    public void Seek(long ms)
    {
        Position=Math.Clamp(ms,0,Total-1);
        int i=Array.BinarySearch(starts,Position);
        Index=i<0?~i-1:i;
    }
    public bool Advance(long ms,bool loop)
    {
        long next=Position+ms;
        Seek(loop?next%Total:next);
        return loop||next<Total;
    }
}
