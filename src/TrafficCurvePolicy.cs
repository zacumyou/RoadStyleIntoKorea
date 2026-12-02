using Colossal.Mathematics;using Unity.Mathematics;
namespace RoadStyleIntoKorea {internal static class TrafficCurvePolicy {
 // Stop synchronization may trim an approach end. Extending the next road's
 // start upstream makes its node connector double back over the approach.
 internal static bool ExtendsRoadStart(Bezier4x3 source,float3 start){
  var forward=math.normalizesafe((source.b-source.a).xz,math.normalizesafe((source.d-source.a).xz));
  return math.dot((start-source.a).xz,forward)<-.05f;
 }
 internal static bool Valid(Bezier4x3 curve,float length)=>math.all(math.isfinite(curve.a))&&math.all(math.isfinite(curve.b))&&math.all(math.isfinite(curve.c))&&math.all(math.isfinite(curve.d))&&math.isfinite(length)&&length>.001f;
}}
