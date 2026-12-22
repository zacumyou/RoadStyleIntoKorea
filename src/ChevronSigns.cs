using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  internal int ChevronBrush;
  static readonly string[] ChevronAssets = { "", "CSKRReflectiveChevronSignL", "CSKRReflectiveChevronSignR", "CSKRChevronSignV", "", "CSKRLEDChevronSignL", "CSKRLEDChevronSignR", "CSKRLEDChevronSignV" };
  Entity chevronHoverRoad;
  bool chevronCached,chevronRightSide,chevronReversed;
  EdgeGeometry chevronHoverShape;
  Geometry.Route chevronLeft, chevronRight;

  // The same outer edge curves used by the parallel lane tool, including deck elevation.
  static Geometry.Route ChevronRoute(EdgeGeometry shape, bool right){
   var start = right ? shape.m_Start.m_Right : shape.m_Start.m_Left;
   var end = right ? shape.m_End.m_Right : shape.m_End.m_Left;
   if(!ValidChevronCurve(start)||!ValidChevronCurve(end))return null;
   var route = new Geometry.Route(start);
   route.Append(new Geometry.Arc(end));
   return route.Length >= 1 && route.Length <= 2048 ? route : null;
  }
  static bool ValidChevronCurve(Bezier4x3 c) => math.all(math.isfinite(c.a)) && math.all(math.isfinite(c.b)) &&
   math.all(math.isfinite(c.c)) && math.all(math.isfinite(c.d));

  bool ChevronTool(Entity road,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer overlay,bool apply,bool reset){
   if(!EntityManager.HasComponent<EdgeGeometry>(road)||InvisibleStyleEdge(road))return false;
   var shape=EntityManager.GetComponentData<EdgeGeometry>(road);
   if(chevronHoverRoad!=road || !chevronHoverShape.Equals(shape)){
    chevronCached=false;chevronHoverRoad=road;chevronHoverShape=shape;
    chevronLeft=ChevronRoute(shape,false);chevronRight=ChevronRoute(shape,true);
   }
   float Distance(Geometry.Route line){
    if(line==null)return float.MaxValue;
    line.Nearest(hit,out var point,out _);return math.distancesq(point,hit);
   }
   float l=Distance(chevronLeft),r=Distance(chevronRight);
   if(math.min(l,r)>36)return false;
   bool right=r<l;
   var tint=new Color(1,.67f,.16f,.95f);
   overlay.DrawCurve(tint,right?shape.m_Start.m_Right:shape.m_Start.m_Left,.16f);
   overlay.DrawCurve(tint,right?shape.m_End.m_Right:shape.m_End.m_Left,.16f);

   var route=right?chevronRight:chevronLeft;
   float mid=route.Length*.5f;
   var forward=route.Direction(mid);
   var pos=route.At(mid);
   bool reverse=chevronReversed;
   if(!reset&&(!chevronCached||chevronRightSide!=right||apply)){
    float best=float.MaxValue;
    foreach(var drive in RoadDrives(road,Lanes(road))){
     drive.Arc.Nearest(pos,out var point,out var tangent);
     float distance=math.distancesq(point,pos);
     if(distance<best){best=distance;reverse=math.dot(forward,tangent)<0;}
    }
    if(best==float.MaxValue)return false;
    chevronCached=true;chevronRightSide=right;chevronReversed=reverse;
   }
   var choice=new ManualDecalChoice{Kind=ManualDecalChoice.Chevron,Symbol=ChevronBrush,Offset=right?1:-1,Reverse=reverse,T=.5f,Width=1,
    Height=ChevronUp*.1f,Direction=new float3(ChevronSide*.1f,ChevronSnap?2:1,0)};
   var shifts=apply&&!reset&&ChevronSnap?new float[ChevronPolicy.Count(route.Length)]:null;
   if(!reset){
    int count=ChevronPolicy.Count(route.Length);
    for(int i=0;i<count;i++){
     float station=ChevronPolicy.Station(route.Length,count,i);
     var preview=SignStation(road,choice,route.At(station),route.Direction(station)*(reverse?-1:1),out var shift);
     if(shifts!=null)shifts[i]=shift;
     overlay.DrawCircle(tint,preview+new float3(0,.12f,0),.55f);
     if(!apply)continue;
     var asset=assets.Get(ChevronAssets[ChevronStyle(choice,route,station)]);
     if(asset==Entity.Null||!EntityManager.HasComponent<ObjectData>(asset)){Status="Missing chevron sign prop";return false;}
    }
   }
   if(!apply&&!reset)return true;
   localStyleCommands.Enqueue(()=>{
    if(!IsRoad(road))return;
    if(!EntityManager.HasBuffer<ManualDecalChoice>(road)){
     if(reset)return;
     EntityManager.AddBuffer<ManualDecalChoice>(road);
    }
    var choices=EntityManager.GetBuffer<ManualDecalChoice>(road);
    for(int i=choices.Length-1;i>=0;i--)
     if(choices[i].Offset==choice.Offset&&(choices[i].Kind==ManualDecalChoice.Chevron||reset&&choices[i].Kind==ManualDecalChoice.ChevronGap))choices.RemoveAt(i);
    if(!reset)choices.Add(choice);
    StoreChevronShifts(road,choice.Offset,shifts);
    MarkUserWork(road);manualDirty.Add(road);targetedActive=true;
   });
   return true;
  }

  static int ChevronStyle(ManualDecalChoice choice,Geometry.Route route,float station){
   if((choice.Symbol&3)!=0)return choice.Symbol;
   return ChevronPolicy.Resolve(choice.Symbol,route.Direction(station-6),route.Direction(station+6),choice.Reverse);
  }
  void PaintChevrons(Entity road,Record record,ManualDecalChoice choice,List<ManualDecalChoice> choices){
   if(!EntityManager.HasComponent<EdgeGeometry>(road))return;
   var shape=EntityManager.GetComponentData<EdgeGeometry>(road);
   var route=ChevronRoute(shape,choice.Offset>0);
   if(route==null)return;
   var center=CurveOf(road);
   int count=ChevronPolicy.Count(route.Length);
   var shifts=ReadChevronShifts(road,choice,count);
   HashSet<int> gaps=null;
   foreach(var entry in choices)if(entry.Kind==ManualDecalChoice.ChevronGap&&entry.Offset==choice.Offset){
    if(gaps==null)gaps=new HashSet<int>();
    gaps.Add(ChevronPolicy.Slot(entry.T,count));
   }
   for(int i=0;i<count;i++){
    if(gaps!=null&&gaps.Contains(i))continue;
    float station=ChevronPolicy.Station(route.Length,count,i);
    int style=ChevronStyle(choice,route,station);
    var prefab=assets.Get(ChevronAssets[style]);
    if(prefab==Entity.Null||!EntityManager.HasComponent<ObjectData>(prefab))continue;
    var position=route.At(station);
    var travel=route.Direction(station)*(choice.Reverse?-1:1);
    position=ParallelPair.AdjustSign(position,travel,choice.Direction.x,choice.Height);
    if(shifts!=null)position-=Geometry.Left(travel)*shifts[i];
    var inward=(style&3)==3?Geometry.Position(center,station/route.Length)-position:default;
    var rotation=ChevronPolicy.Orientation(travel,inward,(style&3)==3);
    PaintObject(road,record,prefab,new Game.Objects.Transform(position,rotation));
    TagSignPiece(record.Paint[record.Paint.Count-1],road,choice,(i+.5f)/count,count);
   }
  }
 }
}
