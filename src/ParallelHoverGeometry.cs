using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal static class ParallelHoverGeometry {
  // A zero course or endpoint elevation selects vanilla terrain fitting. This flag
  // is relative to terrain and does not add height to the authored world positions.
  internal static float CourseElevation(float surface,float terrain){
   float delta=surface-terrain;
   return math.abs(delta)>=.001f?delta:delta<0?-.001f:.001f;
  }
  internal static bool MatchesCourse(Bezier4x3 actual,Bezier4x3 expected){
   float first=math.distancesq(actual.a,expected.a),last=math.distancesq(actual.a,expected.d);
   if(!(math.min(first,last)<=.01f))return false;
   if(last<first)expected=Geometry.Reverse(expected);
   // Keep the five-point tolerance, rejecting unrelated endpoints before cubic evaluation.
   if(!(math.distancesq(actual.d,expected.d)<=.01f))return false;
   for(int i=1;i<=3;i++)
    if(!(math.distancesq(Geometry.Position(actual,i*.25f),Geometry.Position(expected,i*.25f))<=.01f))return false;
   return true;
  }
  // Compare the gap to the bisector of the two tangents. This allows a gentle
  // bend while rejecting endpoints on the far side of the road or another deck.
  internal static float ContinuationError(Bezier4x3 incoming,Bezier4x3 outgoing,bool through=false){
   var a=incoming.d-incoming.c;var b=outgoing.b-outgoing.a;
   var forward=math.normalizesafe(a.xz);var next=math.normalizesafe(b.xz);
   float alignment=math.dot(forward,next);
   if(alignment<.87f)return float.PositiveInfinity;
   var axis=math.normalizesafe(forward+next);
   var delta=outgoing.a-incoming.d;
   float along=math.dot(delta.xz,axis);
   float lateral=math.abs(axis.x*delta.z-axis.y*delta.x);
   float grade=.5f*(a.y/math.max(.001f,math.length(a.xz))+b.y/math.max(.001f,math.length(b.xz)));
   float vertical=math.abs(delta.y-along*grade);
   if(along<-.12f||along>(through?24f:16f)||lateral>.8f||vertical>.45f)return float.PositiveInfinity;
   return lateral+vertical+.03f*math.abs(along)+1f-alignment;
  }
  // A drag can span a longer trimmed junction than a snap to an installed end.
  // Measure the sideways miss along the mean tangent, including on graded roads.
  internal static float DragJoinError(Bezier4x3 incoming,Bezier4x3 outgoing){
   float3 a=Geometry.Tangent(incoming,1),b=Geometry.Tangent(outgoing,0);
   var f=math.normalizesafe(a.xz);var n=math.normalizesafe(b.xz);
   float alignment=math.dot(f,n);var delta=outgoing.a-incoming.d;
   if(alignment<=.5f||math.lengthsq(delta)>=32f*32f)return float.PositiveInfinity;
   var axis=math.normalizesafe(f+n);
   float along=math.dot(delta.xz,axis),side=math.abs(delta.x*axis.y-delta.z*axis.x);
   float grade=.5f*(a.y/math.max(.001f,math.length(a.xz))+b.y/math.max(.001f,math.length(b.xz)));
   float vertical=math.abs(delta.y-along*grade);
   if(along<-.15f||side>1.25f||vertical>1f)return float.PositiveInfinity;
   return 2f*side+vertical+1f-alignment+.02f*math.max(0,along);
  }
  internal static float DragPositionPenalty(float original,float candidate,float startWidth,float width,bool sameAnchor){
   if(!math.isfinite(original)||!math.isfinite(candidate))return sameAnchor?0:1.4f;
   float deviation=math.abs(original-candidate)*width;
   bool similarWidth=math.abs(startWidth-width)<=math.max(.5f,width*.08f);
   if(deviation>1.35f&&(similarWidth||!sameAnchor))return float.PositiveInfinity;
   return math.min(4f,2f*deviation)+(sameAnchor?0f:1.4f);
  }
  internal static bool TryCrossFraction(float2 left,float2 right,float2 endpoint,float2 axis,out float fraction){
   var span=right-left;var delta=endpoint-left;
   float cross=span.x*axis.y-span.y*axis.x;
   fraction=0;if(math.abs(cross)<.1f)return false;
   fraction=(delta.x*axis.y-delta.y*axis.x)/cross;
   return fraction>=0&&fraction<=1;
  }
  internal static Bezier4x3 Join(Bezier4x3 incoming,Bezier4x3 outgoing){
   float handle=math.distance(incoming.d,outgoing.a)/3f;
   return new Bezier4x3(incoming.d,incoming.d+Geometry.Tangent(incoming,1)*handle,
    outgoing.a-Geometry.Tangent(outgoing,0)*handle,outgoing.a);
  }
  internal static float Radius(float metresPerPixel)=>math.clamp(12f*metresPerPixel,3.25f,5f);
  internal static float Retention(float metresPerPixel)=>math.clamp(2.5f*metresPerPixel,.16f,.40f);

  internal static bool KeepPrevious(float previous,float best,float scale)=>
   math.isfinite(previous)&&previous<=best+Retention(scale);

  // The native hit can be snapped to a lane. Intersect the pointer with the
  // surface elevation so distances refer to what is under the cursor.
  internal static float3 PointerAtHeight(Line3.Segment ray,float3 fallback){
   float dy=ray.b.y-ray.a.y;
   if(math.abs(dy)<.001f)return fallback;
   float t=(fallback.y-ray.a.y)/dy;
   return t>=0&&t<=1?math.lerp(ray.a,ray.b,t):fallback;
  }

  internal static float Score(float3 point,float3 hit,float radius,bool reference=false){
   float dy=math.abs(point.y-hit.y);
   float distance=math.distance(point.xz,hit.xz);
   return dy>2f||distance>radius?float.PositiveInfinity:distance+.35f*dy-(reference?.8f:0f);
  }

  // A near miss on a thin installed mesh may win only after all direct hits.
  // Find the smallest box padding hit by the visible part of the ray.
  internal static float MeshPadding(Bounds3 bounds,Line3.Segment ray,float limit,out float depth){
   depth=0;
   if(MathUtils.Intersect(bounds,ray,out float2 exact)){depth=math.max(0,exact.x);return 0;}
   if(limit==0)return float.PositiveInfinity;
   float lo=0,hi=limit;
   if(!MathUtils.Intersect(new Bounds3(bounds.min-hi,bounds.max+hi),ray,out float2 entry))return float.PositiveInfinity;
   depth=math.max(0,entry.x);
   for(int n=0;n<4;n++){
    float mid=(lo+hi)*.5f;
    if(MathUtils.Intersect(new Bounds3(bounds.min-mid,bounds.max+mid),ray,out entry)){hi=mid;depth=math.max(0,entry.x);}
    else lo=mid;
   }
   return hi;
  }

  internal static bool PreferMesh(float padding,float depth,float bestPadding,float bestDepth)=>
   math.isfinite(padding)&&(padding<bestPadding||padding==bestPadding&&depth<bestDepth);

  internal static int DotCount(float length,float spacing)=>math.clamp((int)math.round(length/spacing),1,128);
  internal static float DotDistance(int index,int count,float length,float time){
   float step=length/count;
   return (index+math.frac(time*.9f/step))*step;
  }
 }
}
