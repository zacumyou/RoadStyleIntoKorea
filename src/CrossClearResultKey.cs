using System.Collections.Generic;
using System.IO;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 internal static class CrossClearResultKey {
  internal static string Create(Bezier4x3 curve,List<Geometry.Arc> crossings,List<float> widths,float clearance,List<float3> origins,List<float3> normals){
   using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream)){
    writer.Write("RSIK-cross-clear-314-v1");CurveResultData.Write(writer,curve);writer.Write(clearance);
    writer.Write(crossings.Count);for(int i=0;i<crossings.Count;i++){CurveResultData.Write(writer,crossings[i].Curve);writer.Write(widths[i]);}
    writer.Write(origins.Count);for(int i=0;i<origins.Count;i++){CurveResultData.Write(writer,origins[i]);CurveResultData.Write(writer,normals[i]);}
    writer.Flush();return PavingResultCache.Hash(stream.ToArray());
   }
  }
 }
}
