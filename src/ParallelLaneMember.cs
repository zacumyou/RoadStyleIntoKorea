using Colossal.Serialization.Entities;using Unity.Entities;
namespace RoadStyleIntoKorea {
 // Optional provenance. Older standalone lanes can still be recognized geometrically.
 public struct ParallelSourceRoad:IComponentData,ISerializable {
  public Entity Road;
  public void Serialize<T>(T w) where T:IWriter {w.Write(Road);}
  public void Deserialize<T>(T r) where T:IReader {r.Read(out Road);}
 }
 public struct ParallelLaneMember:IBufferElementData,ISerializable {
  public Entity Value;
  public void Serialize<T>(T w) where T:IWriter {w.Write(Value);}
  public void Deserialize<T>(T r) where T:IReader {r.Read(out Value);}
 }
}
