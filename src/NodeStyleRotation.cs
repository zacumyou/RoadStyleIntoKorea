using Colossal.Mathematics;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal static class NodeStyleRotation {
  internal static float2 Heading(quaternion rotation){
   if(!math.all(math.isfinite(rotation.value))||math.lengthsq(rotation.value)<.5f)return default;
   return math.normalizesafe(math.forward(rotation).xz);
  }
  internal static bool TryTurn(float2 before,float2 after,out float2 turn){
   turn=default;
   if(math.lengthsq(before)<.5f||math.lengthsq(after)<.5f||math.distancesq(before,after)<1e-14f)return false;
   turn=math.normalize(new float2(math.dot(before,after),before.y*after.x-before.x*after.y));
   return true;
  }
  internal static float3 Rotate(float3 p,float2 turn)=>new float3(turn.x*p.x+turn.y*p.z,p.y,turn.x*p.z-turn.y*p.x);
  internal static Bezier4x3 Rotate(Bezier4x3 c,float2 turn)=>new Bezier4x3(Rotate(c.a,turn),Rotate(c.b,turn),Rotate(c.c,turn),Rotate(c.d,turn));
  internal static ManualDecalChoice Rotate(ManualDecalChoice pose,float2 turn){
   pose.LocalPosition=Rotate(pose.LocalPosition,turn);pose.Direction=Rotate(pose.Direction,turn);return pose;
  }
 }
 public partial class StyleSystem {
  bool ReorientNodeChoices(Entity node,float2 before,float2 after){
   if(!NodeStyleRotation.TryTurn(before,after,out var turn))return false;
   if(EntityManager.HasBuffer<ManualDecalChoice>(node)){
    var choices=EntityManager.GetBuffer<ManualDecalChoice>(node);
    for(int i=0;i<choices.Length;i++)if(choices[i].NodePlacement)choices[i]=NodeStyleRotation.Rotate(choices[i],turn);
    manualDirty.Add(node);
   }
   if(EntityManager.HasBuffer<DrawnLineChoice>(node)){
    var choices=EntityManager.GetBuffer<DrawnLineChoice>(node);
    // Node line coordinates use forward and left at unit scale, a fixed rotation of XZ.
    for(int i=0;i<choices.Length;i++){var c=choices[i];c.Local=NodeStyleRotation.Rotate(c.Local,turn);choices[i]=c;}
    DirtyRelatedFills(node);manualDirty.Add(node);
   }
   if(EntityManager.HasBuffer<GuideChoice>(node)){
    var choices=EntityManager.GetBuffer<GuideChoice>(node);
    for(int i=0;i<choices.Length;i++){var c=choices[i];if(c.CleanupOnly)continue;
     c.Start=NodeStyleRotation.Rotate(c.Start,turn);c.End=NodeStyleRotation.Rotate(c.End,turn);choices[i]=c;}
    guideDirty.Add(node);
   }
   if(EntityManager.HasBuffer<RemovedPaintChoice>(node)&&!EntityManager.HasComponent<Game.Net.Curve>(node)){
    var choices=EntityManager.GetBuffer<RemovedPaintChoice>(node);
    for(int i=0;i<choices.Length;i++){var c=choices[i];c.Position=NodeStyleRotation.Rotate(c.Position,turn);choices[i]=c;}
   }
   return true;
  }
 }
}
