using System;
using System.Collections.Generic;
using Game.Prefabs;
using Unity.Collections;
using Unity.Entities;

namespace RoadStyleIntoKorea
{
    internal sealed class AssetCatalog
    {
        internal static string Crosswalk(int size)=>CrosswalkStylePolicy.Asset(size);
        internal const string White="CSKREdgeWhiteSolid6mNetLane";
        internal static string DottedEdge(EdgeStyle style)=>style==EdgeStyle.WhiteSolid?"CSKREdgeWhiteDotted6mNetLane":style==EdgeStyle.YellowSolid?"CSKREdgeYellowDotted6mNetLane":style==EdgeStyle.YellowDouble?"CSKREdgeYellowDoubleDotted6mNetLane":"";
        internal const string BoundaryCrack="CSKRLaneBoundaryCrack8mNetLane";
        internal const string UTurnZone="CSKRUTurnZone8mNetLane";
        internal const string Diamond="CSKRRoadMarkingCrosswalkWarningDecal";
        internal Dictionary<string,Entity> Named {get;private set;}=new Dictionary<string,Entity>(StringComparer.Ordinal);
        internal Dictionary<Entity,string> Names {get;private set;}=new Dictionary<Entity,string>();
        internal static string Arrow(string type)=>"CSKRLaneDirectionArrow"+type+"Decal";
        internal static string Edge(EdgeStyle s)=>s==EdgeStyle.WhiteSolid?White:s==EdgeStyle.YellowSolid?"CSKREdgeYellowSolid6mNetLane":s==EdgeStyle.YellowDouble?"CSKREdgeYellowDouble6mNetLane":s==EdgeStyle.YellowZigzag?"CSKREdgeYellowZigzag6mNetLane":"";
        EntityManager manager;
        Dictionary<string,List<Entity>> duplicates=new Dictionary<string,List<Entity>>(StringComparer.Ordinal);
        int generation;
        readonly Dictionary<string,Entity> winners=new Dictionary<string,Entity>(StringComparer.Ordinal);
        readonly HashSet<string> requested=new HashSet<string>(StringComparer.Ordinal);
        internal readonly Dictionary<string,Entity> Dividers=new Dictionary<string,Entity>(StringComparer.Ordinal);
        internal int DividerRevision {get;private set;}
        internal int Revision {get;private set;}
        static bool Divider(string name)=>name=="Car Lane Line"||name.EndsWith(" Car Lane Line",StringComparison.Ordinal);
        void Track(string name,Entity e){
            if(Names.TryGetValue(e,out var same)){if(same==name)return;Forget(e);}
            if(Named.TryGetValue(name,out var prior)&&prior!=e&&!Valid(manager,prior))Forget(prior);
            Register(Named,duplicates,name,e);Names[e]=name;winners.Remove(name);
            if(Divider(name)){Dividers[name]=e;DividerRevision++;}
            if(Managed(name)){Revision++;requested.Remove(name);}
        }
        void Forget(Entity e){
            if(!Names.TryGetValue(e,out var key))return;
            Names.Remove(e);winners.Remove(key);
            Entity fallback=Entity.Null;
            if(duplicates.TryGetValue(key,out var list)){
                list.Remove(e);if(list.Count>0)fallback=list[0];
                if(list.Count<2)duplicates.Remove(key);
            }
            if(!Named.TryGetValue(key,out var current)||current!=e)return;
            if(fallback!=Entity.Null)Named[key]=fallback;else Named.Remove(key);
            if(Divider(key)){Dividers.Remove(key);DividerRevision++;}
            if(Managed(key))Revision++;
        }
        void Miss(string name){if(Managed(name)){requested.Add(name);RetryRequested=true;}}
        bool Typed(string key,Entity e)=>IsLane(key)?manager.HasComponent<NetLaneGeometryData>(e):manager.HasComponent<ObjectData>(e);
        // Try the native index first. Mod-specific hashes may require the entity fallback.
        internal bool Probe(string key){
            if(prefabSystem==null||!Managed(key))return false;
            var id=new PrefabID(IsLane(key)?"NetLaneGeometryPrefab":"StaticObjectPrefab",key);
            if(!prefabSystem.TryGetPrefab(id,out var p)||p==null||p.name!=key||
               !prefabSystem.TryGetEntity(p,out var e)||!Valid(manager,e)||!Typed(key,e))return false;
            Track(key,e);return true;
        }
        internal void ProbeMissing(){
            if(requested.Count==0)return;
            probeKeys.Clear();
            foreach(var key in requested){probeKeys.Add(key);if(probeKeys.Count==32)break;}
            foreach(var key in probeKeys)if(Probe(key))requested.Remove(key);
            RetryRequested=requested.Count!=0;
        }
        readonly List<string> probeKeys=new List<string>(32);
        internal bool RetryRequested {get;private set;}
        internal void Reset(){
            generation++;Revision++;DividerRevision++;winners.Clear();requested.Clear();Dividers.Clear();previousCount=0;catalogVersion=-1;Named.Clear();Names.Clear();duplicates.Clear();prefabSystem=null;RetryRequested=false;
        }
        static bool Managed(string key)=>key.StartsWith("CSKR",StringComparison.Ordinal)||key=="NA Car Stop Line";
        static bool IsLane(string key)=>key.EndsWith("NetLane",StringComparison.Ordinal)||key=="NA Car Stop Line";
        static bool Valid(EntityManager em,Entity e)=>e!=Entity.Null&&em.Exists(e)&&!em.HasComponent<Game.Common.Deleted>(e)&&!em.HasComponent<Game.Tools.Temp>(e);
        static void Register(Dictionary<string,Entity> named,Dictionary<string,List<Entity>> extra,string name,Entity e){
            if(Managed(name)&&named.TryGetValue(name,out var old)&&old!=e){
                if(!extra.TryGetValue(name,out var list))extra.Add(name,list=new List<Entity>{old});
                if(!list.Contains(e))list.Add(e);
            }
            named[name]=e;
        }
        internal List<Entity> Alternatives(string name)=>duplicates.TryGetValue(name,out var list)?list:null;
        internal Entity Get(string name){
            if(!Named.TryGetValue(name,out var e)){
                Miss(name);
                return Entity.Null;
            }
            if(!Managed(name))return e;
            if(duplicates.TryGetValue(name,out var list)){
                if(winners.TryGetValue(name,out var winner)&&Valid(manager,winner)&&Typed(name,winner))return winner;
                // Never cache a wrong-type fallback: components can become ready later.
                Entity best=Entity.Null;int rank=0;
                foreach(var option in list){
                    if(!Valid(manager,option))continue;
                    int score=(IsLane(name)?manager.HasComponent<NetLaneGeometryData>(option):manager.HasComponent<ObjectData>(option))?2:1;
                    if(score>rank||score==rank&&option.Index<best.Index){rank=score;best=option;}
                }
                if(rank==2)winners[name]=best;else winners.Remove(name);
                e=best;
            }
            if(Valid(manager,e))return e;
            Miss(name);return Entity.Null;
        }
        PrefabSystem prefabSystem;
        internal string Name(Entity e){
            if(Names.TryGetValue(e,out var n))return n;
            // RoadBuilder can register new prefabs after our initial city-load catalog.
            if(prefabSystem!=null&&Valid(manager,e)&&prefabSystem.TryGetPrefab<PrefabBase>(e,out var p)&&p!=null){string name=p.name;Track(name,e);return name;}
            return "";
        }
        internal void Refresh(EntityManager em,PrefabSystem ps)
        {
            foreach(var step in RefreshSteps(em,ps)){}
        }
        // Only managed entity IDs cross frames. Publish a complete catalog atomically;
        // disposal during preload/cancellation leaves the previous catalog intact.
        internal IEnumerable<int> RefreshSteps(EntityManager em,PrefabSystem ps)
        {
            int started=generation;
            int version=em.GetComponentOrderVersion<PrefabData>();
            var extra=new Dictionary<string,List<Entity>>(StringComparer.Ordinal);
            var dividers=new Dictionary<string,Entity>(StringComparer.Ordinal);
            Entity[] snapshot;
            using(var q=em.CreateEntityQuery(ComponentType.ReadOnly<PrefabData>()))
            using(var entities=q.ToEntityArray(Allocator.Temp))snapshot=entities.ToArray();
            yield return 0;
            var named=new Dictionary<string,Entity>(snapshot.Length,StringComparer.Ordinal);
            var names=new Dictionary<Entity,string>(snapshot.Length);
            for(int i=0;i<snapshot.Length;i++){
                var e=snapshot[i];
                if(Valid(em,e)&&ps.TryGetPrefab<PrefabBase>(e,out var p)&&p!=null){string name=p.name;Register(named,extra,name,e);names[e]=name;if(Divider(name))dividers[name]=e;}
                if((i&255)==255)yield return 0;
            }
            // A manual rescan or a world reset may have superseded this iterator.
            if(started!=generation)yield break;
            generation++;Revision++;DividerRevision++;winners.Clear();requested.Clear();
            previous=snapshot;previousCount=snapshot.Length;
            Dividers.Clear();foreach(var kv in dividers)Dividers[kv.Key]=kv.Value;
            manager=em;duplicates=extra;RetryRequested=false;
            prefabSystem=ps;Named=named;Names=names;catalogVersion=version;
        }
        Entity[] previous=Array.Empty<Entity>(),scratch=Array.Empty<Entity>();
        int previousCount;
        // Only IDs survive a frame. An explicit refresh/reset invalidates older scans.
        internal IEnumerable<int> Changes(EntityManager em,bool retry){
            if(prefabSystem==null)yield break;
            int start=generation,version=em.GetComponentOrderVersion<PrefabData>(),count;
            // No structural signal: restrict the fallback to the missing prefab types.
            bool lanes=false,objects=false;
            foreach(var key in requested){if(IsLane(key))lanes=true;else objects=true;}
            if(retry&&!objects&&!lanes)lanes=objects=true;
            RetryRequested=false;requested.Clear();
            using(var query=retry?em.CreateEntityQuery(new EntityQueryDesc{
                All=new[]{ComponentType.ReadOnly<PrefabData>()},
                Any=lanes&&objects?new[]{ComponentType.ReadOnly<NetLaneGeometryData>(),ComponentType.ReadOnly<ObjectData>()}:
                    new[]{lanes?ComponentType.ReadOnly<NetLaneGeometryData>():ComponentType.ReadOnly<ObjectData>()}
            }):em.CreateEntityQuery(ComponentType.ReadOnly<PrefabData>()))
            using(var entities=query.ToEntityArray(Allocator.Temp)){
                count=entities.Length;
                if(scratch.Length<count)scratch=new Entity[count+1024];
                if(count!=0)NativeArray<Entity>.Copy(entities,scratch,count);
            }
            yield return 0;
            int length=retry?count:Math.Max(previousCount,count);
            for(int i=0;i<length;i++){
                if(start!=generation)yield break;
                bool same=!retry&&i<count&&i<previousCount&&previous[i]==scratch[i];
                if(!retry&&!same&&i<previousCount&&!Valid(em,previous[i]))Forget(previous[i]);
                if(i<count){
                    var e=scratch[i];
                    // The typed fallback also catches an in-place name change.
                    if((retry||!Names.ContainsKey(e))&&Valid(em,e)&&
                       prefabSystem.TryGetPrefab<PrefabBase>(e,out var p)&&p!=null){
                        Track(p.name,e);
                    }
                }
                if((i&255)==255)yield return 0;
            }
            if(start!=generation)yield break;
            if(retry)yield break;
            var swap=previous;previous=scratch;scratch=swap;previousCount=count;
            catalogVersion=version;
        }
        int catalogVersion;
        internal bool CatalogCurrent(EntityManager em)=>catalogVersion==em.GetComponentOrderVersion<PrefabData>();
        internal int RequiredCount=>required.Count;
        int requirementMask=-1;
        readonly HashSet<string> required=new HashSet<string>();
        readonly List<string> missing=new List<string>();
        // Borrowed result, consumed synchronously by callers; not a readiness cache.
        internal List<string> Missing(EntityManager em,Settings s)
        {
            int mask=(s.UTurnZones?1:0)|(s.LaneBoundaryCracks?2:0)|(s.Crosswalks?4:0)|((s.SolidApproach||s.LeftGuides)?8:0)|(s.StopLines?16:0)|(s.Diamonds?32:0)|(s.EdgeLines?64:0)|(s.Arrows?128:0);
            if(mask!=requirementMask){
            requirementMask=mask;required.Clear();
            if(s.UTurnZones)required.Add(UTurnZone);
            if(s.LaneBoundaryCracks)required.Add(BoundaryCrack);
            if(s.Crosswalks)foreach(int size in new[]{2,3,4,13})required.Add(Crosswalk(size));
            required.Add(White); // Automatic staggered lane dividers also use the solid white asset.
            if(s.StopLines)required.Add("NA Car Stop Line");
            if(s.Diamonds)required.Add(Diamond);
            if(s.EdgeLines)foreach(var v in new[]{EdgeStyle.WhiteSolid,EdgeStyle.YellowSolid,EdgeStyle.YellowDouble,EdgeStyle.YellowZigzag})required.Add(Edge(v));
            if(s.Arrows)foreach(var v in new[]{"Straight","Left","Right","StraightLeft","StraightRight","LeftRight","StraightLeftRight","UTurn","LeftUTurn","DiagonalLeft","DiagonalRight"})required.Add(Arrow(v));
            }
            missing.Clear();
            foreach(var n in required){var e=Get(n);bool lane=IsLane(n);if(e==Entity.Null||!em.Exists(e)||(lane?!em.HasComponent<NetLaneGeometryData>(e):!em.HasComponent<ObjectData>(e)))missing.Add(n);}
            return missing;
        }
    }
}
