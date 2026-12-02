using System.Collections.Generic;
using Unity.Entities;using Unity.Mathematics;using Game.Net;using Game.Prefabs;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 List<Entity> RoadBoundaryLanes(Entity owner,List<Entity> source=null){var result=new List<Entity>();foreach(var lane in source??Lanes(owner))if(!EntityManager.HasComponent<MasterLane>(lane)&&!EntityManager.HasComponent<Game.Net.ParkingLane>(lane)&&EntityManager.HasComponent<Game.Net.CarLane>(lane)&&(EntityManager.GetComponentData<Game.Net.CarLane>(lane).m_Flags&CarLaneFlags.SideConnection)==0&&MotorLanePrefab(Prefab(lane)))result.Add(lane);return result;}
 IEnumerable<OuterRoadAnalysis.Boundary> RoadBoundaries(Entity owner,bool includeOuter=true,bool includeMedian=true){foreach(var b in RoadEdgeAnalysis(owner,RoadBoundaryLanes(owner)).Boundaries)if(b.Interior?includeMedian:includeOuter)yield return b;}
 internal bool RoadBoundarySide(Entity owner,float3 hit,bool fallback){float distance=float.MaxValue;bool result=fallback;foreach(var boundary in RoadBoundaries(owner)){var c=Geometry.Offset(boundary.Curve,(boundary.Left?1:-1)*boundary.Width*.5f);var arc=new Geometry.Arc(c);var p=Geometry.Position(c,arc.Nearest(hit));float d=math.distancesq(p.xz,hit.xz);if(d<distance){distance=d;result=boundary.Left;}}return result;}
 readonly Dictionary<Entity,OuterRoadAnalysis> outerRoadAnalysis=new Dictionary<Entity,OuterRoadAnalysis>();
 OuterRoadAnalysis RoadEdgeAnalysis(Entity owner,List<Entity> lanes){using(TestTrace.Measure("Analysis.OuterRoadSnapshot")){
  var input=new List<OuterRoadAnalysis.Input>(lanes.Count);foreach(var lane in lanes)input.Add(new OuterRoadAnalysis.Input{Index=lane.Index,Version=lane.Version,Curve=CurveOf(lane),Width=Width(lane)});
  var center=CurveOf(owner);var medians=new List<float2>();
  if(EntityManager.HasComponent<Composition>(owner)&&EntityManager.HasComponent<EdgeGeometry>(owner)){
   var cp=EntityManager.GetComponentData<Composition>(owner).m_Edge;
   if(EntityManager.HasBuffer<NetCompositionPiece>(cp)&&EntityManager.HasComponent<NetCompositionData>(cp)){
    var width=EntityManager.GetComponentData<NetCompositionData>(cp).m_Width;var shape=EntityManager.GetComponentData<EdgeGeometry>(owner);var origin=Geometry.Position(center,.5f);var left=Geometry.Left(Geometry.Tangent(center,.5f));
    if(width>.1f)foreach(var part in EntityManager.GetBuffer<NetCompositionPiece>(cp,true)){
     if((part.m_SectionFlags&(NetSectionFlags.Hidden|NetSectionFlags.HiddenSurface|NetSectionFlags.Underground|NetSectionFlags.Overhead))!=0||(part.m_PieceFlags&(NetPieceFlags.Side|NetPieceFlags.Bottom))!=0)continue;
     if((part.m_SectionFlags&NetSectionFlags.Median)==0&&PavingPolicy.Kind(PieceName(part.m_Piece))!=3)continue;
     float a=math.dot(Geometry.Position(Between(shape.m_Start.m_Left,shape.m_Start.m_Right,.5f+(part.m_Offset.x-part.m_Size.x*.5f)/width,0),1)-origin,left);
     float b=math.dot(Geometry.Position(Between(shape.m_Start.m_Left,shape.m_Start.m_Right,.5f+(part.m_Offset.x+part.m_Size.x*.5f)/width,0),1)-origin,left);
     medians.Add(new float2(math.min(a,b),math.max(a,b)));
    }
   }
  }
  if(outerRoadAnalysis.TryGetValue(owner,out var value)&&value.Matches(center,input,medians)){TestTrace.Count("analysis.outerRoadHit");return value;}
  using(TestTrace.Measure("Analysis.OuterRoadBuild"))value=new OuterRoadAnalysis(center,input,medians);
  if(outerRoadAnalysis.Count>=2048&&!outerRoadAnalysis.ContainsKey(owner)){outerRoadAnalysis.Clear();TestTrace.Count("analysis.outerRoadEviction");}
  outerRoadAnalysis[owner]=value;TestTrace.Count("analysis.outerRoadMiss");return value;
 }}
}}

