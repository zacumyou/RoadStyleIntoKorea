using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 readonly struct StrokeFrame {
  readonly float3 origin,forward,left;readonly float length,width;
  internal StrokeFrame(Bezier4x3 c,float w){
   origin=c.a;length=math.max(1,math.distance(c.a.xz,c.d.xz));width=w;
   forward=math.normalizesafe(new float3(c.d.x-c.a.x,0,c.d.z-c.a.z),new float3(0,0,1));
   left=Geometry.Left(forward);
  }
  float3 Decode(float3 p)=>origin+forward*(p.x*length)+new float3(0,p.y,0)+left*(p.z*width);
  float3 Encode(float3 p){var d=p-origin;return new float3(math.dot(d,forward)/length,d.y,math.dot(d,left)/width);}
  internal Bezier4x3 World(Bezier4x3 c)=>new Bezier4x3(Decode(c.a),Decode(c.b),Decode(c.c),Decode(c.d));
  internal Bezier4x3 Local(Bezier4x3 c)=>new Bezier4x3(Encode(c.a),Encode(c.b),Encode(c.c),Encode(c.d));
 }
 DrawnLineChoice[] SnapshotDrawnLines(Entity road,Bezier4x3 source){
  var choices=ChoiceBuffer<DrawnLineChoice>(road);if(choices==null)return null;
  float width=StrokeWidth(road);
  var frame=new StrokeFrame(source,width);
  for(int i=0;i<choices.Length;i++)choices[i].Local=frame.World(choices[i].Local);
  return choices;
 }
 readonly List<float> lineStops=new List<float>(4),lineCuts=new List<float>(8);
 readonly HashSet<long> mappedFillGroups=new HashSet<long>();
 // Transform a stroke in the local tangent frame of its road. Use the
 // corresponding subcurve, not the entire road, for a short stroke.
 static float3 StrokePoint(float3 p,float3 a,float3 b,float3 from,float3 to){
  var delta=p-a;
  var f=math.normalizesafe(new float3(from.x,0,from.z));
  var g=math.normalizesafe(new float3(to.x,0,to.z));
  return b+math.dot(delta,f)*g+math.dot(delta,Geometry.Left(f))*Geometry.Left(g)+new float3(0,delta.y,0);
 }
 static Bezier4x3 BendStroke(Bezier4x3 stroke,RoadChange road,Bezier4x3 dest,float lo,float hi){
  var c=road.Curve;float start=Project(road,stroke.a),end=Project(road,stroke.d);
  var old=start<end?Geometry.Cut(c,start,end):Geometry.Reverse(Geometry.Cut(c,end,start));
  float u=math.saturate((start-lo)/(hi-lo)),v=math.saturate((end-lo)/(hi-lo));
  var next=u<v?Geometry.Cut(dest,u,v):Geometry.Reverse(Geometry.Cut(dest,v,u));
  float3 a=Geometry.Tangent(c,start),b=Geometry.Tangent(c,end),p=Geometry.Tangent(dest,u),q=Geometry.Tangent(dest,v);
  return new Bezier4x3(StrokePoint(stroke.a,old.a,next.a,a,p),StrokePoint(stroke.b,old.b,next.b,a,p),
   StrokePoint(stroke.c,old.c,next.c,b,q),StrokePoint(stroke.d,old.d,next.d,b,q));
 }
 void ReshapeLines(Entity id,RoadShape old,RoadShape shape){
  if(!EntityManager.HasBuffer<DrawnLineChoice>(id)||Geometry.SameCurve(old.Curve,shape.Curve))return;
  float width=StrokeWidth(id);
  var before=new StrokeFrame(old.Curve,width);var after=new StrokeFrame(shape.Curve,width);
  var source=new RoadChange(id,old,0);
  var target=EntityManager.GetBuffer<DrawnLineChoice>(id);
  for(int i=0;i<target.Length;i++){
   var item=target[i];var c=before.World(item.Local);
   var moved=SameStrokePart(c,old.Curve)?shape.Curve:SameStrokePart(c,Geometry.Reverse(old.Curve))?
    Geometry.Reverse(shape.Curve):BendStroke(c,source,shape.Curve,0,1);
   item.Local=after.Local(moved);target[i]=item;
  }
  manualDirty.Add(id);targetedActive=true;
 }
 // Find all intersections of a stroke with a transverse cut, including
 // strokes which double back. Subdivide the cubic at its extrema first.
 void StrokeCuts(Bezier4x3 c,Bezier4x3 axis,float t){
  var plane=Geometry.Position(axis,t);var normal=Geometry.Tangent(axis,t);normal.y=0;
  float a=math.dot(c.a-plane,normal),b=math.dot(c.b-plane,normal),d=math.dot(c.d-plane,normal),e=math.dot(c.c-plane,normal);
  if(math.min(math.min(a,b),math.min(e,d))>=0||math.max(math.max(a,b),math.max(e,d))<=0)return;
  var stops=lineStops;stops.Clear();stops.Add(0);stops.Add(1);
  float u=-a+3*b-3*e+d,v=2*(a-2*b+e),w=b-a;
  if(math.abs(u)<.000001f){if(math.abs(v)>.000001f)AddCut(stops,-w/v);}
  else if(v*v>4*u*w){float root=math.sqrt(v*v-4*u*w);AddCut(stops,(-v-root)/(2*u));AddCut(stops,(-v+root)/(2*u));}
  stops.Sort();
  for(int i=1;i<stops.Count;i++){
   float lo=stops[i-1],hi=stops[i];
   float left=math.dot(Geometry.Position(c,lo)-plane,normal),right=math.dot(Geometry.Position(c,hi)-plane,normal);
   if((left<0)==(right<0))continue;
   for(int j=0;j<22;j++){
    float mid=(lo+hi)*.5f;
    if((math.dot(Geometry.Position(c,mid)-plane,normal)<0)==(left<0))lo=mid;else hi=mid;
   }
   AddCut(lineCuts,(lo+hi)*.5f);
  }
 }
 void MapDrawnLines(RoadMap map,MappedChoices output){
  var lines=map.Source.Style.Drawn;if(lines==null||lines.Length==0)return;
  int previous=output.Lines?.Count??0;
  var axis=map.Source.Curve;
  var dest=map.Merging?Geometry.Cut(map.Target.Curve,map.Lo,map.Hi):map.Target.Curve;
  if(map.Reverse)dest=Geometry.Reverse(dest);
  var basis=map.Merging?axis:Geometry.Cut(axis,map.Lo,map.Hi);
  bool bent=!SameStrokePart(basis,dest);
  foreach(var original in lines){
   if(original.Style<0)continue;
   var item=original;var c=item.Local;
   bool forward=SameStrokePart(c,axis),backward=!forward&&SameStrokePart(c,Geometry.Reverse(axis));
   if(map.Merging){
    item.Local=forward?dest:backward?Geometry.Reverse(dest):bent?BendStroke(c,map.Source,dest,0,1):c;
    bool joined=false;
    for(int j=previous-1;j>=math.max(0,previous-32);j--){
     var other=output.Lines[j];
     // Use the known interval for aligned runs. Inverting a long chain
     // of tiny control arms otherwise amplifies rounding at each join.
     if((forward||backward)&&JoinAligned(map,other,item,forward!=map.Reverse,out var full)||
        TryJoinStroke(other,item,out full)||TryJoinStroke(item,other,out full)){
      output.Lines[j]=full;joined=true;break;
     }
    }
    if(!joined)AppendMapped(ref output.Lines,item);
    continue;
   }
   if(forward||backward){
    if(map.Span==0){AddMappedLine(output,item,forward?dest:Geometry.Reverse(dest),forward?map.Lo:1-map.Hi);continue;}
    if(RedPavingPolicy.IsRed(item.Style))item.Phase+=forward?map.Prefix:map.Suffix;
    item.Local=forward?dest:Geometry.Reverse(dest);AppendMapped(ref output.Lines,item);
    continue;
   }
   var cuts=lineCuts;cuts.Clear();cuts.Add(0);cuts.Add(1);
   if(map.Lo>0)StrokeCuts(c,axis,map.Lo);
   if(map.Hi<1)StrokeCuts(c,axis,map.Hi);
   cuts.Sort();
   for(int i=1;i<cuts.Count;i++){
    float lo=cuts[i-1],hi=cuts[i];if(hi-lo<.000001f)continue;
    float t=Project(map.Source,Geometry.Position(c,(lo+hi)*.5f));
    if(t<map.Lo||map.Hi<1&&t>=map.Hi)continue;
    var part=Geometry.Cut(c,lo,hi);
    if(bent)part=BendStroke(part,map.Source,dest,map.Lo,map.Hi);
    AddMappedLine(output,item,part,lo);
   }
  }
 }
 static bool SamePaint(DrawnLineChoice a,DrawnLineChoice b)=>
  a.Group==b.Group&&a.FillGroup==b.FillGroup&&a.Style==b.Style&&a.Width==b.Width&&
  a.GuardSurface==b.GuardSurface&&a.FillMode==b.FillMode&&a.FillDecal==b.FillDecal&&
  a.FillWidth==b.FillWidth&&a.FillAngle==b.FillAngle&&a.FillMirror==b.FillMirror&&a.FillSpacing==b.FillSpacing;
 static bool JoinAligned(RoadMap map,DrawnLineChoice a,DrawnLineChoice b,bool forward,out DrawnLineChoice full){
  full=forward?a:b;
  if(!SamePaint(a,b))return false;
  if(RedPavingPolicy.IsRed(a.Style)&&(map.Span==0||math.abs(forward?b.Phase-a.Phase-map.Prefix:a.Phase-b.Phase-map.Span)>.025f))return false;
  var curve=map.Target.Curve;var prefix=Geometry.Cut(curve,0,map.Lo);
  if(!SameStrokePart(a.Local,forward?prefix:Geometry.Reverse(prefix)))return false;
  var joined=map.Hi==1?curve:Geometry.Cut(curve,0,map.Hi);
  full.Local=forward?joined:Geometry.Reverse(joined);return true;
 }
 // Invert de Casteljau only when both fragments reproduce the same cubic.
 static bool TryJoinStroke(DrawnLineChoice a,DrawnLineChoice b,out DrawnLineChoice full){
  full=a;var l=a.Local;var r=b.Local;
  if(math.distancesq(l.d,r.a)>.000004f||!SamePaint(a,b))return false;
  float p=math.distance(l.d,l.c),q=math.distance(r.b,r.a);
  if(math.min(p,q)<.0005f)return false;
  float t=p/(p+q);
  var merged=new Bezier4x3(l.a,l.a+(l.b-l.a)/t,r.d+(r.c-r.d)/(1-t),r.d);
  if(!SameStrokePart(Geometry.Cut(merged,0,t),l)||!SameStrokePart(Geometry.Cut(merged,t,1),r))return false;
  if(RedPavingPolicy.IsRed(a.Style)&&math.abs(b.Phase-a.Phase-Geometry.Arc.MeasureLength(l))>.025f)return false;
  full.Local=merged;return true;
 }
 static bool SameStrokePart(Bezier4x3 x,Bezier4x3 y)=>
  math.distancesq(x.a,y.a)<.000025f&&math.distancesq(x.b,y.b)<.000025f&&
  math.distancesq(x.c,y.c)<.000025f&&math.distancesq(x.d,y.d)<.000025f;
 static void AddCut(List<float> values,float t){if(t>0&&t<1)values.Add(t);}
 void AddMappedLine(MappedChoices output,DrawnLineChoice item,Bezier4x3 part,float start){
  if(start>0&&RedPavingPolicy.IsRed(item.Style)){fromLengths.Load(item.Local);item.Phase+=fromLengths.Distance(start);}
  item.Local=part;AppendMapped(ref output.Lines,item);
 }
 // Membership changes immediately. Coalesce notifications within a batch,
 // bounding scratch space during a save with many unrelated fills.
 void FlushMappedFillGroups(){
  if(mappedFillGroups.Count==0)return;
  try{DirtyFillGroups(mappedFillGroups);}finally{mappedFillGroups.Clear();}
 }
 void StoreMappedLines(Entity road,List<DrawnLineChoice> lines,bool fresh,Bezier4x3 curve){
  bool hadLines=!fresh&&EntityManager.HasBuffer<DrawnLineChoice>(road);
  if((lines==null||lines.Count==0)&&!hadLines)return;
  if(mappedFillGroups.Count>=128)FlushMappedFillGroups();
  var changed=mappedFillGroups;
  if(hadLines)foreach(var c in EntityManager.GetBuffer<DrawnLineChoice>(road,true))if(c.FillGroup!=0)changed.Add(c.FillGroup);
  float width=StrokeWidth(road);
  var frame=new StrokeFrame(curve,width);
  if(lines!=null)for(int i=0;i<lines.Count;i++){
   var c=lines[i];c.Local=frame.Local(c.Local);lines[i]=c;
  }
  StoreMapped(road,lines,fresh);RefreshMappedFill(road,lines);
  if(lines!=null)foreach(var c in lines)if(c.FillGroup!=0)changed.Add(c.FillGroup);
 }
}}
