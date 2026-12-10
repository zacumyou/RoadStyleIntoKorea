using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal static class DrawnJunctionDeck {
  // Each approach starts with its two half-sections touching. At the far end
  // each inner rim must meet the next approach at the same 3D point.
  internal static SidewalkFootprint Build(List<(Bezier4x3 Left,Bezier4x3 Right)> arms){
   if(arms.Count<3)return null;
   const float toleranceSq=.05f*.05f;
   var visited=new bool[arms.Count];
   var corners=new float3[arms.Count];
   int current=0;
   for(int i=0;i<arms.Count;i++){
    if(current<0||visited[current])return null;
    visited[current]=true;
    var arm=arms[current];
    if(!math.all(math.isfinite(arm.Left.a+arm.Left.b+arm.Left.c+arm.Left.d))||
       !math.all(math.isfinite(arm.Right.a+arm.Right.b+arm.Right.c+arm.Right.d))||
       math.distancesq(arm.Left.a,arm.Right.a)>toleranceSq)return null;
    corners[i]=arm.Left.d;
    int next=-1;
    for(int j=0;j<arms.Count;j++){
     if(j==current||math.distancesq(arm.Right.d,arms[j].Left.d)>toleranceSq)continue;
     if(next>=0)return null;
     next=j;
    }
    current=next;
   }
   if(current!=0)return null;
   // Restrict the central fan to a convex, nondegenerate ring. Its chords
   // must never shortcut a concave corner or a disconnected block of roads.
   float winding=0;
   for(int i=0;i<corners.Length;i++){
    var a=corners[i].xz;var edge=corners[(i+1)%corners.Length].xz-a;
    for(int j=0;j<corners.Length;j++){
     if(j==i||j==(i+1)%corners.Length)continue;
     var delta=corners[j].xz-a;float side=edge.x*delta.y-edge.y*delta.x;
     if(math.abs(side)<.0001f)return null;
     if(winding==0)winding=math.sign(side);
     if(side*winding<=0)return null;
    }
   }
   var deck=new SidewalkFootprint();
   foreach(var arm in arms)deck.Add(arm.Left,arm.Right);
   for(int i=1;i+1<corners.Length;i++)deck.AddTriangle(corners[0],corners[i],corners[i+1]);
   return deck;
  }
 }
}
