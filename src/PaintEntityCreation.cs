using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Rendering;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Collections;
using ObjectTransform=Game.Objects.Transform;

namespace RoadStyleIntoKorea {
    public partial class StyleSystem {
        EntityArchetype laneArchetype,crosswalkLaneArchetype,guideGroupArchetype;
        readonly Dictionary<EntityArchetype,EntityArchetype> decalArchetypes=new Dictionary<EntityArchetype,EntityArchetype>();
        void CreatePaintArchetypes(){
            var laneTypes=new ComponentType[]{typeof(Lane),typeof(Game.Net.SecondaryLane),typeof(Curve),typeof(PrefabRef),typeof(Owner),typeof(LaneGeometry),typeof(CullingInfo),typeof(MeshBatch),typeof(Created),typeof(Updated),typeof(GeneratedPaint)};
            // BatchDataHelpers uses curve flag 0 for native EdgeLane / NodeLane.
            // Explicit zero elevation gives detached road paint the same flag.
            Array.Resize(ref laneTypes,laneTypes.Length+1);
            laneTypes[laneTypes.Length-1]=ComponentType.ReadWrite<NodeLane>();
            crosswalkLaneArchetype=EntityManager.CreateArchetype(laneTypes);
            laneTypes[laneTypes.Length-1]=ComponentType.ReadWrite<Game.Net.Elevation>();
            laneArchetype=EntityManager.CreateArchetype(laneTypes);
            Array.Resize(ref laneTypes,laneTypes.Length+1);
            laneTypes[laneTypes.Length-1]=ComponentType.ReadWrite<PaintRemovalGroup>();
            guideGroupArchetype=EntityManager.CreateArchetype(laneTypes);
        }
        Entity CreatePaintLane(Entity owner,Record r,Entity prefab,Bezier4x3 curve,float length,bool crosswalk,NodeLane originalNode){
            long startCreate=PaintTimestamp();
            var e=EntityManager.CreateEntity(crosswalk?crosswalkLaneArchetype:laneArchetype);long created=PaintTimestamp();r.Paint.Add(e);

            EntityManager.SetComponentData(e,new GeneratedPaint{CreationOwner=owner});
            EntityManager.SetComponentData(e,new Owner(owner));
            EntityManager.SetComponentData(e,new PrefabRef{m_Prefab=prefab});
            EntityManager.SetComponentData(e,new Curve{m_Bezier=curve,m_Length=length});
            if(crosswalk)EntityManager.SetComponentData(e,MarkingPolicy.CrosswalkNode(originalNode));
            CountCreation(startCreate,created,true);TestTrace.Count("paint.createdLane");
            return e;
        }
        // Only complete fresh groups enter here. Publish every ID to the record before initialization
        // so the existing guide failure path can retire the entire allocation.
        void CreateGuideLaneBatch(Entity owner,Record record,Entity prefab,Bezier4x3 source,List<Curve> curves){
            using(var entities=new NativeArray<Entity>(curves.Count,Allocator.Temp)){
                int required=checked(record.Paint.Count+curves.Count);
                if(record.Paint.Capacity<required)record.Paint.Capacity=System.Math.Max(required,record.Paint.Capacity*2);
                long start=PaintTimestamp();
                EntityManager.CreateEntity(guideGroupArchetype,entities);
                long created=PaintTimestamp();
                for(int i=0;i<entities.Length;i++)record.Paint.Add(entities[i]);
                var group=new PaintRemovalGroup{First=entities[0],Curve=source};
                for(int i=0;i<entities.Length;i++){
                    var e=entities[i];

                    EntityManager.SetComponentData(e,new GeneratedPaint{CreationOwner=owner});
                    EntityManager.SetComponentData(e,new Owner(owner));
                    EntityManager.SetComponentData(e,new PrefabRef{m_Prefab=prefab});
                    EntityManager.SetComponentData(e,curves[i]);
                    EntityManager.SetComponentData(e,group);
                }
                CountCreation(start,created,true,count:curves.Count);
                TestTrace.Count("paint.createdLane",curves.Count);
                TestTrace.Count("bundle.bypassedNativeReceiver",curves.Count);
            }
        }
        // Runtime only, on generated objects only. Native object updates can
        // move a decal to terrain height after our placement on a bridge.
        struct RoadDecalAnchor:IComponentData { public ObjectTransform Pose; public bool Retried; }
        void RememberDecal(Entity e,ObjectTransform pose){
            if(EntityManager.HasComponent<RoadDecalAnchor>(e))
                EntityManager.SetComponentData(e,new RoadDecalAnchor{Pose=pose});
        }
        ObjectTransform DecalPose(Entity e){
            var live=EntityManager.GetComponentData<ObjectTransform>(e);
            if(!EntityManager.HasComponent<RoadDecalAnchor>(e))return live;
            var anchor=EntityManager.GetComponentData<RoadDecalAnchor>(e).Pose;
            return math.distancesq(live.m_Position.xz,anchor.m_Position.xz)<.01f&&
                math.abs(live.m_Position.y-anchor.m_Position.y)>.3f?anchor:live;
        }
        void RepairDecalHeight(Entity e){
            if(!EntityManager.HasComponent<RoadDecalAnchor>(e)||!EntityManager.HasComponent<ObjectTransform>(e))return;
            var anchor=EntityManager.GetComponentData<RoadDecalAnchor>(e);
            if(anchor.Retried)return;
            var pose=DecalPose(e);
            if(pose.m_Position.y==EntityManager.GetComponentData<ObjectTransform>(e).m_Position.y)return;
            anchor.Retried=true;EntityManager.SetComponentData(e,anchor);
            EntityManager.SetComponentData(e,pose);ReusedPaintChanged(e);TestTrace.Count("paint.deckHeightRestored");
        }
        Entity CreatePaintObject(Record r,Entity prefab,EntityArchetype source,ObjectTransform transform){
            bool known=decalArchetypes.TryGetValue(source,out var final);
            long startCreate=PaintTimestamp();
            var e=EntityManager.CreateEntity(known?final:source);long created=PaintTimestamp();r.Paint.Add(e);
            if(!known){
                // Learn from the native prefab's actual component layout, before any per-decal removal state.
                EntityManager.AddComponent<GeneratedPaint>(e);
                if(!EntityManager.HasComponent<Created>(e))EntityManager.AddComponent<Created>(e);
                if(!EntityManager.HasComponent<Updated>(e))EntityManager.AddComponent<Updated>(e);
                if(EntityManager.HasComponent<Owner>(e))EntityManager.RemoveComponent<Owner>(e);
                // GroundHeightSystem adjusts unowned objects without an explicit elevation.
                // We already place each generated object in world space on its road.
                if(!EntityManager.HasComponent<Game.Objects.Elevation>(e))EntityManager.AddComponent<Game.Objects.Elevation>(e);
                EntityManager.AddComponent<RoadDecalAnchor>(e);
                decalArchetypes.Add(source,EntityManager.GetChunk(e).Archetype);
            }
            EntityManager.SetComponentData(e,new PrefabRef{m_Prefab=prefab});
            RememberDecal(e,transform);EntityManager.SetComponentData(e,transform);CountCreation(startCreate,created,false,!known);TestTrace.Count("paint.createdObject");
            return e;
        }
    }
}
