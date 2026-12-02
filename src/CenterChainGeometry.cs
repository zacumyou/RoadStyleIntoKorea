using System.Collections.Generic;
using Colossal.Mathematics;

namespace RoadStyleIntoKorea {
 internal static class CenterChainGeometry {
  internal static IEnumerable<(Bezier4x3 Curve,bool Second)> Parts(List<Bezier4x3> sections,bool sameStyle){
   if(sameStyle){foreach(var section in sections)yield return (section,false);yield break;}
   var arcs=new Geometry.Arc[sections.Count];float total=0;
   for(int i=0;i<arcs.Length;i++){arcs[i]=new Geometry.Arc(sections[i]);total+=arcs[i].Length;}
   float distance=0;
   foreach(var arc in arcs){
    float split=total*.5f-distance;
    if(split>=arc.Length)yield return (arc.Curve,false);
    else if(split<=0)yield return (arc.Curve,true);
    else{yield return (arc.Slice(0,split),false);yield return (arc.Slice(split,arc.Length),true);}
    distance+=arc.Length;
   }
  }
 }
}
