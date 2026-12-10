using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  sealed class DetailEnd {internal Entity Road;internal int Kind;internal float3 Point,Tangent;internal PavingRegion Region;internal float Offset;}
  void QueueDetailJoins(Entity owner){
   if(!Live(owner))return;
   if(EntityManager.HasComponent<Node>(owner)){manualDirty.Add(owner);return;}
   if(EntityManager.HasComponent<Edge>(owner)){var edge=EntityManager.GetComponentData<Edge>(owner);if(DerivedEndpointAllowed(edge.m_Start,owner))manualDirty.Add(edge.m_Start);if(DerivedEndpointAllowed(edge.m_End,owner))manualDirty.Add(edge.m_End);}
  }
  List<DetailEnd> DetailEnds(Entity road,Entity node,DetailPreview preview=null){
   var result=new List<DetailEnd>();if(!EntityManager.HasComponent<EdgeGeometry>(road))return result;
   bool replace=preview!=null&&road==preview.Road;
   var choices=new List<ManualDecalChoice>();
   if(EntityManager.HasBuffer<ManualDecalChoice>(road))foreach(var saved in EntityManager.GetBuffer<ManualDecalChoice>(road,true)){
    if(saved.Kind!=9&&saved.Kind!=10||preview!=null&&saved.Kind!=preview.Choice.Kind)continue;
    if(!replace||!DetailReplaced(saved,preview.Region,preview.Choice.Kind))choices.Add(saved);
   }
   if(replace)choices.Add(preview.Choice);
   if(choices.Count==0)return result;
   var edge=EntityManager.GetComponentData<Edge>(road);bool start=edge.m_Start==node;
   var geometry=EntityManager.GetComponentData<EdgeGeometry>(road);var section=start?geometry.m_Start:geometry.m_End;float t=start?0:1;
   List<PavingRegion> regions=null;
   foreach(var choice in choices){
    if(choice.Kind!=9&&choice.Kind!=10)continue;
    if(regions==null)regions=PavingRegions(road);
    var region=regions.Find(r=>ResolveDetailOffset(road,r,choice,out _));if(region==null||!ResolveDetailOffset(road,region,choice,out float offset))continue;
    var curve=Between(section.m_Left,section.m_Right,.5f+offset/region.RoadWidth,DetailSurfaceHeight(road,region)+.015f);
    var end=new DetailEnd{Road=road,Region=region,Offset=offset,Kind=choice.Kind,Point=Geometry.Position(curve,t),Tangent=Geometry.Tangent(curve,t)*(start?-1:1)};result.Add(end);
    if(replace&&DetailReplaced(choice,preview.Region,preview.Choice.Kind))preview.End=end;
   }
   return result;
  }
  static bool DetailHeight(List<SidewalkFootprint> surfaces,float3 point,out float height){
   height=float.MinValue;bool found=false;foreach(var surface in surfaces)if(surface.TryHeight(point,out float y)){height=math.max(height,y);found=true;}return found;
  }
  static bool DetailCovered(List<SidewalkFootprint> surfaces,float3 point){
   foreach(var surface in surfaces)if(surface.TryHeight(point,out _))return true;
   return false;
  }
  bool DetailJoinFits(Entity node,Bezier4x3 curve,int kind,List<SidewalkFootprint> surfaces){
   var arc=new Geometry.Arc(curve);int count=math.clamp((int)math.ceil(arc.Length/.25f),2,256);
   float half=SidewalkDetailWidth(kind)*.5f;
   for(int i=0;i<=count;i++){
    float t=arc.T(arc.Length*i/count);var point=Geometry.Position(curve,t);var across=Geometry.Left(Geometry.Tangent(curve,t));
    int columns=math.max(2,(int)math.ceil(half*2/.2f));
    for(int j=0;j<=columns;j++){var sample=point+across*math.lerp(-half,half,(float)j/columns);if(!DetailCovered(surfaces,sample)&&!InsideNodeOpening(node,sample))return false;}
   }
   return true;
  }
  bool DetailCorner(Entity node,Entity road,PavingRegion r,float offset,out Bezier4x3 curve){
   curve=default;
   if(!EntityManager.HasComponent<Composition>(road))return false;
   var edge=EntityManager.GetComponentData<Edge>(road);bool start=edge.m_Start==node;
   if(start?!EntityManager.HasComponent<StartNodeGeometry>(road):edge.m_End!=node||!EntityManager.HasComponent<EndNodeGeometry>(road))return false;
   var shape=start?EntityManager.GetComponentData<StartNodeGeometry>(road).m_Geometry:EntityManager.GetComponentData<EndNodeGeometry>(road).m_Geometry;
   var cp=EntityManager.GetComponentData<Composition>(road);var id=start?cp.m_StartNode:cp.m_EndNode;
   if(shape.m_MiddleRadius>0||!EntityManager.HasComponent<Game.Prefabs.NetCompositionData>(id))return false;
   var data=EntityManager.GetComponentData<Game.Prefabs.NetCompositionData>(id);
   bool right=(start?-offset:offset)>=0;
   var segment=right?shape.m_Right:shape.m_Left;
   float height=DetailSurfaceHeight(road,r)+.015f;
   var roadShape=EntityManager.GetComponentData<EdgeGeometry>(road);
   var section=start?roadShape.m_Start:roadShape.m_End;
   var seam=Geometry.Position(Between(section.m_Left,section.m_Right,.5f+offset/r.RoadWidth,height),start?0:1);
   if(!NodeSurfaceHoverPolicy.CornerRatio(start,offset,r.RoadWidth,data.m_Width,data.m_MiddleOffset,out float ratio))return false;
   curve=Between(segment.m_Left,segment.m_Right,ratio,height);
   return NodeSurfaceHoverPolicy.AlignCorner(seam,ref curve);
  }
  sealed class DetailPreview {
   internal Entity Road;internal PavingRegion Region;internal ManualDecalChoice Choice;internal int Revision;
   internal DetailEnd End;internal readonly List<Bezier4x3> Curves=new List<Bezier4x3>();
  }
  DetailPreview detailPreview;
  static bool DetailReplaced(ManualDecalChoice saved,PavingRegion region,int kind)=>saved.Kind==kind&&saved.Offset>=region.PaintMin-.05f&&saved.Offset<=region.PaintMax+.05f;
  void PreviewDetailJoins(Entity road,PavingRegion region,ManualDecalChoice choice,Game.Rendering.OverlayRenderSystem.Buffer draw,UnityEngine.Color color){
   var h=detailPreview;
   if(h==null||h.Road!=road||h.Region!=region||h.Revision!=toolRevision||h.Choice.Kind!=choice.Kind||h.Choice.Offset!=choice.Offset){
    h=new DetailPreview{Road=road,Region=region,Choice=choice,Revision=toolRevision};
    var edge=EntityManager.GetComponentData<Edge>(road);
    foreach(var node in new[]{edge.m_Start,edge.m_End}){
     if(!DerivedEndpointAllowed(node,road))continue;
     h.End=null;BuildDetailJoins(node,h);
     if(edge.m_Start==edge.m_End)break;
    }
    detailPreview=h;
   }
   foreach(var part in h.Curves)draw.DrawCurve(color,part,choice.Width);
  }
  void BuildDetailJoins(Entity node,DetailPreview preview=null){using(TestTrace.Measure("SidewalkDetailJoins.BuildDetailJoins")){{
   if(!EntityManager.HasBuffer<ConnectedEdge>(node)||!CachedAssetsReady())return;
   var roads=new List<Entity>();foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(IsRoad(link.m_Edge)&&!roads.Contains(link.m_Edge))roads.Add(link.m_Edge);
   if(roads.Count<2||roads.Count>8)return;
   var ends=new List<DetailEnd>();foreach(var road in roads)ends.AddRange(DetailEnds(road,node,preview));if(ends.Count==0)return;
   var pairs=new List<(DetailEnd A,DetailEnd B,float Distance)>();
   for(int i=0;i<ends.Count;i++)for(int j=i+1;j<ends.Count;j++){
    var a=ends[i];var b=ends[j];float gap=math.distance(a.Point,b.Point);
    if(a.Road==b.Road||a.Kind!=b.Kind||gap<.05f||gap>64||math.abs(a.Point.y-b.Point.y)>1.5f||math.dot(a.Tangent,b.Tangent)>.75f)continue;
    var delta=b.Point-a.Point;
    if(math.dot(delta,a.Tangent)<-.25f||math.dot(-delta,b.Tangent)<-.25f)continue;
    pairs.Add((a,b,gap));
   }
   if(preview!=null&&preview.End==null)return;
   var surfaces=new List<SidewalkFootprint>{EdgeSidewalks(node)};bool overlay=false;
   var owners=new List<Entity>(roads){node};
   foreach(var owner in owners)if(records.TryGetValue(owner,out var paving)&&paving.WalkSurface!=null){surfaces.Add(paving.WalkSurface);overlay=true;}
   pairs.Sort((a,b)=>a.Distance.CompareTo(b.Distance));
   Record record=null;if(preview==null){record=new Record();manualRecords[node]=record;}var used=new HashSet<DetailEnd>();
   foreach(var pair in pairs){
    var a=pair.A;var b=pair.B;if(used.Contains(a)||used.Contains(b))continue;
    Bezier4x3 curve=default;bool fits=false;
    // Try a small bounded set of bend radii; never cross a roadway to force a join.
    foreach(float ratio in new[]{1f/3f,.5f,.2f,.7f}){
     float handle=pair.Distance*ratio;
     curve=new Bezier4x3(a.Point,a.Point+a.Tangent*handle,b.Point+b.Tangent*handle,b.Point);
     if(DetailJoinFits(node,curve,a.Kind,surfaces)){fits=true;break;}
    }
    if(!fits){continue;}
    var prefab=assets.Get(SidewalkDetailAsset(a.Kind));if(!Live(prefab))continue;
    foreach(var part in nodeSideRoadCuts.ContainsKey(node)?Geometry.ClearSlices(curve,p=>!InsideNodeOpening(node,p)):new[]{curve}){
     if(preview!=null){if(a==preview.End||b==preview.End)preview.Curves.Add(part);continue;}
     PaintLane(node,record,prefab,part);if(overlay)PaintSidewalkDetailSurface(node,record,a.Kind,part,surfaces);}
    used.Add(a);used.Add(b);   }
   // A single approach owns its native half of the sidewalk even without a peer.
   foreach(var end in ends){
    if(used.Contains(end)||preview!=null&&end!=preview.End)continue;
    if(!DetailCorner(node,end.Road,end.Region,end.Offset,out var corner))continue;
    var prefab=assets.Get(SidewalkDetailAsset(end.Kind));if(!Live(prefab))continue;
    float half=SidewalkDetailWidth(end.Kind)*.5f;
    var arc=new Geometry.Arc(corner);
    bool Clear(float3 p){
     if(InsideNodeOpening(node,p))return false;
     var normal=Geometry.Left(Geometry.Tangent(corner,arc.Nearest(p)))*half;
     return DetailCovered(surfaces,p)&&DetailCovered(surfaces,p+normal)&&DetailCovered(surfaces,p-normal);
    }
    foreach(var part in Geometry.ClearSlices(corner,Clear)){
     if(preview!=null){preview.Curves.Add(part);continue;}
     PaintLane(node,record,prefab,part);
     if(overlay)PaintSidewalkDetailSurface(node,record,end.Kind,part,surfaces);
    }
   }
  }}}
 }
}
