using Colossal.Serialization.Entities;using Unity.Entities;
namespace RoadStyleIntoKorea {
 public struct ParallelLaneMember:IBufferElementData,ISerializable {
  public Entity Value;
  public void Serialize<T>(T w) where T:IWriter {w.Write(Value);}
  public void Deserialize<T>(T r) where T:IReader {r.Read(out Value);}
 }
}
