using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Common;
using Game.Prefabs;
using Game.Simulation;
using Game.Tools;
using Unity.Entities;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Newtonsoft.Json.Linq;
namespace RoadStyleIntoKorea {
 // Small native road construction fixture, enabled only by the leased adapter.
 public partial class RoadTestFixture:ToolBaseSystem {
  public override string toolID=>"RSIK.TestFixture";
  public override PrefabBase GetPrefab()=>null;
  public override bool TrySetPrefab(PrefabBase p)=>false;
  readonly List<Entity> definitions=new List<Entity>();JArray graph;int frame;bool commit;
  public readonly List<string> ErrorDetails=new List<string>();
  public string State="idle";public int Errors,PreviewEdges;
  public void Prepare(JArray value){if(value==null||value.Count<1||value.Count>32)throw new ArgumentException("1..32 road definitions required");graph=(JArray)value.DeepClone();State="queued";frame=0;commit=false;World.GetExistingSystemManaged<ToolSystem>().activeTool=this;}
  public void Commit(){if(State!="ready"||Errors>0)throw new Exception("Native preview is not valid");commit=true;}
  protected override void OnStopRunning(){Clear();applyMode=ApplyMode.Clear;base.OnStopRunning();}
  void Clear(){foreach(var e in definitions)if(EntityManager.Exists(e))EntityManager.DestroyEntity(e);definitions.Clear();}
  float3 Point(JToken token){var p=token as JArray;if(p==null||p.Count!=2)throw new ArgumentException("Point must be x,z");float x=(float)p[0],z=(float)p[1];if(!math.isfinite(x)||!math.isfinite(z)||math.abs(x)>12000||math.abs(z)>12000)throw new Exception("Point out of bounds");var data=World.GetExistingSystemManaged<TerrainSystem>().GetHeightData();var v=new float3(x,0,z);v.y=TerrainUtils.SampleHeight(ref data,v);return v;}
  protected override JobHandle OnUpdate(JobHandle deps){
   applyMode=ApplyMode.None;deps.Complete();
   try{
    if(State=="queued"){
     if(frame++==0){Clear();applyMode=ApplyMode.Clear;return deps;}
     var ps=World.GetExistingSystemManaged<PrefabSystem>();
     foreach(var item in graph){
      var name=(string)item["prefab"];if(!ps.TryGetPrefab(new PrefabID("RoadPrefab",name),out var prefab)||!ps.TryGetEntity(prefab,out var pe)||!EntityManager.HasComponent<RoadData>(pe))throw new Exception("Road prefab unavailable: "+name);
      var a=Point(item["a"]);var d=Point(item["d"]);var b=item["b"]!=null?Point(item["b"]):math.lerp(a,d,1f/3);var c=item["c"]!=null?Point(item["c"]):math.lerp(a,d,2f/3);var curve=new Bezier4x3(a,b,c,d);
      if(MathUtils.Length(curve)<20||MathUtils.Length(curve)>800)throw new Exception("Road length must be 20..800m");
      var e=EntityManager.CreateEntity(typeof(CreationDefinition),typeof(NetCourse),typeof(Updated));definitions.Add(e);
      EntityManager.SetComponentData(e,new CreationDefinition{m_Prefab=pe,m_RandomSeed=12345+definitions.Count});
      EntityManager.SetComponentData(e,new NetCourse{m_Curve=curve,m_Length=MathUtils.Length(curve),m_FixedIndex=-1,m_StartPosition=new CoursePos{m_Position=a,m_Rotation=Game.Net.NetUtils.GetNodeRotation(b-a),m_CourseDelta=0,m_ParentMesh=-1,m_Flags=CoursePosFlags.IsFirst},m_EndPosition=new CoursePos{m_Position=d,m_Rotation=Game.Net.NetUtils.GetNodeRotation(d-c),m_CourseDelta=1,m_ParentMesh=-1,m_Flags=CoursePosFlags.IsLast}});
     }
     State="checking";frame=0;
    }else if(State=="checking"&&++frame>=20){
     m_ErrorQuery.CompleteDependency();Errors=m_ErrorQuery.CalculateEntityCount();ErrorDetails.Clear();
     using(var es=m_ErrorQuery.ToEntityArray(Allocator.Temp))foreach(var e in es){
      if(EntityManager.HasBuffer<Game.Notifications.IconElement>(e))foreach(var item in EntityManager.GetBuffer<Game.Notifications.IconElement>(e,true)){
       if(!EntityManager.HasComponent<PrefabRef>(item.m_Icon))continue;var p=EntityManager.GetComponentData<PrefabRef>(item.m_Icon).m_Prefab;
       if(EntityManager.HasComponent<ToolErrorData>(p))ErrorDetails.Add(EntityManager.GetComponentData<ToolErrorData>(p).m_Error.ToString());
      }
     }
     using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Game.Net.Edge>(),ComponentType.Exclude<Deleted>()))PreviewEdges=q.CalculateEntityCount();
     State=Errors==0&&PreviewEdges>0?"ready":"blocked";
    }else if(commit){commit=false;Clear();applyMode=ApplyMode.Apply;State="applying";frame=0;}
    else if(State=="applying"&&++frame>=20){State="applied";World.GetExistingSystemManaged<ToolSystem>().activeTool=World.GetExistingSystemManaged<DefaultToolSystem>();}
   }catch(Exception e){State="failed: "+e.Message;Clear();applyMode=ApplyMode.Clear;}
   return deps;
  }
 }
}
