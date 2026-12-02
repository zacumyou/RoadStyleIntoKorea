using Unity.Entities;
using Unity.Mathematics;
using Game.Net;
using Game.Prefabs;
using CarLane=Game.Net.CarLane;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  void CaptureCornerPavingWarp(Entity edge,PavingRegion region){
   if(!EntityManager.HasComponent<Composition>(edge)||!EntityManager.HasComponent<Edge>(edge))return;
   var cp=EntityManager.GetComponentData<Composition>(edge);var ends=EntityManager.GetComponentData<Edge>(edge);
   foreach(bool start in new[]{true,false}){
    if(start&&!EntityManager.HasComponent<StartNodeGeometry>(edge)||!start&&!EntityManager.HasComponent<EndNodeGeometry>(edge))continue;
    var composition=start?cp.m_StartNode:cp.m_EndNode;if(!EntityManager.HasComponent<NetCompositionData>(composition))continue;
    var data=EntityManager.GetComponentData<NetCompositionData>(composition);
    var shape=start?EntityManager.GetComponentData<StartNodeGeometry>(edge).m_Geometry:EntityManager.GetComponentData<EndNodeGeometry>(edge).m_Geometry;
    if(shape.m_MiddleRadius>0)continue;
    bool right=(region.PaintMin+region.PaintMax)*(start?-1:1)>=0;
    float origin=right?data.m_MiddleOffset:-data.m_Width*.5f,width=right?data.m_Width*.5f-origin:data.m_MiddleOffset-origin;
    var node=start?ends.m_Start:ends.m_End;if(!EntityManager.HasBuffer<ConnectedEdge>(node))continue;
    var warp=CornerPavingWarp(node,edge,region,start,right,data,right?shape.m_Right:shape.m_Left,origin,width,right?shape.m_SyncVertexTargetsRight:shape.m_SyncVertexTargetsLeft);
    captureText.AppendLine($"PAVING_BOUNDARY node={node} section={region.Section} start={start} right={right} mode={(warp==null?"native-fallback":"connected-drive-boundary")} inner={warp?.Inner} outer={warp?.Outer} maxShift={warp?.MaxShift} preventedExpansion={warp?.PreventedExpansion}");
    if(warp!=null)captureText.AppendLine("PAVING_BOUNDARY_TARGETS "+string.Join(",",warp.Targets));
   }
  }
  PavingNodeWarp CornerPavingWarp(Entity node,Entity edge,PavingRegion region,bool start,bool right,NetCompositionData data,Segment segment,float origin,float width,float4 target){
   if(region.Kind!=2||width<=0)return null;
   float lo=region.PaintMin,hi=region.PaintMax,rawLo=region.Min,rawHi=region.Max;
   if(region.Group!=null)foreach(var part in region.Group){lo=math.min(lo,part.PaintMin);hi=math.max(hi,part.PaintMax);rawLo=math.min(rawLo,part.Min);rawHi=math.max(rawHi,part.Max);}
   bool exteriorRight=lo+hi>0;
   if(exteriorRight?math.abs(rawHi-region.RoadWidth*.5f)>.05f:math.abs(rawLo+region.RoadWidth*.5f)>.05f)return null;
   float margin=exteriorRight?lo-rawLo:rawHi-hi;
   if(margin<.05f)return null;
   float min=start?-hi:lo,max=start?-lo:hi;
   float shift=(data.m_Width-region.RoadWidth)*.5f*(right?1:-1);min+=shift;max+=shift;
   float inner=((right?min:max)-origin)/width,outer=((right?max:min)-origin)/width;
   var sync=new NodeSurfaceSync{Enabled=true,Source=right?data.m_SyncVertexOffsetsRight:data.m_SyncVertexOffsetsLeft,Target=target};
   PavingNodeWarp best=null;
   foreach(var lane in Lanes(node)){
    if(!EntityManager.HasComponent<CarLane>(lane)||EntityManager.HasComponent<MasterLane>(lane)||!EntityManager.HasComponent<Lane>(lane))continue;
    var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
    if((flags&CarLaneFlags.RightLimit)==0||(flags&(CarLaneFlags.UTurnLeft|CarLaneFlags.UTurnRight|CarLaneFlags.SideConnection|CarLaneFlags.Forbidden))!=0)continue;
    var link=EntityManager.GetComponentData<Lane>(lane);int a=link.m_StartNode.GetOwnerIndex(),b=link.m_EndNode.GetOwnerIndex();
    if(a==b||(a!=edge.Index&&b!=edge.Index))continue;
    bool connected=false;foreach(var connection in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(connection.m_Edge.Index==(a==edge.Index?b:a))connected=true;
    if(!connected)continue;
    // Curved outer lanes are valid: full cross-section intersections and endpoint
    // agreement below reject unrelated paths without a near-straight angle cutoff.
    var curve=CurveOf(lane);
    var boundary=Geometry.Offset(curve,-(Width(lane)*.5f+margin));
    var candidate=PavingNodeWarp.Create(segment.m_Left,segment.m_Right,sync,inner,outer,boundary);
    if(candidate!=null&&(best==null||candidate.MaxShift<best.MaxShift))best=candidate;
   }
   return best;
  }
 }
}
