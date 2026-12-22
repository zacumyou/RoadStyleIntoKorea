using System.Collections.Generic;
using Game.Net;
using Game.Common;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  internal int ChevronSide,ChevronUp;
  internal bool ChevronSnap=true,ChevronFlush;
  struct Wall {internal Entity Lane;internal Geometry.Arc Arc;internal float Half;}
  readonly Dictionary<Entity,List<Wall>> walls=new Dictionary<Entity,List<Wall>>();
  bool wallIndexReady;
  Entity indexedRoad;
  Geometry.Arc chevronCenter;
  internal void InvalidateChevronWalls(){
   wallIndexReady=false;chevronCenter=null;
  }
  void IndexWalls(){
   if(wallIndexReady)return;
   walls.Clear();
   using(var query=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ParallelSourceRoad>(),ComponentType.ReadOnly<ParallelLaneMember>(),ComponentType.ReadOnly<Curve>(),ComponentType.ReadOnly<EditorContainer>()))
   using(var lanes=query.ToEntityArray(Allocator.Temp)){
    foreach(var e in lanes){
     if(!Live(e)||EntityManager.HasComponent<Owner>(e))continue;
     var road=EntityManager.GetComponentData<ParallelSourceRoad>(e).Road;
     var prefab=EntityManager.GetComponentData<EditorContainer>(e).m_Prefab;
     if(!IsRoad(road)||!Live(prefab)||!EdgeStyleTool.ParallelBounds(EntityManager,prefab,out var bounds))continue;
     float half=math.max(math.abs(bounds.min.x),math.abs(bounds.max.x));
     if(bounds.max.y<.9f||half>3||!math.isfinite(half))continue;
     if(!walls.TryGetValue(road,out var group))walls.Add(road,group=new List<Wall>());
     group.Add(new Wall{Lane=e,Arc=new Geometry.Arc(CurveOf(e)),Half=half});
    }
   }
   wallIndexReady=true;
  }
  float3 SignStation(Entity road,ManualDecalChoice choice,float3 rim,float3 travel,out float shift){
   var pos=rim;
   if(ChevronSnap){
    IndexWalls();
    if(walls.TryGetValue(road,out var group)){

     var center=CurveOf(road);
     if(chevronCenter==null||road!=indexedRoad||!Geometry.SameCurve(chevronCenter.Curve,center)){indexedRoad=road;chevronCenter=new Geometry.Arc(center);}
     var arc=chevronCenter;
     var inward=Geometry.Position(center,arc.Nearest(rim))-rim;

     float best=float.MaxValue;
     foreach(var wall in group){
      if(!Live(wall.Lane))continue;
      var c=wall.Arc.Curve;float t=wall.Arc.Nearest(rim);
      if(ParallelPair.SnapSign(rim,inward,Geometry.Position(c,t),Geometry.Tangent(c,t),wall.Half,out var q,ChevronFlush)&&
         math.distancesq(q,rim)<best){best=math.distancesq(q,rim);pos=q;}
     }
    }
   }
   shift=math.dot(rim-pos,Geometry.Left(travel));
   return ParallelPair.AdjustSign(rim,travel,choice.Direction.x,choice.Height)-Geometry.Left(travel)*shift;
  }
 }
}
