using System.Text.Json.Nodes;
namespace CakePet.Core;

public sealed partial class PackageEditor
{
    public sealed record MotionLink(string Function,string Motion,string Entry);

    // An edge exists only where playback can advance. Stop on infinite loops and cycles.
    public IReadOnlyList<MotionLink> MotionLinks(RolePackage pack)
    {
        var links=new HashSet<MotionLink>();
        void Trace(string function,string entry)
        {
            var seen=new HashSet<string>();
            string? id=entry;
            while(id!=null&&seen.Add(id)&&pack.Modes.TryGetValue(id,out var mode))
            {
                links.Add(new(function,id,entry));
                id=mode.Loop==LoopKind.Infinite?null:mode.Next;
            }
        }
        if(IsAuthored)
        {
            foreach(var (id,node) in AuthoredActions())
                if(node["type"]?.ToString()=="animation.set"&&node["modes"] is JsonArray pool)
                    foreach(var item in pool)Trace(id,item?.ToString()??"");
        }
        else foreach(var id in FunctionPaths())
            foreach(var mode in pack.Candidates(id))Trace(id,mode);
        return links.ToArray();
    }
}
