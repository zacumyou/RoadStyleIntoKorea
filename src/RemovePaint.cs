using System.Collections.Generic;
using Colossal.Serialization.Entities;
using Game.Common;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea { 
 // Runtime identity of one authored line, independent of its rendered dash pieces.
 struct PaintRemovalGroup:IComponentData {
  public Entity First;public Colossal.Mathematics.Bezier4x3 Curve;
 }
 public struct RemovedPaintChoice:IBufferElementData,ISerializable {
  public Entity Prefab;public float3 Position;
  public void Serialize<T>(T w) where T:IWriter{w.Write(1);w.Write(Prefab);w.Write(Position);}
  public void Deserialize<T>(T r) where T:IReader{r.Read(out int v);r.Read(out Prefab);r.Read(out Position);if(v!=1||!math.all(math.isfinite(Position)))Prefab=Entity.Null;}
 }
 public partial class StyleSystem {
  readonly HashSet<Entity> removedPaint=new HashSet<Entity>();
  void GroupPaintRemoval(Record record,int first,Colossal.Mathematics.Bezier4x3 curve){
   if(record.Paint.Count-first<2)return;
   var group=new PaintRemovalGroup{First=record.Paint[first],Curve=curve};
   for(int i=first;i<record.Paint.Count;i++)EntityManager.AddComponentData(record.Paint[i],group);
  }
  float3 RemovalPosition(Entity owner,float3 world){
   if(EntityManager.HasComponent<Curve>(owner)){
    var arc=new Geometry.Arc(CurveOf(owner));float t=arc.Nearest(world);var p=Geometry.Position(arc.Curve,t);return new float3(t,math.dot(world-p,Geometry.Left(Geometry.Tangent(arc.Curve,t))),world.y-p.y);
   }
   return EntityManager.HasComponent<Node>(owner)?world-EntityManager.GetComponentData<Node>(owner).m_Position:world;
  }
  bool RemovalMatch(Entity owner,float3 a,float3 b)=>RemovalPolicy.Match(EntityManager.HasComponent<Curve>(owner),a,b);
  void ApplyPaintRemoval(Entity owner,Entity paint){
   if(!EntityManager.HasBuffer<RemovedPaintChoice>(owner))return;
   var p=EntityManager.HasComponent<Curve>(paint)?Geometry.Position(CurveOf(paint),.5f):EntityManager.GetComponentData<Game.Objects.Transform>(paint).m_Position;
   var local=RemovalPosition(owner,p);var prefab=Prefab(paint);
   foreach(var choice in EntityManager.GetBuffer<RemovedPaintChoice>(owner,true))if(choice.Prefab==prefab&&RemovalMatch(owner,choice.Position,local)){
    removedPaint.Add(paint);ProtectHidden(paint);EntityManager.AddComponent<Game.Tools.Hidden>(paint);DirtyBatch(paint);break;
   }
  }
  internal void EnforceAllVisibility(){using(TestTrace.Measure("RemovePaint.EnforceAllVisibility")){if(saving||!ready)return;EnforceVisibility();EnforceRemovedPaint();CheckPaintRegistration();}} void EnforceRemovedPaint(){foreach(var e in removedPaint)if(Live(e)&&!EntityManager.HasComponent<Game.Tools.Hidden>(e)){EntityManager.CompleteAllTrackedJobs();EntityManager.AddComponent<Game.Tools.Hidden>(e);DirtyBatch(e);}}
  internal bool RemovePaintTool(Entity target,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer draw,bool apply,bool reset){
   var owners=new HashSet<Entity>{target};
   if(IsRoad(target)){var edge=EntityManager.GetComponentData<Edge>(target);owners.Add(edge.m_Start);owners.Add(edge.m_End);}
   else if(SafeNode(target))foreach(var e in EntityManager.GetBuffer<ConnectedEdge>(target,true))owners.Add(e.m_Edge);
   Entity picked=Entity.Null,owner=Entity.Null;float best=float.MaxValue;Colossal.Mathematics.Bezier4x3 preview=default;float width=0;
   var visitedGroups=new HashSet<Entity>();
   foreach(var o in owners)foreach(var map in new[]{records,approachRecords,approachStopRecords,manualRecords,guideRecords})if(map.TryGetValue(o,out var record))foreach(var e in record.Paint){
    if(!Live(e)||(!reset&&removedPaint.Contains(e))||reset&&!removedPaint.Contains(e))continue;
    if(EntityManager.HasComponent<PaintRemovalGroup>(e)&&!visitedGroups.Add(EntityManager.GetComponentData<PaintRemovalGroup>(e).First))continue;
    var prefab=Prefab(e);var name=assets.Name(prefab);
    if(name.Contains("Gutter")||name.Contains("BrickPed"))continue;
    float d;float3 p;Colossal.Mathematics.Bezier4x3 curve;float w;
    if(EntityManager.HasComponent<Curve>(e)){
     curve=EntityManager.HasComponent<PaintRemovalGroup>(e)?EntityManager.GetComponentData<PaintRemovalGroup>(e).Curve:CurveOf(e);var arc=new Geometry.Arc(curve);p=Geometry.Position(CurveOf(e),.5f);var nearest=Geometry.Position(curve,arc.Nearest(hit));w=EntityManager.HasComponent<Game.Prefabs.NetLaneData>(prefab)?EntityManager.GetComponentData<Game.Prefabs.NetLaneData>(prefab).m_Width:.3f;
     d=math.distance(nearest.xz,hit.xz);if(d>math.max(.25f,w*.5f)||math.abs(nearest.y-hit.y)>1.5f)continue;
    }else if(EntityManager.HasComponent<Game.Objects.Transform>(e)){
     var tr=EntityManager.GetComponentData<Game.Objects.Transform>(e);p=tr.m_Position;var f=math.mul(tr.m_Rotation,new float3(0,0,1));var delta=hit-p;float half=DecalHalfLength(prefab,2f);w=2.3f;
     if(math.abs(delta.y)>1.5f||math.abs(math.dot(delta,f))>half+.25f||math.abs(math.dot(delta,Geometry.Left(f)))>w*.5f)continue;
     d=math.length(delta.xz)*.1f;curve=Geometry.Line(p-f*half,p+f*half);
    }else continue;
    if(d>=best)continue;best=d;picked=e;owner=o;preview=curve;width=w;
   }
   EdgeBundle selectedBundle=null;BundleLine selectedLine=null;
   foreach(var o in owners)if(records.TryGetValue(o,out var bundled))foreach(var bundle in new[]{bundled.EdgeBundle,bundled.JoinBundle})if(bundle!=null)foreach(var line in bundle.Lines){
    bool removed=BundleRemoved(o,line);if(reset!=removed)continue;var arc=new Geometry.Arc(line.Curve);var near=Geometry.Position(line.Curve,arc.Nearest(hit));float distance=math.distance(near.xz,hit.xz);
    if(distance>=best||distance>math.max(.25f,line.Width*.5f)||math.abs(near.y-hit.y)>1.5f)continue;
    best=distance;selectedBundle=bundle;selectedLine=line;
   }
   if(selectedBundle!=null){draw.DrawCurve(reset?new UnityEngine.Color(.2f,.7f,1,.65f):new UnityEngine.Color(1,.25f,.3f,.65f),selectedLine.Curve,math.max(.2f,selectedLine.Width));if((apply||reset)&&S.Enabled)CommitBundleRemoval(selectedBundle,selectedLine,reset);return true;}
   if(picked==Entity.Null)return false;
   draw.DrawCurve(reset?new UnityEngine.Color(.2f,.7f,1,.65f):new UnityEngine.Color(1,.25f,.3f,.65f),preview,math.max(.2f,width));
   if((apply||reset)&&S.Enabled){var selectedOwner=owner;var selected=new HashSet<Entity>{picked};
    if(EntityManager.HasComponent<PaintRemovalGroup>(picked)){
     var group=EntityManager.GetComponentData<PaintRemovalGroup>(picked).First;
     foreach(var map in new[]{records,approachRecords,approachStopRecords,manualRecords,guideRecords})if(map.TryGetValue(owner,out var record))foreach(var e in record.Paint)
      if(Live(e)&&EntityManager.HasComponent<PaintRemovalGroup>(e)&&EntityManager.GetComponentData<PaintRemovalGroup>(e).First==group)selected.Add(e);
    }
    localStyleCommands.Enqueue(()=>{
     if(!Live(selectedOwner))return;
     if(!EntityManager.HasBuffer<RemovedPaintChoice>(selectedOwner))EntityManager.AddBuffer<RemovedPaintChoice>(selectedOwner);
     foreach(var entity in selected){
     if(!Live(entity))continue;
     var prefab=Prefab(entity);var position=RemovalPosition(selectedOwner,EntityManager.HasComponent<Curve>(entity)?Geometry.Position(CurveOf(entity),.5f):EntityManager.GetComponentData<Game.Objects.Transform>(entity).m_Position);
     // Reacquire after each Hidden structural change; retain the v1 save format.
     var choices=EntityManager.GetBuffer<RemovedPaintChoice>(selectedOwner);int index=-1;for(int i=0;i<choices.Length;i++)if(choices[i].Prefab==prefab&&RemovalMatch(selectedOwner,choices[i].Position,position)){index=i;break;}
     if(reset){if(index>=0)choices.RemoveAt(index);removedPaint.Remove(entity);if(Live(entity)){UnprotectHidden(entity);EntityManager.RemoveComponent<Game.Tools.Hidden>(entity);DirtyBatch(entity);}}
     else{if(index<0)choices.Add(new RemovedPaintChoice{Prefab=prefab,Position=position});if(Live(entity)){removedPaint.Add(entity);ProtectHidden(entity);EntityManager.AddComponent<Game.Tools.Hidden>(entity);DirtyBatch(entity);}}
     }
     Status=reset?"개별 표시 복원 / Marking restored":"하나씩 표시 제거 / Marking removed";
    });targetedActive=true;
   }
   return true;
  }
 }
}

