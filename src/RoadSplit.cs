using System.Collections.Generic;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
using Colossal.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // A replacement must prove A--B <=> A--X--...--B. A nearby road or a new
 // A--B on a bulldozed alignment does not qualify. Keep only a short
 // window for ECS updates delivered on consecutive frames.
 sealed class RoadChange {
  internal readonly Entity Road;
  internal Entity A,B,Prefab;
  internal Bezier4x3 Curve;
  // Pending destinations can move. Keep source snapshots immutable.
  internal RoadChange WithStyle(ReplacedStyle style){
   var copy=(RoadChange)MemberwiseClone();copy.Style=style;return copy;
  }
  internal void Refresh(RoadShape current){
   if(A!=current.Ends.m_Start){
    var next=NextA;NextA=NextB;NextB=next;
    A=current.Ends.m_Start;B=current.Ends.m_End;
   }
   Prefab=current.Prefab;Curve=current.Curve;axis=null;
  }
  internal readonly float Until;
  internal bool Used,Waited,Listed;
  // Only a destination can be queued and only a source carries that intent.
  internal bool PendingDefault;
  internal RoadChange NextA,NextB;
  internal RoadChange Next(Entity node)=>node==A?NextA:NextB;
  internal void SetNext(Entity node,RoadChange c){if(node==A)NextA=c;else NextB=c;}
  internal ReplacedStyle Style;
  Geometry.Arc axis;
  internal Geometry.Arc Axis=>axis??(axis=new Geometry.Arc(Curve));
  internal RoadChange(Entity road,RoadShape shape,float now){
   Road=road;A=shape.Ends.m_Start;B=shape.Ends.m_End;Curve=shape.Curve;Prefab=shape.Prefab;Until=now+.5f;
  }
  internal Entity Other(Entity end)=>A==end?B:A;
 }
 sealed class RoadChanges {
  Dictionary<Entity,RoadChange> ids=new Dictionary<Entity,RoadChange>();
  internal Dictionary<Entity,RoadChange> Ends {get;private set;}=new Dictionary<Entity,RoadChange>();
  internal bool Sized {get;private set;}
  internal void ReserveFirstBatch(int count){
   if(count<64||Sized||ids.Count!=0)return;
   Sized=true;
   ids=new Dictionary<Entity,RoadChange>(count);
   Ends=new Dictionary<Entity,RoadChange>(2*count);
   if(Candidates.Capacity<count)Candidates.Capacity=count;
   expiry.ReserveAdditional(count);
  }
  // The suffix holds new/refreshed edges. Retain an earlier whole only
  // when both ends were seen (the missing piece may be internal).
  bool priorBatch;int start;
  internal readonly List<RoadChange> Candidates=new List<RoadChange>();
  internal void Touch(RoadChange c){
   if(c.Listed||c.Used)return;
   c.Listed=true;Candidates.Add(c);
  }
  internal void CancelAuto(){foreach(var c in ids.Values)c.PendingDefault=false;}
  void At(Entity node){
   if(Ends.TryGetValue(node,out var c))for(;c!=null;c=c.Next(node))Touch(c);
  }
  internal void Prepare(RoadChanges other,int end){
   if(!priorBatch||ids.Count==0)return;
   for(int i=other.start;i<end;i++){
    var c=other.Candidates[i];if(!c.Used){At(c.A);At(c.B);}
   }
  }
  internal void Finish(RoadChanges other){
   priorBatch=ids.Count!=0;
   int keep=0;
   for(int i=0;i<Candidates.Count;i++){
    var c=Candidates[i];c.Waited=true;
    if(!c.Used&&other.Ends.ContainsKey(c.A)&&other.Ends.ContainsKey(c.B))Candidates[keep++]=c;
    else c.Listed=false;
   }
   start=keep;
   if(keep<Candidates.Count)Candidates.RemoveRange(keep,Candidates.Count-keep);
  }
  readonly WorkQueue<RoadChange> expiry=new WorkQueue<RoadChange>();
  internal bool TryGetValue(Entity id,out RoadChange c)=>ids.TryGetValue(id,out c);
  internal void Clear(){ids.Clear();Ends.Clear();expiry.Clear();Candidates.Clear();start=0;priorBatch=false;}
  void Link(Entity node,RoadChange c){
   Ends.TryGetValue(node,out var first);c.SetNext(node,first);Ends[node]=c;
  }
  void Unlink(Entity node,RoadChange c){
   var head=Ends[node];var next=c.Next(node);
   if(head==c){if(next==null)Ends.Remove(node);else Ends[node]=next;}
   else{
    while(head.Next(node)!=c)head=head.Next(node);
    head.SetNext(node,next);
   }
   c.SetNext(node,null);
  }
  internal void Remove(RoadChange c){
   if(c.Used)return;
   c.Used=true;ids.Remove(c.Road);Unlink(c.A,c);Unlink(c.B,c);
  }
  internal void Add(RoadChange c){
   if(ids.TryGetValue(c.Road,out var prior))Remove(prior);
   if(c.A==Entity.Null||c.B==Entity.Null||c.A==c.B||c.Prefab==Entity.Null)return;
   ids[c.Road]=c;Link(c.A,c);Link(c.B,c);Touch(c);expiry.Enqueue(c);
  }
  internal void Expire(float now){
   while(expiry.Count>0&&(expiry.Peek().Used||expiry.Peek().Until<now))Remove(expiry.Dequeue());
   if(ids.Count==0){Candidates.Clear();start=0;priorBatch=false;}
  }
 }
 readonly RoadChanges lostRoads=new RoadChanges(),foundRoads=new RoadChanges();
 void ExpireChanges(float now){lostRoads.Expire(now);foundRoads.Expire(now);}
 void RememberLoss(Entity id,RoadShape old,float now){
  if(foundRoads.TryGetValue(id,out var previous))foundRoads.Remove(previous);
  var snapshot=SnapshotRoad(id,old.Curve);
  if(awaitingMap.TryGetValue(id,out var pendingMap)){
   awaitingMap.Remove(id);
   if(RoadMap.Retarget(ref pendingMap,old))snapshot=SnapshotMapped(pendingMap,snapshot);
  }
  bool queued=autoActive&&autoDue.ContainsKey(id);
  if(queued&&!Live(id))autoDue.Remove(id);
  lostRoads.Add(new RoadChange(id,old,now){Style=snapshot,PendingDefault=queued&&snapshot==null});
 }
 // Search only the short-lived edit graph. Reject cycles, alternate paths
 // and exhausted searches rather than copying paint onto a parallel carriageway.
 const int MaxSplitParts=32;
 readonly RoadChange[] walk=new RoadChange[MaxSplitParts],chain=new RoadChange[MaxSplitParts];
 readonly Entity[] stations=new Entity[MaxSplitParts+1];
 readonly float[] cuts=new float[MaxSplitParts+1],travelled=new float[MaxSplitParts+1];
 static bool HasPhase(RoadChange c){
  var lines=c.Style?.Drawn;
  if(lines!=null)foreach(var line in lines)if(RedPavingPolicy.IsRed(line.Style))return true;
  return false;
 }
 int pathCount,walkBudget;bool byLength;
 void FindChain(RoadChange whole,RoadChanges graph,Entity node,int depth){
  if(!graph.Ends.TryGetValue(node,out var neighbors))return;
  stations[depth]=node;
  for(var edge=neighbors;edge!=null;edge=edge.Next(node)){
   if(--walkBudget<0||pathCount<0)return;
   if(edge.Prefab!=whole.Prefab)continue;
   var next=edge.Other(node);
   // A direct replacement is not evidence for transferring the
   // original style to a second route between the same endpoints.
   if(next==whole.B&&depth==0){pathCount=-1;return;}
   bool cycle=false;
   for(int i=0;i<depth;i++)if(stations[i]==next){cycle=true;break;}
   if(cycle)continue;
   if(depth>=MaxSplitParts){pathCount=-1;return;}
   walk[depth]=edge;
   if(next!=whole.B){FindChain(whole,graph,next,depth+1);continue;}
   if(pathCount!=0){pathCount=-1;return;}
   pathCount=depth+1;
   for(int i=0;i<pathCount;i++)chain[i]=walk[i];
  }
 }
 static Bezier4x3 Oriented(RoadChange part,Entity start)=>part.A==start?part.Curve:Geometry.Reverse(part.Curve);
 // At a cut the incoming and outgoing control arms are proportional to
 // the two parameter spans. Reconstruct the spans even after a bend.
 bool MeasureChain(RoadChange whole,out bool direct){
  direct=false;
  byLength=false;var start=whole.A;float weight=1,total=0,previous=0,travel=0;
  float chord=math.distance(whole.Curve.a,whole.Curve.d);
  if(!math.isfinite(chord)||chord<.5f)return false;
  float3 end=whole.Curve.a;bool smooth=true;
  for(int i=0;i<pathCount;i++){
   var part=chain[i];var c=Oriented(part,start);
   float length=math.distance(c.a,c.d);
   if(!math.isfinite(length)||length<.1f||math.distancesq(end,c.a)>2.25f)return false;
   travel+=length;
   float arm=math.distance(c.b,c.a);
   if(i>0){
    var prev=Oriented(chain[i-1],stations[i-1]);
    if(math.min(arm,previous)<.001f||math.dot(Geometry.Tangent(prev,1),Geometry.Tangent(c,0))<.9995f)smooth=false;
    else weight*=arm/previous;
   }
   previous=math.distance(c.d,c.c);
   total+=weight;cuts[i+1]=total;end=c.d;stations[i]=start;start=part.Other(start);
  }
  if(math.distancesq(end,whole.Curve.d)>2.25f||!math.isfinite(travel)||travel>chord*3&&travel>Geometry.Arc.MeasureLength(whole.Curve)*2)return false;
  if(smooth&&math.isfinite(total)){
   for(int i=1;i<pathCount;i++)cuts[i]/=total;
   cuts[pathCount]=1;
   var a=Oriented(chain[0],stations[0]);var b=Oriented(chain[pathCount-1],stations[pathCount-1]);
   // A native two-piece cut already proves the common cubic. Avoid
   // reconstructing and cutting it a second time for phase alignment.
   if(pathCount==2&&cuts[1]>.00001f&&cuts[1]<.99999f&&
      SameStrokePart(Geometry.Cut(whole.Curve,0,cuts[1]),a)&&
      SameStrokePart(Geometry.Cut(whole.Curve,cuts[1],1),b)){
    direct=true;return true;
   }
   var reconstructed=new Bezier4x3(a.a,a.a+(a.b-a.a)/cuts[1],b.d+(b.c-b.d)/(1-cuts[pathCount-1]),b.d);
   for(int i=0;i<pathCount;i++){
    var part=Oriented(chain[i],stations[i]);
    var sub=Geometry.Cut(reconstructed,cuts[i],cuts[i+1]);
    if(!(cuts[i+1]-cuts[i]>.00001f)||math.distancesq(sub.a,part.a)>.0025f||math.distancesq(sub.d,part.d)>.0025f||
       math.distancesq(sub.b,part.b)>.0025f||math.distancesq(sub.c,part.c)>.0025f){smooth=false;break;}
   }
   if(smooth)return true;
  }
  // Independently fitted curves (corners, flattening and changes in grade)
  // do not have a common cubic. Allocate intervals by travelled distance.
  byLength=true;total=0;
  for(int i=0;i<pathCount;i++){
   total+=Geometry.Arc.MeasureLength(chain[i].Curve);cuts[i+1]=total;
  }
  if(!math.isfinite(total)||total<=.1f)return false;
  // Breakpoints for independently fitted edges are distances along the
  // combined path. Keep both coordinates for point and stroke mapping.
  fromLengths.Load(whole.Curve);
  for(int i=1;i<=pathCount;i++){
   travelled[i]=cuts[i];
   cuts[i]=i==pathCount?1:fromLengths.Parameter(travelled[i]/total);
   if(!(cuts[i]-cuts[i-1]>.000001f))return false;
  }
  return true;
 }
 bool MatchWhole(RoadChange whole,bool split){
  var pieces=split?foundRoads:lostRoads;
  if(whole.Used||!pieces.Ends.ContainsKey(whole.A)||!pieces.Ends.ContainsKey(whole.B))return false;
  // Multiple original roads between A and B must not compete on
  // insertion order for the same chain (also applies in reverse).
  var origins=split?lostRoads:foundRoads;
  for(var c=origins.Ends[whole.A];c!=null;c=c.Next(whole.A))
   if(c!=whole&&c.Prefab==whole.Prefab&&c.Other(whole.A)==whole.B)return false;
  pathCount=0;walkBudget=256;
  FindChain(whole,pieces,whole.A,0);
  if(pathCount<2||walkBudget<0||!MeasureChain(whole,out bool direct))return false;
  RoadMap head=null,tail=null;
  bool phase=!direct&&split&&HasPhase(whole);
  if(!direct&&!split)for(int i=0;i<pathCount&&!phase;i++)phase=HasPhase(chain[i]);
  if(phase&&!byLength)for(int i=0;i<pathCount;i++)travelled[i+1]=travelled[i]+Geometry.Arc.MeasureLength(chain[i].Curve);
  for(int i=0;i<pathCount;i++){
   var part=chain[i];bool reverse=part.A!=stations[i];
   var map=new RoadMap(split?whole:part,split?part:whole,reverse,cuts[i],cuts[i+1],!split);
   if(byLength){
    map.DistanceLo=travelled[i]/travelled[pathCount];map.DistanceHi=travelled[i+1]/travelled[pathCount];
   }
   if(phase){map.Prefix=travelled[i];map.Suffix=travelled[pathCount]-travelled[i+1];map.Span=travelled[i+1]-travelled[i];}
   if(split)ApplyRoadMaps(part,map);
   else{
    if(head==null)head=map;else tail.Next=map;
    tail=map;
   }
  }
  if(!split)ApplyRoadMaps(whole,head);
  for(int i=0;i<pathCount;i++)pieces.Remove(chain[i]);
  (split?lostRoads:foundRoads).Remove(whole);return true;
 }
 void MatchChanges(){
  // Either side may arrive last. Check affected endpoints before unlinking
  // any pieces, and preserve split-before-merge priority.
  int previous=lostRoads.Candidates.Count;
  lostRoads.Prepare(foundRoads,foundRoads.Candidates.Count);foundRoads.Prepare(lostRoads,previous);
  if(foundRoads.Ends.Count!=0)foreach(var old in lostRoads.Candidates)MatchWhole(old,true);
  if(lostRoads.Ends.Count!=0)foreach(var fresh in foundRoads.Candidates)MatchWhole(fresh,false);
  lostRoads.Finish(foundRoads);foundRoads.Finish(lostRoads);
  System.Array.Clear(walk,0,walk.Length);System.Array.Clear(chain,0,chain.Length);
 }
 static float Project(RoadChange road,float3 point){
  float t=road.Axis.Nearest(point);var c=road.Curve;
  // Refine the sampled projection so repeated cuts don't walk markers
  // down long non-uniform curves.
  for(int i=0;i<3;i++){
   float u=1-t;var v=(3*u*u*(c.b-c.a)+6*u*t*(c.c-c.b)+3*t*t*(c.d-c.c)).xz;
   float n=math.lengthsq(v);if(n<.000001f)break;
   t=math.saturate(t+math.dot((point-Geometry.Position(c,t)).xz,v)/n);
  }
  return t;
 }
 // Reuse the two cumulative length tables for distance-based choices.
 // The other point styles use the Bezier parameter directly.
 sealed class SplitLengths {
  Bezier4x3 curve;bool ready;
  readonly float[] samples=new float[Geometry.Arc.Steps+1];
  internal void Load(Bezier4x3 c){
   if(ready&&Geometry.ExactCurve(c,curve))return;
   curve=c;Geometry.Arc.FillDistances(c,samples);ready=true;
  }
  internal float Distance(float t)=>Geometry.Arc.Distance(samples,t);
  internal float Fraction(float t)=>Geometry.Arc.Distance(samples,t)/math.max(.0001f,samples[Geometry.Arc.Steps]);
  internal float Parameter(float f){
   int lo=0,hi=Geometry.Arc.Steps;float d=math.saturate(f)*samples[hi];
   while(hi-lo>1){int mid=(lo+hi)/2;if(samples[mid]<d)lo=mid;else hi=mid;}
   return (lo+(d-samples[lo])/math.max(.00001f,samples[hi]-samples[lo]))/Geometry.Arc.Steps;
  }
 }
 readonly SplitLengths fromLengths=new SplitLengths(),toLengths=new SplitLengths();
 sealed class RoadMap {
  internal RoadChange Source;internal readonly RoadChange Target;
  internal readonly bool Merging;
  internal bool Reverse;
  internal float Lo,Hi;
  internal static bool Retarget(ref RoadMap first,RoadShape current){
   var target=first.Target;
   if(target.Prefab!=current.Prefab)return false;
   if(current.Ends.m_Start==target.B&&current.Ends.m_End==target.A)first=ReverseTarget(first);
   else if(current.Ends.m_Start!=target.A||current.Ends.m_End!=target.B)return false;
   target.Refresh(current);return true;
  }
  static RoadMap ReverseTarget(RoadMap first){
   RoadMap head=null;
   while(first!=null){
    var next=first.Next;first.Reverse=!first.Reverse;
    if(first.Merging){
     float prior=first.Lo;first.Lo=1-first.Hi;first.Hi=1-prior;
     if(first.DistanceHi>0){
      prior=first.DistanceLo;first.DistanceLo=1-first.DistanceHi;first.DistanceHi=1-prior;
     }
     prior=first.Prefix;first.Prefix=first.Suffix;first.Suffix=prior;
    }
    first.Next=head;head=first;first=next;
   }
   return head;
  }
  internal RoadMap Next;
  internal float Prefix,Suffix,Span,DistanceLo,DistanceHi;
  internal RoadMap(RoadChange from,RoadChange to,bool reverse,float lo,float hi,bool merging){
   Source=from;Target=to;Reverse=reverse;Lo=lo;Hi=hi;Merging=merging;
  }
  internal bool Point(ref float t){
   t=math.saturate(t);
   if(DistanceHi>0){
    float f=Source.Axis.Distance(t)/math.max(.00001f,Source.Axis.Length);
    if(!Merging){
     if(f<DistanceLo||DistanceHi<1&&f>=DistanceHi)return false;
     f=(f-DistanceLo)/(DistanceHi-DistanceLo);if(Reverse)f=1-f;
    }else f=math.lerp(DistanceLo,DistanceHi,Reverse?1-f:f);
    t=Target.Axis.T(f*Target.Axis.Length);return true;
   }
   if(!Merging){
    if(t<Lo||Hi<1&&t>=Hi)return false;
    t=(t-Lo)/(Hi-Lo);if(Reverse)t=1-t;
   }else{
    if(Reverse)t=1-t;
    t=math.lerp(Lo,Hi,t);
   }
   return true;
  }
  internal bool Pose(ref ManualDecalChoice c){
   if(!Point(ref c.T))return false;
   Orient(ref c);return true;
  }
  internal void Orient(ref ManualDecalChoice c){
   if(Reverse){c.Offset=-c.Offset;c.SignAlong=-c.SignAlong;c.Reverse=!c.Reverse;}
  }
 }
}}
