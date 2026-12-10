using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea
{
    internal static class EdgeJoinPolicy
    {
        internal static bool NativeOffset(Bezier4x3 source,float3 start,float3 into,float3 end,float3 away,out Bezier4x3 curve,out float score)
        {
            curve=default;score=float.MaxValue;
            var a=Geometry.Tangent(source,0);var b=Geometry.Tangent(source,1);
            if(math.dot(a,into)<.8f||math.dot(b,away)<.8f)return false;
            var deltaA=start-source.a;var deltaB=end-source.d;
            float x=math.dot(deltaA,Geometry.Left(a)),y=math.dot(deltaB,Geometry.Left(b));
            // Only small longitudinal corrections for the visible segment end trimming.
            if(math.abs(math.dot(deltaA,a))>4||math.abs(math.dot(deltaB,b))>4||math.abs(deltaA.y)>2||math.abs(deltaB.y)>2)return false;
            curve=Game.Net.NetUtils.OffsetCurveLeftSmooth(source,new float2(x,y));
            // Preserve the native cubic; bridge segment end clearance separately.
            score=math.lengthsq(deltaA)+math.lengthsq(deltaB);
            return math.all(math.isfinite(curve.b))&&math.all(math.isfinite(curve.c));
        }
        internal static System.Collections.Generic.List<Bezier4x3> NativeParts(Bezier4x3 core,float3 start,float3 into,float3 end,float3 away)
        {
            var result=new System.Collections.Generic.List<Bezier4x3>();
            if(math.distance(start,core.a)>.001f)result.Add(Game.Net.NetUtils.FitCurve(start,into,Geometry.Tangent(core,0),core.a));
            result.Add(core);
            if(math.distance(core.d,end)>.001f)result.Add(Game.Net.NetUtils.FitCurve(core.d,Geometry.Tangent(core,1),away,end));
            // An offset native curve can overshoot the trimmed segment anchor.
            // FitCurve then creates a backwards connector with forward tangents.
            foreach(var part in result){
                var chord=math.normalizesafe(part.d-part.a);
                if(math.distance(part.a,part.d)>.025f&&
                   (math.dot(chord,Geometry.Tangent(part,0))<-.1f||math.dot(chord,Geometry.Tangent(part,1))<-.1f)){
                    if(TryCurve(start,into,end,away,out var direct)){
                        TestTrace.Event("JOIN_REFIT",$"reason=backward-connector start={start} end={end} oldParts={result.Count}");
                        return new System.Collections.Generic.List<Bezier4x3>{direct};
                    }
                }
            }
            return result;
        }
        internal static Bezier4x3 CornerBend(Bezier4x3 core,float scale)=>
            new Bezier4x3(core.a,math.lerp(core.a,core.b,scale),math.lerp(core.d,core.c,scale),core.d);
        internal static System.Collections.Generic.List<Bezier4x3> TrimmedJunctionParts(Bezier4x3 core,float3 start,float3 into,float3 end,float3 away){
            var parts=new System.Collections.Generic.List<Bezier4x3>();
            if(TryCurve(start,into,core.a,Geometry.Tangent(core,0),out var before))parts.Add(before);
            parts.Add(core);
            if(TryCurve(core.d,Geometry.Tangent(core,1),end,away,out var after))parts.Add(after);
            return parts;
        }
        internal static bool NativeChain(System.Collections.Generic.List<Bezier4x3> candidates,float3 start,float3 end,out System.Collections.Generic.List<Bezier4x3> path)
        {
            path=new System.Collections.Generic.List<Bezier4x3>();
            return FindChain(candidates,start,end,new bool[candidates.Count],path,0);
        }
        static bool FindChain(System.Collections.Generic.List<Bezier4x3> candidates,float3 point,float3 end,bool[] used,System.Collections.Generic.List<Bezier4x3> path,int depth)
        {
            const float tolerance=.35f;
            if(path.Count>0&&math.distance(point,end)<=tolerance)return true;
            if(depth>=4)return false;
            for(int i=0;i<candidates.Count;i++)
            {
                if(used[i])continue;var c=candidates[i];
                if(math.distance(c.d,point)<math.distance(c.a,point))c=Geometry.Reverse(c);
                if(math.distance(c.a,point)>tolerance||math.distance(c.a,c.d)<.03f)continue;
                used[i]=true;path.Add(c);
                if(FindChain(candidates,c.d,end,used,path,depth+1))return true;
                path.RemoveAt(path.Count-1);used[i]=false;
            }
            return false;
        }
        internal static System.Collections.Generic.IEnumerable<Bezier4x3> FitSections(Bezier4x3 curve,System.Func<float3,float3?> fit)
        {
            Bezier4x3? pending=null;
            foreach(var next in FitSectionsRaw(curve,fit))
            {
                if(pending.HasValue)
                {
                    var p=pending.Value;var direction=math.normalizesafe(next.d-p.a);
                    bool straight=math.distance(p.d,next.a)<.001f;
                    foreach(var point in new[]{p.b,p.c,p.d,next.a,next.b,next.c})
                        straight&=math.length(math.cross(point-p.a,direction))<.001f;
                    if(straight&&math.dot(p.d-p.a,next.d-next.a)>0){pending=Geometry.Line(p.a,next.d);continue;}
                    yield return p;
                }
                pending=next;
            }
            if(pending.HasValue)yield return pending.Value;
        }
        static System.Collections.Generic.IEnumerable<Bezier4x3> FitSectionsRaw(Bezier4x3 curve,System.Func<float3,float3?> fit)
        {
            var arc=new Geometry.Arc(curve);int count=math.max(1,(int)math.ceil(arc.Length/.25f));float unchanged=-1;
            for(int i=0;i<count;i++)
            {
                float lo=arc.Length*i/count,hi=arc.Length*(i+1)/count;
                var a=arc.At(lo);var b=arc.At(hi);var m=arc.At((lo+hi)/2);
                var fa=fit(a);var fb=fit(b);var fm=fit(m);
                bool valid=fa.HasValue&&fb.HasValue&&fm.HasValue;
                bool same=valid&&math.distancesq(a,fa.Value)<.000001f&&math.distancesq(b,fb.Value)<.000001f&&math.distancesq(m,fm.Value)<.000001f;
                if(same){if(unchanged<0)unchanged=lo;continue;}
                if(unchanged>=0){yield return arc.Slice(unchanged,lo);unchanged=-1;}
                if(!valid)continue;
                // Only repaired sections become short segments; intact runs retain
                // their original cubic and continuous dash phase.
                foreach(var line in new[]{Geometry.Line(fa.Value,fm.Value),Geometry.Line(fm.Value,fb.Value)})
                {
                    var midpoint=Geometry.Position(line,.5f);var checkedPoint=fit(midpoint);
                    if(checkedPoint.HasValue&&math.distance(checkedPoint.Value,midpoint)<.01f&&math.distance(line.a,line.d)>.01f)yield return line;
                }
            }
            if(unchanged>=0)yield return arc.Slice(unchanged,arc.Length);
        }
        internal static float InsetOffset(float laneWidth,float paintHalfWidth,float inset)=>math.max(0,laneWidth*.5f-math.max(.075f,paintHalfWidth)-.05f-math.clamp(inset,0,1));
        // Two-road bends are not intersections. Allow quarter turns, but never a hairpin shortcut.
        internal static bool RoadBend(float3 into,float3 away)=>math.dot(math.normalizesafe(into.xz),math.normalizesafe(away.xz))>=-.1f;
        internal static bool OtherSide(bool left,bool firstStart,bool secondStart)=>firstStart==secondStart?!left:left;
        internal static bool TryCurve(float3 start,float3 into,float3 end,float3 away,out Bezier4x3 curve)
        {
            curve=default;float distance=math.distance(start,end);
            if(!math.isfinite(distance)||distance<.03f||distance>40||math.abs(start.y-end.y)>distance*.3f+.2f)return false;
            var chord=math.normalizesafe(end-start);into=math.normalizesafe(into);away=math.normalizesafe(away);
            if(math.dot(into,chord)<.15f||math.dot(away,chord)<.15f||math.dot(into,away)<-.1f)return false;
            // Symmetric bends follow a circular arc; chord/3 pulls 90-degree joins inward.
            float handle=distance/3;
            if(math.abs(math.dot(into,chord)-math.dot(away,chord))<.05f){
                float halfCos=math.sqrt(math.max(0,(1+math.dot(into,away))*.5f));
                handle=distance*2/(3*(1+halfCos));
            }
            curve=new Bezier4x3(start,start+into*handle,end-away*handle,end);return true;
        }
    }
}
