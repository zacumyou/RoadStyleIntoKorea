using System.Collections.Generic;
using Colossal.Mathematics;
using Colossal.Serialization.Entities;
using Game.Common;
using Game.Net;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  sealed class GuideCandidate {internal Bezier4x3 Source,Paint;internal CarLaneFlags Flags;internal int SourceLanes;internal bool Automatic;internal Geometry.Arc Arc;internal GuideChoice Route;}
  struct GuideCommand {internal bool FromDrag;internal Entity Node;internal GuideChoice Choice;internal int Kind;internal bool Crosswalks;}
  readonly WorkQueue<GuideCommand> guideCommands=new WorkQueue<GuideCommand>();
  readonly HashSet<Entity> guideDirty=new HashSet<Entity>();
  readonly Dictionary<Entity,Record> guideRecords=new Dictionary<Entity,Record>();
  readonly List<GuideCandidate> guideCandidates=new List<GuideCandidate>();
  readonly List<float3> guideHoverPoints=new List<float3>();
  static bool ContainsGuidePoint(List<float3> points,float3 point){foreach(var p in points)if(GuidePolicy.Point(p,point))return true;return false;}
  Entity guideNode;int guideRevision=-1;float guideCacheTime;bool guideStarted;float3 guideStart;
  internal bool ToolResetHandled;
  internal bool GuideReady=>Live(guideNode)&&guideCandidates.Count>0;
  internal int GuideStep=>!GuideReady?0:guideStarted?2:1;
  internal void EndGuideEdit(){guidePickCandidates.Clear();guidePickRevision=-1;guidePickTarget=Entity.Null;guideNode=Entity.Null;guideStarted=false;guideCandidates.Clear();guideRevision=-1;}
  internal void GuideAutoTool(Entity target,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer buffer,bool apply,bool reset){
   var node=target;if(IsRoad(target)){var ends=EntityManager.GetComponentData<Edge>(target);node=math.distancesq(hit,CurveOf(target).a)<math.distancesq(hit,CurveOf(target).d)?ends.m_Start:ends.m_End;}
   if(!SafeNode(node)||!IsGuideJunction(node))return;
   var origin=EntityManager.GetComponentData<Node>(node).m_Position;
   float now=UnityEngine.Time.realtimeSinceStartup;
   if(node!=guideNode||guideRevision!=toolRevision){guideNode=node;guideRevision=toolRevision;guideCacheTime=now;guideCandidates.Clear();guideCandidates.AddRange(GuideCandidates(node));}
   float radius=6;foreach(var c in guideCandidates){radius=math.max(radius,math.distance(origin.xz,c.Source.a.xz)+2);radius=math.max(radius,math.distance(origin.xz,c.Source.d.xz)+2);}
   if(math.distance(hit.xz,origin.xz)>radius||math.abs(hit.y-origin.y)>4)return;
   buffer.DrawCircle(new Color(.12f,.8f,1,.18f),origin+new float3(0,.15f,0),radius*2);
   if(reset&&EntityManager.HasBuffer<GuideChoice>(node)&&EntityManager.GetBuffer<GuideChoice>(node,true).Length>0)ToolResetHandled=true;
   if(apply||reset&&ToolResetHandled)guideCommands.Enqueue(new GuideCommand{Node=node,Kind=reset?3:1,Crosswalks=!reset});
  }
  List<GuideCandidate> GuideCandidates(Entity node){
   var result=new List<GuideCandidate>();if(!SafeNode(node))return result;
   var arms=new Dictionary<int,(Entity Road,int Lanes)>();
   foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true))arms[link.m_Edge.Index]=(link.m_Edge,GuideSourceLaneCount(link.m_Edge));
   foreach(var lane in Lanes(node)){
    if(!EntityManager.HasComponent<CarLane>(lane)||EntityManager.HasComponent<MasterLane>(lane))continue;
    var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;if(!RoadSupportPolicy.Drive(flags))continue;
    var c=CurveOf(lane);if(math.distance(c.a,c.d)<1||math.abs(c.a.y-c.d.y)>12)continue;
    if(result.Exists(x=>GuidePolicy.Pair(x.Source.a,x.Source.d,c.a,c.d)))continue;
    float offset=math.min(math.max(.5f,S.GuideLeftOffset),math.max(.5f,Width(lane)*.5f));
    var candidate=new GuideCandidate{Source=c,Paint=Geometry.Offset(c,offset),Flags=flags};
    if(EntityManager.HasComponent<Lane>(lane)){
     var link=EntityManager.GetComponentData<Lane>(lane);
     arms.TryGetValue(link.m_StartNode.GetOwnerIndex(),out var from);candidate.SourceLanes=from.Lanes;
     if(from.Road!=Entity.Null&&arms.TryGetValue(link.m_EndNode.GetOwnerIndex(),out var to)){
      candidate.Route.From=from.Road;candidate.Route.To=to.Road;
      candidate.Route.FromLane=link.m_StartNode.GetLaneIndex()|(link.m_StartNode.IsSecondary()?65536:0);
      candidate.Route.ToLane=link.m_EndNode.GetLaneIndex()|(link.m_EndNode.IsSecondary()?65536:0);
     }
    }
    candidate.Arc=new Geometry.Arc(candidate.Paint);
    result.Add(candidate);
   }
   return result;
  }
  internal void GuideTool(Entity target,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer buffer,bool apply,bool reset){
   Entity node=target;
   if(IsRoad(target)){var ends=EntityManager.GetComponentData<Edge>(target);node=math.distancesq(hit,CurveOf(target).a)<math.distancesq(hit,CurveOf(target).d)?ends.m_Start:ends.m_End;}
   if(guideStarted&&Live(guideNode))node=guideNode;else node=ResolveGuideStartNode(target,node,hit);
   if(!SafeNode(node)){if(reset)guideStarted=false;return;}
   float now=UnityEngine.Time.realtimeSinceStartup;
   if(node!=guideNode||guideRevision!=toolRevision){
    if(node!=guideNode)guideStarted=false;guideNode=node;guideRevision=toolRevision;guideCacheTime=now;
    guideCandidates.Clear();guideCandidates.AddRange(GuideCandidates(node));
    if(guideStarted&&!guideCandidates.Exists(x=>GuidePolicy.Point(x.Source.a,guideStart)))guideStarted=false;
   }
   GuideCandidate picked=null;float best=4;
   var points=guideHoverPoints;points.Clear();
   foreach(var candidate in guideCandidates){
    if(guideStarted&&!GuidePolicy.Point(candidate.Source.a,guideStart))continue;
    var p=guideStarted?candidate.Paint.d:candidate.Paint.a;
    float distance=math.distancesq(p.xz,hit.xz);
    if(math.abs(p.y-hit.y)<3&&distance<best){best=distance;picked=candidate;}
    if(!ContainsGuidePoint(points,p))points.Add(p);
   }
   foreach(var p in points)DrawGuidePoint(buffer,p,guideStarted?new Color(1,.72f,.15f,1):new Color(.12f,.85f,1,1));
   if(guideStarted){var start=guideCandidates.Find(x=>GuidePolicy.Point(x.Source.a,guideStart));if(start!=null)DrawGuidePoint(buffer,start.Paint.a,Color.white);}
   if(picked!=null){DrawGuidePoint(buffer,guideStarted?picked.Paint.d:picked.Paint.a,Color.white);if(guideStarted)buffer.DrawCurve(new Color(.2f,.9f,1,.85f),picked.Paint,.22f);}
   if(!guideStarted&&EntityManager.HasBuffer<GuideChoice>(node)){
    var origin=EntityManager.GetComponentData<Node>(node).m_Position;float nearest=2.25f;GuideCandidate hovered=null;
    foreach(var c in guideCandidates){if(!HasGuide(node,c.Source.a-origin,c.Source.d-origin))continue;float d=math.distancesq(Geometry.Position(c.Paint,c.Arc.Nearest(hit)),hit);if(d<nearest){nearest=d;hovered=c;}}
    if(hovered!=null)buffer.DrawCurve(new Color(1,.65f,.15f,.95f),hovered.Paint,.3f);
   }
   if(reset){
    if(guideStarted){ToolResetHandled=true;guideStarted=false;return;}
    if(EntityManager.HasBuffer<GuideChoice>(node)){
     var origin=EntityManager.GetComponentData<Node>(node).m_Position;float nearest=2.25f;GuideCandidate remove=null;
     foreach(var c in guideCandidates){if(!HasGuide(node,c.Source.a-origin,c.Source.d-origin))continue;var p=Geometry.Position(c.Paint,c.Arc.Nearest(hit));float d=math.distancesq(p,hit);if(d<nearest){nearest=d;remove=c;}}
     if(remove!=null){ToolResetHandled=true;guideCommands.Enqueue(new GuideCommand{Node=node,Kind=2,Choice=new GuideChoice{Start=remove.Source.a-origin,End=remove.Source.d-origin}});}
    }return;
   }
   if(!apply||picked==null)return;
   if(!guideStarted){guideStart=picked.Source.a;guideStarted=true;return;}
   var at=EntityManager.GetComponentData<Node>(node).m_Position;
   guideCommands.Enqueue(new GuideCommand{Node=node,Choice=new GuideChoice{Start=picked.Source.a-at,End=picked.Source.d-at}});guideStarted=false;
  }
  static Camera guidePointCamera;static int guidePointCameraFrame=-1;
  static void DrawGuidePoint(Game.Rendering.OverlayRenderSystem.Buffer buffer,float3 p,Color color){
   if(guidePointCameraFrame!=UnityEngine.Time.frameCount){guidePointCameraFrame=UnityEngine.Time.frameCount;guidePointCamera=Camera.main;}
   var camera=guidePointCamera;float scale=1;
   if(camera!=null&&camera.pixelHeight>0){
    var screen=camera.WorldToScreenPoint((Vector3)p);if(screen.z<=camera.nearClipPlane)return;
    // Horizontal world direction aligned with the camera: measure actual pixel
    // projection rather than assuming a fixed FOV or perspective camera.
    var right=camera.transform.right;right.y=0;right.Normalize();
    var other=camera.WorldToScreenPoint((Vector3)p+right);
    float pixels=Vector2.Distance(new Vector2(screen.x,screen.y),new Vector2(other.x,other.y));
    if(pixels>.0001f)scale=24f/(pixels*1.35f);
   }
   p.y+=.12f*scale;buffer.DrawCircle(new Color(.03f,.04f,.05f,.95f),p,1.35f*scale);buffer.DrawCircle(color,p+new float3(0,.015f*scale,0),.95f*scale);buffer.DrawCircle(Color.white,p+new float3(0,.03f*scale,0),.25f*scale);
  }
  internal void GuideAction(bool clear){if(GuideReady)guideCommands.Enqueue(new GuideCommand{Node=guideNode,Kind=clear?3:1,Crosswalks=!clear});guideStarted=false;}
  void ApplyGuideCrosswalks(Entity node){
   if(!S.Enabled||!S.Crosswalks)return;
   // Snapshot endpoint identities before choices add components and invalidate buffers.
   var endpoints=new Dictionary<Entity,bool>();
   foreach(var crossing in NearbyCrossings(node)){
    var road=CrossingRoad(crossing,out bool start);if(!IsRoad(road))continue;
    var ends=EntityManager.GetComponentData<Edge>(road);
    if((start?ends.m_Start:ends.m_End)==node)endpoints[road]=start;
   }
   foreach(var endpoint in endpoints){
    var road=endpoint.Key;bool start=endpoint.Value;
    ChooseCrosswalk(road,default,false,forcedStart:start,dragAdd:true);
   }
  }
  bool HasGuide(Entity node,float3 start,float3 end){if(!EntityManager.HasBuffer<GuideChoice>(node))return false;foreach(var c in EntityManager.GetBuffer<GuideChoice>(node,true))if(GuidePolicy.Pair(c.Start,c.End,start,end))return true;return false;}
  bool HasAutoGuideCleanup(Entity node){
   if(!EntityManager.HasBuffer<GuideChoice>(node))return false;
   foreach(var choice in EntityManager.GetBuffer<GuideChoice>(node,true))if(choice.CleanupOnly)return true;
   return false;
  }
 void PruneRetiredGuideRoutes(Entity node){
  var choices=EntityManager.GetBuffer<GuideChoice>(node);
  int kept=0;
  for(int i=0;i<choices.Length;i++){
   var c=choices[i];
   if(!c.CleanupOnly&&c.StoredRoute&&(!c.HasRoute||Retired(c.From)||Retired(c.To)))continue;
   if(kept!=i)choices[kept]=c;
   kept++;
  }
  if(kept<choices.Length)choices.ResizeUninitialized(kept);
  bool Retired(Entity road)=>!EntityManager.Exists(road)||EntityManager.HasComponent<Deleted>(road);
 }
  void ReleaseGuides(Entity node){if(!guideRecords.TryGetValue(node,out var record))return;foreach(var e in record.Paint)RetirePaint(e);foreach(var e in record.Hidden)RestoreHidden(e,record);guideRecords.Remove(node);}
  void ClearGuides(){guideCommands.Clear();guideDirty.Clear();foreach(var node in new List<Entity>(guideRecords.Keys))ReleaseGuides(node);EndGuideEdit();}
  void TickGuides(){using(TestTrace.Measure("GuideEditor.TickGuides")){{
   if(guideCommands.Count==0&&guideDirty.Count==0)return;
   bool commandPending=guideCommands.Count>0;
   if(commandPending)EntityManager.CompleteAllTrackedJobs();
   if(guideCommands.Count>0){var command=guideCommands.Dequeue();var node=command.Node;userCommandScope=true;try{MarkUserWork(node);}finally{userCommandScope=false;}
    if(SafeNode(node)&&CachedAssetsReady()){
     var origin=EntityManager.GetComponentData<Node>(node).m_Position;var candidates=command.Kind<2?GuideCandidates(node):null;
     if(!EntityManager.HasBuffer<GuideChoice>(node))EntityManager.AddBuffer<GuideChoice>(node);
     var choices=EntityManager.GetBuffer<GuideChoice>(node);
     bool hadCleanup=HasAutoGuideCleanup(node);
     if(command.Kind==3)choices.Clear();
     else if(command.Kind==2){for(int i=choices.Length-1;i>=0;i--)if(GuidePolicy.Pair(choices[i].Start,choices[i].End,command.Choice.Start,command.Choice.End))choices.RemoveAt(i);}
     else {
      bool automatic=command.Kind==1;
      if(automatic)foreach(var candidate in candidates)candidate.Automatic=AutomaticGuideAllowed(candidate);
      for(int i=0;i<candidates.Count;i++){
       var c=candidates[i].Source;
       bool eligible=automatic?candidates[i].Automatic:GuidePolicy.Pair(c.a-origin,c.d-origin,command.Choice.Start,command.Choice.End);
       if(!eligible)continue;
       bool skip=false;
       if(automatic)for(int j=0;j<candidates.Count;j++)
        if(j!=i&&candidates[j].Automatic&&MarkingPolicy.GuidePrecedes(c,candidates[j].Source,j<i)){skip=true;break;}
       if(skip)continue;
       foreach(var choice in choices)if(GuidePolicy.Pair(choice.Start,choice.End,c.a-origin,c.d-origin)){skip=true;break;}
       if(!skip){var choice=candidates[i].Route;choice.Start=c.a-origin;choice.End=c.d-origin;choices.Add(choice);}
      }
     }
     if(command.Kind==1){bool cleanup=false;foreach(var choice in choices)cleanup|=choice.CleanupOnly;if(!cleanup)choices.Add(new GuideChoice{CleanupOnly=true});TestTrace.Event("AUTO_GUIDE",$"node={node} candidates={candidates.Count} selections={choices.Length} cleanup=true");}
     // Rebuild owned center entities and edge meshes on both apply and reset.
     if(hadCleanup!=HasAutoGuideCleanup(node)){
      ReleaseGuides(node);
      QueueInheritedNodeLines(node);
     }
     if(command.Crosswalks&&command.Kind==1)ApplyGuideCrosswalks(node);
     guideDirty.Add(node);if(EntityManager.HasBuffer<ConnectedEdge>(node))foreach(var edge in EntityManager.GetBuffer<ConnectedEdge>(node,true))QueueBoundaryGuides(edge.m_Edge);targetedActive=true;
    }
   }
   if(defaultsReplacing&&!defaultsFinalizing){foreach(var node in new List<Entity>(guideDirty))if(DeferDefaultNode(node,32))guideDirty.Remove(node);}
   if(progressiveLoad&&guideCommands.Count==0){foreach(var node in new List<Entity>(guideDirty))if(GuideDependenciesPending(node)){guideDirty.Remove(node);DeferLoad(node,32);}}
   if(guideDirty.Count==0)return;Entity work=ReadyOwner(guideDirty,node=>!GuideDependenciesPending(node)&&RecordRegistered(guideRecords,node));if(work==Entity.Null)return;
   if(!commandPending)EntityManager.CompleteAllTrackedJobs();
   guideDirty.Remove(work);ConsumeDeferredLoad(work,32);TraceUserWorkStart(work);ObserveOwnerShape(work);ReleaseGuides(work);
   if(!Live(work)||!EntityManager.HasBuffer<GuideChoice>(work))return;
   PruneRetiredGuideRoutes(work);
   if(StyleBlocked(work)||!SafeNode(work))return;
   var selected=new List<GuideChoice>();foreach(var c in EntityManager.GetBuffer<GuideChoice>(work,true))selected.Add(c);
   if(selected.Count==0)return;
   var position=EntityManager.GetComponentData<Node>(work).m_Position;bool cleanupOnly=true;foreach(var selection in selected)if(!selection.CleanupOnly)cleanupOnly=false;var available=cleanupOnly?new List<GuideCandidate>():GuideCandidates(work);var crossings=NearbyCrossings(work);var limits=CrossingBoundaries(work,S.PaintClearance+.15f,true);var record=new Record();guideRecords[work]=record;
      try{
    CleanGuideInterior(work,record);
    var resolved=ResolveGuideRoutes(work,position,selected,available);
    foreach(var candidate in resolved){
    int removalFirst=record.Paint.Count;
    var batch=progressiveLoad&&currentReuse==null?new List<Curve>():null;
    var prefab=assets.Get(AssetCatalog.White);bool checkedPrefab=false;
    foreach(var interior in EdgeApproachPolicy.Clip(candidate.Paint,limits))
    foreach(var clear in ClearPaint(interior,crossings,S.PaintClearance)){
     var arc=new Geometry.Arc(clear);
     float dash=math.clamp(S.GuideDash,.1f,5),gap=math.clamp(S.GuideGap,.5f,5);
     for(float from=.25f;from<arc.Length-.25f;from+=dash+gap){
      var curve=arc.Slice(from,math.min(from+dash,arc.Length-.25f));
      if(batch==null){PaintLane(work,record,prefab,curve);continue;}
      if(!checkedPrefab){ValidatePaintLane(prefab);checkedPrefab=true;}
      float length=new Geometry.Arc(curve).Length;
      if(!(length<.025f))batch.Add(new Curve{m_Bezier=curve,m_Length=length});
     }
    }
    if(batch==null)GroupPaintRemoval(record,removalFirst,candidate.Paint);
    else if(batch.Count==1)PaintLane(work,record,prefab,batch[0].m_Bezier);
    else if(batch.Count>1){
     using(TestTrace.Measure("Paint.CreateGuideLaneBatch")){
      CreateGuideLaneBatch(work,record,prefab,candidate.Paint,batch);
      for(int i=removalFirst;i<record.Paint.Count;i++)ApplyPaintRemoval(work,record.Paint[i]);
     }
    }
   }if(EntityManager.HasBuffer<ConnectedEdge>(work))foreach(var edge in EntityManager.GetBuffer<ConnectedEdge>(work,true))if(EntityManager.HasBuffer<ManualDecalChoice>(edge.m_Edge)){
    // Cleanup-only work affects divider/stop replacements, not independent
    // arrows, speed signs or manually drawn curves. Avoid rebuilding those.
    bool rebuild=!cleanupOnly;foreach(var manual in EntityManager.GetBuffer<ManualDecalChoice>(edge.m_Edge,true))if(manual.Kind==1||manual.Kind==7){rebuild=true;break;}
    if(rebuild)manualDirty.Add(edge.m_Edge);
   }
   Status="유도선 적용 완료 / Guides applied: "+selected.Count;}
   catch(System.Exception traceError){TestTrace.Event("ERROR", "GuideEditor.cs "+traceError);failed++;ReleaseGuides(work);}  }}}
 }
}
