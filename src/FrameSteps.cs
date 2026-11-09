using System;
using System.Collections.Generic;
namespace RoadStyleIntoKorea {
 // Only managed snapshots may be retained by the supplied iterator.
 internal sealed class FrameSteps:IDisposable {
  IEnumerator<int> steps;
  bool advancing, cancelRequested;
  internal FrameSteps(IEnumerator<int> steps){this.steps=steps;}
  internal bool Advance(Func<bool> withinBudget,Func<IEnumerator<int>,bool> next,int limit=16){
   if(steps==null||cancelRequested)return false;
   advancing=true;
   try{
    for(int i=0;i<limit;i++){
     if(!next(steps)||cancelRequested){Dispose();return false;}
     // Negative yield is an asynchronous dependency, not another cheap CPU step.
     if(steps.Current<0||!withinBudget())break;
    }
    return true;
   }catch{Dispose();throw;}
   finally{advancing=false;if(cancelRequested)Dispose();}
  }
  // A dependent refresh can cancel us from inside MoveNext. Disposing an active
  // compiler-generated iterator clears its nested enumerator mid-foreach.
  public void Dispose(){cancelRequested=true;if(advancing)return;var current=steps;steps=null;current?.Dispose();}
 }
}
