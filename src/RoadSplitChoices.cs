using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // The collector is synchronous. Only immutable source snapshots enter
 // the work queue. Reuse staging lists after copying to ECS or a snapshot.
 readonly MappedChoices mappedScratch=new MappedChoices();
 static void ResetList<T>(ref List<T> items){
  if(items==null)return;
  if(items.Capacity>256)items=null;else items.Clear();
 }
 sealed class MappedChoices {
  internal void Reset(){
   Center=null;Edge=null;Crossing=null;Approach=null;UTurn=null;
   ResetList(ref Paths);ResetList(ref Paving);ResetList(ref Curbs);ResetList(ref Gutters);
   ResetList(ref Manual);ResetList(ref Sides);ResetList(ref Corners);ResetList(ref Removed);ResetList(ref Lines);
  }
  internal CenterChoice? Center;internal EdgeChoice? Edge;internal CrosswalkChoice? Crossing;
  internal ApproachChoice? Approach;internal UTurnChoice? UTurn;
  internal List<CenterPathChoice> Paths;internal List<PavingChoice> Paving;internal List<CurbChoice> Curbs;
  internal List<GutterChoice> Gutters;internal List<ManualDecalChoice> Manual;internal List<SideRoadChoice> Sides;
  internal List<NodeSideRoadChoice> Corners;internal List<RemovedPaintChoice> Removed;internal List<DrawnLineChoice> Lines;
 }
 static void AppendMapped<T>(ref List<T> list,T item){
  if(list==null)list=new List<T>();list.Add(item);
 }
 void StoreMapped<T>(Entity road,T? value,bool fresh) where T:unmanaged,IComponentData {
  bool exists=!fresh&&EntityManager.HasComponent<T>(road);
  if(!value.HasValue){if(exists)EntityManager.RemoveComponent<T>(road);return;}
  if(exists)EntityManager.SetComponentData(road,value.Value);else EntityManager.AddComponentData(road,value.Value);
 }
 void StoreMapped<T>(Entity road,List<T> items,bool fresh) where T:unmanaged,IBufferElementData {
  bool exists=!fresh&&EntityManager.HasBuffer<T>(road);
  if(items==null||items.Count==0){if(exists)EntityManager.RemoveComponent<T>(road);return;}
  var target=exists?EntityManager.GetBuffer<T>(road):EntityManager.AddBuffer<T>(road);
  target.Clear();if(target.Capacity<items.Count)target.Capacity=items.Count;foreach(var item in items)target.Add(item);
 }
 static void MirrorRange(ref float lo,ref float hi){float v=lo;lo=-hi;hi=-v;}
 void MapChoices(RoadMap m,MappedChoices result){
  var old=m.Source.Style;if(old==null)return;
  bool reverse=m.Reverse;
  if(old.Center.HasValue&&!result.Center.HasValue){
   var c=old.Center.Value;if(reverse){int v=c.Left;c.Left=c.Right;c.Right=v;}result.Center=c;
  }
  if(old.Edge.HasValue&&!result.Edge.HasValue){
   var c=old.Edge.Value;if(reverse){int v=c.Left;c.Left=c.Right;c.Right=v;}result.Edge=c;
  }
  if(!result.Approach.HasValue)result.Approach=old.Approach;
  if(old.CenterPaths!=null)foreach(var path in old.CenterPaths){
   var c=path;if(reverse)c.Offset=-c.Offset;
   bool seen=false;if(result.Paths!=null)foreach(var p in result.Paths)if(math.abs(p.Offset-c.Offset)<.001f){seen=true;break;}
   if(!seen)AppendMapped(ref result.Paths,c);
  }
  if(old.Crosswalk.HasValue){
   var c=old.Crosswalk.Value;var dest=result.Crossing??default;
   if(m.Source.A==m.Target.A){dest.Start=c.Start;dest.ForceStartArrows=c.ForceStartArrows;}
   if(m.Source.B==m.Target.A){dest.Start=c.End;dest.ForceStartArrows=c.ForceEndArrows;}
   if(m.Source.A==m.Target.B){dest.End=c.Start;dest.ForceEndArrows=c.ForceStartArrows;}
   if(m.Source.B==m.Target.B){dest.End=c.End;dest.ForceEndArrows=c.ForceEndArrows;}
   if(dest.Start!=0||dest.End!=0||dest.ForceStartArrows||dest.ForceEndArrows)result.Crossing=dest;
  }
  if(old.UTurn.HasValue&&!result.UTurn.HasValue){
   var c=old.UTurn.Value;if(m.Point(ref c.Position)){if(reverse)c.Reverse=!c.Reverse;result.UTurn=c;}
  }
  if(old.Corners!=null)foreach(var item in old.Corners){
   var c=item;var node=c.Start?m.Source.A:m.Source.B;
   if(node!=m.Target.A&&node!=m.Target.B)continue;
   c.Start=node==m.Target.A;AppendMapped(ref result.Corners,c);
  }
  if(old.SideRoad!=null)foreach(var item in old.SideRoad){
   var c=item;if(!m.Point(ref c.T))continue;if(reverse)c.Side=-c.Side;AppendMapped(ref result.Sides,c);
  }
  if(old.Removed!=null)foreach(var item in old.Removed){
   var c=item;if(!m.Point(ref c.Position.x))continue;if(reverse)c.Position.y=-c.Position.y;AppendMapped(ref result.Removed,c);
  }
  List<PavingRegion> regions=null;
  if(old.Paving!=null)foreach(var item in old.Paving){
   var c=item;
   if(reverse){
    MirrorRange(ref c.Min,ref c.Max);
    if(regions==null)regions=PavingRegions(m.Target.Road);
    foreach(var r in regions)if(r.Kind==c.Kind&&r.Min<=c.Min+.01f&&r.Max>=c.Max-.01f){c.Section=r.Section;break;}
   }
   bool seen=false;if(result.Paving!=null)foreach(var p in result.Paving)if(p.Kind==c.Kind&&p.Section==c.Section&&p.Min==c.Min&&p.Max==c.Max){seen=true;break;}
   if(!seen)AppendMapped(ref result.Paving,c);
  }
  if(old.Curb!=null)foreach(var item in old.Curb){
   var c=item;if(reverse)MirrorRange(ref c.Min,ref c.Max);
   bool seen=false;if(result.Curbs!=null)foreach(var p in result.Curbs)if(p.Kind==c.Kind&&p.Min==c.Min&&p.Max==c.Max){seen=true;break;}
   if(!seen)AppendMapped(ref result.Curbs,c);
  }
  if(old.Gutter!=null)foreach(var item in old.Gutter){
   var c=item;if(reverse)MirrorRange(ref c.Min,ref c.Max);
   bool seen=false;if(result.Gutters!=null)foreach(var p in result.Gutters)if(p.Kind==c.Kind&&p.Min==c.Min&&p.Max==c.Max){seen=true;break;}
   if(!seen)AppendMapped(ref result.Gutters,c);
  }
  if(old.Manual!=null)foreach(var item in old.Manual){
   var c=item;
   if(c.Kind==ManualDecalChoice.Chevron||c.Kind==7||c.Kind==9||c.Kind==10){
    m.Orient(ref c);
    bool seen=false;if(result.Manual!=null)foreach(var p in result.Manual)if(p.Kind==c.Kind&&p.Offset==c.Offset&&p.Reverse==c.Reverse){seen=true;break;}
    if(seen)continue;
   }else if(c.Kind==ManualDecalChoice.ChevronGap){
    fromLengths.Load(m.Source.Curve);c.T=fromLengths.Parameter(c.T);
    if(!m.Pose(ref c))continue;
    toLengths.Load(m.Target.Curve);c.T=toLengths.Fraction(c.T);
   }else if(!m.Pose(ref c))continue;
   AppendMapped(ref result.Manual,c);
  }

 }
 void MapOuterGuides(RoadMap m){
  if(m.Source.Road==m.Target.Road)return;
  Entity node=m.Source.A==m.Target.A||m.Source.A==m.Target.B?m.Source.A:m.Source.B;
  if((node!=m.Target.A&&node!=m.Target.B)||!Live(node)||!EntityManager.HasBuffer<GuideChoice>(node))return;
  var guides=EntityManager.GetBuffer<GuideChoice>(node);
  for(int i=0;i<guides.Length;i++){
   var g=guides[i];if(g.From!=m.Source.Road&&g.To!=m.Source.Road)continue;
   if(g.From==m.Source.Road)g.From=m.Target.Road;
   if(g.To==m.Source.Road)g.To=m.Target.Road;
   guides[i]=g;guideDirty.Add(node);targetedActive=true;
  }
 }
 void ApplyRoadMaps(RoadChange target,RoadMap first){
  var road=target.Road;bool styled=false,retained=false;
  for(var m=first;m!=null;m=m.Next){
   MapOuterGuides(m);styled|=m.Source.Style!=null;retained|=m.Source.Road==road;
  }
  // A new road may be edited before its default command starts. Carry
  // the request only across a proven path of entirely pending sources.
  if(!styled&&S.AutoStyleNewRoads){
   bool allPending=true;
   for(var m=first;m!=null;m=m.Next)if(!m.Source.PendingDefault){allPending=false;break;}
   if(allPending){QueueAutoRoad(road,UnityEngine.Time.realtimeSinceStartup+.5f);return;}
  }
  if(autoActive)autoDue.Remove(road);
  if(!styled)return;
  if(retained||HasRoadStyleChoice(road)){
   ReplacedStyle edits=null;
   if(target.Waited)edits=retained?RetainedEdits(first):SnapshotRoad(road,target.Curve);
   CommitMapped(road,BuildMapped(first,edits),target.Curve);return;
  }
  awaitingMap[road]=first;mapWork.Enqueue(first);
 }
 readonly WorkQueue<RoadMap> mapWork=new WorkQueue<RoadMap>();
 readonly Dictionary<Entity,RoadMap> awaitingMap=new Dictionary<Entity,RoadMap>();
 // A shortened ID can still contain the original raw choices when the
 // other pieces arrive. Transform unchanged entries once, leave edits in
 // the new frame, and do not resurrect entries removed on this piece.
 static T[] PartitionEdits<T>(ref T[] current,T[] original) where T:struct {
  if(current==null||current.Length==0)return null;
  if(original==null||original.Length==0){var all=current;current=null;return all;}
  var remaining=new HashSet<T>(original);
  List<T> edits=null;int count=0;
  foreach(var item in current){
   if(remaining.Remove(item))current[count++]=item;
   else AppendMapped(ref edits,item);
  }
  if(count!=current.Length)System.Array.Resize(ref current,count);
  return edits?.ToArray();
 }
 static T? PartitionValue<T>(ref T? current,T? original) where T:struct {
  if(System.Nullable.Equals(current,original))return null;
  var value=current;current=null;return value;
 }
 ReplacedStyle RetainedEdits(RoadMap m){
  while(m.Source.Road!=m.Target.Road)m=m.Next;
  var old=m.Source.Style??new ReplacedStyle();
  var now=SnapshotRoad(m.Target.Road,m.Source.Curve)??new ReplacedStyle();
  var edits=new ReplacedStyle{
   Center=PartitionValue(ref now.Center,old.Center),Edge=PartitionValue(ref now.Edge,old.Edge),
   Approach=PartitionValue(ref now.Approach,old.Approach),UTurn=PartitionValue(ref now.UTurn,old.UTurn),
   Crosswalk=PartitionValue(ref now.Crosswalk,old.Crosswalk),
   CenterPaths=PartitionEdits(ref now.CenterPaths,old.CenterPaths),Manual=PartitionEdits(ref now.Manual,old.Manual),
   Removed=PartitionEdits(ref now.Removed,old.Removed),Corners=PartitionEdits(ref now.Corners,old.Corners),
   Paving=PartitionEdits(ref now.Paving,old.Paving),Curb=PartitionEdits(ref now.Curb,old.Curb),
   Gutter=PartitionEdits(ref now.Gutter,old.Gutter),SideRoad=PartitionEdits(ref now.SideRoad,old.SideRoad),
   Drawn=PartitionEdits(ref now.Drawn,old.Drawn)
  };
  if(edits.Drawn!=null){
   LineFrame(m.Target.Road,out _,out _,out _,out float width);
   var source=new StrokeFrame(m.Source.Curve,width);var target=new StrokeFrame(m.Target.Curve,width);
   for(int i=0;i<edits.Drawn.Length;i++)edits.Drawn[i].Local=target.World(source.Local(edits.Drawn[i].Local));
  }
  m.Source=m.Source.WithStyle(now);
  return edits;
 }
 // Only destinations that waited for matching or application can have
 // newer user edits. An empty native buffer must not suppress inheritance.
 static void Overlay<T>(ref List<T> items,T[] edits,System.Func<T,T,bool> same){
  if(edits==null||edits.Length==0)return;
  if(items==null)items=new List<T>(edits.Length);
  int inherited=items.Count;
  foreach(var edit in edits){
   for(int i=inherited-1;i>=0;i--)if(same(items[i],edit)){items.RemoveAt(i);inherited--;}
   items.Add(edit);
  }
 }
 static bool SameMappedSlot(ManualDecalChoice a,ManualDecalChoice b){
  if(a.Kind!=b.Kind||a.Reverse!=b.Reverse||math.abs(a.Offset-b.Offset)>.001f)return false;
  return a.Kind==7||a.Kind==9||a.Kind==10||a.Kind==ManualDecalChoice.Chevron||math.abs(a.T-b.T)<.00001f;
 }
 static void OverlayEdits(MappedChoices r,ReplacedStyle edits){
  r.Center=edits.Center??r.Center;r.Edge=edits.Edge??r.Edge;r.Approach=edits.Approach??r.Approach;
  r.UTurn=edits.UTurn??r.UTurn;r.Crossing=edits.Crosswalk??r.Crossing;
  Overlay(ref r.Paths,edits.CenterPaths,(a,b)=>math.abs(a.Offset-b.Offset)<.001f);
  Overlay(ref r.Corners,edits.Corners,(a,b)=>a.Start==b.Start&&a.Right==b.Right&&math.abs(a.T-b.T)<.00001f);
  Overlay(ref r.Sides,edits.SideRoad,(a,b)=>a.Side==b.Side&&math.abs(a.T-b.T)<.00001f);
  Overlay(ref r.Manual,edits.Manual,SameMappedSlot);
  Overlay(ref r.Removed,edits.Removed,(a,b)=>a.Prefab==b.Prefab&&a.NameKey==b.NameKey&&a.Position.Equals(b.Position));
  Overlay(ref r.Paving,edits.Paving,(a,b)=>a.Section==b.Section&&a.Kind==b.Kind&&a.Min==b.Min&&a.Max==b.Max);
  Overlay(ref r.Curbs,edits.Curb,(a,b)=>a.Kind==b.Kind&&a.Min==b.Min&&a.Max==b.Max);
  Overlay(ref r.Gutters,edits.Gutter,(a,b)=>a.Kind==b.Kind&&a.Min==b.Min&&a.Max==b.Max);
  Overlay(ref r.Lines,edits.Drawn,(a,b)=>SameStrokePart(a.Local,b.Local)||SameStrokePart(a.Local,Geometry.Reverse(b.Local)));
 }
 MappedChoices BuildMapped(RoadMap first,ReplacedStyle edits){
  var r=mappedScratch;r.Reset();
  // Retained single-valued styles win conflicts. Map lines in path order
  // so a run of adjacent fragments can be recombined linearly.
  RoadMap retained=null;
  for(var m=first;m!=null;m=m.Next)if(m.Source.Road==m.Target.Road){retained=m;break;}
  if(retained!=null)MapChoices(retained,r);
  for(var m=first;m!=null;m=m.Next){
   if(m!=retained)MapChoices(m,r);
   if(m.Source.Style!=null)MapDrawnLines(m,r);
  }
  if(edits!=null)OverlayEdits(r,edits);
  return r;
 }
 // If the owner disappears before its turn, pass its world-space snapshot
 // straight to the next edit without writing buffers to a deleted entity.
 ReplacedStyle SnapshotMapped(RoadMap item,ReplacedStyle edits){
  var r=BuildMapped(item,edits);
  return new ReplacedStyle{
   Center=r.Center,Edge=r.Edge,Approach=r.Approach,Crosswalk=r.Crossing,UTurn=r.UTurn,
   Corners=r.Corners?.ToArray(),Removed=r.Removed?.ToArray(),CenterPaths=r.Paths?.ToArray(),
   Manual=r.Manual?.ToArray(),SideRoad=r.Sides?.ToArray(),Paving=r.Paving?.ToArray(),
   Curb=r.Curbs?.ToArray(),Gutter=r.Gutters?.ToArray(),Drawn=r.Lines?.ToArray()};
 }
 void DrainMapped(bool flush=false){
  if(mapWork.Count==0){FlushMappedFillGroups();return;}
  try{
   var timer=FrameTimer.StartNew();int remaining=32;
   do{
    var item=mapWork.Dequeue();var target=item.Target;var road=target.Road;
    if(!awaitingMap.TryGetValue(road,out var activeItem)||activeItem!=item)continue;
    awaitingMap.Remove(road);
    if(!Live(road)||!EntityManager.HasComponent<Game.Net.Edge>(road)||!EntityManager.HasComponent<Game.Net.Curve>(road))continue;
    var current=ReadShape(road);
    // A save can drain the queue before the next dirty-road pass.
    if(!RoadMap.Retarget(ref item,current))continue;
    knownRoads[road]=current;
    // The choice query covers every mapped component. No structural edits between this read and commit.
    var edits=SnapshotRoad(road,current.Curve);
    CommitMapped(road,BuildMapped(item,edits),current.Curve,edits==null);
   }while(mapWork.Count>0&&(flush||--remaining>0&&timer.Milliseconds<1.5));
  }finally{FlushMappedFillGroups();}
 }
 void CommitMapped(Entity road,MappedChoices r,Colossal.Mathematics.Bezier4x3 curve,bool fresh=false){
  StoreMapped(road,r.Center,fresh);StoreMapped(road,r.Edge,fresh);StoreMapped(road,r.Crossing,fresh);StoreMapped(road,r.UTurn,fresh);StoreMapped(road,r.Approach,fresh);
  StoreMapped(road,r.Paths,fresh);StoreMapped(road,r.Manual,fresh);StoreMapped(road,r.Sides,fresh);StoreMapped(road,r.Corners,fresh);StoreMapped(road,r.Removed,fresh);
  StoreMapped(road,r.Paving,fresh);StoreMapped(road,r.Curbs,fresh);StoreMapped(road,r.Gutters,fresh);
  StoreMappedLines(road,r.Lines,fresh,curve);
  EnqueueRoad(road);manualDirty.Add(road);targetedActive=true;
  if(r.Approach.HasValue&&r.Approach.Value.Enabled)approachPending.Add(road);
  if(r.Curbs?.Count>0||r.Gutters?.Count>0)EnqueueCurb(road);
 }
}}
