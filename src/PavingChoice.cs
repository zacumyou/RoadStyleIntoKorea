using System;
using System.Security.Cryptography;
using System.Text;
using Colossal.Serialization.Entities;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 [InternalBufferCapacity(0)]
 public struct PavingChoice : IBufferElementData, ISerializable {
    public int Section, Kind, Style;
    public float Min, Max;
    public uint SurfaceA, SurfaceB, SurfaceC, SurfaceD;
    public bool WorldLocked;
    internal uint4 Surface {
        get => new uint4(SurfaceA,SurfaceB,SurfaceC,SurfaceD);
        set { SurfaceA=value.x; SurfaceB=value.y; SurfaceC=value.z; SurfaceD=value.w; }
    }
    internal static uint4 SurfaceKey(string id) {
        using(var hash=SHA256.Create()) {
            var b=hash.ComputeHash(Encoding.UTF8.GetBytes(id));
            return new uint4(BitConverter.ToUInt32(b,0),BitConverter.ToUInt32(b,4),BitConverter.ToUInt32(b,8),BitConverter.ToUInt32(b,12));
        }
    }
    public void Serialize<T>(T writer) where T:IWriter {
        writer.Write(2); writer.Write(Section); writer.Write(Kind); writer.Write(Style);
        writer.Write(Min); writer.Write(Max); writer.Write(WorldLocked);
        writer.Write(SurfaceA); writer.Write(SurfaceB); writer.Write(SurfaceC); writer.Write(SurfaceD);
    }
    public void Deserialize<T>(T reader) where T:IReader {
        reader.Read(out int version); reader.Read(out Section); reader.Read(out Kind); reader.Read(out Style);
        reader.Read(out Min); reader.Read(out Max);
        Surface=default; WorldLocked=false;
        if(version==2){
            reader.Read(out WorldLocked); reader.Read(out SurfaceA); reader.Read(out SurfaceB);
            reader.Read(out SurfaceC); reader.Read(out SurfaceD);
        }
        if(version!=1&&version!=2 || Style<0 || Style>PavingPolicy.StyleCount)Style=0;
    }
 }
}
