using System.Collections.Generic;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 // Tracks inputs to color-guide clearance only. Modular upright props are not
 // clearance obstacles; their persistent placement stays in the road buffer.
 internal sealed class ManualColorInputs {
  readonly List<ManualDecalChoice> current=new List<ManualDecalChoice>();
  internal void Begin()=>current.Clear();
  internal void Include(ManualDecalChoice choice){
   if(choice.Kind!=ManualDecalChoice.Modular)current.Add(choice);
  }
  internal bool Finish(ManualDecalChoice[] previous,bool geometryChanged,out ManualDecalChoice[] snapshot){
   snapshot=previous;
   bool changed=current.Count!=(previous?.Length??0);
   for(int i=0;!changed&&i<current.Count;i++)changed=!Same(current[i],previous[i]);
   if(changed)snapshot=current.Count==0?null:current.ToArray();
   return changed||(geometryChanged&&current.Count>0);
  }
  static bool Same(ManualDecalChoice a,ManualDecalChoice b)=>
   a.Kind==b.Kind&&a.Symbol==b.Symbol&&a.T.Equals(b.T)&&a.Offset.Equals(b.Offset)&&
   a.Height.Equals(b.Height)&&a.Width.Equals(b.Width)&&a.Reverse==b.Reverse&&a.NodePlacement==b.NodePlacement&&
   a.LocalPosition.Equals(b.LocalPosition)&&a.Direction.Equals(b.Direction);
 }
}
