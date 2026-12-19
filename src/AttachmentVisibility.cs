using System.Collections.Generic;
using Game.Common;
using Unity.Entities;
using Unity.Collections;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  // Keys include the ECS version. Never alter a whole road, all lamps, or a shared prefab.
  readonly Dictionary<Entity,Entity> socketRoads=new Dictionary<Entity,Entity>();
  readonly Dictionary<Entity,(Entity Prefab,int Remaining)> looseRegistration=new Dictionary<Entity,(Entity,int)>();
  readonly WorkQueue<Entity> looseRecheck=new WorkQueue<Entity>();
  EntityQuery changedOverrides;

  void WatchSocket(Entity road,Record record,Entity piece){
   int i=record.Sockets.Count-1;
   var anchor=record.Sockets[i];
   if(anchor.Host==Entity.Null||removedPaint.Contains(piece))return;
   anchor.Piece=piece;
   record.Sockets[i]=anchor;
   socketRoads[anchor.Host]=road;
   if(EntityManager.HasComponent<Overridden>(anchor.Host))QueuePaintRegistration(anchor.Host);
  }

  void ReleaseSockets(Entity road,Record record){
   if(record.Sockets==null)return;
   foreach(var anchor in record.Sockets)
    if(socketRoads.TryGetValue(anchor.Host,out var owner)&&owner==road)socketRoads.Remove(anchor.Host);
  }

  void IndexRetainedSockets(Entity road,Record record){
   foreach(var a in record.Sockets)if(a.Host!=Entity.Null&&a.Piece!=Entity.Null)socketRoads[a.Host]=road;
  }

  bool RestorePole(Entity host){
   if(!Live(host)||EntityManager.HasComponent<Game.Tools.Hidden>(host)||
      !EntityManager.HasComponent<Overridden>(host)||!ActiveSocket(host))return false;
   EntityManager.RemoveComponent<Overridden>(host);
   return true;
  }

  bool ActiveSocket(Entity host){
   if(!socketRoads.TryGetValue(host,out var road))return false;
   if(IsRoad(road)&&manualRecords.TryGetValue(road,out var record)&&record.Sockets!=null){
    foreach(var anchor in record.Sockets)
     if(anchor.Host==host&&anchor.Piece!=Entity.Null&&Live(anchor.Piece)&&
        EntityManager.HasComponent<SignPiece>(anchor.Piece)&&EntityManager.GetComponentData<SignPiece>(anchor.Piece).Owner==road&&!removedPaint.Contains(anchor.Piece)&&
        SocketPosition(host,out var p)&&Unity.Mathematics.math.distancesq(p,anchor.Position)<.0001f)return true;
   }
   return false;
  }

  // Free signs are vanilla props. Retain references only across the initial native
  // registration passes, never through a move, load, edit or bulldozer operation.
  void RegisterLoose(Entity e,Entity prefab){
   looseRegistration[e]=(prefab,4);
   QueuePaintRegistration(e);
  }
  bool CheckLoose(Entity e){
   if(!looseRegistration.TryGetValue(e,out var work))return false;
   if(!Live(e)||Prefab(e)!=work.Prefab||EntityManager.HasComponent<Game.Tools.Hidden>(e)||
      EntityManager.HasComponent<Owner>(e)){
    looseRegistration.Remove(e);return false;
   }
   if(work.Remaining<=1)looseRegistration.Remove(e);
   else{
    looseRegistration[e]=(work.Prefab,work.Remaining-1);
    looseRecheck.Enqueue(e);
   }
   return true;
  }
  void QueueAttachmentChecks(){
   while(looseRecheck.Count!=0)QueuePaintRegistration(looseRecheck.Dequeue());
   if(socketRoads.Count==0||changedOverrides.IsEmptyIgnoreFilter)return;
   using(var changes=changedOverrides.ToEntityArray(Allocator.Temp))
    foreach(var e in changes)if(socketRoads.ContainsKey(e))QueuePaintRegistration(e);
  }
 }
}
