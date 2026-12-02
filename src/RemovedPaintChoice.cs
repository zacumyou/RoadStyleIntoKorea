using Colossal.Serialization.Entities;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 public struct RemovedPaintChoice : IBufferElementData, ISerializable {
  public Entity Prefab;
  public float3 Position;
  public ulong NameKey;
  internal static ulong Key(string name){
   if(string.IsNullOrEmpty(name))return 0;
   ulong hash=14695981039346656037UL;
   foreach(char c in name)hash=unchecked((hash^c)*1099511628211UL);
   return hash;
  }
  internal bool Matches(Entity prefab,ulong key)=>NameKey!=0?NameKey==key:Prefab!=Entity.Null&&Prefab==prefab;
  public void Serialize<T>(T writer) where T:IWriter{
   writer.Write(2);writer.Write(Prefab);writer.Write(Position);writer.Write(NameKey);
  }
  public void Deserialize<T>(T reader) where T:IReader{
   reader.Read(out int version);reader.Read(out Prefab);reader.Read(out Position);
   NameKey=0;if(version==2)reader.Read(out NameKey);
   if((version!=1&&version!=2)||!math.all(math.isfinite(Position))){Prefab=Entity.Null;NameKey=0;}
  }
 }
}
