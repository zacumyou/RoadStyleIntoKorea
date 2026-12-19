using Colossal.Serialization.Entities;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 public struct GuideChoice:IBufferElementData,ISerializable {
  public float3 Start,End;public bool CleanupOnly;
  internal Entity From,To;internal int FromLane,ToLane;
  // Version 3 references can map to Entity.Null when the referenced road was demolished.
  // Retain the identity-based format until that choice is retired.
  bool unmappedRoute;
  internal bool StoredRoute=>unmappedRoute||From!=Entity.Null||To!=Entity.Null;
  internal bool HasRoute=>From!=Entity.Null&&To!=Entity.Null;
  internal (Entity,int,Entity,int) Route=>(From,FromLane,To,ToLane);
  public void Serialize<T>(T w) where T:IWriter {
   w.Write(StoredRoute?3:2);w.Write(Start);w.Write(End);w.Write(CleanupOnly);
   if(StoredRoute){w.Write(From);w.Write(FromLane);w.Write(To);w.Write(ToLane);}
  }
  public void Deserialize<T>(T r) where T:IReader {
   this=default;r.Read(out int v);r.Read(out Start);r.Read(out End);if(v>=2)r.Read(out CleanupOnly);
   if(v==3){r.Read(out From);r.Read(out FromLane);r.Read(out To);r.Read(out ToLane);unmappedRoute=!HasRoute;}
   if(v<1||v>3||!math.all(math.isfinite(Start))||!math.all(math.isfinite(End)))this=default;
  }
 }
}
