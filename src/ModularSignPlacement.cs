using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  sealed class SignPath {
   internal Geometry.Arc Arc;
   internal bool Center,Outer;
  }
  sealed class SignRoad {
   internal Geometry.Arc Axis;
   internal bool LeftWalk,RightWalk;
   internal List<Drive> Drives;
   internal int Along,Against;
   internal int LaneCount(bool reverse){
    int count=reverse?Against:Along;
    // No-entry faces against traffic on a one-way road.
    return count>0?count:math.max(Along,Against);
   }
   internal readonly List<SignPath> Paths=new List<SignPath>();
   internal void Add(Bezier4x3 curve,bool center,bool outer=false){
    var arc=new Geometry.Arc(curve);
    if(arc.Length>.05f)Paths.Add(new SignPath{Arc=arc,Center=center,Outer=outer});
   }
   internal bool ClearOfTraffic(float3 point,bool center){
    foreach(var drive in Drives){
     drive.Arc.Nearest(point,out var lane,out _);
     // A painted centreline can touch both driving envelopes.
     float minimum=drive.Width*.5f+(center?-.24f:.05f);
     if(math.distance(point.xz,lane.xz)<minimum)return false;
    }
    return true;
   }
   internal bool Snap(float3 hit,out float3 point){
    point=default;float best=9;
    foreach(var path in Paths){
     var arc=path.Arc;
     if(!arc.MayBeNear(hit,3,2))continue;
     var p=Geometry.Position(arc.Curve,arc.Nearest(hit));
     float score=math.distancesq(hit.xz,p.xz);
     if(score>=best||math.abs(p.y-hit.y)>2||!ClearOfTraffic(p,path.Center))continue;
     best=score;point=p;
    }
    return best<9;
   }
   internal ManualDecalChoice At(float3 point,bool reverse,int spec){
    float t=Axis.Nearest(point);
    var origin=Geometry.Position(Axis.Curve,t);
    var tangent=Geometry.Tangent(Axis.Curve,t);
    var normal=Geometry.Left(tangent);
    float along=t==0||t==1?math.dot(point-origin,math.normalizesafe(new float3(tangent.x,0,tangent.z))):0;
    return new ManualDecalChoice{Kind=ManualDecalChoice.Modular,T=t,Offset=math.dot(point-origin,normal),
     Height=point.y-origin.y,SignAlong=along,Reverse=reverse,Width=1,Symbol=ModularSignSpec.Normalize(spec)};
   }
  }
  SignRoad BuildSignRoad(Entity road,EdgeGeometry shape,bool rimOnly=false){
   var lanes=Lanes(road);
   var result=new SignRoad{Axis=new Geometry.Arc(CurveOf(road)),Drives=RoadDrives(road,lanes,true)};
   // RoadDrives already filters non-motor/master/side lanes and joins split paths.
   // Count once per layout, including rim-only Road Builder decks.
   var axisDirection=Geometry.Tangent(result.Axis.Curve,.5f);
   foreach(var drive in result.Drives){
    bool both=(EntityManager.GetComponentData<Game.Net.CarLane>(drive.Entity).m_Flags&CarLaneFlags.Twoway)!=0;
    bool reverse=math.dot(drive.Arc.Direction(drive.Arc.Length*.5f),axisDirection)<0;
    if(both||!reverse)result.Along++;
    if(both||reverse)result.Against++;
   }
   if(rimOnly||!EntityManager.HasComponent<Composition>(road))return result;
   var cp=EntityManager.GetComponentData<Composition>(road).m_Edge;
   if(!EntityManager.HasComponent<NetCompositionData>(cp))return result;
   var data=EntityManager.GetComponentData<NetCompositionData>(cp);
   if(data.m_Width<1)return result;
   void At(float offset,float height,bool center,bool outer=false){
    float fraction=.5f+offset/data.m_Width;
    if(fraction<0||fraction>1)return;
    result.Add(Between(shape.m_Start.m_Left,shape.m_Start.m_Right,fraction,height),center,outer);
    result.Add(Between(shape.m_End.m_Left,shape.m_End.m_Right,fraction,height),center,outer);
   }
   var regions=PavingRegions(road);
   for(int side=-1;side<=1;side+=2){
    bool hasWalk=false;
    foreach(var r in regions)if(r.Kind==1&&(r.Min+r.Max)*side>0)hasWalk=true;
    if(side>0)result.RightWalk=hasWalk;else result.LeftWalk=hasWalk;
    bool added=false;
    foreach(var r in regions){
     if((r.Min+r.Max)*side<=0||!r.Automatic||r.Kind!=(hasWalk?1:2))continue;
     float inset=math.min(.4f,(r.Max-r.Min)*.5f);
     float inner=side>0?r.Min+inset:r.Max-inset;
     float outer=side>0?r.Max-inset:r.Min+inset;
     At(inner,r.Height,false);
     if(math.abs(inner-outer)>.35f)At(outer,r.Height,false,true);
     added=true;
    }
    if(!added&&!hasWalk)At(side*(data.m_Width*.5f-.35f),data.m_SurfaceHeight.min,false);
   }
   if(SingleMedian(road,out float median)){
    float height=data.m_SurfaceHeight.min;
    foreach(var r in regions)if(r.Kind==3&&median>=r.Min&&median<=r.Max)height=r.Height;
    At(median,height,true);
   }else{
    var paths=CenterPaths(road,lanes,EdgeStyle.YellowSolid);
    foreach(var path in paths)result.Add(path.Curve,true);
    // On an asymmetric cross-section the midpoint of the carriageway can be
    // inside a lane. Look for the actual boundary between opposing flows.
    if(EntityManager.HasBuffer<NetCompositionLane>(cp)){
     float left=float.MinValue,right=float.MaxValue;
     foreach(var lane in EntityManager.GetBuffer<NetCompositionLane>(cp,true)){
      if((lane.m_Flags&LaneFlags.Road)==0||
         (lane.m_Flags&(LaneFlags.Master|LaneFlags.Parking|LaneFlags.Virtual|LaneFlags.Secondary))!=0||
         !EntityManager.HasComponent<NetLaneData>(lane.m_Lane)||!MotorLanePrefab(lane.m_Lane))continue;
      float half=EntityManager.GetComponentData<NetLaneData>(lane.m_Lane).m_Width*.5f;
      if((lane.m_Flags&LaneFlags.Invert)!=0)left=math.max(left,lane.m_Position.x+half);
      else right=math.min(right,lane.m_Position.x-half);
     }
     if(left!=float.MinValue&&right!=float.MaxValue&&left<=right+.1f){
      At((left+right)*.5f,data.m_SurfaceHeight.min,true);
      return result;
     }
    }
    if(paths.Count==0)At(0,data.m_SurfaceHeight.min,true);
   }
   return result;
  }
  internal Entity SignNodeRoad(Entity node,float3 hit){
   if(!SafeNode(node)||!EntityManager.HasBuffer<ConnectedEdge>(node))return Entity.Null;
   Entity selected=Entity.Null;float best=float.MaxValue;
   foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true)){
    var road=link.m_Edge;
    if(!IsRoad(road)||!EntityManager.HasComponent<Curve>(road)||!EntityManager.HasComponent<EdgeGeometry>(road)||InvisibleStyleEdge(road))continue;
    var arc=new Geometry.Arc(CurveOf(road));
    float score=math.distancesq(hit,Geometry.Position(arc.Curve,arc.Nearest(hit)));
    if(score<best){best=score;selected=road;}
   }
   return selected;
  }
 }
}
