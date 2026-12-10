using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  internal sealed class SolidDividerPath {
   internal Entity Road;
   internal float Offset;
   internal bool Reverse;
   internal readonly List<DividerTarget> Edges=new List<DividerTarget>();
   internal readonly List<DividerTarget> Joins=new List<DividerTarget>();
  }

  readonly Dictionary<Entity,List<SolidDividerPath>> solidDividerPreview=new Dictionary<Entity,List<SolidDividerPath>>();
  int solidDividerRevision=-1;
  static bool OrdinarySolidDivider(DividerTarget target)=>target.Default==0&&!target.MergeTransition;
  static bool MatchesSolidPath(SolidDividerPath path,DividerTarget target)=>
   SolidDividerGeometry.SameLine(path.Offset,path.Reverse,target.Offset,target.Reverse);

  List<SolidDividerPath> GroupSolidDividerPaths(Entity road,List<DividerTarget> targets){
   var paths=new List<SolidDividerPath>();
   foreach(var target in targets){
    if(target.Node!=Entity.Null||!OrdinarySolidDivider(target)||
       EntityManager.HasComponent<IndividuallyRemovedPaint>(target.Lane)||
       DividerOverride(road,target,out int style)&&style!=0&&style!=DividerStylePolicy.WhiteSolid)continue;
    var path=paths.Find(p=>MatchesSolidPath(p,target));
    if(path==null){
     path=new SolidDividerPath{Road=road,Offset=target.Offset,Reverse=target.Reverse};
     paths.Add(path);
    }
    path.Edges.Add(target);
   }
   foreach(var target in targets){
    if(target.Node==Entity.Null||!OrdinarySolidDivider(target)||
       EntityManager.HasComponent<IndividuallyRemovedPaint>(target.Lane))continue;
    var path=paths.Find(p=>MatchesSolidPath(p,target));
    if(path!=null)path.Joins.Add(target);
   }
   return paths;
  }

  bool SolidDividerRoad(Entity road)=>IsRoad(road)&&EntityManager.HasComponent<Curve>(road)&&!StyleBlocked(road);
  List<SolidDividerPath> ReadSolidDividerPaths(Entity road){
   var lanes=Lanes(road);
   return GroupSolidDividerPaths(road,DividerTargets(road,lanes,RoadDrives(road,lanes)));
  }

  List<SolidDividerPath> PreviewSolidDividerPaths(Entity road){
   if(solidDividerRevision!=toolRevision||solidDividerPreview.Count>=32){
    solidDividerPreview.Clear();solidDividerRevision=toolRevision;
   }
   if(!solidDividerPreview.TryGetValue(road,out var paths))solidDividerPreview[road]=paths=ReadSolidDividerPaths(road);
   return paths;
  }

  internal bool CanEditSolidDividers()=>S!=null&&S.Enabled&&!restoring&&!defaultsReplacing&&CachedAssetsReady();
  internal SolidDividerPath PickSolidDivider(Entity road,float3 hit){
   if(!SolidDividerRoad(road))return null;
   SolidDividerPath picked=null;float best=4;
   foreach(var path in PreviewSolidDividerPaths(road)){
    float distance=SolidDividerDistance(path,hit);
    if(distance<best){best=distance;picked=path;}
   }
   return picked;
  }

  internal float SolidDividerDistance(SolidDividerPath path,float3 hit){
   float best=float.PositiveInfinity;
   foreach(var target in path.Edges){
    if(!target.Arc.MayBeNear(hit,2.6f,1.2f))continue;
    var point=Geometry.Position(target.Curve,target.Arc.Nearest(hit));
    if(math.abs(point.y-hit.y)<=1.2f)best=math.min(best,math.distancesq(point.xz,hit.xz));
   }
   return best;
  }

  internal void DrawSolidDivider(SolidDividerPath path,Game.Rendering.OverlayRenderSystem.Buffer draw,Color color){
   foreach(var t in path.Edges)draw.DrawCurve(color,t.Curve,.28f);
  }

  internal Entity SolidDividerNeighbour(Entity road,bool start,Entity except,out Entity node){
   node=Entity.Null;
   if(!SolidDividerRoad(road))return Entity.Null;
   var ends=EntityManager.GetComponentData<Edge>(road);
   node=start?ends.m_Start:ends.m_End;
   if(!SafeNode(node)||RoundaboutNode(node)||NeighbourAt(node,road,out var other)!=2||
      other==road||other==except||!SolidDividerRoad(other))return Entity.Null;
   return other;
  }

  SolidDividerGeometry.End SolidDividerEnd(SolidDividerPath path,Entity node){
   var position=EntityManager.GetComponentData<Node>(node).m_Position;
   // The native edge can contain multiple fragments of one divider.
   SolidDividerGeometry.End closest=default;float distance=float.PositiveInfinity;
   foreach(var target in path.Edges)for(int i=0;i<2;i++){
    var end=new SolidDividerGeometry.End(target.Curve,i!=0);
    float d=math.distancesq(end.Point,position);
    if(d<distance){distance=d;closest=end;}
   }
   return closest;
  }

  bool SolidDividerLink(SolidDividerPath from,SolidDividerPath to,Entity node,out DividerTarget bridge){
   bridge=null;
   var first=SolidDividerEnd(from,node);var last=SolidDividerEnd(to,node);
   foreach(var join in from.Joins){
    if(join.Node!=node||!to.Joins.Exists(other=>other.Lane==join.Lane)||
       !SolidDividerGeometry.Joins(first,last,join.Curve))continue;
    if(bridge!=null&&!SameCenterPath(bridge.Curve,join.Curve))return false;
    bridge=join;
   }
   return bridge!=null||SolidDividerGeometry.Touches(first,last);
  }

  SolidDividerPath FindSolidDividerLink(SolidDividerPath from,List<SolidDividerPath> candidates,Entity node,out DividerTarget bridge){
   SolidDividerPath found=null;bridge=null;
   foreach(var next in candidates){
    if(!SolidDividerLink(from,next,node,out var join))continue;
    if(found!=null){bridge=null;return null;}
    found=next;bridge=join;
   }
   return found;
  }

  bool SolidDividerJointClear(Entity node,SolidDividerPath from,SolidDividerPath to,DividerTarget bridge){
   var crossings=NearbyCrossings(node);
   if(bridge==null&&crossings.Count>0){
    var end=SolidDividerEnd(from,node).Point;
    foreach(var crossing in crossings){
     var arc=CrossingArc(crossing);var p=Geometry.Position(arc.Curve,arc.Nearest(end));
     if(math.abs(end.y-p.y)<=2&&math.distance(end.xz,p.xz)<CrossingWidth(crossing)*.5f+.35f)return false;
    }
   }
   var roads=new List<Entity>{from.Road,to.Road};var lanes=Lanes(node);
   var traffic=JunctionTraffic(node,lanes,roads,false,throughSeam:ContinuousCenterSeam(node,roads,lanes),nodeOnly:true);
   if(bridge==null)return traffic.Clear(SolidDividerEnd(from,node).Point,.08f,.12f);
   foreach(var clear in ClearPaint(bridge.Curve,crossings,.35f)){
    if(!Geometry.SameCurve(bridge.Curve,clear))continue;
    foreach(var kept in traffic.ClipNativeEdge(clear,.08f))
     if(Geometry.SameCurve(bridge.Curve,kept))return true;
   }
   return false;
  }

  internal SolidDividerPath ContinueSolidDivider(SolidDividerPath from,Entity road,Entity node){
   var next=FindSolidDividerLink(from,PreviewSolidDividerPaths(road),node,out var bridge);
   if(next==null)return null;
   var back=FindSolidDividerLink(next,PreviewSolidDividerPaths(from.Road),node,out _);
   if(back==null||!SolidDividerGeometry.SameLine(back.Offset,back.Reverse,from.Offset,from.Reverse)||
      !SolidDividerJointClear(node,from,next,bridge))return null;
   return next;
  }

  void PaintSolidDivider(Entity road,Record record,DividerTarget target){
   int before=record.Paint.Count;
   PaintDivider(road,record,assets.Get(DividerStylePolicy.Assets[DividerStylePolicy.WhiteSolid]),target.Curve);
   if(record.Paint.Count>before)Hide(target.Lane,record);
  }

  bool HasSolidDivider(SolidDividerPath path)=>DividerOverride(path.Road,path.Edges[0],out int style)&&style==DividerStylePolicy.WhiteSolid;
  bool HasAnySolidDivider(Entity road){
   if(!EntityManager.HasBuffer<ManualDecalChoice>(road))return false;
   foreach(var choice in EntityManager.GetBuffer<ManualDecalChoice>(road,true))
    if(choice.Kind==7&&choice.Symbol==DividerStylePolicy.WhiteSolid)return true;
   return false;
  }

  void PaintSolidDividerJoins(Entity road,Record record,List<DividerTarget> targets){
   if(!HasAnySolidDivider(road)||!DividerReady(DividerStylePolicy.WhiteSolid))return;
   var own=GroupSolidDividerPaths(road,targets);
   foreach(bool start in new[]{true,false}){
    var otherRoad=SolidDividerNeighbour(road,start,Entity.Null,out var node);
    // Both sides ask for the same solid. One road owns the shared paint.
    if(otherRoad==Entity.Null||road.Index>=otherRoad.Index||!HasAnySolidDivider(otherRoad))continue;
    var other=ReadSolidDividerPaths(otherRoad);
    foreach(var path in own){
     if(!HasSolidDivider(path))continue;
     var next=FindSolidDividerLink(path,other,node,out var bridge);
     if(next==null||bridge==null||!HasSolidDivider(next)||
        FindSolidDividerLink(next,own,node,out _)!=path||!SolidDividerJointClear(node,path,next,bridge))continue;
     PaintSolidDivider(road,record,bridge);
    }
   }
  }

  internal void QueueSolidDividerStroke(IEnumerable<SolidDividerPath> paths,bool reset){
   if(!CanEditSolidDividers())return;
   if(!reset&&!DividerReady(DividerStylePolicy.WhiteSolid)){
    Status="흰색 실선 에셋 없음 / White solid line asset unavailable";return;
   }
   foreach(var path in paths)localStyleCommands.Enqueue(()=>SetSolidDivider(path,reset));
  }

  void SetSolidDivider(SolidDividerPath path,bool reset){
   var road=path.Road;
   if(!S.Enabled||restoring||!SolidDividerRoad(road)||!reset&&!DividerReady(DividerStylePolicy.WhiteSolid))return;
   foreach(var target in path.Edges)
    if(!Live(target.Lane)||!EntityManager.HasComponent<Curve>(target.Lane)||!SameCenterPath(target.Curve,CurveOf(target.Lane)))return;
   if(reset!=HasSolidDivider(path))return;
   if(!EntityManager.HasBuffer<ManualDecalChoice>(road))EntityManager.AddBuffer<ManualDecalChoice>(road);
   var choices=EntityManager.GetBuffer<ManualDecalChoice>(road);
   bool Matches(ManualDecalChoice choice)=>choice.Kind==7&&
    SolidDividerGeometry.SameLine(choice.Offset,choice.Reverse,path.Offset,path.Reverse);
   if(!reset)foreach(var choice in choices)
    if(Matches(choice)&&choice.Symbol!=0)return;
   int removeStyle=reset?DividerStylePolicy.WhiteSolid:0;
   for(int i=choices.Length-1;i>=0;i--)
    if(choices[i].Symbol==removeStyle&&Matches(choices[i]))choices.RemoveAt(i);
   if(!reset)choices.Add(new ManualDecalChoice{Kind=7,Symbol=DividerStylePolicy.WhiteSolid,T=.5f,Offset=path.Offset,Width=1,Reverse=path.Reverse});
   targetedActive=true;MarkUserWork(road);RefreshDividerStyles(road);
   foreach(bool start in new[]{true,false}){
    var other=SolidDividerNeighbour(road,start,Entity.Null,out _);
    if(other!=Entity.Null&&HasAnySolidDivider(other)){MarkUserWork(other);manualDirty.Add(other);}
   }
   TestTrace.Event("SOLID_DIVIDER",$"road={road} offset={path.Offset:F2} reverse={path.Reverse} restore={reset}");
  }
 }
}
