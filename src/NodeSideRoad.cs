using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Colossal.Serialization.Entities;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  sealed class NodeCutBinding {internal Entity Road,Node,Original;internal bool Start;internal NativeSideRoadCut Cut;internal List<SideRoadOpening> Openings;}
  readonly Dictionary<Entity,List<NodeCutBinding>> nodeSideRoadCuts=new Dictionary<Entity,List<NodeCutBinding>>();
  sealed class NodeOpeningTarget {
   internal Entity Road,Node,Composition;internal NodeSideRoadChoice Choice;internal Segment Segment;internal NodeSurfaceSync Sync;internal float Origin,Width;internal SideRoadOpening Opening;internal Geometry.Arc HoverArc;internal NodeOpeningTarget Peer;internal bool Secondary;
  }
  bool NodeOpening(Entity road,NodeSideRoadChoice choice,out NodeOpeningTarget target,bool probeOnly=false){
   target=null;if(choice.Width<3||!StyleRoad(road)||!EntityManager.HasComponent<Composition>(road))return false;
   var ends=EntityManager.GetComponentData<Edge>(road);var node=choice.Start?ends.m_Start:ends.m_End;if(!SafeNode(node))return false;
   if(choice.Start&&!EntityManager.HasComponent<StartNodeGeometry>(road)||!choice.Start&&!EntityManager.HasComponent<EndNodeGeometry>(road))return false;
   var cp=EntityManager.GetComponentData<Composition>(road);var composition=choice.Start?cp.m_StartNode:cp.m_EndNode;
   if(!EntityManager.HasComponent<NetCompositionData>(composition)||!EntityManager.HasBuffer<NetCompositionPiece>(composition))return false;
   var data=EntityManager.GetComponentData<NetCompositionData>(composition);var shape=choice.Start?EntityManager.GetComponentData<StartNodeGeometry>(road).m_Geometry:EntityManager.GetComponentData<EndNodeGeometry>(road).m_Geometry;
   if(shape.m_MiddleRadius>0)return false;
   var segment=choice.Right?shape.m_Right:shape.m_Left;float origin=choice.Right?data.m_MiddleOffset:-data.m_Width*.5f,width=choice.Right?data.m_Width*.5f-data.m_MiddleOffset:data.m_Width*.5f+data.m_MiddleOffset;
   if(width<.5f)return false;
   float lo=float.MaxValue,hi=float.MinValue,top=0;var strips=new List<float3>();
   foreach(var part in EntityManager.GetBuffer<NetCompositionPiece>(composition,true)){
    int kind=PavingPolicy.Kind(PieceName(part.m_Piece));
    if((kind!=1&&kind!=2)||(part.m_SectionFlags&(NetSectionFlags.Hidden|NetSectionFlags.HiddenSurface|NetSectionFlags.Median|NetSectionFlags.Underground|NetSectionFlags.Overhead))!=0||(part.m_PieceFlags&(NetPieceFlags.Side|NetPieceFlags.Bottom))!=0)continue;
    float a=part.m_Offset.x-part.m_Size.x*.5f,b=part.m_Offset.x+part.m_Size.x*.5f;if(a<origin-.01f||b>origin+width+.01f)continue;
    if(b-a>.01f)strips.Add(new float3(a,b,(kind==1?part.m_Offset.y+.2f:data.m_SurfaceHeight.min)));
   }
   if(!NodeSideRoadPolicy.Exterior(strips,choice.Right,choice.Right?origin+width:origin,out lo,out hi,out top))return false;
   float inner=choice.Right?lo:hi,outer=choice.Right?hi:lo;
   var curve=Between(segment.m_Left,segment.m_Right,(inner-origin)/width,0);var arc=new Geometry.Arc(curve);float distance=arc.Distance(choice.T);
   if(arc.Length<.2f)return false;
   var at=Geometry.Position(curve,choice.T);var outAt=Geometry.Position(Between(segment.m_Left,segment.m_Right,(outer-origin)/width,0),choice.T);float lateral=math.dot(outAt-at,Geometry.Left(Geometry.Tangent(curve,choice.T)));
   if(math.abs(lateral)<.5f||math.abs(lateral)>16)return false;
   float bottom=data.m_SurfaceHeight.min;
   if(EntityManager.HasBuffer<CurbChoice>(road)){
    foreach(var curb in EntityManager.GetBuffer<CurbChoice>(road,true)){
     float curbLo=choice.Start?-curb.Max:curb.Min,curbHi=choice.Start?-curb.Min:curb.Max;
     if(curb.Kind==2&&math.min(hi,curbHi)-math.max(lo,curbLo)>.05f)top=math.max(top,bottom+NativeCurbGeometry.Rise);
    }
   }
   // Keep the entire flared mouth on its owning sidewalk half. Arc.T
   // clamps at the ends, which otherwise flattens one of the two returns.
   float radiusLimit=math.max(0,math.min(distance,arc.Length-distance)-choice.Width*.5f);
   bool flush=math.abs(top-bottom)<.005f;
   var opening=new SideRoadOpening{Road=arc,Distance=distance,Width=choice.Width,RadiusLimit=radiusLimit,Side=lateral>=0?1:-1,Inner=0,Outer=math.abs(lateral),Top=top,Bottom=bottom,FlushApron=flush,CutSurface=true,HeightsPrepared=true};
   target=new NodeOpeningTarget{Road=road,Node=node,Composition=composition,Choice=choice,Segment=segment,Origin=origin,Width=width,Opening=opening,HoverArc=new Geometry.Arc(Between(segment.m_Left,segment.m_Right,(outer-origin)/width,0)),Sync=new NodeSurfaceSync{Enabled=true,Source=choice.Right?data.m_SyncVertexOffsetsRight:data.m_SyncVertexOffsetsLeft,Target=choice.Right?shape.m_SyncVertexTargetsRight:shape.m_SyncVertexTargetsLeft}};
   if(probeOnly)return true;
   if(choice.Joined){
    foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
     var other=link.m_Edge;if(other==road||!StyleRoad(other))continue;
     for(int side=0;side<2;side++){
      var c=new NodeSideRoadChoice{Width=choice.Width,T=.5f,Right=side==1,Start=EntityManager.GetComponentData<Edge>(other).m_Start==node};
      if(NodeOpening(other,c,out var peer,true)&&JoinOpening(target,peer))return PositionOpening(target,choice.T,choice.Width);
     }
    }
    return false;
   }
   return PositionOpening(target,choice.T,choice.Width);
  }
  static bool JoinOpening(NodeOpeningTarget a,NodeOpeningTarget b){
   if(a.Node!=b.Node||a.Road==b.Road||math.abs(a.Opening.Top-b.Opening.Top)>.12f||math.abs(a.Opening.Bottom-b.Opening.Bottom)>.12f||
     !NodeSideRoadPolicy.Combine(a.Opening.Road,b.Opening.Road,a.HoverArc,b.HoverArc,out var inner,out var outer))return false;
   a.Opening.Road=inner;a.HoverArc=outer;a.Choice.Joined=true;a.Peer=b;b.Secondary=true;b.Opening=a.Opening;return true;
  }
  static bool PositionOpening(NodeOpeningTarget target,float t,float width){
   var o=target.Opening;var arc=o.Road;float d=arc.Distance(t),remaining=math.min(d,arc.Length-d)-width*.5f;
   if(remaining<.349f)return false;
   float depth=math.dot(Geometry.Position(target.HoverArc.Curve,t)-Geometry.Position(arc.Curve,t),Geometry.Left(Geometry.Tangent(arc.Curve,t)));
   if(!math.isfinite(depth)||math.abs(depth)<.5f||math.abs(depth)>16)return false;
   target.Choice.T=t;target.Choice.Width=width;o.Width=width;o.Distance=d;o.RadiusLimit=remaining;o.Outer=math.abs(depth);o.Side=depth>=0?1:-1;
   return true;
  }
  readonly Dictionary<Entity,Record> nodeEntranceNativeLines=new Dictionary<Entity,Record>();
  void RestoreNodeEntranceLines(Entity node){
   if(!nodeEntranceNativeLines.TryGetValue(node,out var record))return;
   foreach(var lane in record.Hidden)RestoreHidden(lane,record);
   foreach(var lane in record.Paint)if(Live(lane))RetirePaint(lane);
   nodeEntranceNativeLines.Remove(node);
  }
  void CutNodeEntranceLines(Entity node){
   var record=new Record();nodeEntranceNativeLines[node]=record;
   foreach(var lane in Lanes(node)){
    if(!Live(lane)||EntityManager.HasComponent<Game.Tools.Hidden>(lane)||EntityManager.HasComponent<GeneratedPaint>(lane)||!EntityManager.HasComponent<Curve>(lane))continue;
    var prefab=Prefab(lane);if(!EntityManager.HasComponent<NetLaneGeometryData>(prefab)||assets.Name(prefab).IndexOf("Edge Line",StringComparison.OrdinalIgnoreCase)<0)continue;
    var curve=CurveOf(lane);var kept=new List<Bezier4x3>(Geometry.ClearSlices(curve,p=>!InsideNodeOpening(node,p,1.5f)));
    if(kept.Count==1&&Geometry.SameCurve(kept[0],curve))continue;
    var arc=new Geometry.Arc(curve);bool crosses=false;int samples=math.max(1,(int)math.ceil(arc.Length/.25f));
    for(int i=0;i<=samples&&!crosses;i++)crosses=InsideNodeOpening(node,arc.At(arc.Length*i/samples),1.5f);
    if(!crosses)continue;
    var cuts=new List<Bounds1>();if(EntityManager.HasBuffer<CutRange>(lane))foreach(var cut in EntityManager.GetBuffer<CutRange>(lane,true))cuts.Add(cut.m_CurveDelta);
    foreach(var part in kept){
     if(cuts.Count==0){PaintLane(node,record,prefab,part);continue;}
     foreach(var visible in Geometry.ClearSlices(part,p=>{float t=arc.Nearest(p);return !cuts.Exists(c=>t>=c.min&&t<=c.max);}))PaintLane(node,record,prefab,visible);
    }
    Hide(lane,record);
   }
  }
  int nodeSideRoadRevision;
  Entity nodeOpeningHover;int nodeOpeningRevision=-1;float nodeOpeningNext;readonly List<NodeOpeningTarget> nodeOpeningCandidates=new List<NodeOpeningTarget>();
  internal bool NodeSideRoadTool(Entity owner,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer draw,bool apply,bool reset){
   if(!S.Enabled||!Live(owner))return false;
   bool edgeTarget=StyleRoad(owner)&&EntityManager.HasComponent<Edge>(owner);
   if(!edgeTarget&&!SafeNode(owner))return false;
   NodeOpeningTarget best=null;float nearest=float.MaxValue;
   if(nodeOpeningHover!=owner||nodeOpeningRevision!=toolRevision||UnityEngine.Time.realtimeSinceStartup>=nodeOpeningNext){
    nodeOpeningHover=owner;nodeOpeningRevision=toolRevision;nodeOpeningNext=UnityEngine.Time.realtimeSinceStartup+.25f;nodeOpeningCandidates.Clear();
    var ends=edgeTarget?EntityManager.GetComponentData<Edge>(owner):default;
    AddNodeOpeningCandidates(edgeTarget?ends.m_Start:owner);
    if(edgeTarget&&ends.m_End!=ends.m_Start)AddNodeOpeningCandidates(ends.m_End);
    if(nodeOpeningLogOwner!=owner||nodeOpeningLogCount!=nodeOpeningCandidates.Count){
     nodeOpeningLogOwner=owner;nodeOpeningLogCount=nodeOpeningCandidates.Count;
     TestTrace.Event("NODE_SIDE_ROAD_HOVER","owner="+owner+" edgeRay="+edgeTarget+" candidates="+nodeOpeningCandidates.Count+" width="+SideRoadWidth);
    }
   }
   
   // Resolve saved owners before matching the current brush. A joined opening
   // may be stored on either approach after entity indices change on reload.
   if(reset){
    var ends=edgeTarget?EntityManager.GetComponentData<Edge>(owner):default;
    best=SavedOpening(edgeTarget?ends.m_Start:owner,hit,ref nearest);
    if(edgeTarget&&ends.m_End!=ends.m_Start)best=SavedOpening(ends.m_End,hit,ref nearest)??best;
    if(best==null)return false;
   }
   if(!reset)
   foreach(var probe in nodeOpeningCandidates){
    if(!NodeSideRoadPolicy.Pick(probe.Opening.Road,probe.HoverArc,hit,SideRoadWidth,out float t,out float score)||score>=nearest)continue;
    if(!PositionOpening(probe,t,SideRoadWidth))continue;
    nearest=score;best=probe;
   }
   if(best==null)return false;
   var node=best.Node;
   var opening=best.Opening;var border=best.HoverArc;float at=border.Distance(best.Choice.T);var middle=border.Slice(at-opening.Width*.5f,at+opening.Width*.5f);
   draw.DrawCurve(new Color(.1f,.7f,1,.65f),middle,2.8f);
   draw.DrawCircle(new Color(.1f,.85f,1,.95f),border.At(at)+new float3(0,.05f,0),.35f);
   if(!apply&&!reset)return true;
   var selected=best;var picked=best.Choice;var chosenWidth=opening.Width;var chosenPoint=opening.Point(0,0);
   localStyleCommands.Enqueue(()=>{
    if(!NodeOpening(selected.Road,picked,out var valid)||valid.Node!=node||math.distance(chosenPoint,valid.Opening.Point(0,0))>.25f)return;
    if(!reset){
     float limit=chosenWidth*.5f;
     var prior=SavedOpening(node,chosenPoint,ref limit);
     if(prior!=null&&prior.Road!=selected.Road)return;
    }
    if(!EntityManager.HasBuffer<NodeSideRoadChoice>(selected.Road)){if(reset)return;EntityManager.AddBuffer<NodeSideRoadChoice>(selected.Road);}
    var choices=EntityManager.GetBuffer<NodeSideRoadChoice>(selected.Road);int found=-1;
    for(int i=0;i<choices.Length;i++)if(reset?choices[i].Equals(picked):choices[i].Start==picked.Start&&choices[i].Right==picked.Right&&NodeOpening(selected.Road,choices[i],out var old)&&math.distance(old.Opening.Point(0,0),chosenPoint)<math.max(old.Opening.Width,chosenWidth)*.65f){found=i;break;}
    if(reset){if(found<0)return;choices.RemoveAt(found);ToolResetHandled=true;}else if(found>=0)choices[found]=picked;else if(choices.Length<8)choices.Add(picked);else return;
    nodeSideRoadRevision++;nodeOpeningRevision=-1;pavingActive=true;EnqueuePaving(node);targetedActive=true;TestTrace.Event("NODE_SIDE_ROAD_CHOICE","node="+node+" road="+selected.Road+" remove="+reset);
   });targetedActive=true;return true;
  }
  NodeOpeningTarget SavedOpening(Entity node,float3 hit,ref float nearest){
   if(!SafeNode(node))return null;
   NodeOpeningTarget best=null;
   foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
    var road=link.m_Edge;if(!EntityManager.HasBuffer<NodeSideRoadChoice>(road))continue;
    foreach(var choice in EntityManager.GetBuffer<NodeSideRoadChoice>(road,true)){
     if(!NodeOpening(road,choice,out var saved)||saved.Node!=node)continue;
     var o=saved.Opening;var a=o.Road.At(o.Distance);var b=saved.HoverArc.At(saved.HoverArc.Distance(choice.T));
     float f=math.saturate(math.dot(hit.xz-a.xz,b.xz-a.xz)/math.max(.001f,math.distancesq(a.xz,b.xz)));
     var q=math.lerp(a,b,f);float distance=math.distance(q.xz,hit.xz);
     if(distance>=nearest||distance>choice.Width*.5f+.5f||math.abs(q.y-hit.y)>2)continue;
     best=saved;nearest=distance;
    }
   }
   return best;
  }
  Entity nodeOpeningLogOwner;int nodeOpeningLogCount=-1;
  void AddNodeOpeningCandidates(Entity node){
   if(!SafeNode(node))return;
   int first=nodeOpeningCandidates.Count;
   foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
    var road=link.m_Edge;if(!StyleRoad(road))continue;var ends=EntityManager.GetComponentData<Edge>(road);
    for(int side=0;side<2;side++)if(NodeOpening(road,new NodeSideRoadChoice{Start=ends.m_Start==node,Right=side==1,T=.5f,Width=SideRoadWidth},out var probe,true))nodeOpeningCandidates.Add(probe);
   }
   int last=nodeOpeningCandidates.Count;
   if(last-first>24)return;
   for(int i=first;i<last;i++)for(int j=i+1;j<last;j++){
    var a=nodeOpeningCandidates[i];var b=nodeOpeningCandidates[j];
    if(a.Peer!=null||b.Peer!=null||a.Secondary||b.Secondary)continue;
    if(a.Road.Index>b.Road.Index){var swap=a;a=b;b=swap;}
    JoinOpening(a,b);
   }
   for(int i=last-1;i>=first;i--)if(nodeOpeningCandidates[i].Secondary)nodeOpeningCandidates.RemoveAt(i);
  }
  void SetNodeCutBinding(NodeCutBinding binding,bool restore){
   if(!EntityManager.Exists(binding.Road)||!EntityManager.HasComponent<Composition>(binding.Road))return;
   var cp=EntityManager.GetComponentData<Composition>(binding.Road);var current=binding.Start?cp.m_StartNode:cp.m_EndNode;
   var expected=restore?binding.Cut.Composition:binding.Original;var next=restore?binding.Original:binding.Cut.Composition;
   if(current!=expected||!EntityManager.Exists(next))return;
   if(binding.Start)cp.m_StartNode=next;else cp.m_EndNode=next;EntityManager.SetComponentData(binding.Road,cp);DirtyBatch(binding.Road);if(Live(binding.Node))DirtyBatch(binding.Node);
  }
  readonly OwnerReferences<Entity> nodeCutsByRoad=new OwnerReferences<Entity>();
  void ForgetNodeCuts(Entity node,List<NodeCutBinding> bindings){
   foreach(var binding in bindings)nodeCutsByRoad.Remove(binding.Road,node);
   nodeSideRoadCuts.Remove(node);
  }
  void ReleaseNodeSideRoadCuts(Entity owner){
   if(nodeSideRoadCuts.TryGetValue(owner,out var own))ReleaseNodeCutGroup(owner,own);
   if(nodeCutsByRoad.TryGet(owner,out var nodes)){
    foreach(var node in new List<Entity>(nodes))ReleaseNodeCutGroup(node,nodeSideRoadCuts[node]);
   }
  }
  void ReleaseNodeCutGroup(Entity node,List<NodeCutBinding> bindings){
   RestoreNodeEntranceLines(node);
   foreach(var binding in bindings){SetNodeCutBinding(binding,true);RetireNativeSideRoadCut(binding.Cut);}
   ForgetNodeCuts(node,bindings);TestTrace.Event("NODE_SIDE_ROAD_RELEASE","node="+node);
  }
  void SuspendNodeSideRoadCuts(){foreach(var group in nodeSideRoadCuts.Values)foreach(var b in group){SetNodeCutBinding(b,true);SuspendCutEntities(b.Cut);}}
  void ResumeNodeSideRoadCuts(){foreach(var group in nodeSideRoadCuts.Values)foreach(var b in group)if(Live(b.Road)&&Live(b.Node))SetNodeCutBinding(b,false);}
  IEnumerable<int> NodeSideRoadSteps(Entity node,Record record){
   if(!SafeNode(node)||!EntityManager.HasBuffer<ConnectedEdge>(node)||retiredSideRoadCuts.Count>=32)yield break;
   if(nodeSideRoadCuts.TryGetValue(node,out var previous))ReleaseNodeCutGroup(node,previous);
   var targets=new List<NodeOpeningTarget>();
   foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(EntityManager.HasBuffer<NodeSideRoadChoice>(link.m_Edge))foreach(var choice in EntityManager.GetBuffer<NodeSideRoadChoice>(link.m_Edge,true))if(NodeOpening(link.m_Edge,choice,out var target)&&target.Node==node&&targets.Count<16){targets.Add(target);if(target.Peer!=null)targets.Add(target.Peer);}
   if(targets.Count==0)yield break;
   foreach(var target in targets)if(SideRoadMaterial(target.Road)==null){Status="노드 샛길의 도로 재질을 찾지 못했습니다 / Node entrance road material unavailable";yield break;}
   int inputRevision=nodeSideRoadRevision;int preparedVertices=0;var bindings=new List<NodeCutBinding>();var builds=new List<(NodeCutBinding Binding,List<NetCompositionPiece> Parts,List<(int Slot,PreparedCutPiece Data)> Prepared)>();bool committed=false,completed=false;
   try{
    var groups=new Dictionary<Entity,List<NodeOpeningTarget>>();foreach(var t in targets){if(!groups.TryGetValue(t.Road,out var list))groups[t.Road]=list=new List<NodeOpeningTarget>();list.Add(t);}
    foreach(var group in groups.Values){
     var t=group[0];var allOpenings=new List<SideRoadOpening>();foreach(var candidate in group)allOpenings.Add(candidate.Opening);var cut=new NativeSideRoadCut{Original=t.Composition,Cells=SideRoadCutGeometry.Cells(allOpenings)};var binding=new NodeCutBinding{Road=t.Road,Node=node,Start=t.Choice.Start,Original=t.Composition,Cut=cut,Openings=allOpenings};bindings.Add(binding);
     var parts=new List<NetCompositionPiece>();foreach(var p in EntityManager.GetBuffer<NetCompositionPiece>(t.Composition,true))if((p.m_PieceFlags&NetPieceFlags.HasMesh)!=0&&(p.m_SectionFlags&NetSectionFlags.Hidden)==0)parts.Add(p);
     var prepared=new List<(int Slot,PreparedCutPiece Data)>();
     for(int slot=0;slot<parts.Count;slot++){
      var part=parts[slot];string name=PieceName(part.m_Piece);
      if((part.m_PieceFlags&NetPieceFlags.HasMesh)==0||(part.m_SectionFlags&(NetSectionFlags.Hidden|NetSectionFlags.Underground|NetSectionFlags.Overhead))!=0)continue;
      int kind=PavingPolicy.Kind(name);
      if(kind!=1&&kind!=2&&!name.StartsWith("Sidewalk Side",StringComparison.Ordinal))continue;
      NodeOpeningTarget half=null;foreach(var candidate in group)if(part.m_Offset.x-part.m_Size.x*.5f>=candidate.Origin-.01f&&part.m_Offset.x+part.m_Size.x*.5f<=candidate.Origin+candidate.Width+.01f){half=candidate;break;}if(half==null)continue;
      var opens=new List<SideRoadOpening>();foreach(var candidate in group)if(candidate.Choice.Right==half.Choice.Right)opens.Add(candidate.Opening);
      var cells=SideRoadCutGeometry.Cells(opens);var offset=part.m_Offset;offset.x-=half.Origin+half.Width*.5f;var sign=new float2((part.m_SectionFlags&NetSectionFlags.Invert)!=0?1:-1,(part.m_SectionFlags&NetSectionFlags.FlipMesh)!=0?1:-1);if((part.m_SectionFlags&NetSectionFlags.HalfLength)!=0){sign.y*=2;offset.z+=part.m_Size.z*.5f;}
      var h=half;Func<float3,float3> deform=p=>PavingMeshGeometry.Deform(p,offset,sign,part.m_Size.z,h.Width,h.Segment.m_Left,h.Segment.m_Right,h.Segment.m_Left,h.Segment.m_Right,true,h.Sync);
      var result=new PreparedCutPiece();foreach(var step in BuildCutPieceSteps(part,h.Width,default,cells,result,deform)){yield return step;if(!NodeCutInputsValid(targets,inputRevision))yield break;}
      preparedVertices+=result.Vertices.Count;if(preparedVertices>65536||prepared.Count>=16){TestTrace.Event("NODE_SIDE_ROAD_LIMIT","node="+node+" vertices="+preparedVertices);Status="노드 샛길 메시 처리 한도 초과 / Node entrance geometry limit exceeded";yield break;}
      prepared.Add((slot,result));
     }
     if(prepared.Count==0)yield break;
     if(!NodeCutInputsValid(targets,inputRevision))yield break;
     builds.Add((binding,parts,prepared));yield return 0;
    }
    if(nodeSideRoadCuts.ContainsKey(node)||!NodeCutInputsValid(targets,inputRevision))yield break;
    foreach(var t in targets)if(!t.Secondary){
     if(!NodeOpening(t.Road,t.Choice,out var currentTarget)||currentTarget.Node!=node||currentTarget.Peer?.Road!=t.Peer?.Road||
        !Geometry.SameCurve(currentTarget.Opening.Road.Curve,t.Opening.Road.Curve)||!Geometry.SameCurve(currentTarget.HoverArc.Curve,t.HoverArc.Curve)||
        currentTarget.Opening.Top!=t.Opening.Top||currentTarget.Opening.Bottom!=t.Opening.Bottom)yield break;
    }
    // No yield or save boundary while transient render aliases are unregistered.
    foreach(var build in builds){foreach(var p in build.Prepared){var part=build.Parts[p.Slot];part.m_Piece=MakeCutPiece(p.Data,build.Binding.Cut);build.Parts[p.Slot]=part;}CommitNodeCutMesh(build.Binding.Original,build.Binding.Cut,build.Parts);}
    nodeSideRoadCuts.Add(node,bindings);committed=true;
    foreach(var b in bindings){nodeCutsByRoad.Add(b.Road,node);SetNodeCutBinding(b,false);}
    TestTrace.Event("NODE_SIDE_ROAD_COMMIT","node="+node+" openings="+targets.Count+" bindings="+bindings.Count);
    foreach(var t in targets){if(t.Secondary)continue;if(!Live(node)||!Live(t.Road))yield break;foreach(var step in PaintSideRoadApronSteps(t.Road,record,new List<SideRoadOpening>{t.Opening}))yield return step;}
    foreach(var t in targets){
     if(t.Secondary)continue;var style=JunctionEdgeStyle(t.Road,t.Opening.Point(0,0));
     if(style==EdgeStyle.None||t.Opening.Width<6)continue;
     style=style==EdgeStyle.Original||!S.EdgeLines?EdgeStyle.WhiteSolid:style;
     if(!Live(assets.Get(AssetCatalog.Edge(style))))continue;
     foreach(int end in new[]{-1,1})PaintSideRoadMarkPath(record,style,t.Opening,t.Opening.MarkPath(end),true);
    }
    CutNodeEntranceLines(node);completed=true;Status="노드 샛길 적용 / Node entrance applied";
   }finally{if(!completed){if(committed&&nodeSideRoadCuts.TryGetValue(node,out var current)&&ReferenceEquals(current,bindings)){RestoreNodeEntranceLines(node);ForgetNodeCuts(node,bindings);}foreach(var b in bindings){SetNodeCutBinding(b,true);RetireNativeSideRoadCut(b.Cut);}TestTrace.Event("NODE_SIDE_ROAD_ABORT","node="+node);}}
  }
  bool InsideNodeOpening(Entity node,float3 point,float inward=0){
   if(!nodeSideRoadCuts.TryGetValue(node,out var bindings))return false;
   foreach(var binding in bindings)foreach(var opening in binding.Openings)if(opening.ContainsEntrancePoint(point,inward))return true;
   return false;
  }
  List<SideRoadCutGeometry.Cell> NodeSideRoadCells(Entity node){if(!nodeSideRoadCuts.TryGetValue(node,out var bindings))return null;var cells=new List<SideRoadCutGeometry.Cell>();foreach(var b in bindings)if(b.Cut.Cells!=null)cells.AddRange(b.Cut.Cells);return cells;}
  bool NodeCutInputsValid(List<NodeOpeningTarget> targets,int revision){
   if(revision!=nodeSideRoadRevision||targets.Count==0||!SafeNode(targets[0].Node))return false;
   foreach(var t in targets){
    if(!StyleRoad(t.Road)||!EntityManager.HasComponent<Composition>(t.Road))return false;
    bool start=t.Choice.Start,right=t.Choice.Right;
    var edge=EntityManager.GetComponentData<Edge>(t.Road);
    var cp=EntityManager.GetComponentData<Composition>(t.Road);
    if((start?edge.m_Start:edge.m_End)!=t.Node||(start?cp.m_StartNode:cp.m_EndNode)!=t.Composition||
       !EntityManager.HasComponent<NetCompositionData>(t.Composition)||!EntityManager.HasBuffer<NetCompositionPiece>(t.Composition))return false;
    if(start?!EntityManager.HasComponent<StartNodeGeometry>(t.Road):!EntityManager.HasComponent<EndNodeGeometry>(t.Road))return false;
    var shape=start?EntityManager.GetComponentData<StartNodeGeometry>(t.Road).m_Geometry:EntityManager.GetComponentData<EndNodeGeometry>(t.Road).m_Geometry;
    var data=EntityManager.GetComponentData<NetCompositionData>(t.Composition);
    if(shape.m_MiddleRadius>0||!SameSegment(right?shape.m_Right:shape.m_Left,t.Segment)||
       !math.all((right?shape.m_SyncVertexTargetsRight:shape.m_SyncVertexTargetsLeft)==t.Sync.Target)||
       !math.all((right?data.m_SyncVertexOffsetsRight:data.m_SyncVertexOffsetsLeft)==t.Sync.Source))return false;
   }
   return true;
  }
 }
}
