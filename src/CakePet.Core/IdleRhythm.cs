using System.Text.Json;
using static CakePet.Core.FunctionProgram;

namespace CakePet.Core;

// One instance per role. Only an ambient selection can advance this sequence.
// Sleep and wake are separate choices so an intervening interaction cancels both.
internal sealed class IdleRhythm
{
    private enum Phase { Entry, Hold, Accent, Rest, Wake }
    private Phase phase;
    public bool Resting=>phase==Phase.Rest;
    private string? lastAccent;
    private long quiet;
    private string[] pool=[];
    private bool climbing;
    // A brief reaction interrupts the pose but preserves accumulated quiet time in the same pool.
    public void Interrupt(){if(phase==Phase.Rest)quiet=0;phase=Phase.Entry;}
    public void Reset(){Interrupt();pool=[];quiet=0;lastAccent=null;}
    public bool Same(string[] modes,bool wall)=>pool.SequenceEqual(modes)&&climbing==wall;
    public void Advance(long ms)=>quiet=Math.Min(86400000L,quiet+ms);
    private static string Mode(JsonElement plan,string name,string fallback)=>Text(Field(plan,name)) is {Length:>0} id?id:fallback;
    public static bool Eligible(string[] modes,JsonElement plan)=>modes.Contains(Mode(plan,"edgeMode","探头"))||
        modes.Contains(Mode(plan,"baseMode","静坐"))&&modes.Contains(Mode(plan,"proneMode","趴着"));

    public (string Mode,int HoldMs) Choose(string[] modes,JsonElement definition,double mood,bool wall,
        Func<string,bool> playable,Random random,Func<string,object?> parameter)
    {
        if(!Same(modes,wall))Reset();
        pool=modes;climbing=wall;
        var plan=Field(definition,"idleRhythm");
        double Chance(string binding,double fallback)=>parameter(Text(Field(plan,binding))) is double p?Math.Clamp(p,0,1):fallback;
        string steady=Mode(plan,"baseMode","静坐"),lying=Mode(plan,"proneMode","趴着"),peek=Mode(plan,"edgeMode","探头");
        bool edge=modes.Contains(peek);
        bool Accent(string id)=>id!=steady&&id!=lying&&id!=peek;
        string[] Valid(string key)=>Items(Field(plan,key)).Select(Text).Where(playable).ToArray();
        string Pick(string[] options)=>options[random.Next(options.Length)];
        int Number(JsonElement item,int fallback)=>item.ValueKind==JsonValueKind.Number&&item.TryGetInt32(out int n)?Math.Clamp(n,1000,3600000):fallback;
        int Duration()
        {
            if(Text(Field(plan,"gapParameter")) is {Length:>0} binding&&parameter(binding) is double seconds){
                int center=(int)Math.Clamp(seconds*1000,1500,2700000);
                return random.Next(center*7/10,center*13/10+1);
            }
            var range=Items(Field(plan,"steadyMs")).ToArray();
            int min=Number(range.ElementAtOrDefault(0),16000),max=Number(range.ElementAtOrDefault(1),32000);
            return random.Next(min,Math.Max(min,max)+1);
        }
        if(phase==Phase.Rest)
        {
            quiet=0;
            var resting=Valid("restModes");
            if(resting.Length>0&&random.NextDouble()<Chance("continueParameter",0))return (Pick(resting),0);
            var wake=Valid("wakeModes");
            if(wake.Length>0){phase=Phase.Wake;return (Pick(wake),0);}
        }
        if(phase==Phase.Hold)
        {
            if(!edge&&!wall&&mood>-7&&quiet>=(Text(Field(plan,"restParameter")) is {Length:>0} restKey&&parameter(restKey) is double secs?secs*1000:Number(Field(plan,"restAfterMs"),90000))&&random.NextDouble()<Chance("sleepParameter",1))
            {
                phase=Phase.Rest;
                var rest=Valid("restModes");
                return rest.Length>0?(Pick(rest),0):(lying,Duration());
            }
            var chance=Field(plan,"accentChance");
            double p=chance.ValueKind==JsonValueKind.Number?Math.Clamp(chance.GetDouble(),0,1):.35;
            p=Chance("activityParameter",p);
            if(random.NextDouble()<(edge?.18:Math.Abs(mood)>=3?Math.Min(1,p+.20):p))
            {
                var low=Items(Field(plan,"lowMoodOnly")).Select(Text).ToArray();
                var choices=modes.Where(m=>Accent(m)&&(mood<=-3||!low.Contains(m))).ToArray();
                if(!edge&&!wall)
                foreach(var band in Items(Field(definition,"idlePools")))
                {
                    var lo=Field(band,"from");var hi=Field(band,"to");
                    if(lo.ValueKind!=JsonValueKind.Number||hi.ValueKind!=JsonValueKind.Number||
                       mood<lo.GetDouble()||mood>hi.GetDouble())continue;
                    var themed=Items(Field(band,"modes")).Select(Text).Where(m=>Accent(m)&&playable(m)).ToArray();
                    if(themed.Length>0&&random.NextDouble()<.8)choices=themed;
                    break;
                }
                var walks=Valid("walkModes").Where(m=>modes.Contains(m)&&m!=lastAccent).ToArray();
                if(walks.Length>0&&random.NextDouble()<Chance("walkParameter",0))choices=walks;
                var fresh=choices.Where(m=>m!=lastAccent).ToArray();
                if(fresh.Length>0)
                {
                    phase=Phase.Accent;lastAccent=Pick(fresh);
                    return (lastAccent,0);
                }
            }
        }
        // A short gesture is always followed by an uninterrupted base pose.
        lastAccent=phase==Phase.Hold?null:lastAccent;
        bool prone=!edge&&!wall&&phase!=Phase.Entry&&random.NextDouble()<(mood<=-3?.65:.32);
        phase=Phase.Hold;
        return (edge?peek:prone?lying:steady,Duration());
    }
}
