using Colossal.Mathematics;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal enum ParallelAnchor { Other, Center, Outer, Curb, Shoulder, SharedRoadside, Rail }
 internal struct ParallelDragGuide {
  internal Entity Owner;
  internal Bezier4x3 Tail,Head;
  internal bool AllowHead,Custom;
  internal float Fraction,StartWidth;
  internal ParallelAnchor Anchor;
  internal bool Active=>Owner!=Entity.Null;

  internal float Order(Bezier4x3 first,Bezier4x3 last,float fraction,float width,bool sameAnchor,out bool flipStroke,out bool flipPath){
   float best=float.PositiveInfinity;
   bool head=false,reverse=false;
   var tail=Tail;var backwards=Head;float original=Fraction,startWidth=StartWidth;
   void Compare(Bezier4x3 incoming,Bezier4x3 outgoing,bool atHead,bool reversed){
    float error=ParallelHoverGeometry.DragJoinError(incoming,outgoing);
    if(!math.isfinite(error))return;
    error+=ParallelHoverGeometry.DragPositionPenalty(atHead?1-original:original,reversed?1-fraction:fraction,startWidth,width,sameAnchor);
    if(error<best){best=error;head=atHead;reverse=reversed;}
   }
   Compare(tail,first,false,false);Compare(tail,Geometry.Reverse(last),false,true);
   if(AllowHead){Compare(backwards,first,true,false);Compare(backwards,Geometry.Reverse(last),true,true);}
   flipStroke=head;flipPath=reverse;return best;
  }
 }
}
