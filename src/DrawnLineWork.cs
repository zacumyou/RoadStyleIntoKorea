using System;
using Unity.Entities;
using Unity.Mathematics;
using Colossal.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 long drawnWorkStarted,drawnRegistrationWait;int drawnWorkSteps;
 FrameSteps drawnWork;Entity drawnWorkOwner,drawnWorkPrefab;
 DrawnLineChoice[] drawnWorkChoices;ManualDecalChoice[] drawnWorkManual;
 float3 drawnOrigin,drawnForward;float drawnLength,drawnWidth;Bezier4x3 drawnCurve;bool drawnRoad,drawnManualChanged;
 void BeginDrawnWork(Entity owner){
  if(drawnWork!=null)throw new InvalidOperationException("Concurrent drawn line restore");
  drawnWorkStarted=System.Diagnostics.Stopwatch.GetTimestamp();drawnWorkSteps=0;drawnRegistrationWait=0;
  shoulderWorkInvalid=false;drawnWorkOwner=owner;drawnWorkPrefab=Prefab(owner);drawnWorkChoices=ChoiceBuffer<DrawnLineChoice>(owner);drawnWorkManual=ChoiceBuffer<ManualDecalChoice>(owner);
  LineFrame(owner,out drawnOrigin,out drawnForward,out drawnLength,out drawnWidth);drawnRoad=IsRoad(owner);drawnCurve=drawnRoad?CurveOf(owner):default;
  drawnManualChanged=manualGeometryChanged;drawnWork=new FrameSteps(BuildDrawnLineSteps(owner).GetEnumerator());TestTrace.Count("manual.drawnWorkStarted");
 }
 static bool SameDrawnInputs<T>(T[] a,T[] b)where T:struct{
  if(a==null||b==null)return a==null&&b==null;
  if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(!a[i].Equals(b[i]))return false;return true;
 }
 bool DrawnChoicesCurrent(Entity owner){
  bool has=EntityManager.HasBuffer<DrawnLineChoice>(owner);if(!has)return drawnWorkChoices==null;if(drawnWorkChoices==null)return false;
  var buffer=EntityManager.GetBuffer<DrawnLineChoice>(owner,true);if(buffer.Length!=drawnWorkChoices.Length)return false;
  for(int i=0;i<buffer.Length;i++)if(!SameDrawnChoice(buffer[i],drawnWorkChoices[i]))return false;return true;
 }
 bool DrawnManualCurrent(Entity owner){
  bool has=EntityManager.HasBuffer<ManualDecalChoice>(owner);if(!has)return drawnWorkManual==null;if(drawnWorkManual==null)return false;
  var buffer=EntityManager.GetBuffer<ManualDecalChoice>(owner,true);if(buffer.Length!=drawnWorkManual.Length)return false;
  for(int i=0;i<buffer.Length;i++)if(!SameManualChoice(buffer[i],drawnWorkManual[i]))return false;return true;
 }
 internal static bool SameDrawnChoice(DrawnLineChoice a,DrawnLineChoice b)=>a.Style==b.Style&&a.Group==b.Group&&a.FillGroup==b.FillGroup&&a.FillMode==b.FillMode&&a.FillDecal==b.FillDecal&&a.FillSpacing.Equals(b.FillSpacing)&&a.FillMirror==b.FillMirror&&a.FillAngle.Equals(b.FillAngle)&&a.FillWidth.Equals(b.FillWidth)&&a.Width.Equals(b.Width)&&a.Phase.Equals(b.Phase)&&a.GuardSurface==b.GuardSurface&&a.Local.a.Equals(b.Local.a)&&a.Local.b.Equals(b.Local.b)&&a.Local.c.Equals(b.Local.c)&&a.Local.d.Equals(b.Local.d);
 internal static bool SameManualChoice(ManualDecalChoice a,ManualDecalChoice b)=>a.Kind==b.Kind&&a.Symbol==b.Symbol&&a.T.Equals(b.T)&&a.Offset.Equals(b.Offset)&&a.Height.Equals(b.Height)&&a.Width.Equals(b.Width)&&a.Reverse==b.Reverse&&a.NodePlacement==b.NodePlacement&&a.LocalPosition.Equals(b.LocalPosition)&&a.Direction.Equals(b.Direction);
 bool DrawnWorkCurrent()=>DrawnWorkInvalidReason()==null;
 string DrawnWorkInvalidReason(){
  if(shoulderWorkInvalid)return "shoulder-run";
  var owner=drawnWorkOwner;if(!LineOwner(owner))return "owner-invalid";
  if(Prefab(owner)!=drawnWorkPrefab||IsRoad(owner)!=drawnRoad)return "prefab-or-type";
  LineFrame(owner,out var origin,out var forward,out var length,out var width);
  if(!origin.Equals(drawnOrigin)||!forward.Equals(drawnForward)||length!=drawnLength||width!=drawnWidth||drawnRoad&&!Geometry.SameCurve(CurveOf(owner),drawnCurve))return "owner-geometry";
  if(!DrawnChoicesCurrent(owner))return "line-selection";
  if(!DrawnManualCurrent(owner))return "manual-selection";return null;
 }
 void FinishDrawnRegistrationWait(){if(drawnRegistrationWait==0)return;TestTrace.Sample("Latency.DrawnRegistrationWait",System.Diagnostics.Stopwatch.GetTimestamp()-drawnRegistrationWait);drawnRegistrationWait=0;}
 void CancelDrawnWork(Entity owner,string reason="release"){
  if(drawnWork==null||drawnWorkOwner!=owner)return;
  FinishDrawnRegistrationWait();TestTrace.Count("manual.drawnCancel."+reason);TestTrace.Count("manual.drawnCancelledSteps",drawnWorkSteps);
  TestTrace.Event("DRAWN_WORK",$"cancel owner={owner} reason={reason} steps={drawnWorkSteps} wallMs={(System.Diagnostics.Stopwatch.GetTimestamp()-drawnWorkStarted)*1000.0/System.Diagnostics.Stopwatch.Frequency:F3}");
  drawnWork.Dispose();drawnWork=null;drawnWorkOwner=Entity.Null;drawnWorkChoices=null;drawnWorkManual=null;TestTrace.Count("manual.drawnWorkCancelled");
 }
 bool AdvanceDrawnWork(){
  FinishDrawnRegistrationWait();var watch=System.Diagnostics.Stopwatch.StartNew();
  bool more=drawnWork.Advance(()=>watch.Elapsed.TotalMilliseconds<2,steps=>{
   drawnWorkSteps++;using(RuntimeCostTrace.Measure("DrawnStep"))using(TestTrace.Measure("DrawnLines.BuildDrawnLines"))return steps.MoveNext();
  },32);
  if(more){TestTrace.Count("manual.drawnWorkYield");return true;}
  TestTrace.Count("manual.drawnCompletedSteps",drawnWorkSteps);
  var owner=drawnWorkOwner;drawnWork=null;drawnWorkOwner=Entity.Null;drawnWorkChoices=null;drawnWorkManual=null;
  manualGeometryChanged=drawnManualChanged;manualDirty.Remove(owner);ReconcileDecalSpacing(owner,false);ObserveOwnerShape(owner);TestTrace.Count("manual.drawnWorkCompleted");return false;
 }
}}
