using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  bool SnapTextRow(Entity owner,Drive lane,ref float3 point,ref float3 forward){
   var keys=UnityEngine.InputSystem.Keyboard.current;
   if(keys!=null&&(keys.leftCtrlKey.isPressed||keys.rightCtrlKey.isPressed))return false;
   var origin=point;var direction=forward;float best=3.5f;float3 result=point,facing=forward;bool found=false;
   void Consider(ManualDecalChoice c){
    ManualPose(owner,c,out var p,out var f);
    var delta=origin-p;float across=math.abs(math.dot(delta,Geometry.Left(f)));
    if(across<1.5f||across>math.max(7,2*lane.Width)||math.abs(delta.y)>1.5f||math.dot(direction,f)<.85f)return;
    if(!lane.Arc.IntersectPlane(p,f,out float at)||at<0||at>lane.Arc.Length)return;
    var next=lane.Arc.At(at);float distance=math.distance(next,origin);
    if(distance>=best||math.abs(math.dot(next-p,f))>.18f)return;
    var tangent=lane.Arc.Direction(at);
    if(math.dot(direction,tangent)<0)tangent=-tangent;
    if(math.dot(f,tangent)<.85f)return;
    found=true;best=distance;result=next;facing=tangent;
   }
   if(EntityManager.HasBuffer<ManualDecalChoice>(owner))
    foreach(var choice in EntityManager.GetBuffer<ManualDecalChoice>(owner,true))
     if(choice.Kind==6)Consider(choice);
   point=result;forward=facing;return found;
  }
 }
}
